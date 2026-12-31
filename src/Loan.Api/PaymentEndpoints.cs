using System.ComponentModel.DataAnnotations;
using System.Security.Claims;
using Common;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.EntityFrameworkCore;

namespace Loan.Api;

public sealed record PaymentResponse(
    Guid Id, Guid LoanId, Guid CustomerId, Guid InstitutionId, DateOnly PaymentDate, long AmountPaidInFils);

public sealed record UploadPaymentsRequest([property: Required, MinLength(1), MaxLength(500)] IReadOnlyList<PaymentUpload> Payments);

public sealed record PaymentUpload(
    Guid LoanId,
    DateOnly PaymentDate,
    [property: Range(typeof(long), "1", "1000000000000")] long AmountPaidInFils);

public enum UploadOutcome { Accepted, Rejected }

public sealed record UploadResult(int Row, UploadOutcome Outcome, string? Reason);

public sealed record UploadPaymentsResponse(int Accepted, int Rejected, IReadOnlyList<UploadResult> Results);

public static class PaymentEndpoints
{
    public static void MapPayments(this WebApplication app)
    {
        app.MapGet("/api/v1/customers/{customerId:guid}/payments/recent", GetRecentAsync).WithTags("Payments").RequireAnyRole()
            .WithSummary("Get the last 5 payments of a customer");
        // Decision: a bank uploads payments for its own loans. The credit bureau can upload them for the loans of every bank.
        app.MapPost("/api/v1/payments/upload", UploadAsync).WithTags("Payments").RequireAnyRole()
            .ProducesValidationProblem()
            .WithSummary("Upload recent payments. Each row gets its own result, numbered from 1");
    }

    private static async Task<Ok<List<PaymentResponse>>> GetRecentAsync(Guid customerId, LoanDb db, ClaimsPrincipal user, CancellationToken ct) =>
        TypedResults.Ok(await db.Payments.AsNoTracking().VisibleTo(Caller.From(user))
            .Where(p => p.CustomerId == customerId)
            .OrderByDescending(p => p.PaymentDate).ThenByDescending(p => p.Id)
            .Take(5)
            .Select(p => new PaymentResponse(p.Id, p.LoanId, p.CustomerId, p.InstitutionId, p.PaymentDate, p.AmountPaidInFils))
            .ToListAsync(ct));

    private static async Task<Results<Ok<UploadPaymentsResponse>, ValidationProblem>> UploadAsync(
        UploadPaymentsRequest request, LoanDb db, ClaimsPrincipal user, TimeProvider clock, CancellationToken ct)
    {
        if (request.Payments.Any(payment => payment is null))
            return ApiDefaults.Invalid("Payments", "A row cannot be null.");

        var caller = Caller.From(user);
        var loanIds = request.Payments.Select(p => p.LoanId).Distinct().ToArray();

        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        // Decision: lock the loans, so two uploads at the same time cannot overpay one loan. EF Core sends the values as parameters.
        var loans = await db.Loans
            .FromSql($"SELECT * FROM loans WHERE id = ANY({loanIds}) AND ({caller.IsBureau} OR institution_id = {caller.InstitutionId}) ORDER BY id FOR UPDATE")
            .ToDictionaryAsync(l => l.Id, ct);
        var paid = await db.Payments.Where(p => loanIds.Contains(p.LoanId)).GroupBy(p => p.LoanId)
            .ToDictionaryAsync(group => group.Key, group => group.Sum(p => p.AmountPaidInFils), ct);

        var results = request.Payments.Select((payment, index) => Process(payment, index + 1)).ToList();
        await db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);

        return TypedResults.Ok(new UploadPaymentsResponse(
            results.Count(r => r.Outcome == UploadOutcome.Accepted),
            results.Count(r => r.Outcome == UploadOutcome.Rejected),
            results));

        UploadResult Process(PaymentUpload row, int number)
        {
            // The loan of another bank gets the same answer as an unknown loan, so a bank learns nothing about it.
            if (!loans.TryGetValue(row.LoanId, out var loan)) return Reject("The loan does not exist.");
            if (loan.Status == LoanStatus.Closed) return Reject("The loan is closed.");
            if (row.PaymentDate < loan.StartDate || row.PaymentDate > clock.Today())
                return Reject("The payment date must be between the loan start date and today.");

            var outstanding = LoanSchedule.For(loan).TotalPayableInFils - paid.GetValueOrDefault(loan.Id);
            if (row.AmountPaidInFils > outstanding) return Reject($"The amount is more than the outstanding {outstanding} fils.");

            db.Payments.Add(new PaymentRecord
            {
                Id = Guid.CreateVersion7(),
                LoanId = loan.Id,
                CustomerId = loan.CustomerId,
                InstitutionId = loan.InstitutionId,
                PaymentDate = row.PaymentDate,
                AmountPaidInFils = row.AmountPaidInFils,
            });
            paid[loan.Id] = paid.GetValueOrDefault(loan.Id) + row.AmountPaidInFils;
            // Decision: a loan closes by itself when it is fully paid. The brief names no function to close a loan.
            if (row.AmountPaidInFils == outstanding) loan.Status = LoanStatus.Closed;
            return new(number, UploadOutcome.Accepted, null);

            UploadResult Reject(string reason) => new(number, UploadOutcome.Rejected, reason);
        }
    }
}

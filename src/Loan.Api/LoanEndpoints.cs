using System.ComponentModel.DataAnnotations;
using System.Security.Claims;
using Common;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.EntityFrameworkCore;

namespace Loan.Api;

public sealed record LoanResponse(
    Guid Id, Guid CustomerId, Guid InstitutionId, string InstitutionName, DateOnly StartDate, int TenorMonths,
    long AmountInFils, decimal AnnualRatePercent, LoanStatus Status);

// Decision: the institution is not a field here. It always comes from the token, so a bank cannot create a loan for another bank.
public sealed record CreateLoanRequest(
    Guid CustomerId,
    DateOnly StartDate,
    [property: Range(1, 480)] int TenorMonths,
    [property: Range(typeof(long), "1", "1000000000000")] long AmountInFils,
    [property: Range(typeof(decimal), "0", "100"), MaxDecimals(3)] decimal AnnualRatePercent);

// PostgreSQL would round extra decimals without an error, so the API refuses them.
[AttributeUsage(AttributeTargets.Property)]
public sealed class MaxDecimalsAttribute(int decimals) : ValidationAttribute($"The field {{0}} can have at most {decimals} decimals.")
{
    public override bool IsValid(object? value) => value is not decimal number || decimal.Round(number, decimals) == number;
}

public sealed record BankCustomerResponse(Guid CustomerId, string CivilId, string Name, int OpenLoans);

public sealed record DelinquentLoanResponse(LoanResponse Loan, int OverdueInstalments, DateOnly OldestDueDate);

public sealed record ActiveLoanTotalResponse(Guid CustomerId, int LoanCount, long TotalAmountInFils);

public sealed record NextPaymentResponse(Guid LoanId, string InstitutionName, DateOnly DueDate, long AmountDueInFils, bool IsOverdue);

public static class LoanEndpoints
{
    private const int CustomerPageSize = 200;
    private static readonly DateOnly EarliestStart = new(2000, 1, 1);

    public static void MapLoans(this WebApplication app)
    {
        app.MapPost("/api/v1/loans", CreateAsync).WithTags("Loans").RequireRole(Role.BankUser)
            .ProducesValidationProblem()
            .ProducesProblem(StatusCodes.Status409Conflict).ProducesProblem(StatusCodes.Status422UnprocessableEntity)
            .ProducesProblem(StatusCodes.Status503ServiceUnavailable)
            .WithSummary("Create a loan for a customer");

        app.MapGet("/api/v1/customers", GetBankCustomersAsync).WithTags("Loans").RequireRole(Role.BankUser)
            .ProducesProblem(StatusCodes.Status503ServiceUnavailable)
            .WithSummary("List the customers who have a loan at the bank of the user, 200 at a time. For the next page, send the last customerId as after");

        // Decision: this service does not own customers, so an unknown customer gives an empty answer here and 404 in the customer service.
        var loans = app.MapGroup("/api/v1/customers/{customerId:guid}").WithTags("Loans").RequireAnyRole()
            .ProducesProblem(StatusCodes.Status503ServiceUnavailable);

        loans.MapGet("/loans", async (Guid customerId, LoanDb db, InstitutionClient institutions, ClaimsPrincipal user, CancellationToken ct) =>
            {
                var names = await institutions.GetNamesAsync(Caller.From(user), ct);
                return TypedResults.Ok((await LoansOf(customerId, db, user).ToListAsync(ct)).Select(loan => ToResponse(loan, names[loan.InstitutionId])));
            })
            .WithSummary("List the loans of a customer");
        loans.MapGet("/loans/delinquent", GetDelinquentAsync)
            .WithSummary("Get the delinquent loans of a customer");
        loans.MapGet("/loans/active-total", GetActiveTotalAsync)
            .WithSummary("Get the total amount of the open loans that are not in a pending court case");
        loans.MapGet("/payments/next-due", GetNextPaymentAsync)
            .WithSummary("Get the next payment that is due, or 204 when nothing is due");
    }

    private static async Task<Results<Created<LoanResponse>, ValidationProblem, ProblemHttpResult>> CreateAsync(
        CreateLoanRequest request, LoanDb db, CustomerClient customers, ClaimsPrincipal principal, TimeProvider clock, CancellationToken ct)
    {
        // Decision: past dates are allowed, because a bank also registers its existing loans.
        if (request.StartDate < EarliestStart || request.StartDate > clock.Today().AddYears(1))
            return ApiDefaults.Invalid("StartDate", $"The start date must be between {EarliestStart:yyyy-MM-dd} and one year from today.");

        // Decision: without the eligibility check there is no loan. A block that disappears during an outage is no block.
        var eligibility = await customers.GetEligibilityAsync(request.CustomerId, ct);
        if (eligibility is null)
            return TypedResults.Problem("The customer does not exist.", statusCode: StatusCodes.Status422UnprocessableEntity);
        if (!eligibility.CanReceiveLoan)
            return TypedResults.Problem("The customer is blocked from receiving a loan.", statusCode: StatusCodes.Status409Conflict);

        var caller = Caller.From(principal);
        var loan = new LoanRecord
        {
            Id = Guid.CreateVersion7(),
            CustomerId = request.CustomerId,
            InstitutionId = caller.InstitutionId,
            StartDate = request.StartDate,
            TenorMonths = request.TenorMonths,
            AmountInFils = request.AmountInFils,
            AnnualRatePercent = request.AnnualRatePercent,
        };
        db.Loans.Add(loan);
        await db.SaveChangesAsync(ct);
        return TypedResults.Created($"/api/v1/customers/{loan.CustomerId}/loans", ToResponse(loan, caller.InstitutionName));
    }

    // Decision: all banks share the customers, so a customer belongs to a bank through a loan. That is why this list is in the loan service.
    private static async Task<Ok<List<BankCustomerResponse>>> GetBankCustomersAsync(
        Guid? after, LoanDb db, CustomerClient customers, ClaimsPrincipal user, CancellationToken ct)
    {
        var page = await db.Loans.AsNoTracking().VisibleTo(Caller.From(user))
            .Where(l => after == null || l.CustomerId > after)
            .GroupBy(l => l.CustomerId)
            .Select(g => new { CustomerId = g.Key, OpenLoans = g.Count(l => l.Status == LoanStatus.Open) })
            .OrderBy(c => c.CustomerId).Take(CustomerPageSize).ToListAsync(ct);
        var names = await customers.GetNamesAsync(page.Select(c => c.CustomerId), ct);
        return TypedResults.Ok(page.ConvertAll(c => new BankCustomerResponse(
            c.CustomerId, names[c.CustomerId].CivilId, names[c.CustomerId].Name, c.OpenLoans)));
    }

    private static async Task<Ok<List<DelinquentLoanResponse>>> GetDelinquentAsync(
        Guid customerId, LoanDb db, InstitutionClient institutions, ClaimsPrincipal user, TimeProvider clock, GracePeriod grace, CancellationToken ct)
    {
        var names = await institutions.GetNamesAsync(Caller.From(user), ct);
        var delinquent = new List<DelinquentLoanResponse>();
        foreach (var (loan, paid) in await OpenLoansWithPaidAsync(LoansOf(customerId, db, user), ct))
        {
            var schedule = LoanSchedule.For(loan);
            var overdue = schedule.OverdueCount(paid, clock.Today(), grace.Days);
            if (overdue > 0) delinquent.Add(new(ToResponse(loan, names[loan.InstitutionId]), overdue, schedule.NextDue(paid)!.DueDate));
        }
        return TypedResults.Ok(delinquent);
    }

    private static async Task<Ok<ActiveLoanTotalResponse>> GetActiveTotalAsync(
        Guid customerId, LoanDb db, ClaimsPrincipal user, CancellationToken ct)
    {
        var amounts = await LoansOf(customerId, db, user)
            .Where(l => l.Status == LoanStatus.Open && l.Litigations.All(c => c.Status != LitigationStatus.Pending))
            .Select(l => l.AmountInFils).ToListAsync(ct);
        return TypedResults.Ok(new ActiveLoanTotalResponse(customerId, amounts.Count, amounts.Sum()));
    }

    private static async Task<Results<Ok<NextPaymentResponse>, NoContent>> GetNextPaymentAsync(
        Guid customerId, LoanDb db, InstitutionClient institutions, ClaimsPrincipal user, TimeProvider clock, CancellationToken ct)
    {
        var names = await institutions.GetNamesAsync(Caller.From(user), ct);
        var next = (await OpenLoansWithPaidAsync(LoansOf(customerId, db, user), ct))
            .Select(item => (item.Loan, Due: LoanSchedule.For(item.Loan).NextDue(item.Paid)))
            .Where(item => item.Due is not null)
            .Select(item => new NextPaymentResponse(item.Loan.Id, names[item.Loan.InstitutionId], item.Due!.DueDate, item.Due.AmountInFils, item.Due.DueDate < clock.Today()))
            .OrderBy(payment => payment.DueDate)
            .FirstOrDefault();
        return next is null ? TypedResults.NoContent() : TypedResults.Ok(next);
    }

    private static IQueryable<LoanRecord> LoansOf(Guid customerId, LoanDb db, ClaimsPrincipal user) =>
        db.Loans.AsNoTracking().VisibleTo(Caller.From(user)).Where(l => l.CustomerId == customerId).OrderBy(l => l.StartDate).ThenBy(l => l.Id);

    private static async Task<List<(LoanRecord Loan, long Paid)>> OpenLoansWithPaidAsync(IQueryable<LoanRecord> loans, CancellationToken ct) =>
        (await loans.Where(l => l.Status == LoanStatus.Open)
            .Select(l => new { Loan = l, Paid = l.Payments.Sum(p => p.AmountPaidInFils) }).ToListAsync(ct))
        .ConvertAll(item => (item.Loan, item.Paid));

    private static LoanResponse ToResponse(LoanRecord loan, string institutionName) => new(
        loan.Id, loan.CustomerId, loan.InstitutionId, institutionName, loan.StartDate, loan.TenorMonths,
        loan.AmountInFils, loan.AnnualRatePercent, loan.Status);
}

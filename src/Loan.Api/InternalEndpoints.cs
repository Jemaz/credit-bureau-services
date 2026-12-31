using System.ComponentModel.DataAnnotations;
using Common;
using Microsoft.EntityFrameworkCore;

namespace Loan.Api;

public sealed record GuiltyVerdict(long LoanAmountInFils, DateOnly VerdictDate);

public sealed record CreditFacts(
    Guid CustomerId, int ActiveLoans, int Delinquencies, IReadOnlyList<GuiltyVerdict> GuiltyVerdicts);

public static class InternalEndpoints
{
    // Decision: this service reports facts and the scoring service grades them, so the grade rules live in one place.
    public static void MapInternal(this WebApplication app) =>
        app.MapPost("/internal/credit-facts", GetCreditFactsAsync).RequireService().ExcludeFromDescription();

    private static async Task<IResult> GetCreditFactsAsync(
        [MaxLength(200)] Guid[] customerIds, LoanDb db, TimeProvider clock, GracePeriod grace, CancellationToken ct)
    {
        var loans = await db.Loans.AsNoTracking().Include(l => l.Payments).Where(l => customerIds.Contains(l.CustomerId)).ToListAsync(ct);
        var guilty = await db.Litigations.AsNoTracking().Include(l => l.Loan)
            .Where(l => customerIds.Contains(l.CustomerId) && l.Status == LitigationStatus.Guilty).ToListAsync(ct);
        var loansOf = loans.ToLookup(l => l.CustomerId);
        var guiltyOf = guilty.ToLookup(l => l.CustomerId);

        return TypedResults.Ok(customerIds.Select(id => new CreditFacts(
            id,
            loansOf[id].Count(l => l.Status == LoanStatus.Open),
            loansOf[id].Sum(l => LoanSchedule.For(l).DelinquencyCount(l.Payments, clock.Today(), grace.Days)),
            guiltyOf[id].Select(l => new GuiltyVerdict(l.Loan.AmountInFils, l.VerdictDate!.Value)).ToList())));
    }
}

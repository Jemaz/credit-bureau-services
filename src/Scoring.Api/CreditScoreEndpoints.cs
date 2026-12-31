using Common;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.EntityFrameworkCore;

namespace Scoring.Api;

public sealed record CreditScoreResponse(Guid CustomerId, Grade Grade, DateTimeOffset CalculatedAt);

public sealed record GradeChangeResponse(Grade Grade, DateTimeOffset CalculatedAt);

public static class CreditScoreEndpoints
{
    private const int HistoryLimit = 200;

    // Decision: a bank may read the grade, which covers the loans of all banks, but not the loans behind it.
    public static void MapCreditScores(this WebApplication app)
    {
        var scores = app.MapGroup("/api/v1/customers/{customerId:guid}/credit-score").WithTags("Credit scores").RequireAnyRole()
            .ProducesProblem(StatusCodes.Status404NotFound);

        scores.MapGet("/", async Task<Results<Ok<CreditScoreResponse>, ProblemHttpResult>> (Guid customerId, ScoringDb db, CancellationToken ct) =>
                await FindAsync(customerId, db, ct) is { } score ? TypedResults.Ok(score) : NotFound("The customer has no grade yet."))
            .WithSummary("Get the latest credit score grade from the timed job");
        scores.MapPost("/recalculate", RecalculateAsync)
            .ProducesProblem(StatusCodes.Status503ServiceUnavailable)
            .WithSummary("Calculate the credit score grade now");
        // Decision: only the credit bureau reads the history. A bank needs just the current grade to decide on a loan.
        scores.MapGet("/history", GetHistoryAsync).RequireRole(Role.CreditBureauUser)
            .WithSummary("Get the last 200 changes of the credit score grade, newest first");
    }

    private static async Task<Results<Ok<CreditScoreResponse>, ProblemHttpResult>> RecalculateAsync(
        Guid customerId, ScoringDb db, CustomerClient customers, Scorer scorer, CancellationToken ct)
    {
        if (!await customers.ExistsAsync(customerId, ct)) return NotFound("The customer does not exist.");
        await scorer.ScoreAsync([customerId], ct);
        return TypedResults.Ok((await FindAsync(customerId, db, ct))!);
    }

    private static async Task<Results<Ok<List<GradeChangeResponse>>, ProblemHttpResult>> GetHistoryAsync(Guid customerId, ScoringDb db, CancellationToken ct)
    {
        var changes = await db.CreditScoreHistory.Where(c => c.CustomerId == customerId)
            .OrderByDescending(c => c.CalculatedAt).ThenByDescending(c => c.Id).Take(HistoryLimit)
            .Select(c => new GradeChangeResponse(c.Grade, c.CalculatedAt)).ToListAsync(ct);
        return changes.Count > 0 ? TypedResults.Ok(changes) : NotFound("The customer has no grade yet.");
    }

    private static Task<CreditScoreResponse?> FindAsync(Guid customerId, ScoringDb db, CancellationToken ct) =>
        db.CreditScores.AsNoTracking().Where(s => s.CustomerId == customerId)
            .Select(s => new CreditScoreResponse(s.CustomerId, s.Grade, s.CalculatedAt))
            .SingleOrDefaultAsync(ct);

    private static ProblemHttpResult NotFound(string detail) => TypedResults.Problem(detail, statusCode: StatusCodes.Status404NotFound);
}

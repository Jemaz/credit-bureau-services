using Common;
using Microsoft.EntityFrameworkCore;

namespace Scoring.Api;

public sealed class Scorer(ScoringDb db, LoanClient loans, CustomerClient customers, Actor actor, TimeProvider clock)
{
    public async Task ScoreAsync(IReadOnlyList<Guid> customerIds, CancellationToken ct)
    {
        // Decision: the time is taken before the facts are read, and an older calculation never replaces a newer one.
        // So the timed job cannot overwrite a manual recalculation with older data.
        var calculatedAt = clock.GetUtcNow();
        var grades = (await loans.GetFactsAsync(customerIds, ct))
            .Select(facts => (facts.CustomerId, Grade: GradeRules.Evaluate(facts, clock.Today()))).ToList();

        // Decision: the block comes before the grade is saved, so a new F is never visible while the customer can still get a loan.
        // If the customer service does not answer, the grade is not saved and the next run tries again.
        var blocked = grades.Where(g => GradeRules.BlocksLoans(g.Grade)).Select(g => g.CustomerId).ToList();
        if (blocked.Count > 0) await customers.BlockAsync(blocked, ct);

        foreach (var (customerId, grade) in grades) await SaveAsync(customerId, grade, calculatedAt, ct);
    }

    // Decision: the grade and its history are saved in one transaction, so they always agree. The first statement also locks the row
    // of the customer, so two calculations at the same time cannot record the same change twice.
    private async Task SaveAsync(Guid customerId, Grade grade, DateTimeOffset calculatedAt, CancellationToken ct)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        // This statement does not pass through AuditInterceptor, so it sets the audit columns itself.
        var saved = await db.Database.ExecuteSqlAsync($"""
            INSERT INTO credit_scores (customer_id, grade, calculated_at, created_at, created_by)
            VALUES ({customerId}, {grade}, {calculatedAt}, {calculatedAt}, {actor.Name})
            ON CONFLICT (customer_id) DO UPDATE SET grade = excluded.grade, calculated_at = excluded.calculated_at,
                edited_at = excluded.created_at, edited_by = excluded.created_by, deleted_at = NULL
            WHERE excluded.calculated_at >= credit_scores.calculated_at
            """, ct);

        // Decision: only a change is recorded. The job runs every minute, so a row for each run would be almost all repeats.
        if (saved > 0 && await LastRecordedAsync(customerId, ct) != grade)
        {
            db.CreditScoreHistory.Add(new GradeChange { Id = Guid.CreateVersion7(), CustomerId = customerId, Grade = grade, CalculatedAt = calculatedAt });
            await db.SaveChangesAsync(ct);
        }
        await transaction.CommitAsync(ct);
    }

    private Task<Grade?> LastRecordedAsync(Guid customerId, CancellationToken ct) =>
        db.CreditScoreHistory.Where(c => c.CustomerId == customerId)
            .OrderByDescending(c => c.CalculatedAt).ThenByDescending(c => c.Id)
            .Select(c => (Grade?)c.Grade).FirstOrDefaultAsync(ct);
}

// Decision: grades come from a timed job, so a slow calculation never delays a reader. The stored time shows how old a grade is.
public sealed class ScoringJob(IServiceScopeFactory scopes, IConfiguration config, ILogger<ScoringJob> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken ct)
    {
        using var timer = new PeriodicTimer(TimeSpan.FromSeconds(int.Parse(config.Required("Scoring:IntervalSeconds"))));
        do
        {
            try
            {
                var count = await ScoreAllAsync(ct);
                logger.LogInformation("Graded {Count} customers", count);
            }
            catch (Exception error) when (!ct.IsCancellationRequested)
            {
                logger.LogError(error, "The scoring run failed. The next run tries again");
            }
        } while (await timer.WaitForNextTickAsync(ct));
    }

    // Decision: we page through all the customers, 200 at a time.
    private async Task<int> ScoreAllAsync(CancellationToken ct)
    {
        await using var scope = scopes.CreateAsyncScope();
        var customers = scope.ServiceProvider.GetRequiredService<CustomerClient>();
        var scorer = scope.ServiceProvider.GetRequiredService<Scorer>();

        var count = 0;
        for (var ids = await customers.GetIdsAsync(null, ct); ids.Count > 0; ids = await customers.GetIdsAsync(ids[^1], ct))
        {
            await scorer.ScoreAsync(ids, ct);
            count += ids.Count;
        }
        return count;
    }
}

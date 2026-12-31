using Common;
using Microsoft.EntityFrameworkCore;

namespace Scoring.Api;

public sealed class CreditScore : AuditedRecord
{
    public required Guid CustomerId { get; init; }
    public required Grade Grade { get; set; }
    public required DateTimeOffset CalculatedAt { get; set; }
}

// One row for each change of the grade. The first row of a customer is the first grade.
public sealed class GradeChange : AuditedRecord
{
    public required Guid Id { get; init; }
    public required Guid CustomerId { get; init; }
    public required Grade Grade { get; init; }
    public required DateTimeOffset CalculatedAt { get; init; }
}

public sealed class ScoringDb(DbContextOptions<ScoringDb> options) : DbContext(options)
{
    public DbSet<CreditScore> CreditScores => Set<CreditScore>();
    public DbSet<GradeChange> CreditScoreHistory => Set<GradeChange>();

    protected override void OnModelCreating(ModelBuilder model)
    {
        model.Entity<CreditScore>(score =>
        {
            score.HasKey(s => s.CustomerId);
            score.Property(s => s.CustomerId).ValueGeneratedNever();
        });
        model.Entity<GradeChange>().HasIndex(c => new { c.CustomerId, c.CalculatedAt });
        model.AddAuditColumns();
    }
}

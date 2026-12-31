using Common;
using Microsoft.EntityFrameworkCore;

namespace Loan.Api;

public enum LoanStatus { Open, Closed }

public enum LitigationStatus { Pending, Guilty, Innocent }

public sealed class LoanRecord : AuditedRecord
{
    public required Guid Id { get; init; }
    public required Guid CustomerId { get; init; }
    public required Guid InstitutionId { get; init; }
    public required DateOnly StartDate { get; init; }
    public required int TenorMonths { get; init; }
    public required long AmountInFils { get; init; }
    public required decimal AnnualRatePercent { get; init; }
    public LoanStatus Status { get; set; }
    public List<PaymentRecord> Payments { get; } = [];
    public List<LitigationRecord> Litigations { get; } = [];
}

public sealed class PaymentRecord : AuditedRecord
{
    public required Guid Id { get; init; }
    public required Guid LoanId { get; init; }
    public LoanRecord Loan { get; init; } = null!;
    public required Guid CustomerId { get; init; }
    public required Guid InstitutionId { get; init; }
    public required DateOnly PaymentDate { get; init; }
    public required long AmountPaidInFils { get; init; }
}

public sealed class LitigationRecord : AuditedRecord
{
    public required Guid Id { get; init; }
    public required string CourtId { get; init; }
    public required Guid LoanId { get; init; }
    public LoanRecord Loan { get; init; } = null!;
    public required Guid CustomerId { get; init; }
    public required Guid InstitutionId { get; init; }
    public LitigationStatus Status { get; set; }
    public DateOnly? VerdictDate { get; set; }
}

public sealed class LoanDb(DbContextOptions<LoanDb> options) : DbContext(options)
{
    public DbSet<LoanRecord> Loans => Set<LoanRecord>();
    public DbSet<PaymentRecord> Payments => Set<PaymentRecord>();
    public DbSet<LitigationRecord> Litigations => Set<LitigationRecord>();

    protected override void OnModelCreating(ModelBuilder model)
    {
        model.Entity<LoanRecord>(loan =>
        {
            loan.HasIndex(l => l.CustomerId);
            // Decision: all money is a whole number of fils (1 Kuwaiti dinar = 1000 fils), so a stored amount never needs rounding.
            loan.Property(l => l.AnnualRatePercent).HasPrecision(6, 3);
            loan.Property(l => l.Status).HasDefaultValue(LoanStatus.Open);
            loan.ToTable(table => table.HasCheckConstraint("ck_loans_values", "amount_in_fils > 0 AND annual_rate_percent >= 0 AND tenor_months > 0"));
        });
        model.Entity<PaymentRecord>(payment =>
        {
            payment.HasIndex(p => new { p.CustomerId, p.PaymentDate });
            payment.HasOne(p => p.Loan).WithMany(l => l.Payments).HasForeignKey(p => p.LoanId).OnDelete(DeleteBehavior.Restrict);
            payment.ToTable(table => table.HasCheckConstraint("ck_payments_amount_paid", "amount_paid_in_fils > 0"));
        });
        model.Entity<LitigationRecord>(litigation =>
        {
            litigation.HasIndex(l => l.CustomerId);
            litigation.Property(l => l.CourtId).HasMaxLength(50);
            litigation.Property(l => l.Status).HasDefaultValue(LitigationStatus.Pending);
            litigation.HasOne(l => l.Loan).WithMany(l => l.Litigations).HasForeignKey(l => l.LoanId).OnDelete(DeleteBehavior.Restrict);
            litigation.ToTable(table => table.HasCheckConstraint("ck_litigations_verdict", "(status = 'Pending') = (verdict_date IS NULL)"));
        });
        model.AddAuditColumns();
    }
}

public static class Visibility
{
    // Decision: a bank sees only its own loans and payments. The bureau sees all of them.
    public static IQueryable<LoanRecord> VisibleTo(this IQueryable<LoanRecord> loans, Caller caller) =>
        caller.IsBureau ? loans : loans.Where(l => l.InstitutionId == caller.InstitutionId);

    public static IQueryable<PaymentRecord> VisibleTo(this IQueryable<PaymentRecord> payments, Caller caller) =>
        caller.IsBureau ? payments : payments.Where(p => p.InstitutionId == caller.InstitutionId);
}

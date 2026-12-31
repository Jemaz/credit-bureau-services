using Common;
using Microsoft.EntityFrameworkCore;

namespace Customer.Api;

public enum LoanEligibility { Eligible, Blocked }

public sealed class CustomerRecord : AuditedRecord
{
    public required Guid Id { get; init; }
    public required string CivilId { get; init; }
    public required string Name { get; set; }
    public required DateOnly DateOfBirth { get; set; }
    public LoanEligibility LoanEligibility { get; set; }
}

public sealed class CustomerDb(DbContextOptions<CustomerDb> options) : DbContext(options)
{
    public DbSet<CustomerRecord> Customers => Set<CustomerRecord>();

    protected override void OnModelCreating(ModelBuilder model)
    {
        model.Entity<CustomerRecord>(customer =>
        {
            customer.Property(c => c.CivilId).HasMaxLength(12).IsFixedLength();
            // Decision: a unique index on CivilId to guard against duplicates.
            customer.HasIndex(c => c.CivilId).IsUnique();
            customer.Property(c => c.Name).HasMaxLength(100);
            customer.Property(c => c.LoanEligibility).HasDefaultValue(LoanEligibility.Eligible);
        });
        model.AddAuditColumns();
    }
}

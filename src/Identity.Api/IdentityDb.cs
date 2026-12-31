using Common;
using Microsoft.EntityFrameworkCore;

namespace Identity.Api;

public sealed class Institution : AuditedRecord
{
    public required Guid Id { get; init; }
    public required string Name { get; init; }
}

public sealed class User : AuditedRecord
{
    public required Guid Id { get; init; }
    public required string Username { get; init; }
    public string PasswordHash { get; set; } = "";
    public required Guid InstitutionId { get; init; }
    public Institution Institution { get; init; } = null!;
    public required Role Role { get; init; }
    public CustomerAccess CustomerAccess { get; set; }
}

public sealed class IdentityDb(DbContextOptions<IdentityDb> options) : DbContext(options)
{
    public DbSet<Institution> Institutions => Set<Institution>();
    public DbSet<User> Users => Set<User>();

    protected override void OnModelCreating(ModelBuilder model)
    {
        model.Entity<Institution>().Property(i => i.Name).HasMaxLength(100);
        model.Entity<User>(user =>
        {
            user.Property(u => u.Username).HasMaxLength(50);
            user.HasIndex(u => u.Username).IsUnique();
            user.Property(u => u.CustomerAccess).HasDefaultValue(CustomerAccess.Read);
        });
        model.AddAuditColumns();
    }
}

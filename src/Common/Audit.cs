using System.Linq.Expressions;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.EntityFrameworkCore.Diagnostics;

namespace Common;

// Decision: every table has these columns. Only AuditInterceptor fills them, so no endpoint can forget or change them.
public abstract class AuditedRecord
{
    public DateTimeOffset CreatedAt { get; private set; }
    public DateTimeOffset? EditedAt { get; private set; }
    public DateTimeOffset? DeletedAt { get; private set; }
    public string CreatedBy { get; private set; } = Actor.System;
    public string? EditedBy { get; private set; }
}

// Decision: who makes the change is the user id or service name from the token, or "system" for the timed job and the demo data.
public sealed class Actor(IHttpContextAccessor http)
{
    public const string System = "system";

    public string Name => http.HttpContext?.User.FindFirst("sub")?.Value ?? System;
}

public sealed class AuditInterceptor(Actor actor, TimeProvider clock) : SaveChangesInterceptor
{
    public override InterceptionResult<int> SavingChanges(DbContextEventData data, InterceptionResult<int> result)
    {
        Stamp(data.Context!);
        return result;
    }

    public override ValueTask<InterceptionResult<int>> SavingChangesAsync(
        DbContextEventData data, InterceptionResult<int> result, CancellationToken ct = default)
    {
        Stamp(data.Context!);
        return ValueTask.FromResult(result);
    }

    public void Stamp(DbContext db)
    {
        foreach (var entry in db.ChangeTracker.Entries<AuditedRecord>().ToList())
        {
            switch (entry.State)
            {
                case EntityState.Added:
                    entry.Property(r => r.CreatedAt).CurrentValue = clock.GetUtcNow();
                    entry.Property(r => r.CreatedBy).CurrentValue = actor.Name;
                    break;
                case EntityState.Modified:
                    MarkEdited(entry);
                    break;
                // Decision: a delete only marks the row, so financial history is never lost. edited_by then shows who deleted it.
                case EntityState.Deleted:
                    entry.State = EntityState.Unchanged;
                    entry.Property(r => r.DeletedAt).CurrentValue = clock.GetUtcNow();
                    MarkEdited(entry);
                    break;
            }
        }
    }

    private void MarkEdited(EntityEntry<AuditedRecord> entry)
    {
        entry.Property(r => r.EditedAt).CurrentValue = clock.GetUtcNow();
        entry.Property(r => r.EditedBy).CurrentValue = actor.Name;
    }
}

public static class AuditModel
{
    // Call this last in OnModelCreating. It hides deleted rows from every query and lets a unique value be used again after a delete.
    public static void AddAuditColumns(this ModelBuilder model)
    {
        foreach (var table in model.Model.GetEntityTypes().ToList())
        {
            if (!table.ClrType.IsAssignableTo(typeof(AuditedRecord)))
                throw new InvalidOperationException($"{table.ClrType.Name} must inherit from {nameof(AuditedRecord)}.");

            var entity = model.Entity(table.ClrType);
            entity.Property(nameof(AuditedRecord.CreatedAt)).HasDefaultValueSql("now()");
            entity.Property(nameof(AuditedRecord.CreatedBy)).HasMaxLength(100).HasDefaultValue(Actor.System);
            entity.Property(nameof(AuditedRecord.EditedBy)).HasMaxLength(100);

            var row = Expression.Parameter(table.ClrType);
            var deletedAt = Expression.Property(row, nameof(AuditedRecord.DeletedAt));
            entity.HasQueryFilter(Expression.Lambda(Expression.Equal(deletedAt, Expression.Constant(null, typeof(DateTimeOffset?))), row));

            foreach (var index in table.GetIndexes().Where(i => i.IsUnique)) index.SetFilter("deleted_at IS NULL");
        }
    }
}

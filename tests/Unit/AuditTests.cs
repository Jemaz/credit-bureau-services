using System.Security.Claims;
using Common;
using Loan.Api;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace Unit;

public sealed class AuditTests
{
    private readonly HttpContextAccessor _http = new();
    private readonly LoanDb _db = new(new DbContextOptionsBuilder<LoanDb>().UseNpgsql("Host=unused").Options);
    private readonly LoanRecord _loan = new()
    {
        Id = Guid.NewGuid(),
        CustomerId = Guid.NewGuid(),
        InstitutionId = Guid.NewGuid(),
        StartDate = new DateOnly(2026, 1, 1),
        TenorMonths = 12,
        AmountInFils = 1000,
        AnnualRatePercent = 5,
    };

    [Fact]
    public void New_row_records_who_created_it()
    {
        SignIn("user-1");
        _db.Add(_loan);
        Stamp();

        Assert.Equal("user-1", _loan.CreatedBy);
        Assert.NotEqual(default, _loan.CreatedAt);
        Assert.Null(_loan.EditedAt);
        Assert.Null(_loan.EditedBy);
    }

    [Fact]
    public void Work_without_a_user_is_recorded_as_system()
    {
        _db.Add(_loan);
        Stamp();

        Assert.Equal("system", _loan.CreatedBy);
    }

    [Fact]
    public void Edit_records_who_changed_the_row()
    {
        _db.Attach(_loan);
        _loan.Status = LoanStatus.Closed;
        SignIn("user-2");
        Stamp();

        Assert.Equal("user-2", _loan.EditedBy);
        Assert.NotNull(_loan.EditedAt);
        Assert.Null(_loan.DeletedAt);
        Assert.False(_db.Entry(_loan).Property(l => l.CreatedBy).IsModified);
    }

    [Fact]
    public void Delete_keeps_the_row_and_marks_it()
    {
        _db.Attach(_loan);
        _db.Remove(_loan);
        SignIn("user-3");
        Stamp();

        Assert.Equal(EntityState.Modified, _db.Entry(_loan).State);
        Assert.NotNull(_loan.DeletedAt);
        Assert.Equal("user-3", _loan.EditedBy);
    }

    private void SignIn(string id) => _http.HttpContext = new DefaultHttpContext { User = new(new ClaimsIdentity([new Claim("sub", id)])) };

    private void Stamp()
    {
        _db.ChangeTracker.DetectChanges();
        new AuditInterceptor(new Actor(_http), TimeProvider.System).Stamp(_db);
    }
}

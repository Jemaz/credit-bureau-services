using Common;
using Identity.Api;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace Seed;

public static class IdentitySeed
{
    public static async Task<int> RunAsync(IdentityDb db, PasswordHasher<User> hasher)
    {
        if (await db.Users.AnyAsync(u => u.Id == SeedIds.BureauUser)) return 0;

        db.Institutions.AddRange(
            new Institution { Id = SeedIds.Bureau, Name = "Credit Bureau" },
            new Institution { Id = SeedIds.GulfBank, Name = "Gulf Demo Bank" },
            new Institution { Id = SeedIds.DesertBank, Name = "Desert Demo Bank" });

        AddUser(SeedIds.BureauUser, "bureau.admin", "Bureau#Demo2026", SeedIds.Bureau, Role.CreditBureauUser, CustomerAccess.ReadWrite);
        AddUser(SeedIds.BankUser, "bank.officer", "Bank#Demo2026", SeedIds.GulfBank, Role.BankUser, CustomerAccess.Read);
        AddUser(SeedIds.OtherBankUser, "desert.officer", "Desert#Demo2026", SeedIds.DesertBank, Role.BankUser, CustomerAccess.Read);
        return await db.SaveChangesAsync();

        void AddUser(Guid id, string username, string password, Guid institutionId, Role role, CustomerAccess access)
        {
            var user = new User { Id = id, Username = username, InstitutionId = institutionId, Role = role, CustomerAccess = access };
            user.PasswordHash = hasher.HashPassword(user, password);
            db.Users.Add(user);
        }
    }
}

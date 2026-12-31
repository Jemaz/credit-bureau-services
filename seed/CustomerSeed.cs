using Customer.Api;
using Common;
using Microsoft.EntityFrameworkCore;

namespace Seed;

public static class CustomerSeed
{
    public static async Task<int> RunAsync(CustomerDb db, DateOnly today)
    {
        if (await db.Customers.AnyAsync(c => c.Id == SeedIds.GradeA)) return 0;

        Add(SeedIds.GradeA, "285010100015", "Sara Al-Demo", new DateOnly(1985, 1, 1));
        Add(SeedIds.GradeB, "290020200024", "Omar Al-Demo", new DateOnly(1990, 2, 2));
        Add(SeedIds.GradeC, "278030300035", "Noura Al-Demo", new DateOnly(1978, 3, 3));
        Add(SeedIds.GradeFDelinquent, "282040400058", "Khaled Al-Demo", new DateOnly(1982, 4, 4));
        Add(SeedIds.GradeFGuilty, "275050500057", "Huda Al-Demo", new DateOnly(1975, 5, 5));
        Add(SeedIds.Blocked, "295060600068", "Yousef Al-Demo", new DateOnly(1995, 6, 6), LoanEligibility.Blocked);
        return await db.SaveChangesAsync();

        void Add(Guid id, string civilId, string name, DateOnly dateOfBirth, LoanEligibility eligibility = LoanEligibility.Eligible) => db.Customers.Add(new CustomerRecord
        {
            Id = id,
            CivilId = civilId,
            Name = name,
            DateOfBirth = dateOfBirth,
            LoanEligibility = eligibility,
        });
    }
}

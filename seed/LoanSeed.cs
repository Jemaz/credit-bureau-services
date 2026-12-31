using Common;
using Loan.Api;
using Microsoft.EntityFrameworkCore;

namespace Seed;

public static class LoanSeed
{
    public static async Task<int> RunAsync(LoanDb db, DateOnly today)
    {
        if (await db.Loans.AnyAsync(l => l.CustomerId == SeedIds.GradeA)) return 0;

        AddLoan(1, SeedIds.GradeA, SeedIds.GulfBank, monthsAgo: 8, dinars: 12_000, paidInstalments: 8);
        AddLoan(2, SeedIds.GradeA, SeedIds.DesertBank, monthsAgo: 3, dinars: 4_000, paidInstalments: 3);
        AddLoan(3, SeedIds.GradeB, SeedIds.GulfBank, monthsAgo: 30, dinars: 3_000, paidInstalments: 24);
        AddLoan(4, SeedIds.GradeC, SeedIds.GulfBank, monthsAgo: 10, dinars: 6_000, paidInstalments: 7);
        AddLoan(5, SeedIds.GradeFDelinquent, SeedIds.GulfBank, monthsAgo: 12, dinars: 9_000, paidInstalments: 4);
        var disputed = AddLoan(6, SeedIds.GradeFGuilty, SeedIds.GulfBank, monthsAgo: 30, dinars: 15_000, paidInstalments: 30, tenorMonths: 60);
        AddLitigation(1, disputed, LitigationStatus.Guilty, today.AddYears(-2));
        var pending = AddLoan(7, SeedIds.GradeA, SeedIds.GulfBank, monthsAgo: 5, dinars: 2_500, paidInstalments: 5);
        AddLitigation(2, pending, LitigationStatus.Pending, null);
        return await db.SaveChangesAsync();

        LoanRecord AddLoan(int number, Guid customerId, Guid institutionId, int monthsAgo, long dinars, int paidInstalments, int tenorMonths = 24)
        {
            var loan = new LoanRecord
            {
                Id = Guid.Parse($"40000000-0000-0000-0000-{number:D12}"),
                CustomerId = customerId,
                InstitutionId = institutionId,
                StartDate = today.AddMonths(-monthsAgo),
                TenorMonths = tenorMonths,
                AmountInFils = dinars * 1000,
                AnnualRatePercent = 5.5m,
                Status = paidInstalments == tenorMonths ? LoanStatus.Closed : LoanStatus.Open,
            };
            db.Loans.Add(loan);

            var paid = 0L;
            for (var instalment = 1; instalment <= paidInstalments; instalment++)
            {
                var due = LoanSchedule.For(loan).NextDue(paid)!;
                paid += due.AmountInFils;
                db.Payments.Add(new PaymentRecord
                {
                    Id = Guid.CreateVersion7(),
                    LoanId = loan.Id,
                    CustomerId = customerId,
                    InstitutionId = institutionId,
                    PaymentDate = due.DueDate < today ? due.DueDate : today,
                    AmountPaidInFils = due.AmountInFils,
                });
            }
            return loan;
        }

        void AddLitigation(int number, LoanRecord loan, LitigationStatus status, DateOnly? verdictDate) => db.Litigations.Add(new LitigationRecord
        {
            Id = Guid.Parse($"50000000-0000-0000-0000-{number:D12}"),
            CourtId = $"KWT-{today.Year}-{number:D4}",
            LoanId = loan.Id,
            CustomerId = loan.CustomerId,
            InstitutionId = loan.InstitutionId,
            Status = status,
            VerdictDate = verdictDate,
        });
    }
}

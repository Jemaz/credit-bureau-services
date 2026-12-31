namespace Loan.Api;

public sealed record Instalment(DateOnly DueDate, long AmountInFils);

public sealed record GracePeriod(int Days);

// Decision: the brief has no due dates, so they are derived: equal monthly instalments on a reducing balance,
// the first one month after the start date. Payments cover the oldest instalment first.
public sealed class LoanSchedule
{
    private readonly List<Instalment> instalments;

    public long TotalPayableInFils { get; }

    public LoanSchedule(long amountInFils, decimal annualRatePercent, int tenorMonths, DateOnly startDate)
    {
        var exact = MonthlyInstalment(amountInFils, annualRatePercent / 100 / 12, tenorMonths);
        var rounded = (long)decimal.Floor(exact);
        TotalPayableInFils = (long)Math.Round(exact * tenorMonths, MidpointRounding.AwayFromZero);

        // Instalments are rounded down to whole fils, so the last one takes the difference and is never negative. Each due date counts from the start date, so a loan
        // that starts on the 31st does not move to the 28th for good after February.
        instalments = Enumerable.Range(1, tenorMonths)
            .Select(number => new Instalment(startDate.AddMonths(number),
                number < tenorMonths ? rounded : TotalPayableInFils - rounded * (tenorMonths - 1)))
            .ToList();
    }

    public static LoanSchedule For(LoanRecord loan) => new(loan.AmountInFils, loan.AnnualRatePercent, loan.TenorMonths, loan.StartDate);

    public Instalment? NextDue(long totalPaid) => Unpaid(totalPaid).FirstOrDefault();

    // Decision: a delinquency is an instalment that was not fully paid when its grace period ended. It still counts after
    // a late payment and after the loan closes, because a credit history that forgets late payments says little.
    public int DelinquencyCount(IReadOnlyCollection<PaymentRecord> payments, DateOnly today, int graceDays)
    {
        var due = 0L;
        return instalments.Count(instalment =>
        {
            due += instalment.AmountInFils;
            var deadline = instalment.DueDate.AddDays(graceDays);
            return deadline < today && payments.Where(p => p.PaymentDate <= deadline).Sum(p => p.AmountPaidInFils) < due;
        });
    }

    public int OverdueCount(long totalPaid, DateOnly today, int graceDays) =>
        Unpaid(totalPaid).Count(instalment => instalment.DueDate.AddDays(graceDays) < today);

    private IEnumerable<Instalment> Unpaid(long totalPaid)
    {
        var covered = totalPaid;
        foreach (var instalment in instalments)
        {
            var used = Math.Min(covered, instalment.AmountInFils);
            covered -= used;
            if (used < instalment.AmountInFils) yield return instalment with { AmountInFils = instalment.AmountInFils - used };
        }
    }

    private static decimal MonthlyInstalment(decimal amount, decimal monthlyRate, int months)
    {
        if (monthlyRate == 0) return amount / months;
        var growth = 1m;
        for (var month = 0; month < months; month++) growth *= 1 + monthlyRate;
        return amount * monthlyRate * growth / (growth - 1);
    }
}

using Loan.Api;
using Xunit;

namespace Unit;

public class LoanScheduleTests
{
    private static readonly DateOnly Start = new(2026, 1, 31);

    [Fact]
    public void Instalments_use_a_reducing_balance()
    {
        var schedule = new LoanSchedule(amountInFils: 10_000_000, annualRatePercent: 6, tenorMonths: 12, Start);

        Assert.Equal(860_664, schedule.NextDue(0)!.AmountInFils);
        Assert.Equal(10_327_972, schedule.TotalPayableInFils);
    }

    [Fact]
    public void Last_instalment_takes_the_rounding_difference()
    {
        var schedule = new LoanSchedule(amountInFils: 100_000, annualRatePercent: 0, tenorMonths: 3, Start);

        Assert.Equal(100_000, schedule.TotalPayableInFils);
        Assert.Equal(33_333, schedule.NextDue(0)!.AmountInFils);
        Assert.Equal(33_334, schedule.NextDue(66_666)!.AmountInFils);
    }

    [Fact]
    public void Small_loan_never_gets_a_negative_instalment()
    {
        var schedule = new LoanSchedule(amountInFils: 300, annualRatePercent: 0, tenorMonths: 480, Start);

        Assert.Equal(300, schedule.NextDue(0)!.AmountInFils);
    }

    [Fact]
    public void Due_dates_return_to_the_31st_after_February()
    {
        var schedule = new LoanSchedule(amountInFils: 300, annualRatePercent: 0, tenorMonths: 3, Start);

        Assert.Equal(new DateOnly(2026, 2, 28), schedule.NextDue(0)!.DueDate);
        Assert.Equal(new DateOnly(2026, 3, 31), schedule.NextDue(100)!.DueDate);
    }

    [Fact]
    public void Partial_payment_leaves_the_rest_of_the_same_instalment()
    {
        var schedule = new LoanSchedule(amountInFils: 300, annualRatePercent: 0, tenorMonths: 3, Start);

        Assert.Equal(new Instalment(new DateOnly(2026, 2, 28), 60), schedule.NextDue(40));
    }

    [Fact]
    public void Paid_loan_has_no_next_payment() =>
        Assert.Null(new LoanSchedule(amountInFils: 300, annualRatePercent: 0, tenorMonths: 3, Start).NextDue(300));

    [Theory]
    [InlineData("2026-03-30", 0)]
    [InlineData("2026-03-31", 1)]
    [InlineData("2026-05-01", 2)]
    public void Instalment_is_overdue_after_the_grace_period(string today, int expected) =>
        Assert.Equal(expected, new LoanSchedule(amountInFils: 300, annualRatePercent: 0, tenorMonths: 3, Start)
            .OverdueCount(0, DateOnly.Parse(today), graceDays: 30));

    [Theory]
    [InlineData("2026-03-30", 2, 0)]
    [InlineData("2026-03-31", 2, 1)]
    [InlineData("2026-12-01", 3, 3)]
    public void Late_payment_stays_a_delinquency_after_it_is_paid(string paymentDate, int tenorMonths, int expected)
    {
        var payment = new PaymentRecord
        {
            Id = Guid.Empty,
            LoanId = Guid.Empty,
            CustomerId = Guid.Empty,
            InstitutionId = Guid.Empty,
            PaymentDate = DateOnly.Parse(paymentDate),
            AmountPaidInFils = 300,
        };

        Assert.Equal(expected, new LoanSchedule(amountInFils: 300, annualRatePercent: 0, tenorMonths, Start)
            .DelinquencyCount([payment], today: new DateOnly(2026, 12, 30), graceDays: 30));
    }
}

using Scoring.Api;
using Xunit;

namespace Unit;

public class GradeRulesTests
{
    private static readonly DateOnly Today = new(2026, 12, 30);

    [Theory]
    [InlineData(1, 0, Grade.A)]
    [InlineData(0, 0, Grade.B)]
    [InlineData(1, 1, Grade.C)]
    [InlineData(1, 3, Grade.C)]
    [InlineData(1, 4, Grade.F)]
    [InlineData(0, 2, Grade.C)]
    public void Grade_follows_loans_and_delinquencies(int active, int delinquencies, Grade expected) =>
        Assert.Equal(expected, Evaluate(active, delinquencies));

    [Theory]
    [InlineData(10_000_001, "2023-12-31", Grade.F)]
    [InlineData(10_000_001, "2023-12-30", Grade.A)]
    [InlineData(10_000_000, "2023-12-31", Grade.A)]
    [InlineData(10_000_000, "2025-12-31", Grade.F)]
    [InlineData(9_999_999, "2025-12-31", Grade.F)]
    [InlineData(9_999_999, "2025-12-30", Grade.A)]
    public void Guilty_verdict_counts_for_three_years_or_one(long loanAmountInFils, string verdictDate, Grade expected) =>
        Assert.Equal(expected, Evaluate(1, 0, new GuiltyVerdict(loanAmountInFils, DateOnly.Parse(verdictDate))));

    private static Grade Evaluate(int active, int delinquencies, params GuiltyVerdict[] verdicts) =>
        GradeRules.Evaluate(new CreditFacts(Guid.Empty, active, delinquencies, verdicts), Today);
}

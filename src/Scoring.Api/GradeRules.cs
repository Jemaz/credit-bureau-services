namespace Scoring.Api;

public enum Grade { A, B, C, F }

public sealed record GuiltyVerdict(long LoanAmountInFils, DateOnly VerdictDate);

public sealed record CreditFacts(
    Guid CustomerId, int ActiveLoans, int Delinquencies, IReadOnlyList<GuiltyVerdict> GuiltyVerdicts);

public static class GradeRules
{
    private const long LargeLoanInFils = 10_000_000; // 10000 dinars

    // Decision: the rules of the brief overlap, so F is checked first. One serious fact outweighs good behaviour elsewhere.
    public static Grade Evaluate(CreditFacts facts, DateOnly today)
    {
        if (facts.GuiltyVerdicts.Any(verdict => IsRecent(verdict, today))) return Grade.F;
        if (facts.Delinquencies > 3) return Grade.F;
        // Decision: the brief gives no grade to 1 to 3 delinquencies with a pending case. F names only guilty verdicts and a
        // pending case is not a verdict, so the grade is C.
        if (facts.Delinquencies > 0) return Grade.C;
        return facts.ActiveLoans > 0 ? Grade.A : Grade.B;
    }

    // Decision: the brief does not connect the grade to the loan eligibility. We assume that an F blocks new loans at every bank.
    public static bool BlocksLoans(Grade grade) => grade == Grade.F;

    // Decision: the brief does not cover a loan of exactly 10000. The 3-year rule says more than 10000, so the 1-year rule applies.
    private static bool IsRecent(GuiltyVerdict verdict, DateOnly today) =>
        verdict.VerdictDate.AddYears(verdict.LoanAmountInFils > LargeLoanInFils ? 3 : 1) > today;
}

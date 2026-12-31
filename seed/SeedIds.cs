namespace Seed;

internal static class SeedIds
{
    public static readonly Guid Bureau = Guid.Parse("10000000-0000-0000-0000-000000000001");
    public static readonly Guid GulfBank = Guid.Parse("10000000-0000-0000-0000-000000000002");
    public static readonly Guid DesertBank = Guid.Parse("10000000-0000-0000-0000-000000000003");

    public static readonly Guid BureauUser = Guid.Parse("20000000-0000-0000-0000-000000000001");
    public static readonly Guid BankUser = Guid.Parse("20000000-0000-0000-0000-000000000002");
    public static readonly Guid OtherBankUser = Guid.Parse("20000000-0000-0000-0000-000000000003");

    public static readonly Guid GradeA = Guid.Parse("30000000-0000-0000-0000-000000000001");
    public static readonly Guid GradeB = Guid.Parse("30000000-0000-0000-0000-000000000002");
    public static readonly Guid GradeC = Guid.Parse("30000000-0000-0000-0000-000000000003");
    public static readonly Guid GradeFDelinquent = Guid.Parse("30000000-0000-0000-0000-000000000004");
    public static readonly Guid GradeFGuilty = Guid.Parse("30000000-0000-0000-0000-000000000005");
    public static readonly Guid Blocked = Guid.Parse("30000000-0000-0000-0000-000000000006");
}

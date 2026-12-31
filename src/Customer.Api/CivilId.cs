using System.ComponentModel.DataAnnotations;
using System.Globalization;

namespace Customer.Api;

// Decision: a Civil ID is checked in full, so a typing mistake is refused before it creates a wrong customer.
// It has a century digit (2 for 19xx, 3 for 20xx), the birth date as YYMMDD, 4 more digits and a check digit.
public static class CivilId
{
    public const string Pattern = "^[23][0-9]{11}$";

    private static readonly int[] Weights = [2, 1, 6, 3, 7, 9, 10, 5, 8, 4, 2];

    public static bool IsValid(string value)
    {
        if (value.Length != 12 || value[0] is not ('2' or '3') || !value.All(char.IsAsciiDigit)) return false;

        if (BirthDate(value) is null) return false;

        var sum = Weights.Select((weight, index) => weight * (value[index] - '0')).Sum();
        return 11 - sum % 11 == value[11] - '0';
    }

    public static DateOnly? BirthDate(string civilId) =>
        DateOnly.TryParseExact((civilId[0] == '2' ? "19" : "20") + civilId[1..7], "yyyyMMdd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var date)
            ? date
            : null;
}

// The base class keeps the pattern in the OpenAPI file.
[AttributeUsage(AttributeTargets.Property)]
public sealed class CivilIdAttribute() : RegularExpressionAttribute(CivilId.Pattern)
{
    public override bool IsValid(object? value) => value is null || (value is string text && CivilId.IsValid(text));
}

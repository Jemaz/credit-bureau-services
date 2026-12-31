using Customer.Api;
using Xunit;

namespace Unit;

public class CivilIdTests
{
    [Theory]
    [InlineData("290010100011")]
    [InlineData("300022900004")] // 29 February 2000
    public void Accepts_a_correct_number(string civilId) => Assert.True(CivilId.IsValid(civilId));

    [Theory]
    [InlineData("290010100012")] // wrong check digit
    [InlineData("290010100020")] // the check value is 10, so no digit fits
    [InlineData("290130100008")] // month 13
    [InlineData("290023000001")] // 30 February
    [InlineData("190010100005")] // unknown century
    [InlineData("29001010001")]
    [InlineData("2900101000110")]
    [InlineData("٢٩٠٠١٠١٠٠٠١٠")]
    [InlineData("")]
    public void Refuses_a_wrong_number(string civilId) => Assert.False(CivilId.IsValid(civilId));
}

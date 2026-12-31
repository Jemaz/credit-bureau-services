using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json.Nodes;
using Xunit;

[assembly: AssemblyFixture(typeof(EndToEnd.Api))]

namespace EndToEnd;

public sealed class Api : IAsyncLifetime
{
    public static readonly string Identity = Url("IDENTITY_URL", 8081);
    public static readonly string Customer = Url("CUSTOMER_URL", 8082);
    public static readonly string Loan = Url("LOAN_URL", 8083);
    public static readonly string Scoring = Url("SCORING_URL", 8084);

    public HttpClient Anonymous { get; } = new();
    public HttpClient Bureau { get; private set; } = null!;
    public HttpClient Bank { get; private set; } = null!;
    public HttpClient OtherBank { get; private set; } = null!;

    public async ValueTask InitializeAsync()
    {
        Bureau = await LoginAsync("bureau.admin", "Bureau#Demo2026");
        Bank = await LoginAsync("bank.officer", "Bank#Demo2026");
        OtherBank = await LoginAsync("desert.officer", "Desert#Demo2026");
    }

    public ValueTask DisposeAsync() => ValueTask.CompletedTask;

    public async Task<HttpClient> LoginAsync(string username, string password)
    {
        var token = await Json(await Anonymous.PostAsJsonAsync($"{Identity}/api/v1/auth/token", new { username, password }));
        var client = new HttpClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", (string)token["accessToken"]!);
        return client;
    }

    public async Task<string> CreateCustomerAsync()
    {
        var civilId = NewCivilId();
        var customer = await Json(await Bureau.PostAsJsonAsync($"{Customer}/api/v1/customers",
            new { civilId, name = "ليلى Test", dateOfBirth = BirthDate(civilId) }), HttpStatusCode.Created);
        return (string)customer["id"]!;
    }

    // NewCivilId makes only numbers of people born in 19xx.
    public static string BirthDate(string civilId) => $"19{civilId[1..3]}-{civilId[3..5]}-{civilId[5..7]}";

    public static string NewCivilId()
    {
        int[] weights = [2, 1, 6, 3, 7, 9, 10, 5, 8, 4, 2];
        while (true)
        {
            var start = $"2{new DateOnly(1950, 1, 1).AddDays(Random.Shared.Next(18_000)):yyMMdd}{Random.Shared.Next(10_000):D4}";
            var checkDigit = 11 - weights.Select((weight, index) => weight * (start[index] - '0')).Sum() % 11;
            if (checkDigit < 10) return $"{start}{checkDigit}";
        }
    }

    public Task<HttpResponseMessage> RequestLoanAsync(HttpClient client, string customerId, int monthsAgo, decimal amountInFils) =>
        client.PostAsJsonAsync($"{Loan}/api/v1/loans", new
        {
            customerId,
            startDate = Today.AddMonths(-monthsAgo),
            tenorMonths = 10,
            amountInFils,
            annualRatePercent = 0,
        });

    public async Task<string> CreateLoanAsync(HttpClient client, string customerId, int monthsAgo, long amountInFils) =>
        (string)(await Json(await RequestLoanAsync(client, customerId, monthsAgo, amountInFils), HttpStatusCode.Created))["id"]!;

    public Task<HttpResponseMessage> UploadAsync(HttpClient client, params object[] payments) =>
        client.PostAsJsonAsync($"{Loan}/api/v1/payments/upload", new { payments });

    public async Task<string> GradeAsync(string customerId) =>
        (string)(await Json(await Bank.PostAsync($"{Scoring}/api/v1/customers/{customerId}/credit-score/recalculate", null)))["grade"]!;

    public static DateOnly Today => DateOnly.FromDateTime(DateTime.UtcNow.AddHours(3));

    public static async Task<JsonNode> Json(HttpResponseMessage response, HttpStatusCode expected = HttpStatusCode.OK)
    {
        var body = await response.Content.ReadAsStringAsync();
        Assert.True(response.StatusCode == expected, $"Expected {expected}, got {response.StatusCode}: {body}");
        return JsonNode.Parse(body)!;
    }

    private static string Url(string variable, int port) => Environment.GetEnvironmentVariable(variable) ?? $"http://localhost:{port}";
}

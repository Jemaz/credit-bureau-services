// These end-to-end tests check for forged tokens, access to another bank's data, role limits, raised privileges and bad input.
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using Xunit;
using static EndToEnd.Api;

namespace EndToEnd;

public class SecurityTests(Api api)
{
    [Fact]
    public async Task Every_service_refuses_a_request_without_a_valid_token()
    {
        var id = Guid.NewGuid();
        string[] addresses = [$"{Identity}/api/v1/users", $"{Customer}/api/v1/customers/{id}", $"{Loan}/api/v1/customers/{id}/loans", $"{Scoring}/api/v1/customers/{id}/credit-score"];
        using var forged = new HttpClient();
        forged.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer",
            $"{Encode("{\"alg\":\"none\"}")}.{Encode("{\"iss\":\"loan-credit-identity\",\"aud\":\"loan-credit-api\",\"role\":\"CreditBureauUser\",\"exp\":9999999999}")}.");

        foreach (var address in addresses)
        {
            Assert.Equal(HttpStatusCode.Unauthorized, (await api.Anonymous.GetAsync(address)).StatusCode);
            Assert.Equal(HttpStatusCode.Unauthorized, (await forged.GetAsync(address)).StatusCode);
        }

        static string Encode(string json) => Convert.ToBase64String(Encoding.UTF8.GetBytes(json)).TrimEnd('=').Replace('+', '-').Replace('/', '_');
    }

    [Fact]
    public async Task Wrong_password_and_unknown_user_get_the_same_answer()
    {
        var wrong = await Json(await LoginAsync("bank.officer"), HttpStatusCode.Unauthorized);
        var unknown = await Json(await LoginAsync("nobody"), HttpStatusCode.Unauthorized);

        Assert.Equal((string)wrong["detail"]!, (string)unknown["detail"]!);

        Task<HttpResponseMessage> LoginAsync(string username) =>
            api.Anonymous.PostAsJsonAsync($"{Identity}/api/v1/auth/token", new { username, password = "wrong" });
    }

    [Fact]
    public async Task Bank_does_not_see_the_loans_of_another_bank()
    {
        var customer = await api.CreateCustomerAsync();
        var loan = await api.CreateLoanAsync(api.OtherBank, customer, monthsAgo: 3, amountInFils: 100);
        await Json(await api.UploadAsync(api.Bureau, new { loanId = loan, paymentDate = Today, amountPaidInFils = 1 }));

        foreach (var list in new[] { "loans", "loans/delinquent", "payments/recent" })
            Assert.Empty((await Json(await api.Bank.GetAsync($"{Loan}/api/v1/customers/{customer}/{list}"))).AsArray());
        Assert.Single((await Json(await api.OtherBank.GetAsync($"{Loan}/api/v1/customers/{customer}/payments/recent"))).AsArray());
        Assert.Single((await Json(await api.Bureau.GetAsync($"{Loan}/api/v1/customers/{customer}/loans"))).AsArray());
    }

    [Fact]
    public async Task Bank_uploads_payments_only_for_its_own_loans()
    {
        var customer = await api.CreateCustomerAsync();
        var own = Payment(await api.CreateLoanAsync(api.Bank, customer, monthsAgo: 1, amountInFils: 100));
        var other = Payment(await api.CreateLoanAsync(api.OtherBank, customer, monthsAgo: 1, amountInFils: 100));
        var unknown = Payment(Guid.NewGuid().ToString());

        Assert.Equal(HttpStatusCode.Unauthorized, (await api.UploadAsync(api.Anonymous, own)).StatusCode);

        var results = (await Json(await api.UploadAsync(api.Bank, own, other, unknown)))["results"]!.AsArray();
        Assert.Equal(["Accepted", "Rejected", "Rejected"], results.Select(row => (string)row!["outcome"]!));
        Assert.Equal((string)results[2]!["reason"]!, (string)results[1]!["reason"]!);
        Assert.Empty((await Json(await api.OtherBank.GetAsync($"{Loan}/api/v1/customers/{customer}/payments/recent"))).AsArray());

        Assert.Equal(2, (int)(await Json(await api.UploadAsync(api.Bureau, own, other)))["accepted"]!);

        static object Payment(string loanId) => new { loanId, paymentDate = Today, amountPaidInFils = 40 };
    }

    [Fact]
    public async Task Roles_limit_each_user()
    {
        var customer = await api.CreateCustomerAsync();

        Assert.Equal(HttpStatusCode.Forbidden, (await api.Bank.GetAsync($"{Identity}/api/v1/users")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await api.Bank.PutAsJsonAsync($"{Customer}/api/v1/customers/{customer}/loan-eligibility", new { loanEligibility = "Eligible" })).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await api.RequestLoanAsync(api.Bureau, customer, 0, 100)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await api.Bureau.PostAsJsonAsync($"{Loan}/internal/credit-facts", new[] { customer })).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await api.Bureau.PostAsJsonAsync($"{Customer}/internal/customers/block", new[] { customer })).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await api.Bank.PostAsJsonAsync($"{Customer}/internal/customers/names", new[] { customer })).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await api.Bureau.GetAsync($"{Loan}/api/v1/customers")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await api.Bank.GetAsync($"{Scoring}/api/v1/customers/{customer}/credit-score/history")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await api.Bureau.GetAsync($"{Scoring}/api/v1/customers/{Guid.NewGuid()}/credit-score/history")).StatusCode);
    }

    [Theory]
    [InlineData("20000000-0000-0000-0000-000000000001", """{"customerAccess":"ReadWrite"}""", HttpStatusCode.Forbidden)]
    [InlineData("20000000-0000-0000-0000-000000000002", """{"customerAccess":"ReadWrite","role":"CreditBureauUser"}""", HttpStatusCode.BadRequest)]
    [InlineData("20000000-0000-0000-0000-000000000002", """{"customerAccess":"InternalService"}""", HttpStatusCode.BadRequest)]
    public async Task Right_changes_cannot_raise_privileges(string userId, string body, HttpStatusCode expected) =>
        await Json(await api.Bureau.PutAsync($"{Identity}/api/v1/users/{userId}/customer-access",
            new StringContent(body, Encoding.UTF8, "application/json")), expected);

    [Theory]
    [InlineData("""{"civilId":"290010100011","name":"<script>alert(1)</script>","dateOfBirth":"1990-01-01"}""")]
    [InlineData("""{"civilId":"1; DROP TABLE","name":"Good Name","dateOfBirth":"1990-01-01"}""")]
    [InlineData("""{"civilId":"290010100011","name":"Good Name","dateOfBirth":"1990-01-01","loanEligibility":"Blocked"}""")]
    [InlineData("""{"civilId":"290010100011","name":"Good Name","dateOfBirth":"2990-01-01"}""")]
    [InlineData("""{"civilId":"290010100012","name":"Good Name","dateOfBirth":"1990-01-01"}""")]
    [InlineData("""{"civilId":""")]
    public async Task Bad_input_gets_a_problem_response(string body)
    {
        var response = await api.Bureau.PostAsync($"{Customer}/api/v1/customers", new StringContent(body, Encoding.UTF8, "application/json"));

        await Json(response, HttpStatusCode.BadRequest);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType!.MediaType);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-5)]
    [InlineData(10.0001)]
    public async Task Loan_amount_must_be_whole_fils(double amountInFils) =>
        await Json(await api.RequestLoanAsync(api.Bank, await api.CreateCustomerAsync(), 0, (decimal)amountInFils), HttpStatusCode.BadRequest);

    [Fact]
    public async Task Missing_fields_never_become_default_values()
    {
        var customer = await api.CreateCustomerAsync();
        var eligibility = $"{Customer}/api/v1/customers/{customer}/loan-eligibility";
        await Json(await api.Bureau.PutAsJsonAsync(eligibility, new { loanEligibility = "Blocked" }));

        await Json(await api.Bureau.PutAsJsonAsync(eligibility, new { }), HttpStatusCode.BadRequest);
        await Json(await api.Bank.PostAsJsonAsync($"{Loan}/api/v1/loans", new { customerId = customer, tenorMonths = 12, amountInFils = 100 }), HttpStatusCode.BadRequest);

        Assert.Equal("Blocked", (string)(await Json(await api.Bureau.GetAsync($"{Customer}/api/v1/customers/{customer}")))["loanEligibility"]!);
    }

    [Theory]
    [InlineData("9999-12-31")]
    [InlineData("0001-01-01")]
    public async Task Loan_start_date_must_be_realistic(string startDate) =>
        await Json(await api.Bank.PostAsJsonAsync($"{Loan}/api/v1/loans",
            new { customerId = await api.CreateCustomerAsync(), startDate, tenorMonths = 12, amountInFils = 100, annualRatePercent = 5 }), HttpStatusCode.BadRequest);

    [Fact]
    public async Task Control_characters_and_null_rows_are_refused()
    {
        await Json(await api.Anonymous.PostAsJsonAsync($"{Identity}/api/v1/auth/token", new { username = "a\0b", password = "x" }), HttpStatusCode.BadRequest);
        await Json(await api.UploadAsync(api.Bureau, [null!]), HttpStatusCode.BadRequest);
        Assert.Equal(HttpStatusCode.BadRequest, (await api.Bank.GetAsync($"{Customer}/api/v1/customers/by-civil-id/a%00b")).StatusCode);
    }

    [Fact]
    public async Task Each_uploaded_row_is_validated() =>
        await Json(await api.UploadAsync(api.Bureau, new { loanId = Guid.NewGuid(), paymentDate = Today, amountPaidInFils = 0 }), HttpStatusCode.BadRequest);

    [Fact]
    public async Task Sql_in_a_value_is_only_text()
    {
        Assert.Equal(HttpStatusCode.NotFound, (await api.Bank.GetAsync($"{Customer}/api/v1/customers/by-civil-id/{Uri.EscapeDataString("' OR '1'='1")}")).StatusCode);

        var customer = $"{Customer}/api/v1/customers/{await api.CreateCustomerAsync()}";
        const string Name = "O' OR 'a' -- b";
        var dateOfBirth = (string)(await Json(await api.Bureau.GetAsync(customer)))["dateOfBirth"]!;
        await Json(await api.Bureau.PutAsJsonAsync(customer, new { name = Name, dateOfBirth }));
        Assert.Equal(Name, (string)(await Json(await api.Bureau.GetAsync(customer)))["name"]!);
    }

    [Fact]
    public async Task Responses_carry_security_headers()
    {
        var headers = (await api.Anonymous.GetAsync($"{Loan}/health")).Headers;

        Assert.Equal("nosniff", Assert.Single(headers.GetValues("X-Content-Type-Options")));
        Assert.Contains("default-src", Assert.Single(headers.GetValues("Content-Security-Policy")));
        Assert.False(headers.Contains("Server"));
    }
}

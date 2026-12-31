using System.Net;
using System.Net.Http.Json;
using Xunit;
using static EndToEnd.Api;

namespace EndToEnd;

public class FunctionTests(Api api)
{
    [Fact]
    public async Task Get_customer_information()
    {
        var id = await api.CreateCustomerAsync();
        var byId = await Json(await api.Bank.GetAsync($"{Customer}/api/v1/customers/{id}"));
        var byCivilId = await Json(await api.Bank.GetAsync($"{Customer}/api/v1/customers/by-civil-id/{byId["civilId"]}"));

        Assert.Equal("ليلى Test", (string)byId["name"]!);
        Assert.Equal("Eligible", (string)byId["loanEligibility"]!);
        Assert.Equal(id, (string)byCivilId["id"]!);
    }

    [Fact]
    public async Task A_civil_id_belongs_to_one_customer()
    {
        var civilId = NewCivilId();
        var request = new { civilId, name = "Same Number", dateOfBirth = BirthDate(civilId) };

        var responses = await Task.WhenAll(Enumerable.Range(0, 5).Select(_ => api.Bureau.PostAsJsonAsync($"{Customer}/api/v1/customers", request)));

        Assert.Single(responses, r => r.StatusCode == HttpStatusCode.Created);
        Assert.Equal(4, responses.Count(r => r.StatusCode == HttpStatusCode.Conflict));
    }

    [Fact]
    public async Task The_birth_date_must_match_the_civil_id()
    {
        var refused = await Json(await api.Bureau.PostAsJsonAsync($"{Customer}/api/v1/customers",
            new { civilId = "290010100011", name = "Wrong Date", dateOfBirth = "1990-01-02" }), HttpStatusCode.BadRequest);
        Assert.Equal("The date of birth does not match the Civil ID.", (string)refused["errors"]!["DateOfBirth"]![0]!);

        var customer = $"{Customer}/api/v1/customers/{await api.CreateCustomerAsync()}";
        var before = (string)(await Json(await api.Bureau.GetAsync(customer)))["dateOfBirth"]!;
        var otherDate = DateOnly.Parse(before).AddDays(1);
        await Json(await api.Bureau.PutAsJsonAsync(customer, new { name = "New Name", dateOfBirth = otherDate }), HttpStatusCode.BadRequest);
        Assert.Equal(before, (string)(await Json(await api.Bureau.GetAsync(customer)))["dateOfBirth"]!);
    }

    [Fact]
    public async Task A_bank_lists_its_own_customers_once_each()
    {
        var mine = await api.CreateCustomerAsync();
        var closed = await api.CreateLoanAsync(api.Bank, mine, monthsAgo: 0, amountInFils: 100);
        await api.UploadAsync(api.Bank, Payment(closed, 100));
        await api.CreateLoanAsync(api.Bank, mine, monthsAgo: 0, amountInFils: 100);
        await api.CreateLoanAsync(api.OtherBank, mine, monthsAgo: 0, amountInFils: 100);
        var otherBank = await api.CreateCustomerAsync();
        await api.CreateLoanAsync(api.OtherBank, otherBank, monthsAgo: 0, amountInFils: 100);

        var customers = new List<System.Text.Json.Nodes.JsonNode>();
        for (string? after = null; ; after = (string)customers[^1]["customerId"]!)
        {
            var page = (await Json(await api.Bank.GetAsync($"{Loan}/api/v1/customers{(after is null ? "" : $"?after={after}")}"))).AsArray();
            if (page.Count == 0) break;
            customers.AddRange(page!);
        }

        var found = Assert.Single(customers, c => (string)c["customerId"]! == mine);
        Assert.Equal("ليلى Test", (string)found["name"]!);
        Assert.Equal(12, ((string)found["civilId"]!).Length);
        Assert.Equal(1, (int)found["openLoans"]!);
        Assert.DoesNotContain(customers, c => (string)c["customerId"]! == otherBank);
    }

    [Theory]
    [InlineData(false, "B")]
    [InlineData(true, "C")]
    public async Task A_bank_checks_any_customer_without_a_loan_at_that_bank(bool lateAtOtherBank, string grade)
    {
        var id = await api.CreateCustomerAsync();
        if (lateAtOtherBank) await api.CreateLoanAsync(api.OtherBank, id, monthsAgo: 3, amountInFils: 1_000);
        var civilId = (string)(await Json(await api.Bureau.GetAsync($"{Customer}/api/v1/customers/{id}")))["civilId"]!;

        var found = await Json(await api.Bank.GetAsync($"{Customer}/api/v1/customers/by-civil-id/{civilId}"));
        Assert.Equal(id, (string)found["id"]!);
        Assert.Equal(grade, await api.GradeAsync(id));
        Assert.Equal(grade, (string)(await Json(await api.Bank.GetAsync($"{Scoring}/api/v1/customers/{id}/credit-score")))["grade"]!);
        Assert.Empty((await Json(await api.Bank.GetAsync($"{Loan}/api/v1/customers/{id}/loans"))).AsArray());
    }

    [Fact]
    public async Task Get_delinquent_loans()
    {
        var customer = await api.CreateCustomerAsync();
        var late = await api.CreateLoanAsync(api.Bank, customer, monthsAgo: 4, amountInFils: 1_000);
        await api.CreateLoanAsync(api.Bank, customer, monthsAgo: 0, amountInFils: 1_000);

        var delinquent = (await Json(await api.Bank.GetAsync($"{Loan}/api/v1/customers/{customer}/loans/delinquent"))).AsArray();

        Assert.Equal(late, (string)Assert.Single(delinquent)!["loan"]!["id"]!);
    }

    [Fact]
    public async Task Get_total_of_active_loans_without_a_pending_case()
    {
        var customer = await api.CreateCustomerAsync();
        await api.CreateLoanAsync(api.Bank, customer, monthsAgo: 0, amountInFils: 1_500_250);
        var paid = await api.CreateLoanAsync(api.Bank, customer, monthsAgo: 0, amountInFils: 100);
        await api.UploadAsync(api.Bank, Payment(paid, 100));
        var disputed = await api.CreateLoanAsync(api.Bank, customer, monthsAgo: 0, amountInFils: 700);
        await CreateCaseAsync(disputed);

        var total = await Json(await api.Bank.GetAsync($"{Loan}/api/v1/customers/{customer}/loans/active-total"));

        Assert.Equal(1, (int)total["loanCount"]!);
        Assert.Equal(1_500_250, (long)total["totalAmountInFils"]!);
    }

    [Fact]
    public async Task Get_next_due_payment()
    {
        var customer = await api.CreateCustomerAsync();
        Assert.Equal(HttpStatusCode.NoContent, (await api.Bank.GetAsync($"{Loan}/api/v1/customers/{customer}/payments/next-due")).StatusCode);
        var loan = await api.CreateLoanAsync(api.Bank, customer, monthsAgo: 0, amountInFils: 1_000);
        await api.UploadAsync(api.Bank, Payment(loan, 130));

        var next = await Json(await api.Bank.GetAsync($"{Loan}/api/v1/customers/{customer}/payments/next-due"));

        Assert.Equal(Today.AddMonths(2).ToString("yyyy-MM-dd"), (string)next["dueDate"]!);
        Assert.Equal(70, (long)next["amountDueInFils"]!);
        Assert.False((bool)next["isOverdue"]!);
    }

    [Fact]
    public async Task Get_last_five_payments()
    {
        var customer = await api.CreateCustomerAsync();
        var loan = await api.CreateLoanAsync(api.Bank, customer, monthsAgo: 1, amountInFils: 1_000);
        await api.UploadAsync(api.Bank, Enumerable.Range(0, 7).Select(day => Payment(loan, 10 + day, Today.AddDays(-day))).ToArray());

        var recent = (await Json(await api.Bank.GetAsync($"{Loan}/api/v1/customers/{customer}/payments/recent"))).AsArray();

        Assert.Equal([10L, 11L, 12L, 13L, 14L], recent.Select(payment => (long)payment!["amountPaidInFils"]!));
    }

    [Fact]
    public async Task Change_rights_to_allow_read_and_write_on_customer_data()
    {
        var user = $"{Identity}/api/v1/users/20000000-0000-0000-0000-000000000003";
        var customer = $"{Customer}/api/v1/customers/{await api.CreateCustomerAsync()}";
        var change = new { name = "New Name", dateOfBirth = (string)(await Json(await api.Bureau.GetAsync(customer)))["dateOfBirth"]! };
        try
        {
            await Json(await api.Bureau.PutAsJsonAsync($"{user}/customer-access", new { customerAccess = "Read" }));
            var reader = await LoginAsync();
            Assert.Equal(HttpStatusCode.OK, (await reader.GetAsync(customer)).StatusCode);
            Assert.Equal(HttpStatusCode.Forbidden, (await reader.PutAsJsonAsync(customer, change)).StatusCode);

            await Json(await api.Bureau.PutAsJsonAsync($"{user}/customer-access", new { customerAccess = "ReadWrite" }));
            Assert.Equal("New Name", (string)(await Json(await (await LoginAsync()).PutAsJsonAsync(customer, change)))["name"]!);
        }
        finally
        {
            await Json(await api.Bureau.PutAsJsonAsync($"{user}/customer-access", new { customerAccess = "Read" }));
        }

        Task<HttpClient> LoginAsync() => api.LoginAsync("desert.officer", "Desert#Demo2026");
    }

    [Fact]
    public async Task Block_a_customer_from_receiving_a_loan()
    {
        var customer = await api.CreateCustomerAsync();
        var eligibility = $"{Customer}/api/v1/customers/{customer}/loan-eligibility";

        await Json(await api.Bureau.PutAsJsonAsync(eligibility, new { loanEligibility = "Blocked" }));
        await Json(await api.RequestLoanAsync(api.Bank, customer, 0, 100), HttpStatusCode.Conflict);

        await Json(await api.Bureau.PutAsJsonAsync(eligibility, new { loanEligibility = "Eligible" }));
        await Json(await api.RequestLoanAsync(api.Bank, customer, 0, 100), HttpStatusCode.Created);
    }

    [Fact]
    public async Task Grade_F_blocks_new_loans_at_every_bank()
    {
        var customer = await api.CreateCustomerAsync();
        var address = $"{Customer}/api/v1/customers/{customer}";
        await api.CreateLoanAsync(api.Bank, customer, monthsAgo: 3, amountInFils: 1_000);
        Assert.Equal("C", await api.GradeAsync(customer));
        Assert.Equal("Eligible", await EligibilityAsync());

        await api.CreateLoanAsync(api.Bank, customer, monthsAgo: 6, amountInFils: 1_000);
        Assert.Equal("F", await api.GradeAsync(customer));

        Assert.Equal("Blocked", await EligibilityAsync());
        await Json(await api.RequestLoanAsync(api.Bank, customer, 0, 100), HttpStatusCode.Conflict);
        await Json(await api.RequestLoanAsync(api.OtherBank, customer, 0, 100), HttpStatusCode.Conflict);

        await Json(await api.Bureau.PutAsJsonAsync($"{address}/loan-eligibility", new { loanEligibility = "Eligible" }));
        await api.GradeAsync(customer);
        Assert.Equal("Blocked", await EligibilityAsync());

        async Task<string> EligibilityAsync() => (string)(await Json(await api.Bank.GetAsync(address)))["loanEligibility"]!;
    }

    [Fact]
    public async Task A_better_grade_does_not_remove_a_block()
    {
        var customer = await api.CreateCustomerAsync();
        var address = $"{Customer}/api/v1/customers/{customer}";
        await Json(await api.Bureau.PutAsJsonAsync($"{address}/loan-eligibility", new { loanEligibility = "Blocked" }));

        Assert.Equal("B", await api.GradeAsync(customer));

        Assert.Equal("Blocked", (string)(await Json(await api.Bank.GetAsync(address)))["loanEligibility"]!);
    }

    [Fact]
    public async Task Upload_payments_reports_each_row()
    {
        var loan = await api.CreateLoanAsync(api.Bank, await api.CreateCustomerAsync(), monthsAgo: 1, amountInFils: 100);

        var upload = await Json(await api.UploadAsync(api.Bank, Payment(loan, 40), Payment(loan, 61), Payment(loan, 60)));

        Assert.Equal(["Accepted", "Rejected", "Accepted"], upload["results"]!.AsArray().Select(row => (string)row!["outcome"]!));
        Assert.Equal([1, 2, 3], upload["results"]!.AsArray().Select(row => (int)row!["row"]!));
    }

    [Fact]
    public async Task Parallel_uploads_cannot_overpay_a_loan()
    {
        var loan = await api.CreateLoanAsync(api.Bank, await api.CreateCustomerAsync(), monthsAgo: 1, amountInFils: 100);

        var uploads = await Task.WhenAll(Enumerable.Range(0, 8).Select(async _ => await Json(await api.UploadAsync(api.Bank, Payment(loan, 30)))));

        Assert.Equal(3, uploads.Sum(upload => (int)upload["accepted"]!));
    }

    [Fact]
    public async Task A_court_case_gets_one_verdict()
    {
        var loan = await api.CreateLoanAsync(api.Bank, await api.CreateCustomerAsync(), monthsAgo: 1, amountInFils: 100);
        var litigation = (string)(await Json(await api.Bureau.PostAsJsonAsync($"{Loan}/api/v1/litigations", new { courtId = "KWT-1", loanId = loan }), HttpStatusCode.Created))["id"]!;

        var responses = await Task.WhenAll(Enumerable.Range(0, 8).Select(number => api.Bureau.PutAsJsonAsync(
            $"{Loan}/api/v1/litigations/{litigation}/verdict", new { status = number % 2 == 0 ? "Guilty" : "Innocent", verdictDate = Today })));

        Assert.Single(responses, r => r.StatusCode == HttpStatusCode.OK);
        Assert.Equal(7, responses.Count(r => r.StatusCode == HttpStatusCode.Conflict));
    }

    [Fact]
    public async Task Create_a_loan_uses_the_institution_of_the_caller()
    {
        var customer = await api.CreateCustomerAsync();
        var loan = await Json(await api.RequestLoanAsync(api.Bank, customer, 0, 5_000), HttpStatusCode.Created);

        Assert.Equal("Gulf Demo Bank", (string)loan["institutionName"]!);
        Assert.Equal("Open", (string)loan["status"]!);
        await Json(await api.RequestLoanAsync(api.Bank, Guid.NewGuid().ToString(), 0, 100), HttpStatusCode.UnprocessableEntity);
    }

    [Fact]
    public async Task Bureau_sees_the_institution_name_of_every_loan()
    {
        var customer = await api.CreateCustomerAsync();
        await api.CreateLoanAsync(api.Bank, customer, monthsAgo: 1, 100);
        await api.CreateLoanAsync(api.OtherBank, customer, monthsAgo: 0, 100);

        var loans = (await Json(await api.Bureau.GetAsync($"{Loan}/api/v1/customers/{customer}/loans"))).AsArray();

        Assert.Equal(["Gulf Demo Bank", "Desert Demo Bank"], loans.Select(loan => (string)loan!["institutionName"]!));
    }

    [Fact]
    public async Task Credit_score_grades()
    {
        var customer = await api.CreateCustomerAsync();
        Assert.Equal("B", await api.GradeAsync(customer));

        await api.CreateLoanAsync(api.Bank, customer, monthsAgo: 0, amountInFils: 1_000);
        Assert.Equal("A", await api.GradeAsync(customer));

        await api.CreateLoanAsync(api.OtherBank, customer, monthsAgo: 3, amountInFils: 1_000);
        Assert.Equal("C", await api.GradeAsync(customer));

        await api.CreateLoanAsync(api.Bank, customer, monthsAgo: 6, amountInFils: 1_000);
        Assert.Equal("F", await api.GradeAsync(customer));
    }

    [Fact]
    public async Task Grade_history_has_one_row_for_each_change()
    {
        var customer = await api.CreateCustomerAsync();
        var address = $"{Scoring}/api/v1/customers/{customer}/credit-score";
        await Task.WhenAll(Enumerable.Range(0, 8).Select(_ => api.GradeAsync(customer)));
        Assert.Equal(["B"], await HistoryAsync());

        await api.CreateLoanAsync(api.Bank, customer, monthsAgo: 0, amountInFils: 1_000);
        await Task.WhenAll(Enumerable.Range(0, 8).Select(_ => api.GradeAsync(customer)));
        await api.CreateLoanAsync(api.Bank, customer, monthsAgo: 3, amountInFils: 1_000);
        await api.GradeAsync(customer);
        await api.GradeAsync(customer);

        Assert.Equal(["C", "A", "B"], await HistoryAsync());
        Assert.Equal("C", (string)(await Json(await api.Bank.GetAsync(address)))["grade"]!);

        async Task<IEnumerable<string>> HistoryAsync() =>
            (await Json(await api.Bureau.GetAsync($"{address}/history"))).AsArray().Select(change => (string)change!["grade"]!);
    }

    [Fact]
    public async Task Late_payments_count_after_the_loan_closes()
    {
        var customer = await api.CreateCustomerAsync();
        var loan = await api.CreateLoanAsync(api.Bank, customer, monthsAgo: 3, amountInFils: 100);
        await Json(await api.UploadAsync(api.Bank, Payment(loan, 100)));

        Assert.Empty((await Json(await api.Bank.GetAsync($"{Loan}/api/v1/customers/{customer}/loans/delinquent"))).AsArray());
        Assert.Equal("C", await api.GradeAsync(customer));
    }

    [Theory]
    [InlineData(20_000_000, -2, "F")]
    [InlineData(20_000_000, -4, "B")]
    [InlineData(5_000_000, 0, "F")]
    [InlineData(5_000_000, -2, "B")]
    public async Task Guilty_verdict_gives_F_while_it_is_recent(int amountInFils, int verdictYears, string expected)
    {
        var customer = await api.CreateCustomerAsync();
        var loan = await api.CreateLoanAsync(api.Bank, customer, monthsAgo: 60, amountInFils);
        var start = Today.AddMonths(-60);
        await Json(await api.UploadAsync(api.Bank, Enumerable.Range(1, 10).Select(month => Payment(loan, amountInFils / 10, start.AddMonths(month))).ToArray()));
        var litigation = await CreateCaseAsync(loan);
        await Json(await api.Bureau.PutAsJsonAsync($"{Loan}/api/v1/litigations/{litigation}/verdict",
            new { status = "Guilty", verdictDate = Today.AddYears(verdictYears) }));

        Assert.Equal(expected, await api.GradeAsync(customer));
        Assert.Equal("Guilty", (string)(await Json(await api.Bureau.GetAsync($"{Loan}/api/v1/litigations/{litigation}")))["status"]!);
    }

    [Theory]
    [InlineData(1, "A")]
    [InlineData(2, "B")]
    [InlineData(3, "C")]
    [InlineData(4, "F")]
    [InlineData(5, "F")]
    public async Task Timed_job_grades_the_seed_customers(int number, string expected)
    {
        var address = $"{Scoring}/api/v1/customers/30000000-0000-0000-0000-{number:D12}/credit-score";
        for (var attempt = 0; attempt < 10 && !(await api.Bank.GetAsync(address)).IsSuccessStatusCode; attempt++)
            await Task.Delay(TimeSpan.FromSeconds(2), TestContext.Current.CancellationToken);

        Assert.Equal(expected, (string)(await Json(await api.Bank.GetAsync(address)))["grade"]!);
        if (expected == "F")
            Assert.Equal("Blocked", (string)(await Json(await api.Bank.GetAsync($"{Customer}/api/v1/customers/30000000-0000-0000-0000-{number:D12}")))["loanEligibility"]!);
    }

    private async Task<string> CreateCaseAsync(string loanId) => (string)(await Json(
        await api.Bureau.PostAsJsonAsync($"{Loan}/api/v1/litigations", new { courtId = "KWT-TEST-1", loanId }), HttpStatusCode.Created))["id"]!;

    private static object Payment(string loanId, long amountPaidInFils, DateOnly? date = null) =>
        new { loanId, paymentDate = date ?? Today, amountPaidInFils };
}

namespace Scoring.Api;

public sealed class CustomerClient(HttpClient http)
{
    public async Task<List<Guid>> GetIdsAsync(Guid? after, CancellationToken ct) =>
        (await http.GetFromJsonAsync<List<Guid>>(after is null ? "/internal/customers/ids" : $"/internal/customers/ids?after={after}", ct))!;

    public async Task<bool> ExistsAsync(Guid customerId, CancellationToken ct)
    {
        using var response = await http.GetAsync($"/internal/customers/{customerId}/loan-eligibility", ct);
        if (response.StatusCode == System.Net.HttpStatusCode.NotFound) return false;
        response.EnsureSuccessStatusCode();
        return true;
    }

    public async Task BlockAsync(IReadOnlyList<Guid> customerIds, CancellationToken ct)
    {
        using var response = await http.PostAsJsonAsync("/internal/customers/block", customerIds, ct);
        response.EnsureSuccessStatusCode();
    }
}

public sealed class LoanClient(HttpClient http)
{
    public async Task<List<CreditFacts>> GetFactsAsync(IReadOnlyList<Guid> customerIds, CancellationToken ct)
    {
        using var response = await http.PostAsJsonAsync("/internal/credit-facts", customerIds, ct);
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<List<CreditFacts>>(ct))!;
    }
}

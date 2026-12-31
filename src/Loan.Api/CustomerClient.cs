using System.Net;

namespace Loan.Api;

public sealed record EligibilityFact(bool CanReceiveLoan);

public sealed record NameFact(Guid Id, string CivilId, string Name);

public sealed class CustomerClient(HttpClient http)
{
    public async Task<EligibilityFact?> GetEligibilityAsync(Guid customerId, CancellationToken ct)
    {
        using var response = await http.GetAsync($"/internal/customers/{customerId}/loan-eligibility", ct);
        if (response.StatusCode == HttpStatusCode.NotFound) return null;
        response.EnsureSuccessStatusCode();
        return await response.Content.ReadFromJsonAsync<EligibilityFact>(ct);
    }

    public async Task<IReadOnlyDictionary<Guid, NameFact>> GetNamesAsync(IEnumerable<Guid> customerIds, CancellationToken ct)
    {
        using var response = await http.PostAsJsonAsync("/internal/customers/names", customerIds, ct);
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<List<NameFact>>(ct))!.ToDictionary(c => c.Id);
    }
}

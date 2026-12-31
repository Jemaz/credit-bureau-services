using Common;

namespace Loan.Api;

public sealed record InstitutionFact(Guid Id, string Name);

// Decision: the identity service owns the institution names, so a loan stores only the id.
public sealed class InstitutionClient(HttpClient http)
{
    // A bank sees only its own loans, and its name is in the token. Only the bureau needs the names of other institutions.
    public async Task<IReadOnlyDictionary<Guid, string>> GetNamesAsync(Caller caller, CancellationToken ct) =>
        caller.IsBureau
            ? (await http.GetFromJsonAsync<List<InstitutionFact>>("/internal/institutions", ct))!.ToDictionary(i => i.Id, i => i.Name)
            : new Dictionary<Guid, string> { [caller.InstitutionId] = caller.InstitutionName };
}

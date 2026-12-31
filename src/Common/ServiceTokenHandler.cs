using System.Net.Http.Headers;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace Common;

public sealed record TokenResponse(string AccessToken, string TokenType, int ExpiresIn);

public sealed class ServiceTokenProvider(IHttpClientFactory clients, IConfiguration config, TimeProvider clock)
{
    // Decision: a lock for async code. When many requests need a new token at once, only one fetches it.
    private readonly SemaphoreSlim gate = new(1, 1);
    private string token = "";
    private DateTimeOffset renewAt = DateTimeOffset.MinValue;

    public async Task<string> GetAsync(CancellationToken ct)
    {
        await gate.WaitAsync(ct);
        try
        {
            if (clock.GetUtcNow() < renewAt) return token;

            var response = await clients.CreateClient("identity").PostAsJsonAsync("/api/v1/auth/service-token",
                new { ClientId = config.Required("ServiceClient:Id"), ClientSecret = config.Required("ServiceClient:Secret") }, ct);
            response.EnsureSuccessStatusCode();
            var issued = (await response.Content.ReadFromJsonAsync<TokenResponse>(ct))!;
            token = issued.AccessToken;
            renewAt = clock.GetUtcNow().AddSeconds(issued.ExpiresIn - 60);
            return token;
        }
        finally
        {
            gate.Release();
        }
    }
}

// Decision: services call each other with their own token, not the user token, so a bank user
// does not need customer rights for the loan service to check eligibility.
public sealed class ServiceTokenHandler(ServiceTokenProvider tokens) : DelegatingHandler
{
    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
    {
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", await tokens.GetAsync(ct));
        return await base.SendAsync(request, ct);
    }
}

public static class ServiceClientExtensions
{
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(5);

    public static void AddServiceTokens(this WebApplicationBuilder builder)
    {
        builder.Services.AddSingleton<ServiceTokenProvider>();
        builder.Services.AddTransient<ServiceTokenHandler>();
        builder.Services.AddHttpClient("identity", http => Configure(http, builder.Configuration.Required("Services:Identity")));
    }

    public static void AddServiceClient<TClient>(this WebApplicationBuilder builder, string service) where TClient : class =>
        builder.Services.AddHttpClient<TClient>(http => Configure(http, builder.Configuration.Required($"Services:{service}")))
            .AddHttpMessageHandler<ServiceTokenHandler>();

    private static void Configure(HttpClient http, string address)
    {
        http.BaseAddress = new Uri(address);
        http.Timeout = Timeout;
    }

    public static string Required(this IConfiguration config, string key) =>
        config[key] ?? throw new InvalidOperationException($"Missing configuration value {key}.");
}

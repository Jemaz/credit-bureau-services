using System.ComponentModel.DataAnnotations;
using System.Security.Cryptography;
using System.Text;
using Common;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace Identity.Api;

public sealed record LoginRequest(
    [property: Required, StringLength(50), RegularExpression("^[A-Za-z0-9._-]+$")] string Username,
    [property: Required, StringLength(128)] string Password);

public sealed record ServiceTokenRequest(
    [property: Required, StringLength(50)] string ClientId,
    [property: Required, StringLength(128)] string ClientSecret);

public static class AuthEndpoints
{
    private static readonly User UnknownUser = new() { Id = Guid.Empty, Username = "", InstitutionId = Guid.Empty, Role = Role.BankUser };

    public static void MapDiscovery(this WebApplication app)
    {
        app.MapGet("/.well-known/openid-configuration", (IConfiguration config) =>
                new { issuer = config.Required("Auth:Issuer"), jwks_uri = config.Required("Auth:KeysAddress") })
            .AllowAnonymous().ExcludeFromDescription();
        app.MapGet("/.well-known/jwks.json", (SigningKey key) => new { keys = new[] { key.PublicJwk() } })
            .AllowAnonymous().ExcludeFromDescription();
    }

    public static void MapAuth(this WebApplication app)
    {
        var auth = app.MapGroup("/api/v1/auth").WithTags("Authentication").AllowAnonymous()
            .ProducesValidationProblem().ProducesProblem(StatusCodes.Status401Unauthorized);

        auth.MapPost("/token", LoginAsync)
            .RequireRateLimiting(LoginRateLimit.Policy)
            .ProducesProblem(StatusCodes.Status429TooManyRequests)
            .WithSummary("Exchange a username and password for an access token");
        auth.MapPost("/service-token", IssueServiceToken)
            .RequireRateLimiting(LoginRateLimit.Policy)
            .ProducesProblem(StatusCodes.Status429TooManyRequests)
            .WithSummary("Exchange service credentials for an access token (service to service)");
    }

    private static async Task<Results<Ok<TokenResponse>, ProblemHttpResult>> LoginAsync(
        LoginRequest request, IdentityDb db, PasswordHasher<User> hasher, TokenIssuer tokens, CancellationToken ct)
    {
        var user = await db.Users.AsNoTracking().Include(u => u.Institution)
            .SingleOrDefaultAsync(u => u.Username == request.Username, ct);
        if (user is null)
        {
            // Decision: do the same slow work for an unknown user, so the response time does not show which usernames exist.
            hasher.HashPassword(UnknownUser, request.Password);
            return InvalidCredentials();
        }

        return hasher.VerifyHashedPassword(user, user.PasswordHash, request.Password) == PasswordVerificationResult.Failed
            ? InvalidCredentials()
            : TypedResults.Ok(tokens.ForUser(user));
    }

    private static Results<Ok<TokenResponse>, ProblemHttpResult> IssueServiceToken(
        ServiceTokenRequest request, IConfiguration config, TokenIssuer tokens)
    {
        var expected = config.GetSection("ServiceClients").GetChildren()
            .SingleOrDefault(client => client.Key == request.ClientId)?.Value;
        return expected is not null && CryptographicOperations.FixedTimeEquals(
            Encoding.UTF8.GetBytes(expected), Encoding.UTF8.GetBytes(request.ClientSecret))
            ? TypedResults.Ok(tokens.ForService(request.ClientId))
            : InvalidCredentials();
    }

    private static ProblemHttpResult InvalidCredentials() =>
        TypedResults.Problem("The credentials are not valid.", statusCode: StatusCodes.Status401Unauthorized);
}

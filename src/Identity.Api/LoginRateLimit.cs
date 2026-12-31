using System.Threading.RateLimiting;
using Common;

namespace Identity.Api;

// Decision: only the login endpoints are limited. They are the only place where an attacker can guess a password.
// Every other endpoint needs a valid token.
public static class LoginRateLimit
{
    public const string Policy = "login";

    public static void AddLoginRateLimit(this WebApplicationBuilder builder)
    {
        var perMinute = int.Parse(builder.Configuration.Required("RateLimits:LoginsPerMinute"));
        builder.Services.AddRateLimiter(limiter =>
        {
            limiter.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
            limiter.AddPolicy(Policy, http => RateLimitPartition.GetFixedWindowLimiter(
                http.Connection.RemoteIpAddress?.ToString() ?? "unknown",
                _ => new FixedWindowRateLimiterOptions { PermitLimit = perMinute, Window = TimeSpan.FromMinutes(1) }));
        });
    }
}

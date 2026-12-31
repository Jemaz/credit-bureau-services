using System.Security.Claims;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;

namespace Common;

public enum Role { BankUser, CreditBureauUser }

public enum CustomerAccess { Read, ReadWrite }

public static class ClaimNames
{
    public const string Role = "role";
    public const string InstitutionId = "institution_id";
    public const string InstitutionName = "institution_name";
    public const string CustomerAccess = "customer_access";
}

public sealed record Caller(Guid UserId, Guid InstitutionId, string InstitutionName, Role Role)
{
    public bool IsBureau => Role == Role.CreditBureauUser;

    public static Caller From(ClaimsPrincipal user) => new(
        Guid.Parse(Required(user, "sub")),
        Guid.Parse(Required(user, ClaimNames.InstitutionId)),
        Required(user, ClaimNames.InstitutionName),
        Enum.Parse<Role>(Required(user, ClaimNames.Role)));

    private static string Required(ClaimsPrincipal user, string type) =>
        user.FindFirstValue(type) ?? throw new InvalidOperationException($"The token has no {type} claim.");
}

public static class AuthorizationExtensions
{
    // Decision: not a member of the Role enum, so no person can ever have it.
    public const string ServiceRole = "InternalService";

    public static TBuilder RequireRole<TBuilder>(this TBuilder builder, Role role) where TBuilder : IEndpointConventionBuilder =>
        builder.RequireAuthorization(policy => policy.RequireRole(role.ToString())).ProducesAuthProblems();

    public static TBuilder RequireAnyRole<TBuilder>(this TBuilder builder) where TBuilder : IEndpointConventionBuilder =>
        builder.RequireAuthorization(policy => policy.RequireRole(Enum.GetNames<Role>())).ProducesAuthProblems();

    public static TBuilder RequireCustomerWrite<TBuilder>(this TBuilder builder) where TBuilder : IEndpointConventionBuilder =>
        builder.RequireAuthorization(policy => policy.RequireRole(Enum.GetNames<Role>())
            .RequireClaim(ClaimNames.CustomerAccess, nameof(CustomerAccess.ReadWrite))).ProducesAuthProblems();

    public static TBuilder RequireService<TBuilder>(this TBuilder builder) where TBuilder : IEndpointConventionBuilder =>
        builder.RequireAuthorization(policy => policy.RequireRole(ServiceRole));

    private static TBuilder ProducesAuthProblems<TBuilder>(this TBuilder builder) where TBuilder : IEndpointConventionBuilder =>
        builder.ProducesProblem(StatusCodes.Status401Unauthorized).ProducesProblem(StatusCodes.Status403Forbidden);
}

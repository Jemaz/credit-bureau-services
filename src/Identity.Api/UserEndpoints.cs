using System.Security.Claims;
using Common;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.EntityFrameworkCore;

namespace Identity.Api;

public sealed record UserResponse(
    Guid Id, string Username, Guid InstitutionId, string InstitutionName, Role Role, CustomerAccess CustomerAccess);

public sealed record UpdateCustomerAccessRequest(CustomerAccess CustomerAccess);

public sealed record InstitutionFact(Guid Id, string Name);

public static class UserEndpoints
{
    public static void MapUsers(this WebApplication app)
    {
        var users = app.MapGroup("/api/v1/users").WithTags("Users").RequireRole(Role.CreditBureauUser);

        users.MapGet("/", async (IdentityDb db, CancellationToken ct) => TypedResults.Ok(
                await db.Users.AsNoTracking().Include(u => u.Institution).OrderBy(u => u.Username).Select(u => ToResponse(u)).ToListAsync(ct)))
            .WithSummary("List the users");
        users.MapPut("/{userId:guid}/customer-access", UpdateCustomerAccessAsync)
            .ProducesProblem(StatusCodes.Status400BadRequest).ProducesProblem(StatusCodes.Status404NotFound)
            .WithSummary("Change the rights of a user: read, or read and write on customer data");
    }

    public static void MapInternal(this WebApplication app) =>
        app.MapGet("/internal/institutions", async (IdentityDb db, CancellationToken ct) => TypedResults.Ok(
                await db.Institutions.Select(i => new InstitutionFact(i.Id, i.Name)).ToListAsync(ct)))
            .RequireService().ExcludeFromDescription();

    // Decision: only the customer access changes here. The role follows the employer of the user, so a bank user can never
    // become a bureau user and see the loans of every bank.
    private static async Task<Results<Ok<UserResponse>, ProblemHttpResult>> UpdateCustomerAccessAsync(
        Guid userId, UpdateCustomerAccessRequest request, IdentityDb db, ClaimsPrincipal principal, ILogger<User> logger, CancellationToken ct)
    {
        var caller = Caller.From(principal);
        // Decision: nobody changes their own rights. This stops self-promotion, and an administrator cannot lock everybody out.
        if (caller.UserId == userId)
            return TypedResults.Problem("You cannot change your own rights.", statusCode: StatusCodes.Status403Forbidden);

        var user = await db.Users.Include(u => u.Institution).SingleOrDefaultAsync(u => u.Id == userId, ct);
        if (user is null)
            return TypedResults.Problem("The user does not exist.", statusCode: StatusCodes.Status404NotFound);

        user.CustomerAccess = request.CustomerAccess;
        await db.SaveChangesAsync(ct);
        logger.LogInformation("User {AdminId} set the customer access of user {UserId} to {Access}", caller.UserId, userId, user.CustomerAccess);
        return TypedResults.Ok(ToResponse(user));
    }

    private static UserResponse ToResponse(User user) =>
        new(user.Id, user.Username, user.InstitutionId, user.Institution.Name, user.Role, user.CustomerAccess);
}

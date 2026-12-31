using System.ComponentModel.DataAnnotations;
using System.Security.Claims;
using Common;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace Customer.Api;

public sealed record CustomerResponse(
    Guid Id, string CivilId, string Name, DateOnly DateOfBirth, LoanEligibility LoanEligibility);

public sealed record CreateCustomerRequest(
    [property: Required, CivilId(ErrorMessage = "The Civil ID is not valid.")] string CivilId,
    [property: Required, RegularExpression(Patterns.Name, ErrorMessage = Patterns.NameError)] string Name,
    DateOnly DateOfBirth);

public sealed record UpdateCustomerRequest(
    [property: Required, RegularExpression(Patterns.Name, ErrorMessage = Patterns.NameError)] string Name,
    DateOnly DateOfBirth);

public sealed record UpdateEligibilityRequest(LoanEligibility LoanEligibility);

public static class Patterns
{
    // Decision: names allow letters of any script, so Arabic names work, and no markup characters.
    public const string Name = @"^[\p{L}\p{M}][\p{L}\p{M}' .\-]{1,99}$";
    public const string NameError = "The name must have 2 to 100 letters, spaces, dots, hyphens or apostrophes.";
}

// Decision: all customer APIs are here: the public endpoints, the internal ones for other services, and the functions behind them.
public static class CustomerEndpoints
{
    public static void MapCustomers(this WebApplication app)
    {
        var customers = app.MapGroup("/api/v1/customers").WithTags("Customers");

        customers.MapGet("/{customerId:guid}", (Guid customerId, CustomerDb db, CancellationToken ct) => FindAsync(db.Customers.Where(c => c.Id == customerId), ct))
            .RequireAnyRole().ProducesProblem(StatusCodes.Status404NotFound)
            .WithSummary("Get customer information");
        customers.MapGet("/by-civil-id/{civilId}", async (string civilId, CustomerDb db, CancellationToken ct) => !CivilId.IsValid(civilId) ? NotFound() : await FindAsync(db.Customers.Where(c => c.CivilId == civilId), ct))
            .RequireAnyRole().ProducesProblem(StatusCodes.Status404NotFound)
            .WithSummary("Get customer information by Civil ID");
        customers.MapPost("/", CreateAsync)
            .RequireCustomerWrite().ProducesValidationProblem().ProducesProblem(StatusCodes.Status409Conflict)
            .WithSummary("Create a customer");
        customers.MapPut("/{customerId:guid}", UpdateAsync)
            .RequireCustomerWrite().ProducesValidationProblem().ProducesProblem(StatusCodes.Status404NotFound)
            .WithSummary("Update customer information");
        customers.MapPut("/{customerId:guid}/loan-eligibility", UpdateEligibilityAsync)
            .RequireRole(Role.CreditBureauUser).ProducesProblem(StatusCodes.Status400BadRequest).ProducesProblem(StatusCodes.Status404NotFound)
            .WithSummary("Block a customer from receiving a loan, or remove the block");
    }

    public static void MapInternal(this WebApplication app)
    {
        var internals = app.MapGroup("/internal/customers").RequireService().ExcludeFromDescription();

        internals.MapGet("/{customerId:guid}/loan-eligibility", async Task<Results<Ok<EligibilityFact>, ProblemHttpResult>> (
            Guid customerId, CustomerDb db, CancellationToken ct) =>
        {
            var eligibility = await db.Customers.Where(c => c.Id == customerId)
                .Select(c => (LoanEligibility?)c.LoanEligibility).SingleOrDefaultAsync(ct);
            return eligibility is null ? NotFound() : TypedResults.Ok(new EligibilityFact(eligibility == LoanEligibility.Eligible));
        });

        internals.MapGet("/ids", async (Guid? after, CustomerDb db, CancellationToken ct) => TypedResults.Ok(
            await db.Customers.Where(c => after == null || c.Id > after).OrderBy(c => c.Id).Select(c => c.Id).Take(200).ToListAsync(ct)));

        internals.MapPost("/names", async ([MaxLength(200)] Guid[] customerIds, CustomerDb db, CancellationToken ct) => TypedResults.Ok(
            await db.Customers.Where(c => customerIds.Contains(c.Id)).Select(c => new NameFact(c.Id, c.CivilId, c.Name)).ToListAsync(ct)));

        internals.MapPost("/block", BlockAsync);
    }

    // Decision: this only blocks and never removes a block, because it cannot know if the credit bureau also has a reason for it.
    private static async Task<NoContent> BlockAsync(
        [MaxLength(200)] Guid[] customerIds, CustomerDb db, ILogger<CustomerRecord> logger, CancellationToken ct)
    {
        var customers = await db.Customers
            .Where(c => customerIds.Contains(c.Id) && c.LoanEligibility == LoanEligibility.Eligible).ToListAsync(ct);
        foreach (var customer in customers) customer.LoanEligibility = LoanEligibility.Blocked;
        await db.SaveChangesAsync(ct);
        foreach (var customer in customers) logger.LogInformation("Customer {CustomerId} is blocked from new loans by the credit grade", customer.Id);
        return TypedResults.NoContent();
    }

    public sealed record EligibilityFact(bool CanReceiveLoan);

    public sealed record NameFact(Guid Id, string CivilId, string Name);

    private static async Task<Results<Ok<CustomerResponse>, ProblemHttpResult>> FindAsync(IQueryable<CustomerRecord> query, CancellationToken ct) =>
        await query.AsNoTracking().SingleOrDefaultAsync(ct) is { } customer ? TypedResults.Ok(ToResponse(customer)) : NotFound();

    private static async Task<Results<Created<CustomerResponse>, ProblemHttpResult, ValidationProblem>> CreateAsync(
        CreateCustomerRequest request, CustomerDb db, TimeProvider clock, CancellationToken ct)
    {
        if (InvalidBirthDate(request.DateOfBirth, request.CivilId, clock) is { } problem) return problem;

        var customer = new CustomerRecord { Id = Guid.CreateVersion7(), CivilId = request.CivilId, Name = request.Name, DateOfBirth = request.DateOfBirth };
        db.Customers.Add(customer);
        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateException error) when (error.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation })
        {
            return TypedResults.Problem("A customer with this Civil ID exists.", statusCode: StatusCodes.Status409Conflict);
        }
        return TypedResults.Created($"/api/v1/customers/{customer.Id}", ToResponse(customer));
    }

    private static async Task<Results<Ok<CustomerResponse>, ProblemHttpResult, ValidationProblem>> UpdateAsync(
        Guid customerId, UpdateCustomerRequest request, CustomerDb db, TimeProvider clock, CancellationToken ct)
    {
        if (await db.Customers.FindAsync([customerId], ct) is not { } customer) return NotFound();
        if (InvalidBirthDate(request.DateOfBirth, customer.CivilId, clock) is { } problem) return problem;

        customer.Name = request.Name;
        customer.DateOfBirth = request.DateOfBirth;
        await db.SaveChangesAsync(ct);
        return TypedResults.Ok(ToResponse(customer));
    }

    private static async Task<Results<Ok<CustomerResponse>, ProblemHttpResult>> UpdateEligibilityAsync(
        Guid customerId, UpdateEligibilityRequest request, CustomerDb db, ClaimsPrincipal principal, ILogger<CustomerRecord> logger, CancellationToken ct)
    {
        if (await db.Customers.FindAsync([customerId], ct) is not { } customer) return NotFound();

        customer.LoanEligibility = request.LoanEligibility;
        await db.SaveChangesAsync(ct);
        logger.LogInformation("User {UserId} set the loan eligibility of customer {CustomerId} to {Eligibility}",
            Caller.From(principal).UserId, customerId, request.LoanEligibility);
        return TypedResults.Ok(ToResponse(customer));
    }

    // Decision: the Civil ID contains the birth date, so a customer cannot be saved with two different ones.
    private static ValidationProblem? InvalidBirthDate(DateOnly date, string civilId, TimeProvider clock)
    {
        if (date >= clock.Today() || date <= clock.Today().AddYears(-130))
            return ApiDefaults.Invalid("DateOfBirth", "The date of birth is not plausible.");
        return CivilId.BirthDate(civilId) == date
            ? null
            : ApiDefaults.Invalid("DateOfBirth", "The date of birth does not match the Civil ID.");
    }

    private static ProblemHttpResult NotFound() =>
        TypedResults.Problem("The customer does not exist.", statusCode: StatusCodes.Status404NotFound);

    private static CustomerResponse ToResponse(CustomerRecord customer) =>
        new(customer.Id, customer.CivilId, customer.Name, customer.DateOfBirth, customer.LoanEligibility);
}

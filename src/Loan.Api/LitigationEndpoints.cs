using System.ComponentModel.DataAnnotations;
using Common;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.EntityFrameworkCore;

namespace Loan.Api;

public sealed record LitigationResponse(
    Guid Id, string CourtId, Guid LoanId, Guid InstitutionId, Guid CustomerId, LitigationStatus Status, DateOnly? VerdictDate);

public sealed record CreateLitigationRequest(
    [property: Required, RegularExpression("^[A-Za-z0-9/-]{1,50}$")] string CourtId,
    Guid LoanId);

public sealed record VerdictRequest(LitigationStatus Status, DateOnly VerdictDate);

public static class LitigationEndpoints
{
    // Decision: court cases come from the bureau, not from the bank that is a party in the case.
    public static void MapLitigations(this WebApplication app)
    {
        var litigations = app.MapGroup("/api/v1/litigations").WithTags("Litigations").RequireRole(Role.CreditBureauUser)
            .ProducesValidationProblem()
            .ProducesProblem(StatusCodes.Status404NotFound).ProducesProblem(StatusCodes.Status409Conflict);

        litigations.MapPost("/", CreateAsync).WithSummary("Register a pending court case for a loan");
        litigations.MapGet("/{litigationId:guid}", async Task<Results<Ok<LitigationResponse>, ProblemHttpResult>> (Guid litigationId, LoanDb db, CancellationToken ct) =>
                await db.Litigations.FindAsync([litigationId], ct) is { } litigation ? TypedResults.Ok(ToResponse(litigation)) : NotFound())
            .WithSummary("Get a court case");
        litigations.MapPut("/{litigationId:guid}/verdict", SetVerdictAsync).WithSummary("Record the verdict of a pending court case");
    }

    private static async Task<Results<Created<LitigationResponse>, ProblemHttpResult>> CreateAsync(
        CreateLitigationRequest request, LoanDb db, CancellationToken ct)
    {
        if (await db.Loans.FindAsync([request.LoanId], ct) is not { } loan)
            return TypedResults.Problem("The loan does not exist.", statusCode: StatusCodes.Status404NotFound);

        var litigation = new LitigationRecord
        {
            Id = Guid.CreateVersion7(),
            CourtId = request.CourtId,
            LoanId = loan.Id,
            CustomerId = loan.CustomerId,
            InstitutionId = loan.InstitutionId,
        };
        db.Litigations.Add(litigation);
        await db.SaveChangesAsync(ct);
        return TypedResults.Created($"/api/v1/litigations/{litigation.Id}", ToResponse(litigation));
    }

    private static async Task<Results<Ok<LitigationResponse>, ProblemHttpResult, ValidationProblem>> SetVerdictAsync(
        Guid litigationId, VerdictRequest request, LoanDb db, TimeProvider clock, CancellationToken ct)
    {
        if (request.Status == LitigationStatus.Pending || request.VerdictDate > clock.Today())
            return ApiDefaults.Invalid("Status", "A verdict is Guilty or Innocent, with a date that is not in the future.");

        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        // Decision: lock the court case, so two verdicts at the same time cannot overwrite each other. EF Core sends the value as a parameter.
        if (await db.Litigations.FromSql($"SELECT * FROM litigations WHERE id = {litigationId} FOR UPDATE")
                .Include(l => l.Loan).SingleOrDefaultAsync(ct) is not { } litigation)
            return NotFound();
        if (litigation.Status != LitigationStatus.Pending)
            return TypedResults.Problem("The court case already has a verdict.", statusCode: StatusCodes.Status409Conflict);
        if (request.VerdictDate < litigation.Loan.StartDate)
            return ApiDefaults.Invalid("VerdictDate", "The verdict is older than the loan.");

        litigation.Status = request.Status;
        litigation.VerdictDate = request.VerdictDate;
        await db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);
        return TypedResults.Ok(ToResponse(litigation));
    }

    private static ProblemHttpResult NotFound() =>
        TypedResults.Problem("The court case does not exist.", statusCode: StatusCodes.Status404NotFound);

    private static LitigationResponse ToResponse(LitigationRecord litigation) => new(
        litigation.Id, litigation.CourtId, litigation.LoanId, litigation.InstitutionId, litigation.CustomerId, litigation.Status, litigation.VerdictDate);
}

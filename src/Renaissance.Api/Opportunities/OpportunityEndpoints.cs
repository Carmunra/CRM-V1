using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using Renaissance.Api.Auth;

namespace Renaissance.Api.Opportunities;

public static class OpportunityEndpoints
{
    public static void MapOpportunityEndpoints(this IEndpointRouteBuilder endpoints)
    {
        var opportunities = endpoints.MapGroup("/api/opportunities")
            .RequireAuthorization(AuthorizationPolicies.Sales);

        opportunities.MapGet("/search", async (
            Guid? clientId,
            string? country,
            DateOnly? createdFrom,
            DateOnly? createdTo,
            string? stage,
            int? page,
            int? pageSize,
            OpportunityService service,
            CancellationToken cancellationToken) =>
        {
            try
            {
                return Results.Ok(await service.SearchAsync(
                    clientId, country, createdFrom, createdTo, stage, page, pageSize, cancellationToken));
            }
            catch (OpportunityValidationException exception)
            {
                return Results.BadRequest(new { error = exception.Message });
            }
        });

        opportunities.MapGet("/", async (OpportunityService service, CancellationToken cancellationToken) =>
            Results.Ok(await service.ListAsync(cancellationToken)));

        opportunities.MapGet("/{id:guid}", async (
            Guid id, OpportunityService service, CancellationToken cancellationToken) =>
        {
            var opportunity = await service.GetAsync(id, cancellationToken);
            return opportunity is null ? Results.NotFound() : Results.Ok(opportunity);
        });

        opportunities.MapGet("/{id:guid}/timeline", async (
            Guid id,
            OpportunityService service,
            ClaimsPrincipal actor,
            CancellationToken cancellationToken) =>
        {
            try
            {
                var timeline = await service.GetTimelineAsync(GetActorId(actor), id, cancellationToken);
                return timeline is null ? Results.NotFound() : Results.Ok(timeline);
            }
            catch (OpportunityValidationException)
            {
                return Results.Forbid();
            }
        });

        opportunities.MapPost("/{id:guid}/interactions", async (
            Guid id,
            RecordOpportunityInteractionRequest request,
            OpportunityService service,
            ClaimsPrincipal actor,
            CancellationToken cancellationToken) =>
        {
            try
            {
                var interaction = await service.RecordInteractionAsync(
                    GetActorId(actor), id, request.Channel, request.FeedbackText, cancellationToken);
                return Results.Created($"/api/opportunities/{id}/timeline", interaction);
            }
            catch (OpportunityValidationException exception)
            {
                return Results.BadRequest(new { error = exception.Message });
            }
            catch (DbUpdateConcurrencyException)
            {
                return Results.Conflict(new { error = "Opportunity changed before the interaction could be saved." });
            }
            catch (DbUpdateException)
            {
                return Results.Conflict(new { error = "Could not save the opportunity interaction." });
            }
        });

        opportunities.MapPost("/{id:guid}/close", async (
            Guid id,
            CloseOpportunityRequest request,
            OpportunityService service,
            ClaimsPrincipal actor,
            CancellationToken cancellationToken) =>
        {
            try
            {
                return Results.Ok(await service.CloseAsync(
                    GetActorId(actor), id, request.Reason, request.Feedback, cancellationToken));
            }
            catch (OpportunityValidationException exception)
            {
                return Results.BadRequest(new { error = exception.Message });
            }
            catch (DbUpdateConcurrencyException)
            {
                return Results.Conflict(new { error = "Opportunity changed before it could be closed." });
            }
            catch (DbUpdateException)
            {
                return Results.Conflict(new { error = "Could not save the closure and its history." });
            }
        });
        opportunities.MapPost("/{id:guid}/pause", async (
            Guid id,
            PauseOpportunityRequest request,
            OpportunityService service,
            ClaimsPrincipal actor,
            CancellationToken cancellationToken) =>
        {
            try
            {
                return Results.Ok(await service.PauseAsync(
                    GetActorId(actor), id, request.FollowUpDate, request.Feedback, cancellationToken));
            }
            catch (OpportunityValidationException exception)
            {
                return Results.BadRequest(new { error = exception.Message });
            }
            catch (DbUpdateConcurrencyException)
            {
                return Results.Conflict(new { error = "Opportunity changed before it could be paused." });
            }
            catch (DbUpdateException)
            {
                return Results.Conflict(new { error = "Could not save the pause and its history." });
            }
        });

        opportunities.MapPost("/{id:guid}/resume", async (
            Guid id,
            OpportunityService service,
            ClaimsPrincipal actor,
            CancellationToken cancellationToken) =>
        {
            try
            {
                return Results.Ok(await service.ResumeAsync(GetActorId(actor), id, cancellationToken));
            }
            catch (OpportunityValidationException exception)
            {
                return Results.BadRequest(new { error = exception.Message });
            }
            catch (DbUpdateConcurrencyException)
            {
                return Results.Conflict(new { error = "Opportunity changed before it could be resumed." });
            }
            catch (DbUpdateException)
            {
                return Results.Conflict(new { error = "Could not save the resume and its history." });
            }
        });
        opportunities.MapPost("/{id:guid}/stage", async (
            Guid id,
            MoveOpportunityStageRequest request,
            OpportunityService service,
            ClaimsPrincipal actor,
            CancellationToken cancellationToken) =>
        {
            try
            {
                var moved = await service.MoveToStageAsync(
                    GetActorId(actor), id, request.Stage, cancellationToken);
                return Results.Ok(moved);
            }
            catch (OpportunityValidationException exception)
            {
                return Results.BadRequest(new { error = exception.Message });
            }
            catch (DbUpdateException)
            {
                return Results.Conflict(new { error = "Could not save the opportunity transition." });
            }
        });
        opportunities.MapPost("/", async (
            OpportunityCreateRequest request,
            OpportunityService service,
            ClaimsPrincipal actor,
            CancellationToken cancellationToken) =>
        {
            try
            {
                var created = await service.CreateAsync(GetActorId(actor), request, cancellationToken);
                return Results.Created($"/api/opportunities/{created.Id}", created);
            }
            catch (OpportunityValidationException exception)
            {
                return Results.BadRequest(new { error = exception.Message });
            }
            catch (DbUpdateException)
            {
                return Results.Conflict(new { error = "Não foi possível salvar a oportunidade e sua auditoria." });
            }
        });
    }

    private static Guid GetActorId(ClaimsPrincipal actor)
    {
        var subject = actor.FindFirstValue(JwtRegisteredClaimNames.Sub);
        return Guid.TryParse(subject, out var id)
            ? id
            : throw new InvalidOperationException("Authenticated user has no valid subject claim.");
    }
}

public sealed record MoveOpportunityStageRequest(string? Stage);
public sealed record PauseOpportunityRequest(DateOnly? FollowUpDate, string? Feedback);
public sealed record CloseOpportunityRequest(string? Reason, string? Feedback);
public sealed record RecordOpportunityInteractionRequest(string? Channel, string? FeedbackText);

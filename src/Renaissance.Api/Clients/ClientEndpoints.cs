using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using Renaissance.Api.Auth;

namespace Renaissance.Api.Clients;

public static class ClientEndpoints
{
    public static void MapClientEndpoints(this IEndpointRouteBuilder endpoints)
    {
        endpoints.MapGet("/api/commercial/sellers", async (
            ClientService service, CancellationToken cancellationToken) =>
            Results.Ok(await service.ListCommercialSellersAsync(cancellationToken)))
            .RequireAuthorization(AuthorizationPolicies.CommercialManager);

        var clients = endpoints.MapGroup("/api/clients")
            .RequireAuthorization(AuthorizationPolicies.Sales);

        clients.MapGet("/", async (
            string? q, bool? includeArchived, ClaimsPrincipal actor, ClientService service, CancellationToken cancellationToken) =>
            Results.Ok(await service.ListAsync(
                GetActorId(actor), AuthorizationPolicies.CanViewAllCommercialData(actor), q, cancellationToken, includeArchived == true)));

        clients.MapGet("/{id:guid}", async (
            Guid id, ClaimsPrincipal actor, ClientService service, CancellationToken cancellationToken) =>
        {
            try
            {
                var client = await service.GetAsync(
                    GetActorId(actor), AuthorizationPolicies.CanViewAllCommercialData(actor), id, cancellationToken);
                return client is null ? Results.NotFound() : Results.Ok(client);
            }
            catch (UnauthorizedAccessException)
            {
                return Results.Forbid();
            }
        });

        clients.MapPost("/", async (
            ClientWriteRequest request,
            ClientService service,
            ClaimsPrincipal actor,
            CancellationToken cancellationToken) =>
        {
            try
            {
                var created = await service.CreateAsync(
                    GetActorId(actor), AuthorizationPolicies.CanViewAllCommercialData(actor), request, cancellationToken);
                return Results.Created($"/api/clients/{created.Id}", created);
            }
            catch (UnauthorizedAccessException)
            {
                return Results.Forbid();
            }
            catch (ClientValidationException exception)
            {
                return Results.BadRequest(new { error = exception.Message });
            }
            catch (DbUpdateException)
            {
                return Results.Conflict(new { error = "Não foi possível salvar o cliente e sua auditoria." });
            }
        });

        clients.MapPut("/{id:guid}", async (
            Guid id,
            ClientWriteRequest request,
            ClientService service,
            ClaimsPrincipal actor,
            CancellationToken cancellationToken) =>
        {
            try
            {
                var updated = await service.UpdateAsync(
                    GetActorId(actor), AuthorizationPolicies.CanViewAllCommercialData(actor), id, request, cancellationToken);
                return updated is null ? Results.NotFound() : Results.Ok(updated);
            }
            catch (UnauthorizedAccessException)
            {
                return Results.Forbid();
            }
            catch (ClientValidationException exception)
            {
                return Results.BadRequest(new { error = exception.Message });
            }
            catch (DbUpdateException)
            {
                return Results.Conflict(new { error = "Não foi possível salvar o cliente e sua auditoria." });
            }
        });

        clients.MapPut("/{id:guid}/followup", async (
            Guid id,
            ClientFollowUpRequest request,
            ClientService service,
            ClaimsPrincipal actor,
            CancellationToken cancellationToken) =>
        {
            try
            {
                var updated = await service.UpdateFollowUpAsync(
                    GetActorId(actor), AuthorizationPolicies.CanViewAllCommercialData(actor), id, request, cancellationToken);
                return updated is null ? Results.NotFound() : Results.Ok(updated);
            }
            catch (UnauthorizedAccessException)
            {
                return Results.Forbid();
            }
            catch (ClientValidationException exception)
            {
                return Results.BadRequest(new { error = exception.Message });
            }
        });

        clients.MapPost("/{id:guid}/transfer", async (
            Guid id,
            TransferClientRequest request,
            ClientService service,
            ClaimsPrincipal actor,
            CancellationToken cancellationToken) =>
        {
            try
            {
                var transferred = await service.TransferAsync(GetActorId(actor), id, request.ResponsibleUserId, cancellationToken);
                return transferred is null ? Results.NotFound() : Results.Ok(transferred);
            }
            catch (ClientValidationException exception)
            {
                return Results.BadRequest(new { error = exception.Message });
            }
        }).RequireAuthorization(AuthorizationPolicies.CommercialManager);

        clients.MapPost("/{id:guid}/archive", async (
            Guid id,
            ClientService service,
            ClaimsPrincipal actor,
            CancellationToken cancellationToken) =>
        {
            try
            {
                var updated = await service.SetArchivedAsync(
                    GetActorId(actor), AuthorizationPolicies.CanViewAllCommercialData(actor), id, archive: true, cancellationToken);
                return updated is null ? Results.NotFound() : Results.Ok(updated);
            }
            catch (UnauthorizedAccessException)
            {
                return Results.Forbid();
            }
            catch (ClientValidationException exception)
            {
                return Results.BadRequest(new { error = exception.Message });
            }
        });

        clients.MapPost("/{id:guid}/restore", async (
            Guid id,
            ClientService service,
            ClaimsPrincipal actor,
            CancellationToken cancellationToken) =>
        {
            try
            {
                var updated = await service.SetArchivedAsync(
                    GetActorId(actor), AuthorizationPolicies.CanViewAllCommercialData(actor), id, archive: false, cancellationToken);
                return updated is null ? Results.NotFound() : Results.Ok(updated);
            }
            catch (UnauthorizedAccessException)
            {
                return Results.Forbid();
            }
            catch (ClientValidationException exception)
            {
                return Results.BadRequest(new { error = exception.Message });
            }
        });

        clients.MapPost("/{id:guid}/primary-opportunity", async (
            Guid id,
            ClientService service,
            ClaimsPrincipal actor,
            CancellationToken cancellationToken) =>
        {
            try
            {
                var oppId = await service.EnsurePrimaryOpportunityAsync(
                    GetActorId(actor), AuthorizationPolicies.CanViewAllCommercialData(actor), id, cancellationToken);
                return oppId is null ? Results.NotFound() : Results.Ok(new { opportunityId = oppId.Value });
            }
            catch (UnauthorizedAccessException)
            {
                return Results.Forbid();
            }
            catch (ClientValidationException exception)
            {
                return Results.BadRequest(new { error = exception.Message });
            }
        });

        clients.MapGet("/{id:guid}/interactions", async (
            Guid id,
            ClientService service,
            ClaimsPrincipal actor,
            CancellationToken cancellationToken) =>
        {
            try
            {
                var interactions = await service.ListInteractionsAsync(
                    GetActorId(actor), AuthorizationPolicies.CanViewAllCommercialData(actor), id, cancellationToken);
                return interactions is null ? Results.NotFound() : Results.Ok(interactions);
            }
            catch (UnauthorizedAccessException)
            {
                return Results.Forbid();
            }
            catch (ClientValidationException exception)
            {
                return Results.BadRequest(new { error = exception.Message });
            }
        });

        clients.MapPost("/{id:guid}/interactions", async (
            Guid id,
            ClientInteractionRequest request,
            ClientService service,
            ClaimsPrincipal actor,
            CancellationToken cancellationToken) =>
        {
            try
            {
                var created = await service.RecordInteractionAsync(
                    GetActorId(actor), AuthorizationPolicies.CanViewAllCommercialData(actor), id, request, cancellationToken);
                return created is null
                    ? Results.NotFound()
                    : Results.Created($"/api/clients/{id}/interactions", created);
            }
            catch (UnauthorizedAccessException)
            {
                return Results.Forbid();
            }
            catch (ClientValidationException exception)
            {
                return Results.BadRequest(new { error = exception.Message });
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

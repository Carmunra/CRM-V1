using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using Renaissance.Api.Auth;

namespace Renaissance.Api.Clients;

public static class ClientEndpoints
{
    public static void MapClientEndpoints(this IEndpointRouteBuilder endpoints)
    {
        var clients = endpoints.MapGroup("/api/clients")
            .RequireAuthorization(AuthorizationPolicies.Sales);

        clients.MapGet("/", async (
            string? q, ClientService service, CancellationToken cancellationToken) =>
            Results.Ok(await service.ListAsync(q, cancellationToken)));

        clients.MapGet("/{id:guid}", async (
            Guid id, ClientService service, CancellationToken cancellationToken) =>
        {
            var client = await service.GetAsync(id, cancellationToken);
            return client is null ? Results.NotFound() : Results.Ok(client);
        });

        clients.MapPost("/", async (
            ClientWriteRequest request,
            ClientService service,
            ClaimsPrincipal actor,
            CancellationToken cancellationToken) =>
        {
            try
            {
                var created = await service.CreateAsync(GetActorId(actor), request, cancellationToken);
                return Results.Created($"/api/clients/{created.Id}", created);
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
                var updated = await service.UpdateAsync(GetActorId(actor), id, request, cancellationToken);
                return updated is null ? Results.NotFound() : Results.Ok(updated);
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
    }

    private static Guid GetActorId(ClaimsPrincipal actor)
    {
        var subject = actor.FindFirstValue(JwtRegisteredClaimNames.Sub);
        return Guid.TryParse(subject, out var id)
            ? id
            : throw new InvalidOperationException("Authenticated user has no valid subject claim.");
    }
}

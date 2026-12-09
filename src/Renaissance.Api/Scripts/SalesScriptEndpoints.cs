using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using Renaissance.Api.Auth;

namespace Renaissance.Api.Scripts;

public static class SalesScriptEndpoints
{
    public static void MapSalesScriptEndpoints(this IEndpointRouteBuilder endpoints)
    {
        var group = endpoints.MapGroup("/api/scripts")
            .RequireAuthorization(AuthorizationPolicies.Sales);

        group.MapGet("", async (
            string? q,
            string? category,
            SalesScriptService service,
            CancellationToken cancellationToken) =>
            Results.Ok(await service.ListAsync(q, category, cancellationToken)));

        group.MapPost("", async (
            SaveSalesScriptRequest request,
            ClaimsPrincipal actor,
            SalesScriptService service,
            CancellationToken cancellationToken) =>
        {
            try
            {
                var created = await service.CreateAsync(GetActorId(actor), request, cancellationToken);
                return Results.Created($"/api/scripts/{created.Id}", created);
            }
            catch (SalesScriptValidationException ex)
            {
                return Results.BadRequest(new { error = ex.Message });
            }
        });

        group.MapPut("/{id:guid}", async (
            Guid id,
            SaveSalesScriptRequest request,
            ClaimsPrincipal actor,
            SalesScriptService service,
            CancellationToken cancellationToken) =>
        {
            try
            {
                var updated = await service.UpdateAsync(
                    GetActorId(actor),
                    AuthorizationPolicies.CanViewAllCommercialData(actor),
                    id,
                    request,
                    cancellationToken);
                return updated is null ? Results.NotFound() : Results.Ok(updated);
            }
            catch (UnauthorizedAccessException)
            {
                return Results.Forbid();
            }
            catch (SalesScriptValidationException ex)
            {
                return Results.BadRequest(new { error = ex.Message });
            }
        });

        group.MapDelete("/{id:guid}", async (
            Guid id,
            ClaimsPrincipal actor,
            SalesScriptService service,
            CancellationToken cancellationToken) =>
        {
            try
            {
                var deleted = await service.DeleteAsync(
                    GetActorId(actor),
                    AuthorizationPolicies.CanViewAllCommercialData(actor),
                    id,
                    cancellationToken);
                return deleted ? Results.NoContent() : Results.NotFound();
            }
            catch (UnauthorizedAccessException)
            {
                return Results.Forbid();
            }
        });

        group.MapPost("/{id:guid}/use", async (
            Guid id,
            SalesScriptService service,
            CancellationToken cancellationToken) =>
        {
            var updated = await service.BumpUsageAsync(id, cancellationToken);
            return updated is null ? Results.NotFound() : Results.Ok(updated);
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

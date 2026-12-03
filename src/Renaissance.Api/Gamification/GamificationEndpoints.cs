using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using Renaissance.Api.Auth;

namespace Renaissance.Api.Gamification;

public static class GamificationEndpoints
{
    public static void MapGamificationEndpoints(this IEndpointRouteBuilder endpoints)
    {
        var group = endpoints.MapGroup("/api/gamification")
            .RequireAuthorization(AuthorizationPolicies.Sales);

        group.MapGet("/summary", async (
            GamificationService service,
            ClaimsPrincipal actor,
            CancellationToken cancellationToken) =>
        {
            var actorId = Guid.Parse(actor.FindFirstValue(JwtRegisteredClaimNames.Sub)!);
            return Results.Ok(await service.GetSummaryAsync(actorId, cancellationToken));
        });

        group.MapPost("/rewards", async (
            CreateSalesRewardRequest request,
            GamificationService service,
            ClaimsPrincipal actor,
            CancellationToken cancellationToken) =>
        {
            try
            {
                var actorId = Guid.Parse(actor.FindFirstValue(JwtRegisteredClaimNames.Sub)!);
                var created = await service.CreateRewardAsync(actorId, request, cancellationToken);
                return Results.Created($"/api/gamification/rewards/{created.Id}", created);
            }
            catch (GamificationValidationException error)
            {
                return Results.BadRequest(new { error = error.Message });
            }
        }).RequireAuthorization(AuthorizationPolicies.CommercialManager);

        group.MapDelete("/rewards/{id:guid}", async (
            Guid id,
            GamificationService service,
            CancellationToken cancellationToken) =>
        {
            var deleted = await service.DeleteRewardAsync(id, cancellationToken);
            return deleted ? Results.NoContent() : Results.NotFound();
        }).RequireAuthorization(AuthorizationPolicies.CommercialManager);
    }
}

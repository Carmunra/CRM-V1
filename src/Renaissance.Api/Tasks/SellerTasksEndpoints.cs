using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using Renaissance.Api.Auth;

namespace Renaissance.Api.Tasks;

public static class SellerTasksEndpoints
{
    public static void MapSellerTasksEndpoints(this IEndpointRouteBuilder endpoints)
    {
        var profile = endpoints.MapGroup("/api/profile/settings")
            .RequireAuthorization(AuthorizationPolicies.Sales);

        profile.MapGet("", async (
            ClaimsPrincipal actor,
            SellerTasksService service,
            CancellationToken cancellationToken) =>
            Results.Ok(await service.GetSettingsAsync(GetActorId(actor), cancellationToken)));

        profile.MapPut("", async (
            SaveSellerSettingsRequest request,
            ClaimsPrincipal actor,
            SellerTasksService service,
            CancellationToken cancellationToken) =>
        {
            try
            {
                var saved = await service.SaveSettingsAsync(GetActorId(actor), request, cancellationToken);
                return Results.Ok(saved);
            }
            catch (SellerTasksValidationException ex)
            {
                return Results.BadRequest(new { error = ex.Message });
            }
        });

        var tasks = endpoints.MapGroup("/api/tasks")
            .RequireAuthorization(AuthorizationPolicies.Sales);

        tasks.MapGet("", async (
            ClaimsPrincipal actor,
            SellerTasksService service,
            CancellationToken cancellationToken) =>
            Results.Ok(await service.GetDailyTasksAsync(
                GetActorId(actor),
                AuthorizationPolicies.CanViewAllCommercialData(actor),
                cancellationToken)));

        tasks.MapPost("/{clientId:guid}/complete", async (
            Guid clientId,
            CompleteFollowUpRequest request,
            ClaimsPrincipal actor,
            SellerTasksService service,
            CancellationToken cancellationToken) =>
        {
            try
            {
                var ok = await service.CompleteFollowUpAsync(
                    GetActorId(actor),
                    AuthorizationPolicies.CanViewAllCommercialData(actor),
                    clientId,
                    request,
                    cancellationToken);
                return ok ? Results.NoContent() : Results.NotFound();
            }
            catch (UnauthorizedAccessException)
            {
                return Results.Forbid();
            }
            catch (SellerTasksValidationException ex)
            {
                return Results.BadRequest(new { error = ex.Message });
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

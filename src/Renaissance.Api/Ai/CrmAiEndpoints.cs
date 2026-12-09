using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using Renaissance.Api.Auth;

namespace Renaissance.Api.Ai;

public static class CrmAiEndpoints
{
    public static void MapCrmAiEndpoints(this IEndpointRouteBuilder endpoints)
    {
        var group = endpoints.MapGroup("/api/ai")
            .RequireAuthorization(AuthorizationPolicies.Sales);

        group.MapGet("/status", (CrmAiService service) => Results.Ok(service.GetStatus()));

        group.MapPost("/weekly-plan", async (
            WeeklyPlanAiRequest request,
            CrmAiService service,
            CancellationToken cancellationToken) =>
        {
            try
            {
                var plan = await service.SuggestWeeklyPlanAsync(request, cancellationToken);
                return Results.Ok(new { plan });
            }
            catch (CrmAiValidationException ex)
            {
                return Results.BadRequest(new { error = ex.Message });
            }
            catch (GeminiNotConfiguredException ex)
            {
                return Results.Json(new { error = ex.Message }, statusCode: StatusCodes.Status503ServiceUnavailable);
            }
            catch (GeminiRequestException ex)
            {
                return Results.Json(new { error = ex.Message }, statusCode: StatusCodes.Status502BadGateway);
            }
        });

        group.MapPost("/daily-closing", async (
            DailyClosingAiRequest request,
            CrmAiService service,
            CancellationToken cancellationToken) =>
        {
            try
            {
                var result = await service.DraftDailyClosingAsync(request, cancellationToken);
                return Results.Ok(result);
            }
            catch (GeminiNotConfiguredException ex)
            {
                return Results.Json(new { error = ex.Message }, statusCode: StatusCodes.Status503ServiceUnavailable);
            }
            catch (GeminiRequestException ex)
            {
                return Results.Json(new { error = ex.Message }, statusCode: StatusCodes.Status502BadGateway);
            }
        });

        group.MapPost("/ask", async (
            AskAiRequest request,
            ClaimsPrincipal actor,
            CrmAiService service,
            CancellationToken cancellationToken) =>
        {
            try
            {
                var answer = await service.AskAsync(
                    GetActorId(actor),
                    AuthorizationPolicies.CanViewAllCommercialData(actor),
                    request,
                    cancellationToken);
                return Results.Ok(new { answer });
            }
            catch (CrmAiValidationException ex)
            {
                return Results.BadRequest(new { error = ex.Message });
            }
            catch (GeminiNotConfiguredException ex)
            {
                return Results.Json(new { error = ex.Message }, statusCode: StatusCodes.Status503ServiceUnavailable);
            }
            catch (GeminiRequestException ex)
            {
                return Results.Json(new { error = ex.Message }, statusCode: StatusCodes.Status502BadGateway);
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

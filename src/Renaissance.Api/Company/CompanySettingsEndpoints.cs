using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using Renaissance.Api.Auth;

namespace Renaissance.Api.Company;

public static class CompanySettingsEndpoints
{
    public static void MapCompanySettingsEndpoints(this IEndpointRouteBuilder endpoints)
    {
        var group = endpoints.MapGroup("/api/company-settings");

        group.MapGet("", async (CompanySettingsService service, CancellationToken cancellationToken) =>
        {
            var settings = await service.GetAsync(cancellationToken);
            return settings is null ? Results.NotFound() : Results.Ok(settings);
        }).RequireAuthorization(AuthorizationPolicies.CompanySettingsRead);

        group.MapPut("", async (
            SaveCompanySettingsRequest request,
            CompanySettingsService service,
            ClaimsPrincipal actor,
            CancellationToken cancellationToken) =>
        {
            try
            {
                var actorId = Guid.Parse(actor.FindFirstValue(JwtRegisteredClaimNames.Sub)!);
                var saved = await service.SaveAsync(actorId, request, cancellationToken);
                return Results.Ok(saved);
            }
            catch (CompanySettingsValidationException error)
            {
                return Results.BadRequest(new { error = error.Message });
            }
        }).RequireAuthorization(AuthorizationPolicies.Administrator);
    }
}

using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using Renaissance.Api.Auth;

namespace Renaissance.Api.Logistics;

public static class LogisticsEndpoints
{
    public static void MapLogisticsEndpoints(this IEndpointRouteBuilder endpoints)
    {
        var group = endpoints.MapGroup("/api/logistics");

        group.MapPut("/products/{id:guid}/specs", async (
            Guid id,
            UpdateProductLogisticsSpecsRequest request,
            LogisticsService service,
            ClaimsPrincipal actor,
            CancellationToken cancellationToken) =>
        {
            try
            {
                var updated = await service.UpdateProductSpecsAsync(id, GetActorId(actor), request, cancellationToken);
                return updated is null ? Results.NotFound() : Results.Ok(updated);
            }
            catch (LogisticsValidationException error)
            {
                return Results.BadRequest(new { error = error.Message });
            }
            catch (LogisticsConflictException error)
            {
                return Results.Conflict(new { error = error.Message });
            }
            catch (DbUpdateException)
            {
                return Results.Conflict(new { error = "Conflito de unicidade ao salvar as especificações logísticas." });
            }
        }).RequireAuthorization(AuthorizationPolicies.Logistics);

        group.MapGet("/products/{id:guid}/cubage", async (
            Guid id,
            int quantity,
            LogisticsService service,
            CancellationToken cancellationToken) =>
        {
            try
            {
                var estimate = await service.CalculateProductCubageAsync(id, quantity, cancellationToken);
                return estimate is null ? Results.NotFound() : Results.Ok(estimate);
            }
            catch (LogisticsValidationException error)
            {
                return Results.BadRequest(new { error = error.Message });
            }
        }).RequireAuthorization(AuthorizationPolicies.CatalogRead);

        group.MapGet("/inventory", async (
            Guid? productId,
            string? search,
            bool? onlyOutOfStock,
            LogisticsService service,
            CancellationToken cancellationToken) =>
            Results.Ok(await service.ListInventoryAsync(productId, search, onlyOutOfStock ?? false, cancellationToken)))
            .RequireAuthorization(AuthorizationPolicies.CatalogRead);

        group.MapPost("/inventory/lots", async (
            CreateStockLotRequest request,
            LogisticsService service,
            ClaimsPrincipal actor,
            CancellationToken cancellationToken) =>
        {
            try
            {
                var created = await service.CreateStockLotAsync(GetActorId(actor), request, cancellationToken);
                return Results.Created($"/api/logistics/inventory?productId={created.ProductId}", created);
            }
            catch (LogisticsValidationException error)
            {
                return Results.BadRequest(new { error = error.Message });
            }
            catch (LogisticsConflictException error)
            {
                return Results.Conflict(new { error = error.Message });
            }
            catch (DbUpdateException)
            {
                return Results.Conflict(new { error = "Já existe um lote com este código para o produto informado." });
            }
        }).RequireAuthorization(AuthorizationPolicies.Logistics);

        group.MapPost("/inventory/lots/{lotId:guid}/movements", async (
            Guid lotId,
            RecordStockMovementRequest request,
            LogisticsService service,
            ClaimsPrincipal actor,
            CancellationToken cancellationToken) =>
        {
            try
            {
                var updated = await service.RecordStockMovementAsync(lotId, GetActorId(actor), request, cancellationToken);
                return updated is null ? Results.NotFound() : Results.Ok(updated);
            }
            catch (LogisticsValidationException error)
            {
                return Results.BadRequest(new { error = error.Message });
            }
            catch (LogisticsConflictException error)
            {
                return Results.Conflict(new { error = error.Message });
            }
            catch (DbUpdateConcurrencyException)
            {
                return Results.Conflict(new { error = "Conflito de concorrência ao movimentar este lote. Recarregue e tente novamente." });
            }
        }).RequireAuthorization(AuthorizationPolicies.Logistics);

        group.MapGet("/inventory/movements", async (
            Guid? productId,
            Guid? lotId,
            int? take,
            LogisticsService service,
            CancellationToken cancellationToken) =>
            Results.Ok(await service.ListMovementsAsync(productId, lotId, take ?? 100, cancellationToken)))
            .RequireAuthorization(AuthorizationPolicies.CatalogRead);

        group.MapGet("/lead-times", async (
            string? country,
            string? modal,
            LogisticsService service,
            CancellationToken cancellationToken) =>
        {
            try
            {
                return Results.Ok(await service.ListLeadTimesAsync(country, modal, cancellationToken));
            }
            catch (LogisticsValidationException error)
            {
                return Results.BadRequest(new { error = error.Message });
            }
        }).RequireAuthorization(AuthorizationPolicies.CatalogRead);

        group.MapGet("/lead-times/lookup", async (
            string? country,
            string? modal,
            LogisticsService service,
            CancellationToken cancellationToken) =>
        {
            try
            {
                var found = await service.LookupLeadTimeAsync(country, modal, cancellationToken);
                return found is null ? Results.NotFound() : Results.Ok(found);
            }
            catch (LogisticsValidationException error)
            {
                return Results.BadRequest(new { error = error.Message });
            }
        }).RequireAuthorization(AuthorizationPolicies.CatalogRead);

        group.MapPost("/lead-times", async (
            SaveStandardLeadTimeRequest request,
            LogisticsService service,
            ClaimsPrincipal actor,
            CancellationToken cancellationToken) =>
        {
            try
            {
                var created = await service.CreateLeadTimeAsync(GetActorId(actor), request, cancellationToken);
                return Results.Created($"/api/logistics/lead-times/{created.Id}", created);
            }
            catch (LogisticsValidationException error)
            {
                return Results.BadRequest(new { error = error.Message });
            }
            catch (LogisticsConflictException error)
            {
                return Results.Conflict(new { error = error.Message });
            }
            catch (DbUpdateException)
            {
                return Results.Conflict(new { error = "Já existe um prazo padronizado para este país e modal." });
            }
        }).RequireAuthorization(AuthorizationPolicies.Logistics);

        group.MapPut("/lead-times/{id:guid}", async (
            Guid id,
            SaveStandardLeadTimeRequest request,
            LogisticsService service,
            ClaimsPrincipal actor,
            CancellationToken cancellationToken) =>
        {
            try
            {
                var updated = await service.UpdateLeadTimeAsync(id, GetActorId(actor), request, cancellationToken);
                return updated is null ? Results.NotFound() : Results.Ok(updated);
            }
            catch (LogisticsValidationException error)
            {
                return Results.BadRequest(new { error = error.Message });
            }
            catch (LogisticsConflictException error)
            {
                return Results.Conflict(new { error = error.Message });
            }
            catch (DbUpdateException)
            {
                return Results.Conflict(new { error = "Já existe outro prazo padronizado para este país e modal." });
            }
        }).RequireAuthorization(AuthorizationPolicies.Logistics);

        group.MapDelete("/lead-times/{id:guid}", async (
            Guid id,
            LogisticsService service,
            ClaimsPrincipal actor,
            CancellationToken cancellationToken) =>
        {
            var deleted = await service.DeleteLeadTimeAsync(id, GetActorId(actor), cancellationToken);
            return deleted ? Results.NoContent() : Results.NotFound();
        }).RequireAuthorization(AuthorizationPolicies.Logistics);
    }

    private static Guid GetActorId(ClaimsPrincipal actor) =>
        Guid.Parse(actor.FindFirstValue(JwtRegisteredClaimNames.Sub)!);
}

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

        endpoints.MapGet("/api/proposals/{id:guid}/logistics-assessment", async (
            Guid id,
            string? country,
            string? modal,
            ClaimsPrincipal actor,
            LogisticsQuoteService quotes,
            CancellationToken cancellationToken) =>
        {
            try
            {
                var assessment = await quotes.AssessProposalAsync(
                    id,
                    GetActorId(actor),
                    AuthorizationPolicies.CanViewAllCommercialData(actor),
                    country,
                    modal,
                    cancellationToken);
                return assessment is null ? Results.NotFound() : Results.Ok(assessment);
            }
            catch (UnauthorizedAccessException)
            {
                return Results.Forbid();
            }
            catch (LogisticsValidationException error)
            {
                return Results.BadRequest(new { error = error.Message });
            }
        }).RequireAuthorization(AuthorizationPolicies.Sales);

        endpoints.MapGet("/api/proposals/{id:guid}/logistics-quotes", async (
            Guid id,
            ClaimsPrincipal actor,
            LogisticsQuoteService quotes,
            CancellationToken cancellationToken) =>
        {
            try
            {
                var list = await quotes.ListProposalQuotesAsync(
                    id, GetActorId(actor), AuthorizationPolicies.CanViewAllCommercialData(actor), cancellationToken);
                return list is null ? Results.NotFound() : Results.Ok(list);
            }
            catch (UnauthorizedAccessException)
            {
                return Results.Forbid();
            }
        }).RequireAuthorization(AuthorizationPolicies.Sales);

        endpoints.MapPost("/api/proposals/{id:guid}/logistics-quotes", async (
            Guid id,
            CreateLogisticsQuoteRequest request,
            ClaimsPrincipal actor,
            LogisticsQuoteService quotes,
            CancellationToken cancellationToken) =>
        {
            try
            {
                var created = await quotes.CreateProposalQuoteAsync(
                    id, GetActorId(actor), AuthorizationPolicies.CanViewAllCommercialData(actor), request, cancellationToken);
                return created is null ? Results.NotFound() : Results.Created($"/api/proposals/{id}/logistics-quotes", created);
            }
            catch (UnauthorizedAccessException)
            {
                return Results.Forbid();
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
                return Results.Conflict(new { error = "Já existe uma cotação pendente para esta proposta." });
            }
        }).RequireAuthorization(AuthorizationPolicies.Sales);

        endpoints.MapPost("/api/proposals/{id:guid}/logistics-quotes/{quoteId:guid}/cancel", async (
            Guid id,
            Guid quoteId,
            ClaimsPrincipal actor,
            LogisticsQuoteService quotes,
            CancellationToken cancellationToken) =>
        {
            try
            {
                var cancelled = await quotes.CancelProposalQuoteAsync(
                    id, quoteId, GetActorId(actor), AuthorizationPolicies.CanViewAllCommercialData(actor), cancellationToken);
                return cancelled is null ? Results.NotFound() : Results.Ok(cancelled);
            }
            catch (UnauthorizedAccessException)
            {
                return Results.Forbid();
            }
            catch (LogisticsConflictException error)
            {
                return Results.Conflict(new { error = error.Message });
            }
        }).RequireAuthorization(AuthorizationPolicies.Sales);

        group.MapGet("/quotes", async (
            string? status,
            LogisticsQuoteService quotes,
            CancellationToken cancellationToken) =>
        {
            try
            {
                return Results.Ok(await quotes.ListLogisticsQueueAsync(status, cancellationToken));
            }
            catch (LogisticsValidationException error)
            {
                return Results.BadRequest(new { error = error.Message });
            }
        }).RequireAuthorization(AuthorizationPolicies.Logistics);

        group.MapPost("/quotes/{quoteId:guid}/respond", async (
            Guid quoteId,
            RespondLogisticsQuoteRequest request,
            ClaimsPrincipal actor,
            LogisticsQuoteService quotes,
            CancellationToken cancellationToken) =>
        {
            try
            {
                var answered = await quotes.RespondQuoteAsync(quoteId, GetActorId(actor), request, cancellationToken);
                return answered is null ? Results.NotFound() : Results.Ok(answered);
            }
            catch (LogisticsValidationException error)
            {
                return Results.BadRequest(new { error = error.Message });
            }
            catch (LogisticsConflictException error)
            {
                return Results.Conflict(new { error = error.Message });
            }
        }).RequireAuthorization(AuthorizationPolicies.Logistics);

        var finance = endpoints.MapGroup("/api/finance/orders")
            .RequireAuthorization(AuthorizationPolicies.PaymentRelease);

        finance.MapGet("", async (
            string? paymentStatus,
            LogisticsOrderService orders,
            CancellationToken cancellationToken) =>
        {
            try
            {
                return Results.Ok(await orders.ListFinanceOrdersAsync(paymentStatus, cancellationToken));
            }
            catch (LogisticsValidationException error)
            {
                return Results.BadRequest(new { error = error.Message });
            }
        });

        finance.MapPost("/{orderId:guid}/confirm-payment", async (
            Guid orderId,
            ConfirmOrderPaymentRequest request,
            ClaimsPrincipal actor,
            LogisticsOrderService orders,
            CancellationToken cancellationToken) =>
        {
            try
            {
                var released = await orders.ConfirmPaymentAndReleaseAsync(orderId, GetActorId(actor), request, cancellationToken);
                return released is null ? Results.NotFound() : Results.Ok(released);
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
                return Results.Conflict(new { error = "Conflito ao liberar este pedido para a Logística." });
            }
        });

        group.MapGet("/orders", async (
            string? status,
            LogisticsOrderService orders,
            CancellationToken cancellationToken) =>
        {
            try
            {
                return Results.Ok(await orders.ListLogisticsOrdersAsync(status, cancellationToken));
            }
            catch (LogisticsValidationException error)
            {
                return Results.BadRequest(new { error = error.Message });
            }
        }).RequireAuthorization(AuthorizationPolicies.Logistics);

        group.MapGet("/orders/{id:guid}", async (
            Guid id,
            LogisticsOrderService orders,
            CancellationToken cancellationToken) =>
        {
            var found = await orders.GetLogisticsOrderAsync(id, cancellationToken);
            return found is null ? Results.NotFound() : Results.Ok(found);
        }).RequireAuthorization(AuthorizationPolicies.Logistics);

        group.MapPost("/orders/{id:guid}/start-separation", async (
            Guid id,
            ClaimsPrincipal actor,
            LogisticsOrderService orders,
            CancellationToken cancellationToken) =>
        {
            try
            {
                var updated = await orders.StartSeparationAsync(id, GetActorId(actor), cancellationToken);
                return updated is null ? Results.NotFound() : Results.Ok(updated);
            }
            catch (LogisticsConflictException error)
            {
                return Results.Conflict(new { error = error.Message });
            }
            catch (DbUpdateConcurrencyException)
            {
                return Results.Conflict(new { error = "Conflito de concorrência ao iniciar a separação." });
            }
        }).RequireAuthorization(AuthorizationPolicies.Logistics);

        group.MapPost("/orders/{id:guid}/ship", async (
            Guid id,
            ShipLogisticsOrderRequest request,
            ClaimsPrincipal actor,
            LogisticsOrderService orders,
            CancellationToken cancellationToken) =>
        {
            try
            {
                var updated = await orders.ShipOrderAsync(id, GetActorId(actor), request, cancellationToken);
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
        }).RequireAuthorization(AuthorizationPolicies.Logistics);

        group.MapPost("/orders/{id:guid}/deliver", async (
            Guid id,
            DeliverLogisticsOrderRequest request,
            ClaimsPrincipal actor,
            LogisticsOrderService orders,
            CancellationToken cancellationToken) =>
        {
            try
            {
                var updated = await orders.DeliverOrderAsync(id, GetActorId(actor), request, cancellationToken);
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
        }).RequireAuthorization(AuthorizationPolicies.Logistics);

        group.MapPost("/orders/{id:guid}/incidents", async (
            Guid id,
            CreateLogisticsIncidentRequest request,
            ClaimsPrincipal actor,
            LogisticsOrderService orders,
            CancellationToken cancellationToken) =>
        {
            try
            {
                var updated = await orders.CreateIncidentAsync(id, GetActorId(actor), request, cancellationToken);
                return updated is null ? Results.NotFound() : Results.Created($"/api/logistics/orders/{id}", updated);
            }
            catch (LogisticsValidationException error)
            {
                return Results.BadRequest(new { error = error.Message });
            }
            catch (LogisticsConflictException error)
            {
                return Results.Conflict(new { error = error.Message });
            }
        }).RequireAuthorization(AuthorizationPolicies.Logistics);

        group.MapPost("/orders/{id:guid}/incidents/{incidentId:guid}/resolve", async (
            Guid id,
            Guid incidentId,
            ResolveLogisticsIncidentRequest request,
            ClaimsPrincipal actor,
            LogisticsOrderService orders,
            CancellationToken cancellationToken) =>
        {
            try
            {
                var updated = await orders.ResolveIncidentAsync(id, incidentId, GetActorId(actor), request, cancellationToken);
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
        }).RequireAuthorization(AuthorizationPolicies.Logistics);

        group.MapGet("/alerts", async (
            LogisticsOrderService orders,
            CancellationToken cancellationToken) =>
            Results.Ok(await orders.GetActiveAlertsAsync(cancellationToken)))
            .RequireAuthorization(AuthorizationPolicies.LogisticsAlertsRead);
    }

    private static Guid GetActorId(ClaimsPrincipal actor) =>
        Guid.Parse(actor.FindFirstValue(JwtRegisteredClaimNames.Sub)!);
}

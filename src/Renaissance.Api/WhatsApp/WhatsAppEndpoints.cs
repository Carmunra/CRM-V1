using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using Renaissance.Api.Auth;

namespace Renaissance.Api.WhatsApp;

public static class WhatsAppEndpoints
{
    public static void MapWhatsAppAndOrderEndpoints(this IEndpointRouteBuilder endpoints)
    {
        var wa = endpoints.MapGroup("/api/whatsapp")
            .RequireAuthorization(AuthorizationPolicies.CommercialManager);

        wa.MapGet("/settings", async (WhatsAppAutomationService service, CancellationToken cancellationToken) =>
            Results.Ok(await service.GetSettingsAsync(cancellationToken)));

        wa.MapPut("/settings", async (
            SaveWhatsAppSettingsRequest request,
            WhatsAppAutomationService service,
            ClaimsPrincipal actor,
            CancellationToken cancellationToken) =>
        {
            try
            {
                return Results.Ok(await service.SaveSettingsAsync(ActorId(actor), request, cancellationToken));
            }
            catch (WhatsAppValidationException ex)
            {
                return Results.BadRequest(new { error = ex.Message });
            }
        });

        wa.MapGet("/status", async (IWhatsAppGateway gateway, CancellationToken cancellationToken) =>
            Results.Ok(await gateway.GetConnectionStatusAsync(cancellationToken)));

        wa.MapPost("/connect", async (IWhatsAppGateway gateway, CancellationToken cancellationToken) =>
            Results.Ok(await gateway.ConnectAndGetQrCodeAsync(cancellationToken)));

        wa.MapPost("/disconnect", async (IWhatsAppGateway gateway, CancellationToken cancellationToken) =>
            Results.Ok(await gateway.DisconnectAsync(cancellationToken)));

        wa.MapPost("/test", async (WhatsAppAutomationService service, CancellationToken cancellationToken) =>
        {
            try
            {
                var result = await service.SendTestMessageAsync(cancellationToken);
                return result.Succeeded ? Results.Ok(result) : Results.BadRequest(new { error = result.Message });
            }
            catch (WhatsAppValidationException ex)
            {
                return Results.BadRequest(new { error = ex.Message });
            }
        });

        wa.MapPost("/send-daily-digest", async (WhatsAppAutomationService service, CancellationToken cancellationToken) =>
        {
            try
            {
                var result = await service.SendDailyDigestNowAsync(markAsSentToday: false, cancellationToken);
                return result.Sent ? Results.Ok(result) : Results.BadRequest(new { error = result.Message, preview = result.Preview });
            }
            catch (WhatsAppValidationException ex)
            {
                return Results.BadRequest(new { error = ex.Message });
            }
        });

        var orders = endpoints.MapGroup("/api/orders")
            .RequireAuthorization(AuthorizationPolicies.Sales);

        orders.MapGet("", async (
            ClaimsPrincipal actor,
            WhatsAppAutomationService service,
            CancellationToken cancellationToken) =>
            Results.Ok(await service.ListOrdersAsync(
                ActorId(actor), AuthorizationPolicies.CanViewAllCommercialData(actor), cancellationToken)));

        orders.MapPost("/{orderId:guid}/resend-whatsapp", async (
            Guid orderId,
            ClaimsPrincipal actor,
            WhatsAppAutomationService service,
            CancellationToken cancellationToken) =>
        {
            try
            {
                var updated = await service.ResendOrderWhatsAppAsync(
                    orderId, ActorId(actor), AuthorizationPolicies.CanViewAllCommercialData(actor), cancellationToken);
                return updated is null ? Results.NotFound() : Results.Ok(updated);
            }
            catch (UnauthorizedAccessException)
            {
                return Results.Forbid();
            }
            catch (WhatsAppValidationException ex)
            {
                return Results.BadRequest(new { error = ex.Message });
            }
        });

        endpoints.MapPost("/api/proposal-versions/{versionId:guid}/order", async (
            Guid versionId,
            CreateSalesOrderRequest? request,
            ClaimsPrincipal actor,
            WhatsAppAutomationService service,
            CancellationToken cancellationToken) =>
        {
            try
            {
                var created = await service.CreateOrderFromProposalVersionAsync(
                    versionId,
                    ActorId(actor),
                    AuthorizationPolicies.CanViewAllCommercialData(actor),
                    request?.Notes,
                    cancellationToken);
                return created is null ? Results.NotFound() : Results.Created($"/api/orders/{created.Id}", created);
            }
            catch (UnauthorizedAccessException)
            {
                return Results.Forbid();
            }
            catch (WhatsAppValidationException ex)
            {
                return Results.BadRequest(new { error = ex.Message });
            }
        }).RequireAuthorization(AuthorizationPolicies.Sales);
    }

    private static Guid ActorId(ClaimsPrincipal actor) =>
        Guid.Parse(actor.FindFirstValue(JwtRegisteredClaimNames.Sub)!);
}

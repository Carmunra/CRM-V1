using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using Renaissance.Api.Auth;

namespace Renaissance.Api.Reports;

public static class CommercialReportEndpoints
{
    public static void MapCommercialReportEndpoints(this IEndpointRouteBuilder endpoints)
    {
        var group = endpoints.MapGroup("/api/reports")
            .RequireAuthorization(AuthorizationPolicies.Sales);

        group.MapGet("", async (
            string? kind,
            bool? includeArchived,
            ClaimsPrincipal actor,
            CommercialReportService service,
            CancellationToken cancellationToken) =>
        {
            try
            {
                return Results.Ok(await service.ListAsync(
                    GetActorId(actor),
                    AuthorizationPolicies.CanViewAllCommercialData(actor),
                    kind,
                    includeArchived == true,
                    cancellationToken));
            }
            catch (CommercialReportValidationException ex)
            {
                return Results.BadRequest(new { error = ex.Message });
            }
        });

        group.MapGet("/{id:guid}", async (
            Guid id,
            ClaimsPrincipal actor,
            CommercialReportService service,
            CancellationToken cancellationToken) =>
        {
            try
            {
                var detail = await service.GetAsync(
                    GetActorId(actor),
                    AuthorizationPolicies.CanViewAllCommercialData(actor),
                    id,
                    cancellationToken);
                return detail is null ? Results.NotFound() : Results.Ok(detail);
            }
            catch (UnauthorizedAccessException)
            {
                return Results.Forbid();
            }
        });

        group.MapPost("/draft", async (
            DraftCommercialReportRequest request,
            ClaimsPrincipal actor,
            CommercialReportService service,
            CancellationToken cancellationToken) =>
        {
            try
            {
                return Results.Ok(await service.BuildDraftAsync(
                    GetActorId(actor),
                    AuthorizationPolicies.CanViewAllCommercialData(actor),
                    request,
                    cancellationToken));
            }
            catch (CommercialReportValidationException ex)
            {
                return Results.BadRequest(new { error = ex.Message });
            }
        });

        group.MapPost("", async (
            SaveCommercialReportRequest request,
            ClaimsPrincipal actor,
            CommercialReportService service,
            CancellationToken cancellationToken) =>
        {
            try
            {
                var created = await service.CreateAsync(GetActorId(actor), request, cancellationToken);
                return Results.Created($"/api/reports/{created.Id}", created);
            }
            catch (CommercialReportValidationException ex)
            {
                return Results.BadRequest(new { error = ex.Message });
            }
        });

        group.MapPut("/{id:guid}", async (
            Guid id,
            SaveCommercialReportRequest request,
            ClaimsPrincipal actor,
            CommercialReportService service,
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
            catch (CommercialReportValidationException ex)
            {
                return Results.BadRequest(new { error = ex.Message });
            }
        });

        group.MapPost("/{id:guid}/rebuild", async (
            Guid id,
            ClaimsPrincipal actor,
            CommercialReportService service,
            CancellationToken cancellationToken) =>
        {
            try
            {
                var rebuilt = await service.RebuildAsync(
                    GetActorId(actor),
                    AuthorizationPolicies.CanViewAllCommercialData(actor),
                    id,
                    cancellationToken);
                return rebuilt is null ? Results.NotFound() : Results.Ok(rebuilt);
            }
            catch (UnauthorizedAccessException)
            {
                return Results.Forbid();
            }
        });

        group.MapPost("/{id:guid}/archive", async (
            Guid id,
            ClaimsPrincipal actor,
            CommercialReportService service,
            CancellationToken cancellationToken) =>
        {
            try
            {
                var ok = await service.ArchiveAsync(
                    GetActorId(actor),
                    AuthorizationPolicies.CanViewAllCommercialData(actor),
                    id,
                    cancellationToken);
                return ok ? Results.NoContent() : Results.NotFound();
            }
            catch (UnauthorizedAccessException)
            {
                return Results.Forbid();
            }
        });

        group.MapGet("/{id:guid}/pdf", async (
            Guid id,
            ClaimsPrincipal actor,
            HttpResponse response,
            CommercialReportService service,
            CancellationToken cancellationToken) =>
        {
            try
            {
                var file = await service.ExportAsync(
                    GetActorId(actor),
                    AuthorizationPolicies.CanViewAllCommercialData(actor),
                    id,
                    "pdf",
                    cancellationToken);
                if (file is null) return Results.NotFound();
                response.Headers.CacheControl = "no-store";
                return Results.File(file.Value.Bytes, "application/pdf", file.Value.FileName);
            }
            catch (UnauthorizedAccessException)
            {
                return Results.Forbid();
            }
        });

        group.MapGet("/{id:guid}/docx", async (
            Guid id,
            ClaimsPrincipal actor,
            HttpResponse response,
            CommercialReportService service,
            CancellationToken cancellationToken) =>
        {
            try
            {
                var file = await service.ExportAsync(
                    GetActorId(actor),
                    AuthorizationPolicies.CanViewAllCommercialData(actor),
                    id,
                    "docx",
                    cancellationToken);
                if (file is null) return Results.NotFound();
                response.Headers.CacheControl = "no-store";
                return Results.File(
                    file.Value.Bytes,
                    "application/vnd.openxmlformats-officedocument.wordprocessingml.document",
                    file.Value.FileName);
            }
            catch (UnauthorizedAccessException)
            {
                return Results.Forbid();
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

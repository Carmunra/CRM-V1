using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using Microsoft.AspNetCore.Mvc;
using Renaissance.Api.Auth;

namespace Renaissance.Api.Documents;

public static class CommercialDocumentEndpoints
{
    public static void MapCommercialDocumentEndpoints(this IEndpointRouteBuilder endpoints)
    {
        var group = endpoints.MapGroup("/api/documents")
            .RequireAuthorization(AuthorizationPolicies.Sales);

        group.MapGet("", async (
            string? category,
            string? q,
            CommercialDocumentService service,
            CancellationToken cancellationToken) =>
            Results.Ok(await service.ListAsync(category, q, cancellationToken)));

        group.MapPost("", async (
            HttpRequest httpRequest,
            ClaimsPrincipal actor,
            CommercialDocumentService service,
            CancellationToken cancellationToken) =>
        {
            if (!httpRequest.HasFormContentType)
                return Results.BadRequest(new { error = "Envie o documento via multipart/form-data." });

            var form = await httpRequest.ReadFormAsync(cancellationToken);
            var file = form.Files.GetFile("file");
            if (file is null)
                return Results.BadRequest(new { error = "Selecione um arquivo para envio." });

            if (file.Length > CommercialDocumentService.MaxFileSizeBytes)
                return Results.BadRequest(new { error = "O arquivo excede o limite de 5 MB." });

            await using var ms = new MemoryStream();
            await file.CopyToAsync(ms, cancellationToken);

            try
            {
                var created = await service.UploadAsync(
                    GetActorId(actor),
                    form["title"].ToString(),
                    form["description"].ToString(),
                    form["category"].ToString(),
                    file.FileName,
                    ms.ToArray(),
                    cancellationToken);
                return Results.Created($"/api/documents/{created.Id}", created);
            }
            catch (CommercialDocumentValidationException ex)
            {
                return Results.BadRequest(new { error = ex.Message });
            }
        }).WithMetadata(new RequestSizeLimitAttribute(6 * 1024 * 1024));

        group.MapGet("/{id:guid}/download", async (
            Guid id,
            HttpResponse response,
            CommercialDocumentService service,
            CancellationToken cancellationToken) =>
        {
            var file = await service.DownloadAsync(id, cancellationToken);
            if (file is null) return Results.NotFound();
            response.Headers.CacheControl = "no-store";
            response.Headers["X-Content-Type-Options"] = "nosniff";
            return Results.File(file.Value.Bytes, file.Value.MimeType, file.Value.FileName);
        });

        group.MapDelete("/{id:guid}", async (
            Guid id,
            ClaimsPrincipal actor,
            CommercialDocumentService service,
            CancellationToken cancellationToken) =>
        {
            try
            {
                var archived = await service.ArchiveAsync(
                    GetActorId(actor),
                    AuthorizationPolicies.CanViewAllCommercialData(actor),
                    id,
                    cancellationToken);
                return archived ? Results.NoContent() : Results.NotFound();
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

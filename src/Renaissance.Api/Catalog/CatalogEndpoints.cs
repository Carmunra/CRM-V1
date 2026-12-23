using Renaissance.Api.Auth;
using Renaissance.Api.Company;

namespace Renaissance.Api.Catalog;

public static class CatalogEndpoints
{
    public static void MapCatalogEndpoints(this IEndpointRouteBuilder endpoints)
    {
        var catalog = endpoints.MapGroup("/api/catalog/products");

        catalog.MapGet("", async (CatalogService service, CancellationToken cancellationToken) =>
            Results.Ok(await service.ListAsync(cancellationToken)))
            .RequireAuthorization(AuthorizationPolicies.CatalogRead);

        catalog.MapGet("/{id:guid}", async (Guid id, CatalogService service, CancellationToken cancellationToken) =>
        {
            var product = await service.GetAsync(id, cancellationToken);
            return product is null ? Results.NotFound() : Results.Ok(product);
        }).RequireAuthorization(AuthorizationPolicies.CatalogRead);

        catalog.MapGet("/{id:guid}/datasheet.pdf", async (
            Guid id,
            HttpResponse response,
            CatalogService service,
            BrandResolver brandResolver,
            CancellationToken cancellationToken) =>
        {
            var product = await service.GetAsync(id, cancellationToken);
            if (product is null) return Results.NotFound();
            var brand = await brandResolver.ResolveAsync(cancellationToken);
            var bytes = CatalogDatasheetPdfRenderer.Render(product, brand.BrandName);
            response.Headers.CacheControl = "no-store";
            var safeName = string.Concat(product.Name.ToLowerInvariant().Select(ch => char.IsLetterOrDigit(ch) ? ch : '-')).Trim('-');
            return Results.File(bytes, "application/pdf", $"datasheet-{safeName}.pdf");
        }).RequireAuthorization(AuthorizationPolicies.CatalogRead);

        catalog.MapPost("", async (
            SaveCatalogProductRequest request,
            CatalogService service,
            CancellationToken cancellationToken) =>
        {
            try
            {
                var created = await service.CreateAsync(request, cancellationToken);
                return Results.Created($"/api/catalog/products/{created.Id}", created);
            }
            catch (CatalogValidationException error)
            {
                return Results.BadRequest(new { error = error.Message });
            }
        }).RequireAuthorization(AuthorizationPolicies.CommercialManager);

        catalog.MapPut("/{id:guid}", async (
            Guid id,
            SaveCatalogProductRequest request,
            CatalogService service,
            CancellationToken cancellationToken) =>
        {
            try
            {
                var updated = await service.UpdateAsync(id, request, cancellationToken);
                return updated is null ? Results.NotFound() : Results.Ok(updated);
            }
            catch (CatalogValidationException error)
            {
                return Results.BadRequest(new { error = error.Message });
            }
        }).RequireAuthorization(AuthorizationPolicies.CommercialManager);
    }
}

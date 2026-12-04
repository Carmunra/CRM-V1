using Microsoft.EntityFrameworkCore;
using Renaissance.Api.Data;

namespace Renaissance.Api.Catalog;

public sealed record SaveCatalogProductRequest(string? Name, decimal ReferencePrice, decimal MinimumPrice);

public sealed record CatalogProductView(
    Guid Id,
    string Name,
    decimal ReferencePrice,
    decimal MinimumPrice,
    DateTimeOffset CreatedAt,
    DateTimeOffset UpdatedAt,
    string? Sku = null,
    string? InternationalDescription = null,
    string? Category = null,
    string? Ncm = null,
    decimal? NetWeightGrams = null,
    int? UnitsPerBox = null,
    decimal? BoxLengthCm = null,
    decimal? BoxWidthCm = null,
    decimal? BoxHeightCm = null,
    decimal? BoxGrossWeightKg = null,
    bool IsActive = true);

public sealed class CatalogValidationException(string message) : Exception(message);

public sealed class CatalogService(CrmDbContext db)
{
    private const decimal MaximumPrice = 9_999_999_999_999_999.99m;

    public async Task<IReadOnlyList<CatalogProductView>> ListAsync(CancellationToken cancellationToken) =>
        (await db.CatalogProducts.AsNoTracking()
            .OrderBy(product => product.Name)
            .ThenBy(product => product.Id)
            .ToListAsync(cancellationToken))
        .Select(ToView)
        .ToArray();

    public async Task<CatalogProductView?> GetAsync(Guid id, CancellationToken cancellationToken)
    {
        var product = await db.CatalogProducts.AsNoTracking()
            .SingleOrDefaultAsync(item => item.Id == id, cancellationToken);
        return product is null ? null : ToView(product);
    }

    public async Task<CatalogProductView> CreateAsync(SaveCatalogProductRequest request, CancellationToken cancellationToken)
    {
        var (name, referencePrice, minimumPrice) = Validate(request);
        var now = DateTimeOffset.UtcNow;
        var product = new CatalogProduct
        {
            Name = name,
            ReferencePrice = referencePrice,
            MinimumPrice = minimumPrice,
            CreatedAt = now,
            UpdatedAt = now
        };
        db.CatalogProducts.Add(product);
        await db.SaveChangesAsync(cancellationToken);
        return ToView(product);
    }

    public async Task<CatalogProductView?> UpdateAsync(
        Guid id,
        SaveCatalogProductRequest request,
        CancellationToken cancellationToken)
    {
        var (name, referencePrice, minimumPrice) = Validate(request);
        var product = await db.CatalogProducts.SingleOrDefaultAsync(item => item.Id == id, cancellationToken);
        if (product is null) return null;

        product.Name = name;
        product.ReferencePrice = referencePrice;
        product.MinimumPrice = minimumPrice;
        product.UpdatedAt = DateTimeOffset.UtcNow;
        await db.SaveChangesAsync(cancellationToken);
        return ToView(product);
    }

    private static (string Name, decimal ReferencePrice, decimal MinimumPrice) Validate(SaveCatalogProductRequest request)
    {
        var name = request.Name?.Trim();
        if (string.IsNullOrWhiteSpace(name) || name.Length > 240)
            throw new CatalogValidationException("Informe um nome de produto com até 240 caracteres.");
        if (!IsValidPrice(request.ReferencePrice))
            throw new CatalogValidationException("Informe um preço de referência positivo em USD com até duas casas decimais.");
        if (!IsValidPrice(request.MinimumPrice))
            throw new CatalogValidationException("Informe um preço mínimo positivo em USD com até duas casas decimais.");
        if (request.MinimumPrice > request.ReferencePrice)
            throw new CatalogValidationException("O preço mínimo não pode ser maior que o preço de referência.");
        return (name, request.ReferencePrice, request.MinimumPrice);
    }

    private static bool IsValidPrice(decimal value) =>
        value > 0 && value <= MaximumPrice && value == decimal.Round(value, 2);

    public static CatalogProductView ToView(CatalogProduct product) => new(
        product.Id,
        product.Name,
        product.ReferencePrice,
        product.MinimumPrice,
        product.CreatedAt,
        product.UpdatedAt,
        product.Sku,
        product.InternationalDescription,
        product.Category,
        product.Ncm,
        product.NetWeightGrams,
        product.UnitsPerBox,
        product.BoxLengthCm,
        product.BoxWidthCm,
        product.BoxHeightCm,
        product.BoxGrossWeightKg,
        product.IsActive);
}

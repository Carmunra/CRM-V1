using Microsoft.EntityFrameworkCore;
using Renaissance.Api.Data;

namespace Renaissance.Api.Catalog;

public sealed record SaveCatalogProductRequest(
    string? Name,
    decimal ReferencePrice,
    decimal MinimumPrice,
    string? Presentation = null,
    string? Category = null,
    decimal? FirstOffer = null,
    decimal? SecondOffer = null,
    decimal? SpecialOffer = null,
    int? UnitsPerBox = null,
    string? UnitLabel = null,
    string? Note = null,
    string? Description = null,
    int? SortOrder = null,
    bool? IsActive = null,
    string? ImageUrl = null);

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
    bool IsActive = true,
    string? Presentation = null,
    decimal? FirstOffer = null,
    decimal? SecondOffer = null,
    decimal? SpecialOffer = null,
    string? UnitLabel = null,
    string? Note = null,
    string? Description = null,
    int SortOrder = 0,
    string? ImageUrl = null);

public sealed class CatalogValidationException(string message) : Exception(message);

public sealed class CatalogService(CrmDbContext db)
{
    private const decimal MaximumPrice = 9_999_999_999_999_999.99m;

    public async Task<IReadOnlyList<CatalogProductView>> ListAsync(CancellationToken cancellationToken) =>
        (await db.CatalogProducts.AsNoTracking()
            .OrderBy(product => product.SortOrder)
            .ThenBy(product => product.Name)
            .ThenBy(product => product.Presentation)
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
        var validated = Validate(request);
        var now = DateTimeOffset.UtcNow;
        var product = new CatalogProduct
        {
            Name = validated.Name,
            Presentation = validated.Presentation,
            Category = validated.Category,
            ReferencePrice = validated.ReferencePrice,
            MinimumPrice = validated.MinimumPrice,
            FirstOffer = validated.FirstOffer,
            SecondOffer = validated.SecondOffer,
            SpecialOffer = validated.SpecialOffer,
            UnitsPerBox = validated.UnitsPerBox,
            UnitLabel = validated.UnitLabel,
            ImageUrl = validated.ImageUrl,
            Note = validated.Note,
            Description = validated.Description,
            SortOrder = validated.SortOrder ?? 0,
            IsActive = validated.IsActive ?? true,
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
        var validated = Validate(request);
        var product = await db.CatalogProducts.SingleOrDefaultAsync(item => item.Id == id, cancellationToken);
        if (product is null) return null;

        product.Name = validated.Name;
        product.ReferencePrice = validated.ReferencePrice;
        product.MinimumPrice = validated.MinimumPrice;
        if (request.Presentation is not null) product.Presentation = validated.Presentation;
        if (request.Category is not null) product.Category = validated.Category;
        if (request.FirstOffer is not null) product.FirstOffer = validated.FirstOffer;
        if (request.SecondOffer is not null) product.SecondOffer = validated.SecondOffer;
        if (request.SpecialOffer is not null) product.SpecialOffer = validated.SpecialOffer;
        if (request.UnitsPerBox is not null) product.UnitsPerBox = validated.UnitsPerBox;
        if (request.UnitLabel is not null) product.UnitLabel = validated.UnitLabel;
        if (request.ImageUrl is not null) product.ImageUrl = validated.ImageUrl;
        if (request.Note is not null) product.Note = validated.Note;
        if (request.Description is not null) product.Description = validated.Description;
        if (validated.SortOrder.HasValue) product.SortOrder = validated.SortOrder.Value;
        if (validated.IsActive.HasValue) product.IsActive = validated.IsActive.Value;
        product.UpdatedAt = DateTimeOffset.UtcNow;
        await db.SaveChangesAsync(cancellationToken);
        return ToView(product);
    }

    private static ValidatedCatalogProduct Validate(SaveCatalogProductRequest request)
    {
        var name = request.Name?.Trim();
        if (string.IsNullOrWhiteSpace(name) || name.Length > 240)
            throw new CatalogValidationException("Informe um nome de produto com até 240 caracteres.");

        if (request.FirstOffer.HasValue && !IsValidPrice(request.FirstOffer.Value))
            throw new CatalogValidationException("Informe uma 1ª oferta positiva em USD com até duas casas decimais.");
        if (request.SecondOffer.HasValue && !IsValidPrice(request.SecondOffer.Value))
            throw new CatalogValidationException("Informe uma 2ª oferta positiva em USD com até duas casas decimais.");
        if (request.SpecialOffer.HasValue && !IsValidPrice(request.SpecialOffer.Value))
            throw new CatalogValidationException("Informe uma oferta especial positiva em USD com até duas casas decimais.");

        if (request.FirstOffer.HasValue && request.SecondOffer.HasValue && request.SecondOffer.Value > request.FirstOffer.Value)
            throw new CatalogValidationException("A 2ª oferta não pode ser maior que a 1ª oferta.");
        if (request.SecondOffer.HasValue && request.SpecialOffer.HasValue && request.SpecialOffer.Value > request.SecondOffer.Value)
            throw new CatalogValidationException("A oferta especial não pode ser maior que a 2ª oferta.");
        if (request.FirstOffer.HasValue && request.SpecialOffer.HasValue && request.SpecialOffer.Value > request.FirstOffer.Value)
            throw new CatalogValidationException("A oferta especial não pode ser maior que a 1ª oferta.");

        var referencePrice = request.ReferencePrice > 0
            ? request.ReferencePrice
            : request.FirstOffer ?? 0m;
        var minimumPrice = request.MinimumPrice > 0
            ? request.MinimumPrice
            : request.SpecialOffer ?? request.SecondOffer ?? request.FirstOffer ?? 0m;

        if (!IsValidPrice(referencePrice))
            throw new CatalogValidationException("Informe um preço de referência positivo em USD com até duas casas decimais.");
        if (!IsValidPrice(minimumPrice))
            throw new CatalogValidationException("Informe um preço mínimo positivo em USD com até duas casas decimais.");
        if (minimumPrice > referencePrice)
            throw new CatalogValidationException("O preço mínimo não pode ser maior que o preço de referência.");

        if (request.UnitsPerBox.HasValue && request.UnitsPerBox.Value <= 0)
            throw new CatalogValidationException("Unidades por caixa deve ser um inteiro positivo.");

        var presentation = OptionalText(request.Presentation, 100, "Apresentação");
        var category = OptionalText(request.Category, 100, "Categoria");
        var unitLabel = OptionalText(request.UnitLabel, 40, "Rótulo da unidade");
        var imageUrl = OptionalText(request.ImageUrl, 1000, "URL da foto");
        var note = OptionalText(request.Note, 500, "Observação");
        var description = OptionalText(request.Description, 1000, "Descrição");

        return new ValidatedCatalogProduct(
            name, referencePrice, minimumPrice, presentation, category,
            request.FirstOffer, request.SecondOffer, request.SpecialOffer,
            request.UnitsPerBox, unitLabel, imageUrl, note, description,
            request.SortOrder, request.IsActive);
    }

    private static string? OptionalText(string? value, int maxLength, string label)
    {
        var normalized = string.IsNullOrWhiteSpace(value) ? null : value.Trim();
        if (normalized?.Length > maxLength)
            throw new CatalogValidationException($"{label} deve ter até {maxLength} caracteres.");
        return normalized;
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
        product.IsActive,
        product.Presentation,
        product.FirstOffer,
        product.SecondOffer,
        product.SpecialOffer,
        product.UnitLabel,
        product.Note,
        product.Description,
        product.SortOrder,
        product.ImageUrl);

    private sealed record ValidatedCatalogProduct(
        string Name,
        decimal ReferencePrice,
        decimal MinimumPrice,
        string? Presentation,
        string? Category,
        decimal? FirstOffer,
        decimal? SecondOffer,
        decimal? SpecialOffer,
        int? UnitsPerBox,
        string? UnitLabel,
        string? ImageUrl,
        string? Note,
        string? Description,
        int? SortOrder,
        bool? IsActive);
}

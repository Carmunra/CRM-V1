namespace Renaissance.Api.Catalog;

public sealed class CatalogProduct
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public required string Name { get; set; }
    public decimal ReferencePrice { get; set; }
    public decimal MinimumPrice { get; set; }
    public string? Sku { get; set; }
    public string? InternationalDescription { get; set; }
    public string? Category { get; set; }
    public string? Ncm { get; set; }
    public decimal? NetWeightGrams { get; set; }
    public int? UnitsPerBox { get; set; }
    public decimal? BoxLengthCm { get; set; }
    public decimal? BoxWidthCm { get; set; }
    public decimal? BoxHeightCm { get; set; }
    public decimal? BoxGrossWeightKg { get; set; }
    public bool IsActive { get; set; } = true;
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
    public DateTimeOffset UpdatedAt { get; set; } = DateTimeOffset.UtcNow;
}

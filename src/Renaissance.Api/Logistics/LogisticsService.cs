using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Renaissance.Api.Catalog;
using Renaissance.Api.Data;

namespace Renaissance.Api.Logistics;

public sealed record UpdateProductLogisticsSpecsRequest(
    string? Sku,
    string? InternationalDescription,
    string? Category,
    string? Ncm,
    decimal? NetWeightGrams,
    int? UnitsPerBox,
    decimal? BoxLengthCm,
    decimal? BoxWidthCm,
    decimal? BoxHeightCm,
    decimal? BoxGrossWeightKg,
    bool IsActive = true);

public sealed record ProductCubageView(
    Guid ProductId,
    string ProductName,
    string? Sku,
    int Quantity,
    int UnitsPerBox,
    int EstimatedBoxes,
    decimal ExactBoxes,
    decimal SingleBoxVolumeM3,
    decimal TotalVolumeM3,
    decimal BoxGrossWeightKg,
    decimal TotalGrossWeightKg);

public sealed record CreateStockLotRequest(
    Guid ProductId,
    string? LotNumber,
    DateOnly? ExpirationDate,
    int InitialQuantity,
    string? Reason = null,
    string? ExternalReference = null);

public sealed record RecordStockMovementRequest(
    string? MovementType,
    int Quantity,
    string? Reason,
    string? ExternalReference = null,
    int? ExpectedRevision = null);

public sealed record StockLotView(
    Guid Id,
    Guid ProductId,
    string LotNumber,
    DateOnly? ExpirationDate,
    int PhysicalQuantity,
    int ReservedQuantity,
    int AvailableQuantity,
    int Revision,
    DateTimeOffset CreatedAt,
    DateTimeOffset UpdatedAt);

public sealed record ProductInventoryView(
    Guid ProductId,
    string ProductName,
    string? Sku,
    string? InternationalDescription,
    string? Category,
    string? Ncm,
    decimal? NetWeightGrams,
    int? UnitsPerBox,
    decimal? BoxLengthCm,
    decimal? BoxWidthCm,
    decimal? BoxHeightCm,
    decimal? BoxGrossWeightKg,
    bool HasCompleteCubage,
    bool IsActive,
    decimal ReferencePrice,
    int TotalPhysical,
    int TotalReserved,
    int TotalAvailable,
    IReadOnlyList<StockLotView> Lots);

public sealed record StockMovementView(
    Guid Id,
    Guid LotId,
    Guid ProductId,
    string ProductName,
    string? Sku,
    string LotNumber,
    string MovementType,
    int QuantityDelta,
    int PreviousQuantity,
    int NewQuantity,
    string Reason,
    string? ExternalReference,
    Guid UserId,
    string UserName,
    DateTimeOffset OccurredAt);

public sealed record SaveStandardLeadTimeRequest(
    string? DestinationCountry,
    string? Modal,
    int EstimatedBusinessDays,
    string? Notes = null);

public sealed record StandardLeadTimeView(
    Guid Id,
    string DestinationCountry,
    string Modal,
    int EstimatedBusinessDays,
    string? Notes,
    DateTimeOffset CreatedAt,
    DateTimeOffset UpdatedAt);

public sealed class LogisticsValidationException(string message) : Exception(message);
public sealed class LogisticsConflictException(string message) : Exception(message);

public sealed class LogisticsService(CrmDbContext db)
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    public async Task<CatalogProductView?> UpdateProductSpecsAsync(
        Guid productId,
        Guid actorId,
        UpdateProductLogisticsSpecsRequest request,
        CancellationToken cancellationToken)
    {
        var product = await db.CatalogProducts.SingleOrDefaultAsync(p => p.Id == productId, cancellationToken);
        if (product is null) return null;

        var sku = NormalizeOptionalUpper(request.Sku, 60, "SKU");
        var intlDesc = NormalizeOptional(request.InternationalDescription, 400, "Descrição internacional");
        var category = NormalizeOptional(request.Category, 100, "Categoria");
        var ncm = NormalizeOptional(request.Ncm, 20, "NCM");

        ValidateOptionalPositiveDecimal(request.NetWeightGrams, 3, "peso líquido unitário (g)");
        ValidateOptionalPositiveInt(request.UnitsPerBox, "unidades por caixa");
        ValidateOptionalPositiveDecimal(request.BoxLengthCm, 2, "comprimento da caixa (cm)");
        ValidateOptionalPositiveDecimal(request.BoxWidthCm, 2, "largura da caixa (cm)");
        ValidateOptionalPositiveDecimal(request.BoxHeightCm, 2, "altura da caixa (cm)");
        ValidateOptionalPositiveDecimal(request.BoxGrossWeightKg, 3, "peso bruto da caixa (kg)");

        if (sku is not null &&
            await db.CatalogProducts.AsNoTracking().AnyAsync(p => p.Id != productId && p.Sku == sku, cancellationToken))
        {
            throw new LogisticsConflictException($"Já existe outro produto cadastrado com o SKU '{sku}'.");
        }

        var previous = SnapshotSpecs(product);

        product.Sku = sku;
        product.InternationalDescription = intlDesc;
        product.Category = category;
        product.Ncm = ncm;
        product.NetWeightGrams = request.NetWeightGrams;
        product.UnitsPerBox = request.UnitsPerBox;
        product.BoxLengthCm = request.BoxLengthCm;
        product.BoxWidthCm = request.BoxWidthCm;
        product.BoxHeightCm = request.BoxHeightCm;
        product.BoxGrossWeightKg = request.BoxGrossWeightKg;
        product.IsActive = request.IsActive;
        product.UpdatedAt = DateTimeOffset.UtcNow;

        db.AuditLogs.Add(new AuditLog
        {
            UserId = actorId,
            Entity = "produto_especificacao_logistica",
            EntityId = product.Id,
            Action = "atualizado",
            PreviousData = JsonDocument.Parse(JsonSerializer.Serialize(previous, JsonOptions)),
            NewData = JsonDocument.Parse(JsonSerializer.Serialize(SnapshotSpecs(product), JsonOptions))
        });

        await db.SaveChangesAsync(cancellationToken);
        return CatalogService.ToView(product);
    }

    public async Task<ProductCubageView?> CalculateProductCubageAsync(
        Guid productId,
        int quantity,
        CancellationToken cancellationToken)
    {
        var product = await db.CatalogProducts.AsNoTracking()
            .SingleOrDefaultAsync(p => p.Id == productId, cancellationToken);
        if (product is null) return null;

        var estimate = CubageCalculator.Calculate(
            quantity,
            product.UnitsPerBox,
            product.BoxLengthCm,
            product.BoxWidthCm,
            product.BoxHeightCm,
            product.BoxGrossWeightKg);

        return new ProductCubageView(
            product.Id,
            product.Name,
            product.Sku,
            estimate.Quantity,
            estimate.UnitsPerBox,
            estimate.EstimatedBoxes,
            estimate.ExactBoxes,
            estimate.SingleBoxVolumeM3,
            estimate.TotalVolumeM3,
            estimate.BoxGrossWeightKg,
            estimate.TotalGrossWeightKg);
    }

    public async Task<IReadOnlyList<ProductInventoryView>> ListInventoryAsync(
        Guid? productId,
        string? search,
        bool onlyOutOfStock,
        CancellationToken cancellationToken)
    {
        var productsQuery = db.CatalogProducts.AsNoTracking().AsQueryable();
        if (productId is not null)
            productsQuery = productsQuery.Where(p => p.Id == productId.Value);

        var products = await productsQuery
            .OrderBy(p => p.Name)
            .ThenBy(p => p.Id)
            .ToListAsync(cancellationToken);

        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim();
            products = products.Where(p =>
                p.Name.Contains(term, StringComparison.OrdinalIgnoreCase) ||
                (p.Sku?.Contains(term, StringComparison.OrdinalIgnoreCase) ?? false) ||
                (p.Category?.Contains(term, StringComparison.OrdinalIgnoreCase) ?? false) ||
                (p.Ncm?.Contains(term, StringComparison.OrdinalIgnoreCase) ?? false))
                .ToList();
        }

        var productIds = products.Select(p => p.Id).ToArray();
        var lots = productIds.Length == 0
            ? []
            : await db.WarehouseStockLots.AsNoTracking()
                .Where(l => productIds.Contains(l.ProductId))
                .ToListAsync(cancellationToken);

        var lotsByProduct = lots.GroupBy(l => l.ProductId)
            .ToDictionary(
                g => g.Key,
                g => g
                    .OrderBy(l => l.ExpirationDate is null ? 1 : 0)
                    .ThenBy(l => l.ExpirationDate)
                    .ThenBy(l => l.LotNumber, StringComparer.Ordinal)
                    .Select(ToLotView)
                    .ToArray());

        var result = new List<ProductInventoryView>(products.Count);
        foreach (var product in products)
        {
            var productLots = lotsByProduct.TryGetValue(product.Id, out var list) ? list : [];
            var totalPhysical = productLots.Sum(l => l.PhysicalQuantity);
            var totalReserved = productLots.Sum(l => l.ReservedQuantity);
            var totalAvailable = totalPhysical - totalReserved;
            if (onlyOutOfStock && totalAvailable > 0) continue;

            var hasCompleteCubage = product.UnitsPerBox is > 0 &&
                product.BoxLengthCm is > 0 &&
                product.BoxWidthCm is > 0 &&
                product.BoxHeightCm is > 0 &&
                product.BoxGrossWeightKg is > 0;

            result.Add(new ProductInventoryView(
                product.Id,
                product.Name,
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
                hasCompleteCubage,
                product.IsActive,
                product.ReferencePrice,
                totalPhysical,
                totalReserved,
                totalAvailable,
                productLots));
        }

        return result;
    }

    public async Task<StockLotView> CreateStockLotAsync(
        Guid actorId,
        CreateStockLotRequest request,
        CancellationToken cancellationToken)
    {
        var lotNumber = NormalizeRequiredUpper(request.LotNumber, 80, "Número do lote");
        if (request.InitialQuantity < 0)
            throw new LogisticsValidationException("A quantidade física inicial do lote não pode ser negativa.");

        var externalRef = NormalizeOptional(request.ExternalReference, 120, "Referência externa");
        var reason = string.IsNullOrWhiteSpace(request.Reason)
            ? "Cadastro inicial do lote no galpão"
            : NormalizeOptional(request.Reason, 500, "Motivo")!;

        var productExists = await db.CatalogProducts.AsNoTracking()
            .AnyAsync(p => p.Id == request.ProductId, cancellationToken);
        if (!productExists)
            throw new LogisticsValidationException("Produto informado não encontrado no catálogo.");

        var duplicate = await db.WarehouseStockLots.AsNoTracking()
            .AnyAsync(l => l.ProductId == request.ProductId && l.LotNumber == lotNumber, cancellationToken);
        if (duplicate)
            throw new LogisticsConflictException($"Já existe um lote '{lotNumber}' cadastrado para este produto.");

        var now = DateTimeOffset.UtcNow;
        var lot = new WarehouseStockLot
        {
            ProductId = request.ProductId,
            LotNumber = lotNumber,
            ExpirationDate = request.ExpirationDate,
            PhysicalQuantity = request.InitialQuantity,
            ReservedQuantity = 0,
            Revision = 1,
            CreatedAt = now,
            UpdatedAt = now
        };
        db.WarehouseStockLots.Add(lot);

        if (request.InitialQuantity > 0)
        {
            db.StockMovements.Add(new StockMovement
            {
                LotId = lot.Id,
                ProductId = lot.ProductId,
                MovementType = StockMovementType.Inbound,
                QuantityDelta = request.InitialQuantity,
                PreviousQuantity = 0,
                NewQuantity = request.InitialQuantity,
                Reason = reason,
                ExternalReference = externalRef,
                UserId = actorId,
                OccurredAt = now
            });
        }

        db.AuditLogs.Add(new AuditLog
        {
            UserId = actorId,
            Entity = "estoque_lote",
            EntityId = lot.Id,
            Action = "criado",
            NewData = JsonDocument.Parse(JsonSerializer.Serialize(new
            {
                lot.ProductId,
                lot.LotNumber,
                lot.ExpirationDate,
                lot.PhysicalQuantity,
                lot.ReservedQuantity,
                reason
            }, JsonOptions))
        });

        await db.SaveChangesAsync(cancellationToken);
        return ToLotView(lot);
    }

    public async Task<StockLotView?> RecordStockMovementAsync(
        Guid lotId,
        Guid actorId,
        RecordStockMovementRequest request,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(request.MovementType) ||
            !Enum.TryParse<StockMovementType>(request.MovementType.Trim(), ignoreCase: true, out var movementType) ||
            movementType is not (StockMovementType.Inbound or StockMovementType.Outbound or StockMovementType.Adjustment))
        {
            throw new LogisticsValidationException("Tipo de movimentação inválido. Use Inbound, Outbound ou Adjustment.");
        }

        var reason = NormalizeRequired(request.Reason, 500, "Motivo da movimentação");
        var externalRef = NormalizeOptional(request.ExternalReference, 120, "Referência externa");

        var lot = await db.WarehouseStockLots.SingleOrDefaultAsync(l => l.Id == lotId, cancellationToken);
        if (lot is null) return null;

        if (request.ExpectedRevision is not null && request.ExpectedRevision.Value != lot.Revision)
            throw new LogisticsConflictException("O saldo deste lote foi atualizado por outro usuário. Recarregue antes de movimentar.");

        var previousPhysical = lot.PhysicalQuantity;
        int newPhysical;
        int delta;

        switch (movementType)
        {
            case StockMovementType.Inbound:
                if (request.Quantity <= 0)
                    throw new LogisticsValidationException("A quantidade de entrada deve ser maior que zero.");
                newPhysical = checked(previousPhysical + request.Quantity);
                delta = request.Quantity;
                break;

            case StockMovementType.Outbound:
                if (request.Quantity <= 0)
                    throw new LogisticsValidationException("A quantidade de saída deve ser maior que zero.");
                newPhysical = previousPhysical - request.Quantity;
                if (newPhysical < 0)
                    throw new LogisticsValidationException("Saldo físico insuficiente neste lote para realizar a saída.");
                if (newPhysical < lot.ReservedQuantity)
                    throw new LogisticsValidationException(
                        $"A saída deixaria o saldo físico ({newPhysical}) abaixo da quantidade reservada ({lot.ReservedQuantity}).");
                delta = -request.Quantity;
                break;

            case StockMovementType.Adjustment:
                if (request.Quantity < 0)
                    throw new LogisticsValidationException("O saldo físico alvo do ajuste não pode ser negativo.");
                if (request.Quantity < lot.ReservedQuantity)
                    throw new LogisticsValidationException(
                        $"O saldo físico alvo ({request.Quantity}) não pode ser menor que a quantidade reservada ({lot.ReservedQuantity}).");
                if (request.Quantity == previousPhysical)
                    throw new LogisticsValidationException("O saldo físico alvo é igual ao saldo atual; nenhuma alteração foi aplicada.");
                newPhysical = request.Quantity;
                delta = newPhysical - previousPhysical;
                break;

            default:
                throw new LogisticsValidationException("Tipo de movimentação não suportado.");
        }

        var now = DateTimeOffset.UtcNow;
        var previousSnapshot = new { lot.PhysicalQuantity, lot.ReservedQuantity, lot.Revision };

        lot.PhysicalQuantity = newPhysical;
        lot.Revision++;
        lot.UpdatedAt = now;

        db.StockMovements.Add(new StockMovement
        {
            LotId = lot.Id,
            ProductId = lot.ProductId,
            MovementType = movementType,
            QuantityDelta = delta,
            PreviousQuantity = previousPhysical,
            NewQuantity = newPhysical,
            Reason = reason,
            ExternalReference = externalRef,
            UserId = actorId,
            OccurredAt = now
        });

        db.AuditLogs.Add(new AuditLog
        {
            UserId = actorId,
            Entity = "estoque_lote",
            EntityId = lot.Id,
            Action = $"movimentacao_{movementType.ToString().ToLowerInvariant()}",
            PreviousData = JsonDocument.Parse(JsonSerializer.Serialize(previousSnapshot, JsonOptions)),
            NewData = JsonDocument.Parse(JsonSerializer.Serialize(new
            {
                lot.PhysicalQuantity,
                lot.ReservedQuantity,
                lot.Revision,
                movementType = movementType.ToString(),
                delta,
                reason,
                externalRef
            }, JsonOptions))
        });

        await db.SaveChangesAsync(cancellationToken);
        return ToLotView(lot);
    }

    public async Task<IReadOnlyList<StockMovementView>> ListMovementsAsync(
        Guid? productId,
        Guid? lotId,
        int take,
        CancellationToken cancellationToken)
    {
        var limit = Math.Clamp(take <= 0 ? 100 : take, 1, 500);
        var query = db.StockMovements.AsNoTracking()
            .Include(m => m.Product)
            .Include(m => m.Lot)
            .Include(m => m.User)
            .AsQueryable();

        if (productId is not null)
            query = query.Where(m => m.ProductId == productId.Value);
        if (lotId is not null)
            query = query.Where(m => m.LotId == lotId.Value);

        var rows = await query
            .OrderByDescending(m => m.OccurredAt)
            .ThenByDescending(m => m.Id)
            .Take(limit)
            .ToListAsync(cancellationToken);

        return rows.Select(m => new StockMovementView(
            m.Id,
            m.LotId,
            m.ProductId,
            m.Product?.Name ?? string.Empty,
            m.Product?.Sku,
            m.Lot?.LotNumber ?? string.Empty,
            m.MovementType.ToString(),
            m.QuantityDelta,
            m.PreviousQuantity,
            m.NewQuantity,
            m.Reason,
            m.ExternalReference,
            m.UserId,
            m.User?.Name ?? string.Empty,
            m.OccurredAt)).ToArray();
    }

    private static StockLotView ToLotView(WarehouseStockLot lot) => new(
        lot.Id,
        lot.ProductId,
        lot.LotNumber,
        lot.ExpirationDate,
        lot.PhysicalQuantity,
        lot.ReservedQuantity,
        lot.PhysicalQuantity - lot.ReservedQuantity,
        lot.Revision,
        lot.CreatedAt,
        lot.UpdatedAt);

    private static string NormalizeRequired(string? value, int maxLength, string fieldLabel)
    {
        var normalized = NormalizeOptional(value, maxLength, fieldLabel);
        if (normalized is null)
            throw new LogisticsValidationException($"{fieldLabel} é obrigatório.");
        return normalized;
    }

    private static string NormalizeRequiredUpper(string? value, int maxLength, string fieldLabel) =>
        NormalizeRequired(value, maxLength, fieldLabel).ToUpperInvariant();

    public async Task<IReadOnlyList<StandardLeadTimeView>> ListLeadTimesAsync(
        string? country,
        string? modal,
        CancellationToken cancellationToken)
    {
        var query = db.StandardLeadTimes.AsNoTracking().AsQueryable();
        if (!string.IsNullOrWhiteSpace(country))
        {
            var normalizedCountry = country.Trim().ToUpperInvariant();
            query = query.Where(lt => lt.DestinationCountry == normalizedCountry);
        }
        if (!string.IsNullOrWhiteSpace(modal))
        {
            if (!Enum.TryParse<TransportModal>(modal.Trim(), ignoreCase: true, out var parsedModal))
                throw new LogisticsValidationException("Modal inválido. Use Air, Sea, Road ou Courier.");
            query = query.Where(lt => lt.Modal == parsedModal);
        }

        var rows = await query
            .OrderBy(lt => lt.DestinationCountry)
            .ThenBy(lt => lt.Modal)
            .ToListAsync(cancellationToken);

        return rows.Select(ToLeadTimeView).ToArray();
    }

    public async Task<StandardLeadTimeView?> LookupLeadTimeAsync(
        string? country,
        string? modal,
        CancellationToken cancellationToken)
    {
        var normalizedCountry = ValidateCountryIso2(country);
        var parsedModal = ValidateTransportModal(modal);
        var row = await db.StandardLeadTimes.AsNoTracking()
            .SingleOrDefaultAsync(lt => lt.DestinationCountry == normalizedCountry && lt.Modal == parsedModal, cancellationToken);
        return row is null ? null : ToLeadTimeView(row);
    }

    public async Task<StandardLeadTimeView> CreateLeadTimeAsync(
        Guid actorId,
        SaveStandardLeadTimeRequest request,
        CancellationToken cancellationToken)
    {
        var (country, modal, days, notes) = ValidateLeadTime(request);
        var duplicate = await db.StandardLeadTimes.AsNoTracking()
            .AnyAsync(lt => lt.DestinationCountry == country && lt.Modal == modal, cancellationToken);
        if (duplicate)
            throw new LogisticsConflictException($"Já existe um prazo padronizado cadastrado para {country} ({modal}).");

        var now = DateTimeOffset.UtcNow;
        var entity = new StandardLeadTime
        {
            DestinationCountry = country,
            Modal = modal,
            EstimatedBusinessDays = days,
            Notes = notes,
            CreatedAt = now,
            UpdatedAt = now
        };
        db.StandardLeadTimes.Add(entity);
        db.AuditLogs.Add(new AuditLog
        {
            UserId = actorId,
            Entity = "prazo_padronizado",
            EntityId = entity.Id,
            Action = "criado",
            NewData = JsonDocument.Parse(JsonSerializer.Serialize(new
            {
                entity.DestinationCountry,
                modal = entity.Modal.ToString(),
                entity.EstimatedBusinessDays,
                entity.Notes
            }, JsonOptions))
        });

        await db.SaveChangesAsync(cancellationToken);
        return ToLeadTimeView(entity);
    }

    public async Task<StandardLeadTimeView?> UpdateLeadTimeAsync(
        Guid id,
        Guid actorId,
        SaveStandardLeadTimeRequest request,
        CancellationToken cancellationToken)
    {
        var (country, modal, days, notes) = ValidateLeadTime(request);
        var entity = await db.StandardLeadTimes.SingleOrDefaultAsync(lt => lt.Id == id, cancellationToken);
        if (entity is null) return null;

        var duplicate = await db.StandardLeadTimes.AsNoTracking()
            .AnyAsync(lt => lt.Id != id && lt.DestinationCountry == country && lt.Modal == modal, cancellationToken);
        if (duplicate)
            throw new LogisticsConflictException($"Já existe outro prazo padronizado cadastrado para {country} ({modal}).");

        var previous = new
        {
            entity.DestinationCountry,
            modal = entity.Modal.ToString(),
            entity.EstimatedBusinessDays,
            entity.Notes
        };

        entity.DestinationCountry = country;
        entity.Modal = modal;
        entity.EstimatedBusinessDays = days;
        entity.Notes = notes;
        entity.UpdatedAt = DateTimeOffset.UtcNow;

        db.AuditLogs.Add(new AuditLog
        {
            UserId = actorId,
            Entity = "prazo_padronizado",
            EntityId = entity.Id,
            Action = "atualizado",
            PreviousData = JsonDocument.Parse(JsonSerializer.Serialize(previous, JsonOptions)),
            NewData = JsonDocument.Parse(JsonSerializer.Serialize(new
            {
                entity.DestinationCountry,
                modal = entity.Modal.ToString(),
                entity.EstimatedBusinessDays,
                entity.Notes
            }, JsonOptions))
        });

        await db.SaveChangesAsync(cancellationToken);
        return ToLeadTimeView(entity);
    }

    public async Task<bool> DeleteLeadTimeAsync(Guid id, Guid actorId, CancellationToken cancellationToken)
    {
        var entity = await db.StandardLeadTimes.SingleOrDefaultAsync(lt => lt.Id == id, cancellationToken);
        if (entity is null) return false;

        db.AuditLogs.Add(new AuditLog
        {
            UserId = actorId,
            Entity = "prazo_padronizado",
            EntityId = entity.Id,
            Action = "removido",
            PreviousData = JsonDocument.Parse(JsonSerializer.Serialize(new
            {
                entity.DestinationCountry,
                modal = entity.Modal.ToString(),
                entity.EstimatedBusinessDays,
                entity.Notes
            }, JsonOptions))
        });

        db.StandardLeadTimes.Remove(entity);
        await db.SaveChangesAsync(cancellationToken);
        return true;
    }

    private static (string Country, TransportModal Modal, int Days, string? Notes) ValidateLeadTime(SaveStandardLeadTimeRequest request)
    {
        var country = ValidateCountryIso2(request.DestinationCountry);
        var modal = ValidateTransportModal(request.Modal);
        if (request.EstimatedBusinessDays <= 0 || request.EstimatedBusinessDays > 365)
            throw new LogisticsValidationException("Informe o prazo estimado entre 1 e 365 dias úteis.");
        var notes = NormalizeOptional(request.Notes, 500, "Observações");
        return (country, modal, request.EstimatedBusinessDays, notes);
    }

    private static string ValidateCountryIso2(string? country)
    {
        if (string.IsNullOrWhiteSpace(country))
            throw new LogisticsValidationException("Informe o código ISO-2 do país de destino (ex.: US, PT, CL).");
        var normalized = country.Trim().ToUpperInvariant();
        if (normalized.Length != 2 || !char.IsAsciiLetterUpper(normalized[0]) || !char.IsAsciiLetterUpper(normalized[1]))
            throw new LogisticsValidationException("O país de destino deve seguir o código ISO-2 com 2 letras (ex.: US, BR, PT).");
        return normalized;
    }

    private static TransportModal ValidateTransportModal(string? modal)
    {
        if (string.IsNullOrWhiteSpace(modal) ||
            !Enum.TryParse<TransportModal>(modal.Trim(), ignoreCase: true, out var parsed))
        {
            throw new LogisticsValidationException("Modal inválido. Use Air, Sea, Road ou Courier.");
        }
        return parsed;
    }

    private static StandardLeadTimeView ToLeadTimeView(StandardLeadTime lt) => new(
        lt.Id,
        lt.DestinationCountry,
        lt.Modal.ToString(),
        lt.EstimatedBusinessDays,
        lt.Notes,
        lt.CreatedAt,
        lt.UpdatedAt);

    private static object SnapshotSpecs(CatalogProduct product) => new
    {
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
        product.IsActive
    };

    private static string? NormalizeOptional(string? value, int maxLength, string fieldLabel)
    {
        if (string.IsNullOrWhiteSpace(value)) return null;
        var trimmed = value.Trim();
        if (trimmed.Length > maxLength)
            throw new LogisticsValidationException($"{fieldLabel} deve ter no máximo {maxLength} caracteres.");
        return trimmed;
    }

    private static string? NormalizeOptionalUpper(string? value, int maxLength, string fieldLabel)
    {
        var normalized = NormalizeOptional(value, maxLength, fieldLabel);
        return normalized?.ToUpperInvariant();
    }

    private static void ValidateOptionalPositiveDecimal(decimal? value, int maxDecimals, string fieldLabel)
    {
        if (value is null) return;
        if (value <= 0 || value > 999_999_999m || value != decimal.Round(value.Value, maxDecimals))
            throw new LogisticsValidationException($"Informe um valor positivo válido para {fieldLabel} (até {maxDecimals} casas decimais).");
    }

    private static void ValidateOptionalPositiveInt(int? value, string fieldLabel)
    {
        if (value is null) return;
        if (value <= 0)
            throw new LogisticsValidationException($"Informe um número inteiro positivo para {fieldLabel}.");
    }
}

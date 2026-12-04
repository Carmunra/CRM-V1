using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Renaissance.Api.Data;

namespace Renaissance.Api.Logistics;

public sealed record QuoteItemSnapshot(
    Guid? CatalogProductId,
    string ProductName,
    string? Sku,
    int Quantity,
    string StockStatus,
    int AvailableQuantity,
    int ShortfallQuantity,
    int? EstimatedBoxes,
    decimal? TotalVolumeM3,
    decimal? TotalGrossWeightKg);

public sealed record LogisticsQuoteView(
    Guid Id,
    Guid ProposalId,
    int ProposalRevision,
    bool IsStale,
    Guid OpportunityId,
    Guid ClientId,
    string ClientName,
    Guid RequestedByUserId,
    string RequestedByName,
    string DestinationCountry,
    string Modal,
    string TriggerReason,
    string? SellerNotes,
    string Status,
    int? EstimatedLeadTimeDays,
    decimal? EstimatedFreightUsd,
    string? LogisticsNotes,
    Guid? AnsweredByUserId,
    string? AnsweredByName,
    DateTimeOffset? AnsweredAt,
    DateTimeOffset CreatedAt,
    DateTimeOffset UpdatedAt,
    IReadOnlyList<QuoteItemSnapshot> Items);

public sealed record ProposalLogisticsAssessmentView(
    Guid ProposalId,
    int ProposalRevision,
    string? DestinationCountry,
    string? Modal,
    int? StandardLeadTimeDays,
    string? StandardLeadTimeNotes,
    bool HasOutOfStockItems,
    bool HasMissingCubageSpecs,
    bool NeedsLogisticsQuote,
    int TotalEstimatedBoxes,
    decimal TotalVolumeM3,
    decimal TotalGrossWeightKg,
    IReadOnlyList<QuoteItemSnapshot> Items,
    LogisticsQuoteView? LatestQuote);

public sealed record CreateLogisticsQuoteRequest(
    string? DestinationCountry,
    string? Modal,
    bool SpecialFreight = false,
    string? Notes = null);

public sealed record RespondLogisticsQuoteRequest(
    int EstimatedLeadTimeDays,
    decimal? EstimatedFreightUsd = null,
    string? Notes = null);

public sealed class LogisticsQuoteService(CrmDbContext db)
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    public async Task<ProposalLogisticsAssessmentView?> AssessProposalAsync(
        Guid proposalId,
        Guid actorId,
        bool canViewAll,
        string? country,
        string? modal,
        CancellationToken cancellationToken)
    {
        var proposal = await db.Proposals.AsNoTracking()
            .Include(p => p.Items)
            .SingleOrDefaultAsync(p => p.Id == proposalId, cancellationToken);
        if (proposal is null) return null;

        if (!canViewAll && proposal.ResponsibleUserId != actorId)
            throw new UnauthorizedAccessException("Você só pode consultar a avaliação logística das propostas da sua carteira.");

        var normalizedCountry = NormalizeOptionalCountryIso2(country);
        var parsedModal = ParseOptionalModal(modal);

        var (items, hasOutOfStock, hasMissingCubage, totalBoxes, totalVol, totalWeight) =
            await EvaluateItemsAsync(proposal.Items, cancellationToken);

        int? standardDays = null;
        string? standardNotes = null;
        if (normalizedCountry is not null && parsedModal is not null)
        {
            var lt = await db.StandardLeadTimes.AsNoTracking()
                .SingleOrDefaultAsync(x => x.DestinationCountry == normalizedCountry && x.Modal == parsedModal.Value, cancellationToken);
            if (lt is not null)
            {
                standardDays = lt.EstimatedBusinessDays;
                standardNotes = lt.Notes;
            }
        }

        var latestEntity = await db.LogisticsQuoteRequests.AsNoTracking()
            .Include(q => q.Client)
            .Include(q => q.RequestedByUser)
            .Include(q => q.AnsweredByUser)
            .Where(q => q.ProposalId == proposal.Id)
            .OrderByDescending(q => q.CreatedAt)
            .ThenByDescending(q => q.Id)
            .FirstOrDefaultAsync(cancellationToken);

        var latestView = latestEntity is null ? null : ToQuoteView(latestEntity, proposal.Revision);
        var missingStandardLeadTime = normalizedCountry is not null && parsedModal is not null && standardDays is null;
        var needsQuote = hasOutOfStock || missingStandardLeadTime;

        return new ProposalLogisticsAssessmentView(
            proposal.Id,
            proposal.Revision,
            normalizedCountry,
            parsedModal?.ToString(),
            standardDays,
            standardNotes,
            hasOutOfStock,
            hasMissingCubage,
            needsQuote,
            totalBoxes,
            totalVol,
            totalWeight,
            items,
            latestView);
    }

    public async Task<IReadOnlyList<LogisticsQuoteView>?> ListProposalQuotesAsync(
        Guid proposalId,
        Guid actorId,
        bool canViewAll,
        CancellationToken cancellationToken)
    {
        var proposal = await db.Proposals.AsNoTracking()
            .Where(p => p.Id == proposalId)
            .Select(p => new { p.Id, p.ResponsibleUserId, p.Revision })
            .SingleOrDefaultAsync(cancellationToken);
        if (proposal is null) return null;

        if (!canViewAll && proposal.ResponsibleUserId != actorId)
            throw new UnauthorizedAccessException("Você só pode consultar cotações das propostas da sua carteira.");

        var rows = await db.LogisticsQuoteRequests.AsNoTracking()
            .Include(q => q.Client)
            .Include(q => q.RequestedByUser)
            .Include(q => q.AnsweredByUser)
            .Where(q => q.ProposalId == proposalId)
            .OrderByDescending(q => q.CreatedAt)
            .ThenByDescending(q => q.Id)
            .ToListAsync(cancellationToken);

        return rows.Select(q => ToQuoteView(q, proposal.Revision)).ToArray();
    }

    public async Task<LogisticsQuoteView?> CreateProposalQuoteAsync(
        Guid proposalId,
        Guid actorId,
        bool canViewAll,
        CreateLogisticsQuoteRequest request,
        CancellationToken cancellationToken)
    {
        var proposal = await db.Proposals.AsNoTracking()
            .Include(p => p.Items)
            .SingleOrDefaultAsync(p => p.Id == proposalId, cancellationToken);
        if (proposal is null) return null;

        if (!canViewAll && proposal.ResponsibleUserId != actorId)
            throw new UnauthorizedAccessException("Você só pode solicitar cotação para propostas da sua carteira.");

        if (proposal.Items.Count == 0)
            throw new LogisticsValidationException("Inclua pelo menos um item na proposta antes de solicitar cotação à Logística.");

        var country = NormalizeOptionalCountryIso2(request.DestinationCountry)
            ?? throw new LogisticsValidationException("Informe o código ISO-2 do país de destino (ex.: US, CO, PT).");
        var modal = ParseOptionalModal(request.Modal)
            ?? throw new LogisticsValidationException("Selecione o modal de transporte (Air, Sea, Road ou Courier).");

        var sellerNotes = string.IsNullOrWhiteSpace(request.Notes) ? null : request.Notes.Trim();
        if (sellerNotes?.Length > 1000)
            throw new LogisticsValidationException("As observações do vendedor devem ter no máximo 1000 caracteres.");

        var hasPending = await db.LogisticsQuoteRequests.AsNoTracking()
            .AnyAsync(q => q.ProposalId == proposal.Id && q.Status == LogisticsQuoteStatus.Pending, cancellationToken);
        if (hasPending)
            throw new LogisticsConflictException("Já existe uma cotação de prazo pendente para esta proposta. Aguarde a resposta ou cancele a solicitação atual.");

        var (items, hasOutOfStock, _, _, _, _) = await EvaluateItemsAsync(proposal.Items, cancellationToken);
        if (!hasOutOfStock && !request.SpecialFreight)
        {
            throw new LogisticsValidationException(
                "Todos os itens de catálogo estão em estoque disponível. Solicite cotação à Logística apenas quando houver falta de estoque ou marque Frete Especial.");
        }

        var triggerReason = (hasOutOfStock, request.SpecialFreight) switch
        {
            (true, true) => LogisticsQuoteTriggerReason.Both,
            (true, false) => LogisticsQuoteTriggerReason.OutOfStock,
            _ => LogisticsQuoteTriggerReason.SpecialFreight
        };

        var opportunity = await db.Opportunities.AsNoTracking()
            .Include(o => o.Client)
            .SingleAsync(o => o.Id == proposal.OpportunityId, cancellationToken);
        var requester = await db.Users.AsNoTracking()
            .SingleAsync(u => u.Id == actorId, cancellationToken);

        var now = DateTimeOffset.UtcNow;
        var entity = new LogisticsQuoteRequest
        {
            ProposalId = proposal.Id,
            ProposalRevision = proposal.Revision,
            OpportunityId = proposal.OpportunityId,
            ClientId = opportunity.ClientId,
            RequestedByUserId = actorId,
            DestinationCountry = country,
            Modal = modal,
            TriggerReason = triggerReason,
            SellerNotes = sellerNotes,
            ItemsSnapshotJson = JsonSerializer.Serialize(items, JsonOptions),
            Status = LogisticsQuoteStatus.Pending,
            CreatedAt = now,
            UpdatedAt = now
        };
        db.LogisticsQuoteRequests.Add(entity);

        db.AuditLogs.Add(new AuditLog
        {
            UserId = actorId,
            Entity = "cotacao_prazo",
            EntityId = entity.Id,
            Action = "solicitada",
            NewData = JsonDocument.Parse(JsonSerializer.Serialize(new
            {
                entity.ProposalId,
                entity.ProposalRevision,
                entity.DestinationCountry,
                modal = entity.Modal.ToString(),
                triggerReason = entity.TriggerReason.ToString(),
                entity.SellerNotes
            }, JsonOptions))
        });

        await db.SaveChangesAsync(cancellationToken);
        entity.Client = opportunity.Client;
        entity.RequestedByUser = requester;
        return ToQuoteView(entity, proposal.Revision);
    }

    public async Task<LogisticsQuoteView?> CancelProposalQuoteAsync(
        Guid proposalId,
        Guid quoteId,
        Guid actorId,
        bool canViewAll,
        CancellationToken cancellationToken)
    {
        var proposal = await db.Proposals.AsNoTracking()
            .Where(p => p.Id == proposalId)
            .Select(p => new { p.Id, p.ResponsibleUserId, p.Revision })
            .SingleOrDefaultAsync(cancellationToken);
        if (proposal is null) return null;

        if (!canViewAll && proposal.ResponsibleUserId != actorId)
            throw new UnauthorizedAccessException("Você só pode cancelar cotações das propostas da sua carteira.");

        var entity = await db.LogisticsQuoteRequests
            .Include(q => q.Client)
            .Include(q => q.RequestedByUser)
            .Include(q => q.AnsweredByUser)
            .SingleOrDefaultAsync(q => q.Id == quoteId && q.ProposalId == proposalId, cancellationToken);
        if (entity is null) return null;

        if (entity.Status != LogisticsQuoteStatus.Pending)
            throw new LogisticsConflictException("Apenas cotações pendentes podem ser canceladas.");

        entity.Status = LogisticsQuoteStatus.Cancelled;
        entity.UpdatedAt = DateTimeOffset.UtcNow;

        db.AuditLogs.Add(new AuditLog
        {
            UserId = actorId,
            Entity = "cotacao_prazo",
            EntityId = entity.Id,
            Action = "cancelada",
            NewData = JsonDocument.Parse(JsonSerializer.Serialize(new
            {
                entity.ProposalId,
                status = entity.Status.ToString()
            }, JsonOptions))
        });

        await db.SaveChangesAsync(cancellationToken);
        return ToQuoteView(entity, proposal.Revision);
    }

    public async Task<IReadOnlyList<LogisticsQuoteView>> ListLogisticsQueueAsync(
        string? status,
        CancellationToken cancellationToken)
    {
        var query = db.LogisticsQuoteRequests.AsNoTracking()
            .Include(q => q.Client)
            .Include(q => q.RequestedByUser)
            .Include(q => q.AnsweredByUser)
            .AsQueryable();

        if (!string.IsNullOrWhiteSpace(status))
        {
            if (!Enum.TryParse<LogisticsQuoteStatus>(status.Trim(), ignoreCase: true, out var parsedStatus))
                throw new LogisticsValidationException("Status de cotação inválido. Use Pending, Answered ou Cancelled.");
            query = query.Where(q => q.Status == parsedStatus);
        }

        var rows = await query
            .OrderByDescending(q => q.Status == LogisticsQuoteStatus.Pending)
            .ThenByDescending(q => q.CreatedAt)
            .ThenByDescending(q => q.Id)
            .Take(200)
            .ToListAsync(cancellationToken);

        var proposalIds = rows.Select(q => q.ProposalId).Distinct().ToArray();
        var revisions = proposalIds.Length == 0
            ? new Dictionary<Guid, int>()
            : await db.Proposals.AsNoTracking()
                .Where(p => proposalIds.Contains(p.Id))
                .ToDictionaryAsync(p => p.Id, p => p.Revision, cancellationToken);

        return rows.Select(q => ToQuoteView(
            q,
            revisions.TryGetValue(q.ProposalId, out var rev) ? rev : null)).ToArray();
    }

    public async Task<LogisticsQuoteView?> RespondQuoteAsync(
        Guid quoteId,
        Guid actorId,
        RespondLogisticsQuoteRequest request,
        CancellationToken cancellationToken)
    {
        if (request.EstimatedLeadTimeDays <= 0 || request.EstimatedLeadTimeDays > 365)
            throw new LogisticsValidationException("Informe o prazo estimado entre 1 e 365 dias úteis.");

        if (request.EstimatedFreightUsd is not null &&
            (request.EstimatedFreightUsd < 0 || request.EstimatedFreightUsd > 999_999_999m ||
             request.EstimatedFreightUsd != decimal.Round(request.EstimatedFreightUsd.Value, 2)))
        {
            throw new LogisticsValidationException("Informe um valor de frete estimado em USD não negativo com até duas casas decimais.");
        }

        var notes = string.IsNullOrWhiteSpace(request.Notes) ? null : request.Notes.Trim();
        if (notes?.Length > 1000)
            throw new LogisticsValidationException("As observações da Logística devem ter no máximo 1000 caracteres.");

        var entity = await db.LogisticsQuoteRequests
            .Include(q => q.Client)
            .Include(q => q.RequestedByUser)
            .SingleOrDefaultAsync(q => q.Id == quoteId, cancellationToken);
        if (entity is null) return null;

        if (entity.Status != LogisticsQuoteStatus.Pending)
            throw new LogisticsConflictException("Esta cotação já foi respondida ou cancelada.");

        var responder = await db.Users.AsNoTracking().SingleAsync(u => u.Id == actorId, cancellationToken);
        var currentRevision = await db.Proposals.AsNoTracking()
            .Where(p => p.Id == entity.ProposalId)
            .Select(p => (int?)p.Revision)
            .SingleOrDefaultAsync(cancellationToken);

        var now = DateTimeOffset.UtcNow;
        entity.Status = LogisticsQuoteStatus.Answered;
        entity.EstimatedLeadTimeDays = request.EstimatedLeadTimeDays;
        entity.EstimatedFreightUsd = request.EstimatedFreightUsd;
        entity.LogisticsNotes = notes;
        entity.AnsweredByUserId = actorId;
        entity.AnsweredAt = now;
        entity.UpdatedAt = now;

        db.AuditLogs.Add(new AuditLog
        {
            UserId = actorId,
            Entity = "cotacao_prazo",
            EntityId = entity.Id,
            Action = "respondida",
            NewData = JsonDocument.Parse(JsonSerializer.Serialize(new
            {
                entity.ProposalId,
                entity.EstimatedLeadTimeDays,
                entity.EstimatedFreightUsd,
                entity.LogisticsNotes
            }, JsonOptions))
        });

        await db.SaveChangesAsync(cancellationToken);
        entity.AnsweredByUser = responder;
        return ToQuoteView(entity, currentRevision);
    }

    private async Task<(IReadOnlyList<QuoteItemSnapshot> Items, bool HasOutOfStock, bool HasMissingCubage, int TotalBoxes, decimal TotalVolumeM3, decimal TotalGrossWeightKg)>
        EvaluateItemsAsync(IEnumerable<Proposals.ProposalItem> proposalItems, CancellationToken cancellationToken)
    {
        var ordered = proposalItems.OrderBy(i => i.Position).ToArray();
        var productIds = ordered
            .Where(i => i.CatalogProductId is not null)
            .Select(i => i.CatalogProductId!.Value)
            .Distinct()
            .ToArray();

        var products = productIds.Length == 0
            ? new Dictionary<Guid, Catalog.CatalogProduct>()
            : await db.CatalogProducts.AsNoTracking()
                .Where(p => productIds.Contains(p.Id))
                .ToDictionaryAsync(p => p.Id, cancellationToken);

        var stockByProduct = productIds.Length == 0
            ? new Dictionary<Guid, int>()
            : await db.WarehouseStockLots.AsNoTracking()
                .Where(l => productIds.Contains(l.ProductId))
                .GroupBy(l => l.ProductId)
                .Select(g => new { ProductId = g.Key, Available = g.Sum(x => x.PhysicalQuantity - x.ReservedQuantity) })
                .ToDictionaryAsync(x => x.ProductId, x => x.Available, cancellationToken);

        var result = new List<QuoteItemSnapshot>(ordered.Length);
        var hasOutOfStock = false;
        var hasMissingCubage = false;
        var totalBoxes = 0;
        var totalVolume = 0m;
        var totalWeight = 0m;

        foreach (var item in ordered)
        {
            if (item.CatalogProductId is null || !products.TryGetValue(item.CatalogProductId.Value, out var product))
            {
                result.Add(new QuoteItemSnapshot(
                    item.CatalogProductId,
                    item.Description,
                    null,
                    item.Quantity,
                    "FreeItem",
                    0,
                    0,
                    null,
                    null,
                    null));
                continue;
            }

            var available = stockByProduct.GetValueOrDefault(product.Id, 0);
            var shortfall = Math.Max(0, item.Quantity - available);
            var stockStatus = shortfall == 0 ? "InStock" : "OutOfStock";
            if (shortfall > 0) hasOutOfStock = true;

            int? boxes = null;
            decimal? vol = null;
            decimal? weight = null;
            if (product.UnitsPerBox is > 0 &&
                product.BoxLengthCm is > 0 &&
                product.BoxWidthCm is > 0 &&
                product.BoxHeightCm is > 0 &&
                product.BoxGrossWeightKg is > 0)
            {
                var est = CubageCalculator.Calculate(
                    item.Quantity,
                    product.UnitsPerBox,
                    product.BoxLengthCm,
                    product.BoxWidthCm,
                    product.BoxHeightCm,
                    product.BoxGrossWeightKg);
                boxes = est.EstimatedBoxes;
                vol = est.TotalVolumeM3;
                weight = est.TotalGrossWeightKg;
                totalBoxes += est.EstimatedBoxes;
                totalVolume += est.TotalVolumeM3;
                totalWeight += est.TotalGrossWeightKg;
            }
            else
            {
                hasMissingCubage = true;
            }

            result.Add(new QuoteItemSnapshot(
                product.Id,
                product.Name,
                product.Sku,
                item.Quantity,
                stockStatus,
                available,
                shortfall,
                boxes,
                vol,
                weight));
        }

        return (
            result,
            hasOutOfStock,
            hasMissingCubage,
            totalBoxes,
            Math.Round(totalVolume, 4, MidpointRounding.AwayFromZero),
            Math.Round(totalWeight, 3, MidpointRounding.AwayFromZero));
    }

    private static string? NormalizeOptionalCountryIso2(string? country)
    {
        if (string.IsNullOrWhiteSpace(country)) return null;
        var trimmed = country.Trim().ToUpperInvariant();
        if (trimmed.Length != 2 || !char.IsAsciiLetterUpper(trimmed[0]) || !char.IsAsciiLetterUpper(trimmed[1]))
            throw new LogisticsValidationException("Informe o código ISO-2 do país com 2 letras (ex.: US, PT, CL).");
        return trimmed;
    }

    private static TransportModal? ParseOptionalModal(string? modal)
    {
        if (string.IsNullOrWhiteSpace(modal)) return null;
        if (!Enum.TryParse<TransportModal>(modal.Trim(), ignoreCase: true, out var parsed))
            throw new LogisticsValidationException("Modal inválido. Use Air, Sea, Road ou Courier.");
        return parsed;
    }

    private static LogisticsQuoteView ToQuoteView(LogisticsQuoteRequest entity, int? currentProposalRevision)
    {
        var items = JsonSerializer.Deserialize<List<QuoteItemSnapshot>>(entity.ItemsSnapshotJson, JsonOptions) ?? [];
        var isStale = currentProposalRevision is not null && currentProposalRevision.Value != entity.ProposalRevision;
        return new LogisticsQuoteView(
            entity.Id,
            entity.ProposalId,
            entity.ProposalRevision,
            isStale,
            entity.OpportunityId,
            entity.ClientId,
            entity.Client?.CompanyName ?? string.Empty,
            entity.RequestedByUserId,
            entity.RequestedByUser?.Name ?? string.Empty,
            entity.DestinationCountry,
            entity.Modal.ToString(),
            entity.TriggerReason.ToString(),
            entity.SellerNotes,
            entity.Status.ToString(),
            entity.EstimatedLeadTimeDays,
            entity.EstimatedFreightUsd,
            entity.LogisticsNotes,
            entity.AnsweredByUserId,
            entity.AnsweredByUser?.Name,
            entity.AnsweredAt,
            entity.CreatedAt,
            entity.UpdatedAt,
            items);
    }
}

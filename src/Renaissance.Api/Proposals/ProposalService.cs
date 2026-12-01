using Microsoft.EntityFrameworkCore;
using Renaissance.Api.Catalog;
using Renaissance.Api.Data;

namespace Renaissance.Api.Proposals;

public sealed record SaveProposalRequest(ProposalItemInput?[]? Items, int? Revision = null);
public sealed record ProposalItemInput(Guid? Id, string? Description, decimal Quantity, decimal? UnitPrice = null, Guid? CatalogProductId = null);
public sealed record ProposalItemView(Guid Id, Guid? CatalogProductId, string Description, int Quantity, decimal UnitPrice, decimal? EvaluatedMinimumPrice);
public sealed record ProposalView(Guid Id, Guid OpportunityId, Guid ClientId, Guid ResponsibleUserId, string Currency,
    int Revision, bool PendingApproval, decimal Subtotal, decimal Total, IReadOnlyList<ProposalItemView> Items);

public sealed class ProposalValidationException(string message) : Exception(message);
public sealed class ProposalRevisionConflictException : Exception { }

public sealed class ProposalService(CrmDbContext db)
{
    private const decimal MaximumUnitPrice = 9_999_999_999_999_999.99m;

    public async Task<IReadOnlyList<ProposalView>?> ListAsync(Guid opportunityId, CancellationToken cancellationToken)
    {
        var opportunity = await db.Opportunities.AsNoTracking()
            .SingleOrDefaultAsync(row => row.Id == opportunityId, cancellationToken);
        if (opportunity is null) return null;

        var proposals = await db.Proposals.AsNoTracking().Include(row => row.Items)
            .Where(row => row.OpportunityId == opportunityId)
            .OrderByDescending(row => row.CreatedAt).ThenBy(row => row.Id).ToListAsync(cancellationToken);
        return proposals.Select(row => ToView(row, opportunity.ClientId)).ToArray();
    }

    public async Task<ProposalView?> GetAsync(Guid id, CancellationToken cancellationToken)
    {
        var proposal = await db.Proposals.AsNoTracking().Include(row => row.Items)
            .SingleOrDefaultAsync(row => row.Id == id, cancellationToken);
        if (proposal is null) return null;
        var clientId = await GetClientIdAsync(proposal.OpportunityId, cancellationToken);
        return ToView(proposal, clientId);
    }

    public async Task<ProposalView?> CreateAsync(Guid opportunityId, Guid actorId, bool isMaster,
        SaveProposalRequest request, CancellationToken cancellationToken)
    {
        var opportunity = await db.Opportunities.AsNoTracking()
            .SingleOrDefaultAsync(row => row.Id == opportunityId, cancellationToken);
        if (opportunity is null) return null;
        EnsureCanWrite(opportunity.ResponsibleUserId, actorId, isMaster);

        var catalog = await LoadCatalogProductsAsync(request.Items, cancellationToken);
        var proposal = new Proposal { OpportunityId = opportunityId, ResponsibleUserId = opportunity.ResponsibleUserId };
        var items = PrepareItems(proposal, request.Items, catalog);
        proposal.Items.AddRange(items);
        proposal.PendingApproval = HasItemBelowFloor(proposal.Items);
        var view = ToView(proposal, opportunity.ClientId);
        db.Proposals.Add(proposal);
        await db.SaveChangesAsync(cancellationToken);
        return view;
    }

    public async Task<ProposalView?> UpdateAsync(Guid id, Guid actorId, bool canEditOthers,
        SaveProposalRequest request, CancellationToken cancellationToken)
    {
        var proposal = await db.Proposals.Include(row => row.Items).SingleOrDefaultAsync(row => row.Id == id, cancellationToken);
        if (proposal is null) return null;
        EnsureCanWrite(proposal.ResponsibleUserId, actorId, canEditOthers);
        if (request.Revision is null or <= 0)
            throw new ProposalValidationException("Informe a revisão carregada antes de editar a proposta.");
        if (request.Revision != proposal.Revision)
            throw new ProposalRevisionConflictException();

        var catalog = await LoadCatalogProductsAsync(request.Items, cancellationToken);
        var updated = PrepareItems(proposal, request.Items, catalog);
        var clientId = await GetClientIdAsync(proposal.OpportunityId, cancellationToken);
        var existing = proposal.Items.ToDictionary(item => item.Id);
        var retained = updated.Select(item => item.Id).ToHashSet();
        foreach (var removed in existing.Values.Where(item => !retained.Contains(item.Id)))
        {
            proposal.Items.Remove(removed);
            db.Remove(removed);
        }

        foreach (var item in updated)
        {
            if (!existing.TryGetValue(item.Id, out var saved))
            {
                proposal.Items.Add(item);
                db.Add(item);
                continue;
            }
            saved.CatalogProductId = item.CatalogProductId;
            saved.Description = item.Description;
            saved.Quantity = item.Quantity;
            saved.UnitPrice = item.UnitPrice;
            saved.EvaluatedMinimumPrice = item.EvaluatedMinimumPrice;
            saved.Position = item.Position;
        }

        proposal.PendingApproval = HasItemBelowFloor(proposal.Items);
        proposal.UpdatedAt = DateTimeOffset.UtcNow;
        proposal.Revision++;
        var view = ToView(proposal, clientId);
        await db.SaveChangesAsync(cancellationToken);
        return view;
    }

    private Task<Guid> GetClientIdAsync(Guid opportunityId, CancellationToken cancellationToken) =>
        db.Opportunities.Where(row => row.Id == opportunityId).Select(row => row.ClientId).SingleAsync(cancellationToken);

    private async Task<IReadOnlyDictionary<Guid, CatalogProduct>> LoadCatalogProductsAsync(
        ProposalItemInput?[]? inputs,
        CancellationToken cancellationToken)
    {
        var productIds = inputs?
            .Where(item => item?.CatalogProductId is not null)
            .Select(item => item!.CatalogProductId!.Value)
            .Distinct()
            .ToArray() ?? [];
        if (productIds.Length == 0) return new Dictionary<Guid, CatalogProduct>();
        return await db.CatalogProducts.AsNoTracking()
            .Where(product => productIds.Contains(product.Id))
            .ToDictionaryAsync(product => product.Id, cancellationToken);
    }

    private static void EnsureCanWrite(Guid ownerId, Guid actorId, bool canEditOthers)
    {
        if (ownerId != actorId && !canEditOthers) throw new UnauthorizedAccessException();
    }

    private static bool HasItemBelowFloor(IEnumerable<ProposalItem> items) =>
        items.Any(item => item.CatalogProductId is not null &&
            item.EvaluatedMinimumPrice is { } floor &&
            item.UnitPrice < floor);

    private static List<ProposalItem> PrepareItems(
        Proposal proposal,
        ProposalItemInput?[]? inputs,
        IReadOnlyDictionary<Guid, CatalogProduct> catalog)
    {
        if (inputs is not { Length: > 0 })
            throw new ProposalValidationException("Inclua pelo menos um item na proposta.");

        var existing = proposal.Items.Select(item => item.Id).ToHashSet();
        var result = new List<ProposalItem>(inputs.Length);
        foreach (var input in inputs)
        {
            if (input is null)
                throw new ProposalValidationException("Informe os dados completos de cada item.");
            if (input.Id is { } id && !existing.Remove(id))
                throw new ProposalValidationException("O item informado não pertence a esta proposta ou está repetido.");
            if (input.Quantity <= 0 || input.Quantity > int.MaxValue || input.Quantity != decimal.Truncate(input.Quantity))
                throw new ProposalValidationException("Informe uma quantidade inteira positiva para cada item.");

            CatalogProduct? product = null;
            if (input.CatalogProductId is { } productId && !catalog.TryGetValue(productId, out product))
                throw new ProposalValidationException("O produto de catálogo informado não foi encontrado.");

            var description = string.IsNullOrWhiteSpace(input.Description)
                ? product?.Name
                : input.Description.Trim();
            if (string.IsNullOrWhiteSpace(description) || description.Length > 240)
                throw new ProposalValidationException("Informe uma descrição de até 240 caracteres para cada item.");

            var unitPrice = input.UnitPrice ?? product?.ReferencePrice;
            if (unitPrice is null || unitPrice <= 0 || unitPrice > MaximumUnitPrice || unitPrice != decimal.Round(unitPrice.Value, 2))
                throw new ProposalValidationException("Informe um preço positivo em USD com até duas casas decimais.");

            result.Add(new ProposalItem
            {
                Id = input.Id ?? Guid.NewGuid(),
                ProposalId = proposal.Id,
                CatalogProductId = product?.Id,
                Description = description,
                Quantity = (int)input.Quantity,
                UnitPrice = unitPrice.Value,
                EvaluatedMinimumPrice = product?.MinimumPrice,
                Position = result.Count
            });
        }
        return result;
    }

    private static ProposalView ToView(Proposal proposal, Guid clientId)
    {
        var items = proposal.Items.OrderBy(item => item.Position)
            .Select(item => new ProposalItemView(
                item.Id,
                item.CatalogProductId,
                item.Description,
                item.Quantity,
                item.UnitPrice,
                item.EvaluatedMinimumPrice))
            .ToArray();
        // Leave room in decimal's coefficient for both cents digits.
        var total = 0m;
        foreach (var item in items)
        {
            total += item.Quantity * item.UnitPrice;
            if (total > decimal.MaxValue / 100m)
                throw new ProposalValidationException("O total do rascunho excede a faixa monetária suportada.");
        }
        return new ProposalView(proposal.Id, proposal.OpportunityId, clientId, proposal.ResponsibleUserId,
            proposal.Currency, proposal.Revision, proposal.PendingApproval, total, total, items);
    }
}

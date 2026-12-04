using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Renaissance.Api.Catalog;
using Renaissance.Api.Data;
using Renaissance.Api.Logistics;

namespace Renaissance.Api.Proposals;

public sealed record SaveProposalRequest(
    ProposalItemInput?[]? Items,
    int? Revision = null,
    decimal? DiscountAmount = null,
    decimal? FreightAmount = null,
    DateOnly? ValidUntil = null,
    string? CommercialTerms = null,
    string? Language = null);

public sealed record ProposalApprovalRequest(string? Decision, string? Notes, int? Revision = null);
public sealed record IssueProposalVersionRequest(int? Revision = null, string? IdempotencyKey = null);
public sealed record RecordProposalSendRequest(DateTimeOffset? SentAt, string? Channel, string? Notes = null);
public sealed record RecordProposalOutcomeRequest(string? Outcome, string? Notes = null);
public sealed record ProposalTrackingEventView(
    Guid Id,
    Guid ProposalVersionId,
    string EventType,
    string? Channel,
    DateTimeOffset? SentAt,
    string? Outcome,
    string? Notes,
    Guid UserId,
    string Author,
    DateTimeOffset OccurredAt);
public sealed record ProposalIssuerSnapshot(
    string LegalName,
    string? TradeName,
    string? TaxId,
    string? StateRegistration,
    string? Address,
    string? Phone,
    string? ContactEmail,
    string? InternationalBankDetails,
    string? LogoUrl);
public sealed record ProposalClientSnapshot(
    Guid Id,
    string CompanyName,
    string? Country,
    string? TaxId,
    string? BillingAddress,
    string? ShippingAddress,
    string? ContactName,
    string? ContactEmail,
    string ContactPhone);
public sealed record ProposalOpportunitySnapshot(
    Guid Id,
    string Title,
    string? DestinationCountry,
    string ResponsibleUserName);
public sealed record ProposalApprovalSnapshot(
    string Status,
    string? DecidedByName,
    DateTimeOffset? DecidedAt,
    string? Notes);
public sealed record ProposalItemSnapshot(
    Guid Id,
    Guid? CatalogProductId,
    string Description,
    int Quantity,
    decimal UnitPrice,
    decimal LineTotal,
    decimal? EvaluatedMinimumPrice);
public sealed record ProposalVersionSnapshot(
    int TemplateVersion,
    string PublicCode,
    int VersionNumber,
    DateTimeOffset IssuedAt,
    string IssuedByName,
    string Currency,
    string Language,
    decimal Subtotal,
    decimal DiscountAmount,
    decimal FreightAmount,
    decimal Total,
    DateOnly? ValidUntil,
    string? CommercialTerms,
    ProposalApprovalSnapshot Approval,
    ProposalIssuerSnapshot Issuer,
    ProposalClientSnapshot Client,
    ProposalOpportunitySnapshot Opportunity,
    IReadOnlyList<ProposalItemSnapshot> Items);
public sealed record ProposalVersionView(
    Guid Id,
    Guid ProposalId,
    int VersionNumber,
    string PublicCode,
    int DraftRevision,
    string Currency,
    string Language,
    decimal Subtotal,
    decimal DiscountAmount,
    decimal FreightAmount,
    decimal Total,
    Guid IssuedByUserId,
    string IssuedByName,
    DateTimeOffset IssuedAt,
    DateTimeOffset? LastSentAt,
    string? LastSentChannel,
    string? CommercialOutcome,
    IReadOnlyList<ProposalTrackingEventView> TrackingEvents,
    ProposalVersionSnapshot Snapshot);
public sealed record IssuedVersionResult(ProposalVersionView Version, bool IsNew);
public sealed record ProposalItemInput(Guid? Id, string? Description, decimal Quantity, decimal? UnitPrice = null, Guid? CatalogProductId = null);
public sealed record ProposalItemView(Guid Id, Guid? CatalogProductId, string Description, int Quantity, decimal UnitPrice, decimal? EvaluatedMinimumPrice);
public sealed record ProposalView(
    Guid Id,
    Guid OpportunityId,
    Guid ClientId,
    Guid ResponsibleUserId,
    string Currency,
    int Revision,
    bool PendingApproval,
    string ApprovalStatus,
    Guid? ApprovalDecidedByUserId,
    string? ApprovalDecidedByName,
    DateTimeOffset? ApprovalDecidedAt,
    string? ApprovalNotes,
    decimal Subtotal,
    decimal DiscountAmount,
    decimal FreightAmount,
    decimal Total,
    DateOnly? ValidUntil,
    string? CommercialTerms,
    string Language,
    IReadOnlyList<ProposalItemView> Items);

public sealed class ProposalValidationException(string message) : Exception(message);
public sealed class ProposalRevisionConflictException : Exception { }

public sealed class ProposalService(CrmDbContext db)
{
    private const decimal MaximumUnitPrice = 9_999_999_999_999_999.99m;
    private static readonly string[] SupportedLanguages = ["PT", "EN", "ES"];
    private static readonly JsonSerializerOptions SnapshotJsonOptions = new(JsonSerializerDefaults.Web);

    public async Task<IReadOnlyList<ProposalView>?> ListAsync(
        Guid opportunityId, Guid actorId, bool canViewAll, CancellationToken cancellationToken)
    {
        var opportunity = await db.Opportunities.AsNoTracking()
            .SingleOrDefaultAsync(row => row.Id == opportunityId, cancellationToken);
        if (opportunity is null) return null;
        EnsureCanWrite(opportunity.ResponsibleUserId, actorId, canViewAll);

        var proposals = await db.Proposals.AsNoTracking().Include(row => row.Items)
            .Where(row => row.OpportunityId == opportunityId)
            .OrderByDescending(row => row.CreatedAt).ThenBy(row => row.Id).ToListAsync(cancellationToken);
        var approvers = await LoadApproverNamesAsync(proposals, cancellationToken);
        return proposals.Select(row => ToView(row, opportunity.ClientId, approvers)).ToArray();
    }

    public async Task<ProposalView?> GetAsync(
        Guid id, Guid actorId, bool canViewAll, CancellationToken cancellationToken)
    {
        var proposal = await db.Proposals.AsNoTracking().Include(row => row.Items)
            .SingleOrDefaultAsync(row => row.Id == id, cancellationToken);
        if (proposal is null) return null;
        EnsureCanWrite(proposal.ResponsibleUserId, actorId, canViewAll);
        var clientId = await GetClientIdAsync(proposal.OpportunityId, cancellationToken);
        var approvers = await LoadApproverNamesAsync([proposal], cancellationToken);
        return ToView(proposal, clientId, approvers);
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
        var subtotal = ComputeSubtotal(items);
        var terms = ValidateCommercialTerms(request, subtotal, defaultDiscount: 0m, defaultFreight: 0m, defaultLanguage: "PT");

        proposal.Items.AddRange(items);
        proposal.DiscountAmount = terms.DiscountAmount;
        proposal.FreightAmount = terms.FreightAmount;
        proposal.ValidUntil = terms.ValidUntil;
        proposal.CommercialTerms = terms.CommercialTerms;
        proposal.Language = terms.Language;
        ApplyFloorApprovalState(proposal);

        var view = ToView(proposal, opportunity.ClientId, EmptyApprovers);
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
        var subtotal = ComputeSubtotal(updated);
        var terms = ValidateCommercialTerms(
            request,
            subtotal,
            defaultDiscount: proposal.DiscountAmount,
            defaultFreight: proposal.FreightAmount,
            defaultLanguage: proposal.Language);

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

        proposal.DiscountAmount = terms.DiscountAmount;
        proposal.FreightAmount = terms.FreightAmount;
        proposal.ValidUntil = request.ValidUntil ?? proposal.ValidUntil;
        proposal.CommercialTerms = request.CommercialTerms is null ? proposal.CommercialTerms : terms.CommercialTerms;
        proposal.Language = terms.Language;
        ApplyFloorApprovalState(proposal);
        proposal.UpdatedAt = DateTimeOffset.UtcNow;
        proposal.Revision++;
        var view = ToView(proposal, clientId, EmptyApprovers);
        await db.SaveChangesAsync(cancellationToken);
        return view;
    }

    public async Task<ProposalView?> DecideApprovalAsync(
        Guid id,
        Guid actorId,
        ProposalApprovalRequest request,
        CancellationToken cancellationToken)
    {
        var proposal = await db.Proposals.Include(row => row.Items).SingleOrDefaultAsync(row => row.Id == id, cancellationToken);
        if (proposal is null) return null;
        if (request.Revision is null or <= 0)
            throw new ProposalValidationException("Informe a revisão carregada antes de registrar a decisão.");
        if (request.Revision != proposal.Revision)
            throw new ProposalRevisionConflictException();
        if (!HasItemBelowFloor(proposal.Items))
            throw new ProposalValidationException("Esta proposta não possui item abaixo do preço mínimo.");

        var normalizedDecision = request.Decision?.Trim();
        var decision = normalizedDecision switch
        {
            nameof(ProposalApprovalStatus.Approved) => ProposalApprovalStatus.Approved,
            nameof(ProposalApprovalStatus.Rejected) => ProposalApprovalStatus.Rejected,
            _ => throw new ProposalValidationException("Informe uma decisão válida: Approved ou Rejected.")
        };

        var notes = request.Notes?.Trim();
        if (string.IsNullOrWhiteSpace(notes) || notes.Length > 2000)
            throw new ProposalValidationException("Informe uma observação obrigatória de até 2000 caracteres para a decisão gerencial.");

        var now = DateTimeOffset.UtcNow;
        proposal.ApprovalStatus = decision;
        proposal.PendingApproval = decision != ProposalApprovalStatus.Approved;
        proposal.ApprovalDecidedByUserId = actorId;
        proposal.ApprovalDecidedAt = now;
        proposal.ApprovalNotes = notes;
        proposal.UpdatedAt = now;
        proposal.Revision++;

        db.AuditLogs.Add(new AuditLog
        {
            UserId = actorId,
            Entity = "proposta",
            EntityId = proposal.Id,
            Action = decision == ProposalApprovalStatus.Approved ? "aprovacao_concedida" : "aprovacao_recusada",
            NewData = JsonDocument.Parse(JsonSerializer.Serialize(new
            {
                proposal.Revision,
                approvalStatus = decision.ToString(),
                approvalNotes = notes
            }, new JsonSerializerOptions(JsonSerializerDefaults.Web)))
        });

        var clientId = await GetClientIdAsync(proposal.OpportunityId, cancellationToken);
        var approverName = await db.Users.AsNoTracking()
            .Where(user => user.Id == actorId)
            .Select(user => user.Name)
            .SingleAsync(cancellationToken);
        await db.SaveChangesAsync(cancellationToken);
        return ToView(proposal, clientId, new Dictionary<Guid, string> { [actorId] = approverName });
    }

    public async Task<IReadOnlyList<ProposalVersionView>?> ListVersionsAsync(
        Guid proposalId,
        Guid actorId,
        bool canViewAll,
        CancellationToken cancellationToken)
    {
        var proposalOwner = await db.Proposals.AsNoTracking()
            .Where(row => row.Id == proposalId)
            .Select(row => (Guid?)row.ResponsibleUserId)
            .SingleOrDefaultAsync(cancellationToken);
        if (proposalOwner is null)
            return null;
        EnsureCanWrite(proposalOwner.Value, actorId, canViewAll);

        var versions = await db.ProposalVersions.AsNoTracking()
            .Where(row => row.ProposalId == proposalId)
            .OrderByDescending(row => row.VersionNumber)
            .ToListAsync(cancellationToken);
        var versionIds = versions.Select(row => row.Id).ToArray();
        var events = versionIds.Length == 0
            ? []
            : await db.ProposalTrackingEvents.AsNoTracking()
                .Where(row => versionIds.Contains(row.ProposalVersionId))
                .OrderBy(row => row.OccurredAt).ThenBy(row => row.Id)
                .ToListAsync(cancellationToken);
        var userNames = await LoadUserNamesAsync(
            versions.Select(row => row.IssuedByUserId).Concat(events.Select(ev => ev.UserId)),
            cancellationToken);
        var eventsByVersion = events.GroupBy(ev => ev.ProposalVersionId)
            .ToDictionary(group => group.Key, group => (IReadOnlyList<ProposalTrackingEvent>)group.ToArray());
        return versions.Select(row => ToVersionView(
            row,
            userNames,
            eventsByVersion.GetValueOrDefault(row.Id, []))).ToArray();
    }

    public async Task<ProposalVersionView?> GetVersionAsync(
        Guid versionId,
        Guid actorId,
        bool canViewAll,
        CancellationToken cancellationToken)
    {
        var version = await db.ProposalVersions.AsNoTracking()
            .SingleOrDefaultAsync(row => row.Id == versionId, cancellationToken);
        if (version is null) return null;
        var proposalOwner = await db.Proposals.AsNoTracking()
            .Where(row => row.Id == version.ProposalId)
            .Select(row => row.ResponsibleUserId)
            .SingleAsync(cancellationToken);
        EnsureCanWrite(proposalOwner, actorId, canViewAll);
        return await LoadVersionViewAsync(version, cancellationToken);
    }

    private async Task<ProposalVersionView?> GetVersionInternalAsync(Guid versionId, CancellationToken cancellationToken)
    {
        var version = await db.ProposalVersions.AsNoTracking()
            .SingleOrDefaultAsync(row => row.Id == versionId, cancellationToken);
        return version is null ? null : await LoadVersionViewAsync(version, cancellationToken);
    }

    private async Task<ProposalVersionView> LoadVersionViewAsync(
        ProposalVersion version,
        CancellationToken cancellationToken)
    {
        var events = await db.ProposalTrackingEvents.AsNoTracking()
            .Where(row => row.ProposalVersionId == version.Id)
            .OrderBy(row => row.OccurredAt).ThenBy(row => row.Id)
            .ToListAsync(cancellationToken);
        var userNames = await LoadUserNamesAsync(
            events.Select(ev => ev.UserId).Append(version.IssuedByUserId),
            cancellationToken);
        return ToVersionView(version, userNames, events);
    }

    public async Task<ProposalVersionView?> RecordSendAsync(
        Guid versionId,
        Guid actorId,
        bool canEditOthers,
        RecordProposalSendRequest request,
        CancellationToken cancellationToken)
    {
        var version = await db.ProposalVersions.AsNoTracking()
            .SingleOrDefaultAsync(row => row.Id == versionId, cancellationToken);
        if (version is null) return null;
        var proposal = await db.Proposals.AsNoTracking()
            .SingleAsync(row => row.Id == version.ProposalId, cancellationToken);
        EnsureCanWrite(proposal.ResponsibleUserId, actorId, canEditOthers);

        if (request.SentAt is not { } sentAt)
            throw new ProposalValidationException("Informe a data e hora do envio manual.");
        var normalizedChannel = request.Channel?.Trim();
        if (!Enum.GetNames<OpportunityContactChannel>().Contains(normalizedChannel, StringComparer.Ordinal) ||
            !Enum.TryParse<OpportunityContactChannel>(normalizedChannel, ignoreCase: false, out var channel) ||
            !Enum.IsDefined(channel))
            throw new ProposalValidationException("Selecione um canal de envio válido.");
        var notes = string.IsNullOrWhiteSpace(request.Notes) ? null : request.Notes.Trim();
        if (notes?.Length > 4000)
            throw new ProposalValidationException("A observação do envio deve ter até 4000 caracteres.");

        var trackingEvent = new ProposalTrackingEvent
        {
            ProposalVersionId = version.Id,
            OpportunityId = proposal.OpportunityId,
            EventType = "Sent",
            Channel = channel,
            SentAt = sentAt,
            Notes = notes,
            UserId = actorId,
            OccurredAt = DateTimeOffset.UtcNow
        };
        db.ProposalTrackingEvents.Add(trackingEvent);
        await db.SaveChangesAsync(cancellationToken);
        return await GetVersionInternalAsync(version.Id, cancellationToken);
    }

    public async Task<ProposalVersionView?> RecordOutcomeAsync(
        Guid versionId,
        Guid actorId,
        bool canEditOthers,
        RecordProposalOutcomeRequest request,
        CancellationToken cancellationToken)
    {
        var version = await db.ProposalVersions.AsNoTracking()
            .SingleOrDefaultAsync(row => row.Id == versionId, cancellationToken);
        if (version is null) return null;
        var proposal = await db.Proposals.AsNoTracking()
            .SingleAsync(row => row.Id == version.ProposalId, cancellationToken);
        EnsureCanWrite(proposal.ResponsibleUserId, actorId, canEditOthers);

        var normalizedOutcome = request.Outcome?.Trim();
        if (!Enum.GetNames<ProposalCommercialOutcome>().Contains(normalizedOutcome, StringComparer.Ordinal) ||
            !Enum.TryParse<ProposalCommercialOutcome>(normalizedOutcome, ignoreCase: false, out var outcome) ||
            !Enum.IsDefined(outcome))
            throw new ProposalValidationException("Selecione um resultado comercial válido (Pending, Accepted ou Rejected).");
        var notes = string.IsNullOrWhiteSpace(request.Notes) ? null : request.Notes.Trim();
        if (notes?.Length > 4000)
            throw new ProposalValidationException("A observação do resultado deve ter até 4000 caracteres.");

        var trackingEvent = new ProposalTrackingEvent
        {
            ProposalVersionId = version.Id,
            OpportunityId = proposal.OpportunityId,
            EventType = "OutcomeRecorded",
            Outcome = outcome,
            Notes = notes,
            UserId = actorId,
            OccurredAt = DateTimeOffset.UtcNow
        };
        db.ProposalTrackingEvents.Add(trackingEvent);
        await db.SaveChangesAsync(cancellationToken);
        return await GetVersionInternalAsync(version.Id, cancellationToken);
    }

    public async Task<(byte[] Bytes, string FileName)?> RenderVersionPdfAsync(
        Guid versionId,
        Guid actorId,
        bool canViewAll,
        CancellationToken cancellationToken)
    {
        var version = await db.ProposalVersions.AsNoTracking()
            .SingleOrDefaultAsync(row => row.Id == versionId, cancellationToken);
        if (version is null) return null;
        var proposalOwner = await db.Proposals.AsNoTracking()
            .Where(row => row.Id == version.ProposalId)
            .Select(row => row.ResponsibleUserId)
            .SingleAsync(cancellationToken);
        EnsureCanWrite(proposalOwner, actorId, canViewAll);
        var snapshot = JsonSerializer.Deserialize<ProposalVersionSnapshot>(version.SnapshotJson, SnapshotJsonOptions)
            ?? throw new InvalidOperationException("Stored proposal version snapshot is invalid.");
        var bytes = ProposalPdfRenderer.Render(snapshot);
        return (bytes, $"{version.PublicCode}.pdf");
    }

    public async Task<IssuedVersionResult?> IssueVersionAsync(
        Guid proposalId,
        Guid actorId,
        bool canEditOthers,
        IssueProposalVersionRequest request,
        CancellationToken cancellationToken)
    {
        var proposal = await db.Proposals.AsNoTracking().Include(row => row.Items)
            .SingleOrDefaultAsync(row => row.Id == proposalId, cancellationToken);
        if (proposal is null) return null;
        EnsureCanWrite(proposal.ResponsibleUserId, actorId, canEditOthers);

        var idempotencyKey = string.IsNullOrWhiteSpace(request.IdempotencyKey) ? null : request.IdempotencyKey.Trim();
        if (idempotencyKey?.Length > 100)
            throw new ProposalValidationException("A chave de idempotência deve ter até 100 caracteres.");

        if (idempotencyKey is not null)
        {
            var existingVersion = await db.ProposalVersions.AsNoTracking()
                .SingleOrDefaultAsync(row => row.ProposalId == proposal.Id && row.IdempotencyKey == idempotencyKey, cancellationToken);
            if (existingVersion is not null)
            {
                var replayed = await GetVersionInternalAsync(existingVersion.Id, cancellationToken);
                return new IssuedVersionResult(replayed!, IsNew: false);
            }
        }

        if (request.Revision is null or <= 0)
            throw new ProposalValidationException("Informe a revisão carregada antes de emitir a proposta.");
        if (request.Revision != proposal.Revision)
            throw new ProposalRevisionConflictException();

        if (proposal.Items.Count == 0)
            throw new ProposalValidationException("Inclua pelo menos um item antes de emitir a proposta.");

        if (proposal.PendingApproval ||
            (HasItemBelowFloor(proposal.Items) && proposal.ApprovalStatus != ProposalApprovalStatus.Approved))
            throw new ProposalValidationException("A proposta possui item abaixo do preço mínimo e exige aprovação da gerência comercial antes da emissão.");

        var hasPendingLogisticsQuote = await db.LogisticsQuoteRequests.AsNoTracking()
            .AnyAsync(q => q.ProposalId == proposal.Id &&
                           q.Status == LogisticsQuoteStatus.Pending &&
                           q.ProposalRevision == proposal.Revision,
                cancellationToken);
        if (hasPendingLogisticsQuote)
            throw new ProposalValidationException("Aguardando resposta de prazo da Logística para a cotação em aberto desta proposta.");

        var company = await db.CompanySettings.AsNoTracking()
            .OrderBy(item => item.Id)
            .FirstOrDefaultAsync(cancellationToken);
        if (company is null)
            throw new ProposalValidationException("Configure os dados da empresa emitente antes de emitir uma proposta.");

        var opportunity = await db.Opportunities.AsNoTracking()
            .Include(item => item.Client)
            .Include(item => item.ResponsibleUser)
            .SingleAsync(item => item.Id == proposal.OpportunityId, cancellationToken);

        var userIds = new List<Guid> { actorId };
        if (proposal.ApprovalDecidedByUserId is { } approverId) userIds.Add(approverId);
        var userNames = await LoadUserNamesAsync(userIds, cancellationToken);
        var issuedByName = userNames.GetValueOrDefault(actorId, string.Empty);
        var approverName = proposal.ApprovalDecidedByUserId is { } decidedId
            ? userNames.GetValueOrDefault(decidedId)
            : null;

        var subtotal = ComputeSubtotal(proposal.Items);
        var total = subtotal - proposal.DiscountAmount + proposal.FreightAmount;
        if (proposal.DiscountAmount > subtotal || total < 0 || total > decimal.MaxValue / 100m)
            throw new ProposalValidationException("Os valores da proposta são inválidos para emissão.");

        var nextVersionNumber = (await db.ProposalVersions.AsNoTracking()
            .Where(row => row.ProposalId == proposal.Id)
            .MaxAsync(row => (int?)row.VersionNumber, cancellationToken) ?? 0) + 1;

        var now = DateTimeOffset.UtcNow;
        var publicCode = $"PROP-{now:yyyyMMdd}-{proposal.Id.ToString("N")[..8].ToUpperInvariant()}-v{nextVersionNumber}";
        var orderedItems = proposal.Items.OrderBy(item => item.Position)
            .Select(item => new ProposalItemSnapshot(
                item.Id,
                item.CatalogProductId,
                item.Description,
                item.Quantity,
                item.UnitPrice,
                item.Quantity * item.UnitPrice,
                item.EvaluatedMinimumPrice))
            .ToArray();

        var snapshot = new ProposalVersionSnapshot(
            TemplateVersion: 1,
            PublicCode: publicCode,
            VersionNumber: nextVersionNumber,
            IssuedAt: now,
            IssuedByName: issuedByName,
            Currency: proposal.Currency,
            Language: proposal.Language,
            Subtotal: subtotal,
            DiscountAmount: proposal.DiscountAmount,
            FreightAmount: proposal.FreightAmount,
            Total: total,
            ValidUntil: proposal.ValidUntil,
            CommercialTerms: proposal.CommercialTerms,
            Approval: new ProposalApprovalSnapshot(
                proposal.ApprovalStatus.ToString(),
                approverName,
                proposal.ApprovalDecidedAt,
                proposal.ApprovalNotes),
            Issuer: new ProposalIssuerSnapshot(
                company.LegalName,
                company.TradeName,
                company.TaxId,
                company.StateRegistration,
                company.Address,
                company.Phone,
                company.ContactEmail,
                company.InternationalBankDetails,
                company.LogoUrl),
            Client: new ProposalClientSnapshot(
                opportunity.Client!.Id,
                opportunity.Client.CompanyName,
                opportunity.Client.Country,
                opportunity.Client.TaxId,
                opportunity.Client.BillingAddress,
                opportunity.Client.ShippingAddress,
                opportunity.Client.ContactName,
                opportunity.Client.ContactEmail,
                opportunity.Client.ContactPhone),
            Opportunity: new ProposalOpportunitySnapshot(
                opportunity.Id,
                opportunity.Title,
                opportunity.DestinationCountry ?? opportunity.Client.Country,
                opportunity.ResponsibleUser?.Name ?? string.Empty),
            Items: orderedItems);

        var version = new ProposalVersion
        {
            ProposalId = proposal.Id,
            VersionNumber = nextVersionNumber,
            PublicCode = publicCode,
            DraftRevision = proposal.Revision,
            IdempotencyKey = idempotencyKey,
            Currency = proposal.Currency,
            Language = proposal.Language,
            Subtotal = subtotal,
            DiscountAmount = proposal.DiscountAmount,
            FreightAmount = proposal.FreightAmount,
            Total = total,
            SnapshotJson = JsonSerializer.Serialize(snapshot, SnapshotJsonOptions),
            IssuedByUserId = actorId,
            IssuedAt = now
        };

        db.ProposalVersions.Add(version);
        db.AuditLogs.Add(new AuditLog
        {
            UserId = actorId,
            Entity = "proposta_versao",
            EntityId = version.Id,
            Action = "emitida",
            NewData = JsonDocument.Parse(JsonSerializer.Serialize(new
            {
                version.ProposalId,
                version.VersionNumber,
                version.PublicCode,
                version.DraftRevision,
                version.Language
            }, SnapshotJsonOptions))
        });

        await db.SaveChangesAsync(cancellationToken);
        return new IssuedVersionResult(ToVersionView(version, userNames, [], snapshot), IsNew: true);
    }

    private async Task<IReadOnlyDictionary<Guid, string>> LoadUserNamesAsync(
        IEnumerable<Guid> userIds,
        CancellationToken cancellationToken)
    {
        var ids = userIds.Distinct().ToArray();
        if (ids.Length == 0) return EmptyApprovers;
        return await db.Users.AsNoTracking()
            .Where(user => ids.Contains(user.Id))
            .ToDictionaryAsync(user => user.Id, user => user.Name, cancellationToken);
    }

    private static ProposalVersionView ToVersionView(
        ProposalVersion version,
        IReadOnlyDictionary<Guid, string> userNames,
        IReadOnlyList<ProposalTrackingEvent> trackingEvents,
        ProposalVersionSnapshot? preloadedSnapshot = null)
    {
        var snapshot = preloadedSnapshot
            ?? JsonSerializer.Deserialize<ProposalVersionSnapshot>(version.SnapshotJson, SnapshotJsonOptions)
            ?? throw new InvalidOperationException("Stored proposal version snapshot is invalid.");
        var orderedEvents = trackingEvents
            .OrderBy(ev => ev.OccurredAt).ThenBy(ev => ev.Id)
            .Select(ev => new ProposalTrackingEventView(
                ev.Id,
                ev.ProposalVersionId,
                ev.EventType,
                ev.Channel?.ToString(),
                ev.SentAt,
                ev.Outcome?.ToString(),
                ev.Notes,
                ev.UserId,
                userNames.GetValueOrDefault(ev.UserId, string.Empty),
                ev.OccurredAt))
            .ToArray();
        var latestSend = trackingEvents.Where(ev => ev.EventType == "Sent").OrderByDescending(ev => ev.OccurredAt).FirstOrDefault();
        var latestOutcome = trackingEvents.Where(ev => ev.EventType == "OutcomeRecorded").OrderByDescending(ev => ev.OccurredAt).FirstOrDefault();
        return new ProposalVersionView(
            version.Id,
            version.ProposalId,
            version.VersionNumber,
            version.PublicCode,
            version.DraftRevision,
            version.Currency,
            version.Language,
            version.Subtotal,
            version.DiscountAmount,
            version.FreightAmount,
            version.Total,
            version.IssuedByUserId,
            userNames.GetValueOrDefault(version.IssuedByUserId, snapshot.IssuedByName),
            version.IssuedAt,
            latestSend?.SentAt,
            latestSend?.Channel?.ToString(),
            latestOutcome?.Outcome?.ToString(),
            orderedEvents,
            snapshot);
    }

    private static readonly IReadOnlyDictionary<Guid, string> EmptyApprovers = new Dictionary<Guid, string>();

    private async Task<IReadOnlyDictionary<Guid, string>> LoadApproverNamesAsync(
        IEnumerable<Proposal> proposals,
        CancellationToken cancellationToken)
    {
        var approverIds = proposals
            .Where(proposal => proposal.ApprovalDecidedByUserId is not null)
            .Select(proposal => proposal.ApprovalDecidedByUserId!.Value)
            .Distinct()
            .ToArray();
        if (approverIds.Length == 0) return EmptyApprovers;
        return await db.Users.AsNoTracking()
            .Where(user => approverIds.Contains(user.Id))
            .ToDictionaryAsync(user => user.Id, user => user.Name, cancellationToken);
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

    private static void ApplyFloorApprovalState(Proposal proposal)
    {
        var belowFloor = HasItemBelowFloor(proposal.Items);
        proposal.PendingApproval = belowFloor;
        proposal.ApprovalStatus = belowFloor ? ProposalApprovalStatus.Pending : ProposalApprovalStatus.NotRequired;
        proposal.ApprovalDecidedByUserId = null;
        proposal.ApprovalDecidedAt = null;
        proposal.ApprovalNotes = null;
    }

    private static ValidatedTerms ValidateCommercialTerms(
        SaveProposalRequest request,
        decimal subtotal,
        decimal defaultDiscount,
        decimal defaultFreight,
        string defaultLanguage)
    {
        var discount = request.DiscountAmount ?? defaultDiscount;
        if (discount < 0 || discount > MaximumUnitPrice || discount != decimal.Round(discount, 2))
            throw new ProposalValidationException("Informe um desconto não negativo em USD com até duas casas decimais.");
        if (discount > subtotal)
            throw new ProposalValidationException("O desconto não pode exceder o subtotal da proposta.");

        var freight = request.FreightAmount ?? defaultFreight;
        if (freight < 0 || freight > MaximumUnitPrice || freight != decimal.Round(freight, 2))
            throw new ProposalValidationException("Informe um frete não negativo em USD com até duas casas decimais.");

        var total = subtotal - discount + freight;
        if (total > decimal.MaxValue / 100m)
            throw new ProposalValidationException("O total do rascunho excede a faixa monetária suportada.");

        var language = request.Language is null ? defaultLanguage : request.Language.Trim().ToUpperInvariant();
        if (!SupportedLanguages.Contains(language, StringComparer.Ordinal))
            throw new ProposalValidationException("Selecione um idioma válido para a proposta (PT, EN ou ES).");

        var commercialTerms = string.IsNullOrWhiteSpace(request.CommercialTerms) ? null : request.CommercialTerms.Trim();
        if (commercialTerms?.Length > 2000)
            throw new ProposalValidationException("As condições comerciais devem ter até 2000 caracteres.");

        return new ValidatedTerms(discount, freight, request.ValidUntil, commercialTerms, language);
    }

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

    private static decimal ComputeSubtotal(IEnumerable<ProposalItem> items)
    {
        var subtotal = 0m;
        foreach (var item in items)
        {
            subtotal += item.Quantity * item.UnitPrice;
            if (subtotal > decimal.MaxValue / 100m)
                throw new ProposalValidationException("O total do rascunho excede a faixa monetária suportada.");
        }
        return subtotal;
    }

    private static ProposalView ToView(
        Proposal proposal,
        Guid clientId,
        IReadOnlyDictionary<Guid, string> approvers)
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
        var subtotal = ComputeSubtotal(proposal.Items);
        var total = subtotal - proposal.DiscountAmount + proposal.FreightAmount;
        if (total > decimal.MaxValue / 100m)
            throw new ProposalValidationException("O total do rascunho excede a faixa monetária suportada.");
        var approverName = proposal.ApprovalDecidedByUserId is { } approverId &&
            approvers.TryGetValue(approverId, out var name)
            ? name
            : null;
        return new ProposalView(
            proposal.Id,
            proposal.OpportunityId,
            clientId,
            proposal.ResponsibleUserId,
            proposal.Currency,
            proposal.Revision,
            proposal.PendingApproval,
            proposal.ApprovalStatus.ToString(),
            proposal.ApprovalDecidedByUserId,
            approverName,
            proposal.ApprovalDecidedAt,
            proposal.ApprovalNotes,
            subtotal,
            proposal.DiscountAmount,
            proposal.FreightAmount,
            total,
            proposal.ValidUntil,
            proposal.CommercialTerms,
            proposal.Language,
            items);
    }

    private sealed record ValidatedTerms(
        decimal DiscountAmount,
        decimal FreightAmount,
        DateOnly? ValidUntil,
        string? CommercialTerms,
        string Language);
}

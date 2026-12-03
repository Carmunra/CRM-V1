using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Renaissance.Api.Auth;
using Renaissance.Api.Data;

namespace Renaissance.Api.Opportunities;

public sealed record OpportunityCreateRequest(
    Guid ClientId,
    string Title,
    string? DestinationCountry = null,
    Guid? ResponsibleUserId = null);

public sealed record OpportunityResponse(
    Guid Id,
    Guid ClientId,
    string ClientName,
    string? Country,
    string Title,
    string Stage,
    Guid ResponsibleUserId,
    string ResponsibleUserName,
    DateTimeOffset CreatedAt,
    DateTimeOffset UpdatedAt,
    DateOnly? FollowUpDate,
    string? ClosedReason,
    string Priority = "C",
    string? NextAction = null,
    string? ProductsWorked = null,
    decimal ProposalTotal = 0m);

public sealed record OpportunityTimelineItemResponse(
    Guid Id,
    string Type,
    string? Channel,
    string? Text,
    string? StageAtMoment,
    string? FromStage,
    string? ToStage,
    DateOnly? FollowUpDate,
    string? ClosureReason,
    string Author,
    DateTimeOffset OccurredAt);

public sealed record OpportunitySearchResponse(
    IReadOnlyList<OpportunityResponse> Items,
    int TotalCount,
    int Page,
    int PageSize);

public sealed class OpportunityService(CrmDbContext db)
{
    public async Task<OpportunitySearchResponse> SearchAsync(
        Guid actorId,
        bool canViewAll,
        Guid? clientId,
        string? country,
        DateOnly? createdFrom,
        DateOnly? createdTo,
        string? stage,
        int? requestedPage,
        int? requestedPageSize,
        CancellationToken cancellationToken)
    {
        if (createdFrom is { } startDay && createdTo is { } endDay && startDay > endDay)
            throw new OpportunityValidationException("Creation start date must not be after the end date.");
        var normalizedCountry = string.IsNullOrWhiteSpace(country) ? null : country.Trim();
        if (normalizedCountry?.Length > 100)
            throw new OpportunityValidationException("Country filter must be at most 100 characters.");
        var normalizedStage = stage?.Trim();
        OpportunityStage? parsedStage = null;
        if (!string.IsNullOrWhiteSpace(normalizedStage))
        {
            if (!Enum.GetNames<OpportunityStage>().Contains(normalizedStage, StringComparer.Ordinal) ||
                !Enum.TryParse<OpportunityStage>(normalizedStage, ignoreCase: false, out var value) ||
                !Enum.IsDefined(value))
                throw new OpportunityValidationException("Choose a valid opportunity stage.");
            parsedStage = value;
        }
        var page = requestedPage ?? 1;
        var pageSize = requestedPageSize ?? 50;
        if (page < 1 || pageSize < 1 || pageSize > 100 || page > int.MaxValue / pageSize)
            throw new OpportunityValidationException("Page must be at least 1 and page size must be between 1 and 100.");
        if (createdTo == DateOnly.MaxValue)
            throw new OpportunityValidationException("Creation end date is out of range.");

        var query = db.Opportunities.AsNoTracking()
            .Include(opportunity => opportunity.Client)
            .Include(opportunity => opportunity.ResponsibleUser)
            .AsQueryable();
        if (!canViewAll)
            query = query.Where(opportunity => opportunity.ResponsibleUserId == actorId);
        if (clientId is { } selectedClient)
            query = query.Where(opportunity => opportunity.ClientId == selectedClient);
        if (normalizedCountry is not null)
        {
            var countryTerm = normalizedCountry.ToLowerInvariant();
            query = query.Where(opportunity =>
                ((opportunity.DestinationCountry ?? opportunity.Client!.Country) ?? "")
                    .ToLower().Contains(countryTerm));
        }
        if (createdFrom is { } firstDay)
        {
            var from = new DateTimeOffset(firstDay.ToDateTime(TimeOnly.MinValue), TimeSpan.Zero);
            query = query.Where(opportunity => opportunity.CreatedAt >= from);
        }
        if (createdTo is { } lastDay)
        {
            var until = new DateTimeOffset(lastDay.AddDays(1).ToDateTime(TimeOnly.MinValue), TimeSpan.Zero);
            query = query.Where(opportunity => opportunity.CreatedAt < until);
        }
        if (parsedStage is { } selectedStage)
            query = query.Where(opportunity => opportunity.Stage == selectedStage);

        var totalCount = await query.CountAsync(cancellationToken);
        var opportunities = await query
            .OrderBy(opportunity => opportunity.Client!.Priority)
            .ThenByDescending(opportunity => opportunity.CreatedAt)
            .ThenBy(opportunity => opportunity.Id)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync(cancellationToken);
        var proposalTotals = await LoadProposalTotalsAsync(opportunities.Select(o => o.Id), cancellationToken);
        return new OpportunitySearchResponse(
            opportunities.Select(o => ToResponse(o, proposalTotals.GetValueOrDefault(o.Id, 0m))).ToArray(), totalCount, page, pageSize);
    }

    public async Task<OpportunityTimelineItemResponse> RecordInteractionAsync(
        Guid actorId,
        bool canViewAll,
        Guid opportunityId,
        string? channel,
        string? feedbackText,
        CancellationToken cancellationToken)
    {
        var actor = await db.Users.AsNoTracking()
            .SingleOrDefaultAsync(user => user.Id == actorId && user.IsActive, cancellationToken);
        if (actor is null || (actor.Department != UserDepartments.Sales && !actor.IsGlobalMaster))
            throw new OpportunityValidationException("Authenticated user cannot record opportunity interactions.");

        var normalizedChannel = channel?.Trim();
        if (!Enum.GetNames<OpportunityContactChannel>().Contains(normalizedChannel, StringComparer.Ordinal) ||
            !Enum.TryParse<OpportunityContactChannel>(normalizedChannel, ignoreCase: false, out var parsedChannel) ||
            !Enum.IsDefined(parsedChannel))
            throw new OpportunityValidationException("Choose a valid contact channel.");
        var normalizedText = Required(feedbackText, 4000, "Feedback");
        var opportunity = await db.Opportunities
            .SingleOrDefaultAsync(item => item.Id == opportunityId, cancellationToken);
        if (opportunity is null)
            throw new OpportunityValidationException("Opportunity was not found.");
        if (!canViewAll && opportunity.ResponsibleUserId != actorId)
            throw new UnauthorizedAccessException("Você só pode registrar interações em oportunidades da sua carteira.");
        if (opportunity.Stage is OpportunityStage.Won or OpportunityStage.Closed)
            throw new OpportunityValidationException("Won and closed opportunities cannot receive new interactions.");

        var interaction = new OpportunityInteraction
        {
            OpportunityId = opportunity.Id,
            UserId = actorId,
            Channel = parsedChannel,
            StageAtMoment = opportunity.Stage,
            FeedbackText = normalizedText,
            CreatedAt = DateTimeOffset.UtcNow
        };
        db.OpportunityInteractions.Add(interaction);
        await db.SaveChangesAsync(cancellationToken);

        return new OpportunityTimelineItemResponse(
            interaction.Id,
            "Interaction",
            interaction.Channel.ToString(),
            interaction.FeedbackText,
            interaction.StageAtMoment.ToString(),
            null,
            null,
            null,
            null,
            actor.Name,
            interaction.CreatedAt);
    }

    public async Task<IReadOnlyList<OpportunityTimelineItemResponse>?> GetTimelineAsync(
        Guid actorId,
        bool canViewAll,
        Guid opportunityId,
        CancellationToken cancellationToken)
    {
        var actor = await db.Users.AsNoTracking()
            .SingleOrDefaultAsync(user => user.Id == actorId && user.IsActive, cancellationToken);
        if (actor is null || (actor.Department != UserDepartments.Sales && !actor.IsGlobalMaster))
            throw new OpportunityValidationException("Authenticated user cannot read opportunity timelines.");
        var opportunity = await db.Opportunities.AsNoTracking()
            .Where(item => item.Id == opportunityId)
            .Select(item => new { item.Id, item.ClientId, item.ResponsibleUserId })
            .SingleOrDefaultAsync(cancellationToken);
        if (opportunity is null)
            return null;
        if (!canViewAll && opportunity.ResponsibleUserId != actorId)
            throw new UnauthorizedAccessException("Você só pode consultar oportunidades da sua própria carteira.");

        var stageEventEntities = await db.OpportunityStageEvents.AsNoTracking()
            .Where(item => item.OpportunityId == opportunityId)
            .Include(item => item.User)
            .ToListAsync(cancellationToken);
        var stageEvents = stageEventEntities.Select(item => new OpportunityTimelineItemResponse(
                item.Id,
                item.Action,
                null,
                item.Feedback,
                null,
                item.FromStage.HasValue ? item.FromStage.Value.ToString() : null,
                item.ToStage.ToString(),
                item.FollowUpDate,
                item.ClosureReason,
                item.User!.Name,
                item.OccurredAt));
        var interactionEntities = await db.OpportunityInteractions.AsNoTracking()
            .Where(item => item.OpportunityId == opportunityId)
            .Include(item => item.User)
            .ToListAsync(cancellationToken);
        var interactions = interactionEntities.Select(item => new OpportunityTimelineItemResponse(
                item.Id,
                "Interaction",
                item.Channel.ToString(),
                item.FeedbackText,
                item.StageAtMoment.ToString(),
                null,
                null,
                null,
                null,
                item.User!.Name,
                item.CreatedAt));

        var proposalEventEntities = await db.ProposalTrackingEvents.AsNoTracking()
            .Where(item => item.OpportunityId == opportunityId)
            .ToListAsync(cancellationToken);
        var proposalVersionIds = proposalEventEntities.Select(item => item.ProposalVersionId).Distinct().ToArray();
        var proposalUserIds = proposalEventEntities.Select(item => item.UserId).Distinct().ToArray();
        var versionCodes = proposalVersionIds.Length == 0
            ? new Dictionary<Guid, string>()
            : await db.ProposalVersions.AsNoTracking()
                .Where(version => proposalVersionIds.Contains(version.Id))
                .ToDictionaryAsync(version => version.Id, version => version.PublicCode, cancellationToken);
        var proposalAuthors = proposalUserIds.Length == 0
            ? new Dictionary<Guid, string>()
            : await db.Users.AsNoTracking()
                .Where(user => proposalUserIds.Contains(user.Id))
                .ToDictionaryAsync(user => user.Id, user => user.Name, cancellationToken);
        var proposalEvents = proposalEventEntities.Select(item =>
        {
            var code = versionCodes.GetValueOrDefault(item.ProposalVersionId, item.ProposalVersionId.ToString("N")[..8]);
            var author = proposalAuthors.GetValueOrDefault(item.UserId, string.Empty);
            if (item.EventType == "Sent")
            {
                var summary = $"{code} · Enviada em {item.SentAt:yyyy-MM-dd HH:mm} UTC";
                if (!string.IsNullOrWhiteSpace(item.Notes)) summary += $" · {item.Notes}";
                return new OpportunityTimelineItemResponse(
                    item.Id,
                    "ProposalSent",
                    item.Channel?.ToString(),
                    summary,
                    null,
                    null,
                    null,
                    null,
                    null,
                    author,
                    item.OccurredAt);
            }
            var outcomeSummary = $"{code} · Resultado: {item.Outcome}";
            if (!string.IsNullOrWhiteSpace(item.Notes)) outcomeSummary += $" · {item.Notes}";
            return new OpportunityTimelineItemResponse(
                item.Id,
                "ProposalOutcome",
                null,
                outcomeSummary,
                null,
                null,
                null,
                null,
                null,
                author,
                item.OccurredAt);
        });

        var clientInteractionEntities = await db.ClientInteractions.AsNoTracking()
            .Where(item => item.ClientId == opportunity.ClientId)
            .Include(item => item.User)
            .ToListAsync(cancellationToken);
        var clientInteractions = clientInteractionEntities.Select(item => new OpportunityTimelineItemResponse(
            item.Id,
            "Interaction",
            item.Channel.ToString(),
            item.Notes,
            null,
            null,
            null,
            null,
            null,
            item.User?.Name ?? string.Empty,
            item.CreatedAt));

        return stageEvents.Concat(interactions).Concat(clientInteractions).Concat(proposalEvents)
            .OrderBy(item => item.OccurredAt)
            .ThenBy(item => item.Id)
            .ToArray();
    }

    public async Task<IReadOnlyList<OpportunityResponse>> ListAsync(
        Guid actorId, bool canViewAll, CancellationToken cancellationToken)
    {
        var query = db.Opportunities.AsNoTracking()
            .Include(opportunity => opportunity.Client)
            .Include(opportunity => opportunity.ResponsibleUser)
            .AsQueryable();
        if (!canViewAll)
            query = query.Where(opportunity => opportunity.ResponsibleUserId == actorId);

        var items = await query
            .OrderBy(opportunity => opportunity.Client!.Priority)
            .ThenByDescending(opportunity => opportunity.CreatedAt)
            .ThenBy(opportunity => opportunity.Id)
            .ToListAsync(cancellationToken);
        var totals = await LoadProposalTotalsAsync(items.Select(o => o.Id), cancellationToken);
        return items.Select(o => ToResponse(o, totals.GetValueOrDefault(o.Id, 0m))).ToArray();
    }

    public async Task<OpportunityResponse?> GetAsync(
        Guid actorId, bool canViewAll, Guid id, CancellationToken cancellationToken)
    {
        var opportunity = await db.Opportunities.AsNoTracking()
            .Include(item => item.Client)
            .Include(item => item.ResponsibleUser)
            .SingleOrDefaultAsync(item => item.Id == id, cancellationToken);
        if (opportunity is null) return null;
        if (!canViewAll && opportunity.ResponsibleUserId != actorId)
            throw new UnauthorizedAccessException("Você só pode consultar oportunidades da sua própria carteira.");
        var totals = await LoadProposalTotalsAsync([opportunity.Id], cancellationToken);
        return ToResponse(opportunity, totals.GetValueOrDefault(opportunity.Id, 0m));
    }

    public async Task<OpportunityResponse> CreateAsync(
        Guid actorId,
        bool canViewAll,
        OpportunityCreateRequest request,
        CancellationToken cancellationToken)
    {
        var actor = await db.Users.AsNoTracking()
            .SingleOrDefaultAsync(user => user.Id == actorId && user.IsActive, cancellationToken);
        if (actor is null || (actor.Department != UserDepartments.Sales && !actor.IsGlobalMaster))
            throw new OpportunityValidationException("Usuário autenticado não tem acesso às oportunidades.");

        var title = Required(request.Title, 200, "Necessidade");
        var destinationCountry = Optional(request.DestinationCountry, 100, "País de destino");
        var client = await db.Clients.AsNoTracking()
            .SingleOrDefaultAsync(item => item.Id == request.ClientId, cancellationToken);
        if (client is null)
            throw new OpportunityValidationException("Selecione um cliente cadastrado.");
        if (!canViewAll && client.ResponsibleUserId != actorId)
            throw new UnauthorizedAccessException("Você só pode criar oportunidades para clientes da sua própria carteira.");

        var responsibleUserId = client.ResponsibleUserId;
        if (request.ResponsibleUserId is { } requestedResponsible)
        {
            if (!canViewAll && requestedResponsible != client.ResponsibleUserId)
                throw new OpportunityValidationException("VENDAS herda o responsável definido no cadastro do cliente.");
            responsibleUserId = requestedResponsible;
        }

        var validResponsible = await db.Users.AsNoTracking().AnyAsync(user =>
            user.Id == responsibleUserId && user.IsActive &&
            (user.Department == UserDepartments.Sales || user.IsGlobalMaster),
            cancellationToken);
        if (!validResponsible)
            throw new OpportunityValidationException("O responsável deve ser um usuário ativo de VENDAS ou Master Global.");

        var now = DateTimeOffset.UtcNow;
        var opportunity = new Opportunity
        {
            ClientId = client.Id,
            ResponsibleUserId = responsibleUserId,
            Title = title,
            DestinationCountry = destinationCountry,
            Stage = OpportunityStage.Prospecting,
            CreatedAt = now,
            UpdatedAt = now
        };
        db.Opportunities.Add(opportunity);
        db.AuditLogs.Add(new AuditLog
        {
            UserId = actorId,
            Entity = "oportunidade",
            EntityId = opportunity.Id,
            Action = "criado",
            NewData = Snapshot(opportunity)
        });
        await db.SaveChangesAsync(cancellationToken);

        opportunity.Client = client;
        opportunity.ResponsibleUser = await db.Users.AsNoTracking()
            .SingleAsync(user => user.Id == responsibleUserId, cancellationToken);
        return ToResponse(opportunity);
    }

    public async Task<OpportunityResponse> MoveToStageAsync(
        Guid actorId,
        bool canViewAll,
        Guid opportunityId,
        string? requestedStage,
        CancellationToken cancellationToken)
    {
        var actor = await db.Users.AsNoTracking()
            .SingleOrDefaultAsync(user => user.Id == actorId && user.IsActive, cancellationToken);
        if (actor is null || (actor.Department != UserDepartments.Sales && !actor.IsGlobalMaster))
            throw new OpportunityValidationException("Authenticated user cannot move opportunities.");

        if (!Enum.TryParse<OpportunityStage>(requestedStage, ignoreCase: false, out var nextStage))
            throw new OpportunityValidationException("Choose a valid active stage.");

        var opportunity = await db.Opportunities
            .Include(item => item.Client)
            .Include(item => item.ResponsibleUser)
            .SingleOrDefaultAsync(item => item.Id == opportunityId, cancellationToken);
        if (opportunity is null)
            throw new OpportunityValidationException("Opportunity was not found.");
        if (!canViewAll && opportunity.ResponsibleUserId != actorId)
            throw new UnauthorizedAccessException("Você só pode mover oportunidades da sua própria carteira.");

        OpportunityStage[] activeStages =
        [
            OpportunityStage.Prospecting,
            OpportunityStage.Outreach,
            OpportunityStage.Conversation,
            OpportunityStage.ProposalSent,
            OpportunityStage.Negotiation,
            OpportunityStage.Won
        ];
        var currentIndex = Array.IndexOf(activeStages, opportunity.Stage);
        if (currentIndex < 0 || currentIndex == activeStages.Length - 1 ||
            nextStage != activeStages[currentIndex + 1])
            throw new OpportunityValidationException("Move the opportunity to the next adjacent active stage.");

        var occurredAt = DateTimeOffset.UtcNow;
        opportunity.Stage = nextStage;
        opportunity.UpdatedAt = occurredAt;
        db.OpportunityStageEvents.Add(new OpportunityStageEvent
        {
            OpportunityId = opportunity.Id,
            FromStage = activeStages[currentIndex],
            ToStage = nextStage,
            UserId = actorId,
            OccurredAt = occurredAt
        });
        await db.SaveChangesAsync(cancellationToken);
        return ToResponse(opportunity);
    }
    public async Task<OpportunityResponse> PauseAsync(
        Guid actorId,
        bool canViewAll,
        Guid opportunityId,
        DateOnly? followUpDate,
        string? feedback,
        CancellationToken cancellationToken)
    {
        var actor = await db.Users.AsNoTracking()
            .SingleOrDefaultAsync(user => user.Id == actorId && user.IsActive, cancellationToken);
        if (actor is null || (actor.Department != UserDepartments.Sales && !actor.IsGlobalMaster))
            throw new OpportunityValidationException("Authenticated user cannot pause opportunities.");

        if (followUpDate is null || followUpDate < DateOnly.FromDateTime(DateTime.Now))
            throw new OpportunityValidationException("Follow-up date must be today or later.");
        var normalizedFeedback = Required(feedback, 4000, "Feedback");
        var opportunity = await db.Opportunities
            .Include(item => item.Client)
            .Include(item => item.ResponsibleUser)
            .SingleOrDefaultAsync(item => item.Id == opportunityId, cancellationToken);
        if (opportunity is null)
            throw new OpportunityValidationException("Opportunity was not found.");
        if (!canViewAll && opportunity.ResponsibleUserId != actorId)
            throw new UnauthorizedAccessException("Você só pode pausar oportunidades da sua própria carteira.");
        if (opportunity.Stage is OpportunityStage.Paused or OpportunityStage.Won or OpportunityStage.Closed)
            throw new OpportunityValidationException("Only an active, non-terminal opportunity can be paused.");

        var previousStage = opportunity.Stage;
        var occurredAt = DateTimeOffset.UtcNow;
        opportunity.Stage = OpportunityStage.Paused;
        opportunity.FollowUpDate = followUpDate;
        opportunity.UpdatedAt = occurredAt;
        db.OpportunityStageEvents.Add(new OpportunityStageEvent
        {
            OpportunityId = opportunity.Id,
            FromStage = previousStage,
            ToStage = OpportunityStage.Paused,
            Action = "Paused",
            Feedback = normalizedFeedback,
            FollowUpDate = followUpDate,
            UserId = actorId,
            OccurredAt = occurredAt
        });
        await db.SaveChangesAsync(cancellationToken);
        return ToResponse(opportunity);
    }

    public async Task<OpportunityResponse> ResumeAsync(
        Guid actorId,
        bool canViewAll,
        Guid opportunityId,
        CancellationToken cancellationToken)
    {
        var actor = await db.Users.AsNoTracking()
            .SingleOrDefaultAsync(user => user.Id == actorId && user.IsActive, cancellationToken);
        if (actor is null || (actor.Department != UserDepartments.Sales && !actor.IsGlobalMaster))
            throw new OpportunityValidationException("Authenticated user cannot resume opportunities.");

        var opportunity = await db.Opportunities
            .Include(item => item.Client)
            .Include(item => item.ResponsibleUser)
            .SingleOrDefaultAsync(item => item.Id == opportunityId, cancellationToken);
        if (opportunity is null)
            throw new OpportunityValidationException("Opportunity was not found.");
        if (!canViewAll && opportunity.ResponsibleUserId != actorId)
            throw new UnauthorizedAccessException("Você só pode retomar oportunidades da sua própria carteira.");
        if (opportunity.Stage != OpportunityStage.Paused)
            throw new OpportunityValidationException("Only a paused opportunity can be resumed.");

        var pause = await db.OpportunityStageEvents.AsNoTracking()
            .Where(item => item.OpportunityId == opportunityId && item.Action == "Paused")
            .OrderByDescending(item => item.OccurredAt)
            .FirstOrDefaultAsync(cancellationToken);
        if (pause?.FromStage is not { } previousStage ||
            previousStage is OpportunityStage.Paused or OpportunityStage.Won or OpportunityStage.Closed)
            throw new OpportunityValidationException("The previous active stage for this pause is unavailable.");

        var occurredAt = DateTimeOffset.UtcNow;
        opportunity.Stage = previousStage;
        opportunity.UpdatedAt = occurredAt;
        db.OpportunityStageEvents.Add(new OpportunityStageEvent
        {
            OpportunityId = opportunity.Id,
            FromStage = OpportunityStage.Paused,
            ToStage = previousStage,
            Action = "Resumed",
            FollowUpDate = opportunity.FollowUpDate,
            UserId = actorId,
            OccurredAt = occurredAt
        });
        await db.SaveChangesAsync(cancellationToken);
        return ToResponse(opportunity);
    }
    public async Task<OpportunityResponse> CloseAsync(
        Guid actorId,
        bool canViewAll,
        Guid opportunityId,
        string? reason,
        string? feedback,
        CancellationToken cancellationToken)
    {
        var actor = await db.Users.AsNoTracking()
            .SingleOrDefaultAsync(user => user.Id == actorId && user.IsActive, cancellationToken);
        if (actor is null || (actor.Department != UserDepartments.Sales && !actor.IsGlobalMaster))
            throw new OpportunityValidationException("Authenticated user cannot close opportunities.");

        var normalizedReason = Required(reason, 4000, "Closure reason");
        var normalizedFeedback = Required(feedback, 4000, "Feedback");
        var opportunity = await db.Opportunities
            .Include(item => item.Client)
            .Include(item => item.ResponsibleUser)
            .SingleOrDefaultAsync(item => item.Id == opportunityId, cancellationToken);
        if (opportunity is null)
            throw new OpportunityValidationException("Opportunity was not found.");
        if (!canViewAll && opportunity.ResponsibleUserId != actorId)
            throw new UnauthorizedAccessException("Você só pode encerrar oportunidades da sua própria carteira.");
        if (opportunity.Stage is OpportunityStage.Won or OpportunityStage.Closed)
            throw new OpportunityValidationException("Won and closed opportunities are terminal.");

        var previousStage = opportunity.Stage;
        var occurredAt = DateTimeOffset.UtcNow;
        opportunity.Stage = OpportunityStage.Closed;
        opportunity.ClosedReason = normalizedReason;
        opportunity.UpdatedAt = occurredAt;
        db.OpportunityStageEvents.Add(new OpportunityStageEvent
        {
            OpportunityId = opportunity.Id,
            FromStage = previousStage,
            ToStage = OpportunityStage.Closed,
            Action = "Closed",
            Feedback = normalizedFeedback,
            FollowUpDate = opportunity.FollowUpDate,
            ClosureReason = normalizedReason,
            UserId = actorId,
            OccurredAt = occurredAt
        });
        await db.SaveChangesAsync(cancellationToken);
        return ToResponse(opportunity);
    }
    private static string Required(string? value, int maxLength, string label)
    {
        var normalized = value?.Trim();
        if (string.IsNullOrWhiteSpace(normalized) || normalized.Length > maxLength)
            throw new OpportunityValidationException($"{label} é obrigatório e deve ter até {maxLength} caracteres.");
        return normalized;
    }

    private static string? Optional(string? value, int maxLength, string label)
    {
        var normalized = string.IsNullOrWhiteSpace(value) ? null : value.Trim();
        if (normalized?.Length > maxLength)
            throw new OpportunityValidationException($"{label} deve ter até {maxLength} caracteres.");
        return normalized;
    }

    private static JsonDocument Snapshot(Opportunity opportunity) =>
        JsonDocument.Parse(JsonSerializer.Serialize(new
        {
            opportunity.ClientId,
            opportunity.ResponsibleUserId,
            opportunity.Title,
            opportunity.DestinationCountry,
            stage = opportunity.Stage.ToString()
        }, new JsonSerializerOptions(JsonSerializerDefaults.Web)));

    private async Task<Dictionary<Guid, decimal>> LoadProposalTotalsAsync(
        IEnumerable<Guid> opportunityIds, CancellationToken cancellationToken)
    {
        var ids = opportunityIds.Distinct().ToArray();
        if (ids.Length == 0) return [];
        var proposals = await db.Proposals.AsNoTracking()
            .Include(p => p.Items)
            .Where(p => ids.Contains(p.OpportunityId))
            .ToListAsync(cancellationToken);
        var totals = new Dictionary<Guid, decimal>();
        foreach (var group in proposals.GroupBy(p => p.OpportunityId))
        {
            var latest = group.OrderByDescending(p => p.UpdatedAt).First();
            var subtotal = latest.Items.Sum(i => i.Quantity * i.UnitPrice);
            totals[group.Key] = Math.Max(0m, subtotal - latest.DiscountAmount + latest.FreightAmount);
        }
        return totals;
    }

    private static OpportunityResponse ToResponse(Opportunity opportunity, decimal proposalTotal = 0m) => new(
        opportunity.Id,
        opportunity.ClientId,
        opportunity.Client?.CompanyName ?? string.Empty,
        opportunity.DestinationCountry ?? opportunity.Client?.Country,
        opportunity.Title,
        opportunity.Stage.ToString(),
        opportunity.ResponsibleUserId,
        opportunity.ResponsibleUser?.Name ?? string.Empty,
        opportunity.CreatedAt,
        opportunity.UpdatedAt,
        opportunity.FollowUpDate ?? opportunity.Client?.NextContactDate,
        opportunity.ClosedReason,
        opportunity.Client?.Priority ?? "C",
        opportunity.Client?.NextAction,
        opportunity.Client?.ProductsWorked,
        proposalTotal);
}

public sealed class OpportunityValidationException(string message) : Exception(message);

using Microsoft.EntityFrameworkCore;
using Renaissance.Api.Auth;
using Renaissance.Api.Company;
using Renaissance.Api.Data;

namespace Renaissance.Api.Gamification;

public sealed record CreateSalesRewardRequest(string? Title, string? Description, int RequiredXp);

public sealed record SalesRewardView(
    Guid Id,
    string Title,
    string? Description,
    int RequiredXp,
    bool Unlocked,
    int ProgressPercent,
    int RemainingXp);

public sealed record GamificationBadgeView(
    string Code,
    string Title,
    string Description,
    bool Unlocked);

public sealed record LeaderboardEntryView(
    Guid UserId,
    string Name,
    int TotalXp,
    int Level,
    string LevelTitle,
    int ContactsLogged,
    int ProposalsIssued,
    int DealsWon,
    bool IsCurrentUser);

public sealed record GamificationSummaryView(
    int TotalXp,
    int TodayXp,
    int Level,
    string LevelTitle,
    int CurrentLevelFloorXp,
    int NextLevelXp,
    int XpToNextLevel,
    int ProgressPercent,
    int ContactsLogged,
    int ClientsOwned,
    int StageMoves,
    int ProposalsIssued,
    int DealsWon,
    IReadOnlyList<GamificationBadgeView> Badges,
    IReadOnlyList<SalesRewardView> Rewards,
    IReadOnlyList<LeaderboardEntryView> Leaderboard);

public sealed class GamificationValidationException(string message) : Exception(message);

public sealed class GamificationService(CrmDbContext db, BrandResolver brandResolver)
{
    public const int XpPerContact = 10;
    public const int XpPerClient = 25;
    public const int XpPerStageMove = 30;
    public const int XpPerProposalVersion = 50;
    public const int XpPerDealWon = 150;

    private static readonly (int Level, int MinXp, string Title)[] Levels =
    [
        (1, 0, "Prospector"),
        (2, 100, "Connector"),
        (3, 300, "Pipeline Builder"),
        (4, 600, "Account Hunter"),
        (5, 1000, "Negotiator"),
        (6, 1600, "Closing Specialist"),
        (7, 2500, "Opportunity Expert"),
        (8, 4000, "Deal Maker"),
        (9, 6000, "LATAM Rainmaker"),
        (10, 10000, "Renaissance Legend")
    ];

    public async Task<string> GetLegendTitleAsync(CancellationToken cancellationToken)
    {
        var brand = await brandResolver.ResolveAsync(cancellationToken);
        return brand.LegendTitle;
    }

    public async Task<GamificationSummaryView> GetSummaryAsync(Guid actorId, CancellationToken cancellationToken)
    {
        var todayStart = new DateTimeOffset(DateTime.UtcNow.Date, TimeSpan.Zero);
        var legendTitle = await GetLegendTitleAsync(cancellationToken);

        var activeCommercialUsers = await db.Users.AsNoTracking()
            .Where(user => user.IsActive && (user.Department == UserDepartments.Sales || user.IsGlobalMaster))
            .Select(user => new { user.Id, user.Name })
            .ToListAsync(cancellationToken);

        var clientInteractions = await db.ClientInteractions.AsNoTracking()
            .Select(x => new { x.UserId, x.CreatedAt })
            .ToListAsync(cancellationToken);
        var oppInteractions = await db.OpportunityInteractions.AsNoTracking()
            .Select(x => new { x.UserId, x.CreatedAt })
            .ToListAsync(cancellationToken);
        var clients = await db.Clients.AsNoTracking()
            .Select(x => new { x.ResponsibleUserId, x.CreatedAt })
            .ToListAsync(cancellationToken);
        var stageEvents = await db.OpportunityStageEvents.AsNoTracking()
            .Select(x => new { x.UserId, x.Action, x.ToStage, x.OccurredAt })
            .ToListAsync(cancellationToken);
        var proposalVersions = await db.ProposalVersions.AsNoTracking()
            .Select(x => new { x.IssuedByUserId, x.IssuedAt })
            .ToListAsync(cancellationToken);

        UserXpStats Compute(Guid userId)
        {
            var contacts = clientInteractions.Count(x => x.UserId == userId) +
                oppInteractions.Count(x => x.UserId == userId);
            var contactsToday = clientInteractions.Count(x => x.UserId == userId && x.CreatedAt >= todayStart) +
                oppInteractions.Count(x => x.UserId == userId && x.CreatedAt >= todayStart);

            var ownedClients = clients.Count(x => x.ResponsibleUserId == userId);
            var clientsToday = clients.Count(x => x.ResponsibleUserId == userId && x.CreatedAt >= todayStart);

            var moves = stageEvents.Count(x => x.UserId == userId && x.Action == "StageChanged");
            var movesToday = stageEvents.Count(x => x.UserId == userId && x.Action == "StageChanged" && x.OccurredAt >= todayStart);

            var won = stageEvents.Count(x => x.UserId == userId && x.Action == "StageChanged" && x.ToStage == OpportunityStage.Won);
            var wonToday = stageEvents.Count(x => x.UserId == userId && x.Action == "StageChanged" && x.ToStage == OpportunityStage.Won && x.OccurredAt >= todayStart);

            var proposals = proposalVersions.Count(x => x.IssuedByUserId == userId);
            var proposalsToday = proposalVersions.Count(x => x.IssuedByUserId == userId && x.IssuedAt >= todayStart);

            var totalXp = (contacts * XpPerContact) +
                (ownedClients * XpPerClient) +
                (moves * XpPerStageMove) +
                (proposals * XpPerProposalVersion) +
                (won * XpPerDealWon);

            var todayXp = (contactsToday * XpPerContact) +
                (clientsToday * XpPerClient) +
                (movesToday * XpPerStageMove) +
                (proposalsToday * XpPerProposalVersion) +
                (wonToday * XpPerDealWon);

            return new UserXpStats(totalXp, todayXp, contacts, ownedClients, moves, proposals, won);
        }

        var me = Compute(actorId);
        var (level, title, floorXp, nextXp, xpToNext, progressPct) = ResolveLevel(me.TotalXp, legendTitle);

        var badges = new GamificationBadgeView[]
        {
            new("first_contact", "Primeiro Contato", "Registre seu primeiro log de conversa com um cliente.", me.Contacts >= 1),
            new("active_communicator", "Comunicador Ativo", "Registre pelo menos 10 contatos comerciais.", me.Contacts >= 10),
            new("portfolio_builder", "Construtor de Carteira", "Tenha 5 ou mais clientes cadastrados na carteira.", me.Clients >= 5),
            new("first_proposal", "Primeira Proposta", "Emita sua primeira proposta comercial em PDF.", me.Proposals >= 1),
            new("deal_closer", "Fechador de Negócios", "Conquiste sua primeira venda ganha no funil.", me.Won >= 1),
            new("top_performer", "Alta Performance", "Alcance 1.000 XP acumulados na jornada comercial.", me.TotalXp >= 1000)
        };

        var rewardEntities = await db.SalesRewards.AsNoTracking()
            .Where(reward => reward.IsActive)
            .OrderBy(reward => reward.RequiredXp)
            .ThenBy(reward => reward.Title)
            .ToListAsync(cancellationToken);

        var rewards = rewardEntities.Select(reward =>
        {
            var unlocked = me.TotalXp >= reward.RequiredXp;
            var pct = Math.Clamp((int)Math.Round(me.TotalXp * 100.0 / Math.Max(1, reward.RequiredXp)), 0, 100);
            var remaining = Math.Max(0, reward.RequiredXp - me.TotalXp);
            return new SalesRewardView(reward.Id, reward.Title, reward.Description, reward.RequiredXp, unlocked, pct, remaining);
        }).ToArray();

        var leaderboard = activeCommercialUsers
            .Select(user =>
            {
                var stats = Compute(user.Id);
                var lvl = ResolveLevel(stats.TotalXp, legendTitle);
                return new LeaderboardEntryView(
                    user.Id,
                    user.Name,
                    stats.TotalXp,
                    lvl.Level,
                    lvl.Title,
                    stats.Contacts,
                    stats.Proposals,
                    stats.Won,
                    user.Id == actorId);
            })
            .OrderByDescending(item => item.TotalXp)
            .ThenBy(item => item.Name)
            .Take(20)
            .ToArray();

        return new GamificationSummaryView(
            me.TotalXp,
            me.TodayXp,
            level,
            title,
            floorXp,
            nextXp,
            xpToNext,
            progressPct,
            me.Contacts,
            me.Clients,
            me.Moves,
            me.Proposals,
            me.Won,
            badges,
            rewards,
            leaderboard);
    }

    public async Task<SalesRewardView> CreateRewardAsync(
        Guid actorId, CreateSalesRewardRequest request, CancellationToken cancellationToken)
    {
        var title = request.Title?.Trim();
        if (string.IsNullOrWhiteSpace(title) || title.Length > 160)
            throw new GamificationValidationException("Título da recompensa é obrigatório (até 160 caracteres).");
        var description = string.IsNullOrWhiteSpace(request.Description) ? null : request.Description.Trim();
        if (description?.Length > 500)
            throw new GamificationValidationException("Descrição deve ter até 500 caracteres.");
        if (request.RequiredXp <= 0 || request.RequiredXp > 1_000_000)
            throw new GamificationValidationException("XP necessário deve ser maior que zero.");

        var reward = new SalesReward
        {
            Title = title,
            Description = description,
            RequiredXp = request.RequiredXp,
            IsActive = true,
            CreatedAt = DateTimeOffset.UtcNow
        };
        db.SalesRewards.Add(reward);
        await db.SaveChangesAsync(cancellationToken);

        return new SalesRewardView(reward.Id, reward.Title, reward.Description, reward.RequiredXp, false, 0, reward.RequiredXp);
    }

    public async Task<bool> DeleteRewardAsync(Guid id, CancellationToken cancellationToken)
    {
        var reward = await db.SalesRewards.SingleOrDefaultAsync(item => item.Id == id, cancellationToken);
        if (reward is null) return false;
        db.SalesRewards.Remove(reward);
        await db.SaveChangesAsync(cancellationToken);
        return true;
    }

    private static (int Level, string Title, int FloorXp, int NextXp, int XpToNext, int ProgressPct) ResolveLevel(
        int totalXp,
        string? legendTitle = null)
    {
        var current = Levels[0];
        var next = Levels[1];
        for (var i = 0; i < Levels.Length; i++)
        {
            if (totalXp >= Levels[i].MinXp)
            {
                current = Levels[i];
                next = i + 1 < Levels.Length ? Levels[i + 1] : Levels[i];
            }
        }

        var currentTitle = current.Level == 10 && !string.IsNullOrWhiteSpace(legendTitle)
            ? legendTitle
            : current.Title;

        if (current.Level == next.Level)
        {
            return (current.Level, currentTitle, current.MinXp, current.MinXp, 0, 100);
        }

        var span = Math.Max(1, next.MinXp - current.MinXp);
        var gained = Math.Max(0, totalXp - current.MinXp);
        var pct = Math.Clamp((int)Math.Round(gained * 100.0 / span), 0, 100);
        return (current.Level, currentTitle, current.MinXp, next.MinXp, Math.Max(0, next.MinXp - totalXp), pct);
    }

    private sealed record UserXpStats(int TotalXp, int TodayXp, int Contacts, int Clients, int Moves, int Proposals, int Won);
}

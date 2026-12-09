using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Renaissance.Api.Data;

namespace Renaissance.Api.Tasks;

public sealed record SaveSellerSettingsRequest(
    string? DisplayName,
    string? Department,
    int DailyNewContactsTarget,
    int FollowUpHorizonDays);

public sealed record SellerSettingsView(
    Guid UserId,
    string? DisplayName,
    string? Department,
    int DailyNewContactsTarget,
    int FollowUpHorizonDays,
    DateTimeOffset UpdatedAt);

public sealed record SellerTaskItemView(
    Guid ClientId,
    string CompanyName,
    string? Country,
    string Priority,
    string? NextAction,
    DateOnly? NextContactDate,
    string Bucket,
    Guid ResponsibleUserId,
    string ResponsibleUserName);

public sealed record SellerTasksSummaryView(
    DateOnly ReferenceDate,
    int DailyNewContactsTarget,
    int NewContactsToday,
    int FollowUpHorizonDays,
    int OverdueCount,
    int TodayCount,
    int UpcomingCount,
    IReadOnlyList<SellerTaskItemView> Tasks);

public sealed record CompleteFollowUpRequest(
    string? Channel,
    string? Summary,
    string? NextAction = null,
    DateOnly? NextContactDate = null);

public sealed class SellerTasksValidationException(string message) : Exception(message);

public sealed class SellerTasksService(CrmDbContext db)
{
    public async Task<SellerSettingsView> GetSettingsAsync(Guid userId, CancellationToken cancellationToken)
    {
        var settings = await db.SellerSettings.AsNoTracking()
            .SingleOrDefaultAsync(s => s.UserId == userId, cancellationToken);
        if (settings is not null)
        {
            return ToView(settings);
        }

        var user = await db.Users.AsNoTracking().SingleOrDefaultAsync(u => u.Id == userId, cancellationToken);
        return new SellerSettingsView(
            userId,
            user?.Name,
            user?.Department,
            10,
            7,
            DateTimeOffset.UtcNow);
    }

    public async Task<SellerSettingsView> SaveSettingsAsync(
        Guid userId,
        SaveSellerSettingsRequest request,
        CancellationToken cancellationToken)
    {
        if (request.DailyNewContactsTarget < 1 || request.DailyNewContactsTarget > 500)
            throw new SellerTasksValidationException("A meta diária de novos contatos deve estar entre 1 e 500.");
        if (request.FollowUpHorizonDays < 1 || request.FollowUpHorizonDays > 90)
            throw new SellerTasksValidationException("O horizonte de follow-up deve estar entre 1 e 90 dias.");

        var displayName = string.IsNullOrWhiteSpace(request.DisplayName) ? null : request.DisplayName.Trim();
        if (displayName?.Length > 120)
            throw new SellerTasksValidationException("Nome de exibição deve ter até 120 caracteres.");
        var department = string.IsNullOrWhiteSpace(request.Department) ? null : request.Department.Trim();
        if (department?.Length > 80)
            throw new SellerTasksValidationException("Departamento deve ter até 80 caracteres.");

        var now = DateTimeOffset.UtcNow;
        var existing = await db.SellerSettings.SingleOrDefaultAsync(s => s.UserId == userId, cancellationToken);
        if (existing is null)
        {
            existing = new SellerSettings
            {
                UserId = userId,
                DisplayName = displayName,
                Department = department,
                DailyNewContactsTarget = request.DailyNewContactsTarget,
                FollowUpHorizonDays = request.FollowUpHorizonDays,
                CreatedAt = now,
                UpdatedAt = now
            };
            db.SellerSettings.Add(existing);
        }
        else
        {
            existing.DisplayName = displayName;
            existing.Department = department;
            existing.DailyNewContactsTarget = request.DailyNewContactsTarget;
            existing.FollowUpHorizonDays = request.FollowUpHorizonDays;
            existing.UpdatedAt = now;
        }

        await db.SaveChangesAsync(cancellationToken);
        return ToView(existing);
    }

    public async Task<SellerTasksSummaryView> GetDailyTasksAsync(
        Guid actorId,
        bool canViewAll,
        CancellationToken cancellationToken)
    {
        var settings = await GetSettingsAsync(actorId, cancellationToken);
        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        var horizonEnd = today.AddDays(settings.FollowUpHorizonDays);

        var clientsQuery = db.Clients.AsNoTracking()
            .Include(c => c.ResponsibleUser)
            .Where(c => c.ArchivedAt == null);

        if (!canViewAll)
        {
            clientsQuery = clientsQuery.Where(c => c.ResponsibleUserId == actorId);
        }

        var relevantClients = await clientsQuery
            .Where(c => c.NextContactDate != null || c.NextAction != null)
            .ToListAsync(cancellationToken);

        var tasks = new List<SellerTaskItemView>();
        foreach (var client in relevantClients)
        {
            string bucket;
            if (client.NextContactDate is null)
            {
                bucket = "Unscheduled";
            }
            else if (client.NextContactDate.Value < today)
            {
                bucket = "Overdue";
            }
            else if (client.NextContactDate.Value == today)
            {
                bucket = "Today";
            }
            else if (client.NextContactDate.Value <= horizonEnd)
            {
                bucket = "Upcoming";
            }
            else
            {
                continue;
            }

            tasks.Add(new SellerTaskItemView(
                client.Id,
                client.CompanyName,
                client.Country,
                client.Priority,
                client.NextAction,
                client.NextContactDate,
                bucket,
                client.ResponsibleUserId,
                client.ResponsibleUser?.Name ?? string.Empty));
        }

        static int BucketRank(string b) => b switch
        {
            "Overdue" => 0,
            "Today" => 1,
            "Upcoming" => 2,
            _ => 3
        };

        var ordered = tasks
            .OrderBy(t => BucketRank(t.Bucket))
            .ThenBy(t => t.NextContactDate ?? DateOnly.MaxValue)
            .ThenBy(t => t.Priority)
            .ThenBy(t => t.CompanyName)
            .ToArray();

        var startOfDay = new DateTimeOffset(today.ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc));
        var newContactsToday = await db.ClientInteractions.AsNoTracking()
            .CountAsync(i => i.UserId == actorId && i.CreatedAt >= startOfDay, cancellationToken);

        return new SellerTasksSummaryView(
            today,
            settings.DailyNewContactsTarget,
            newContactsToday,
            settings.FollowUpHorizonDays,
            ordered.Count(t => t.Bucket == "Overdue"),
            ordered.Count(t => t.Bucket == "Today"),
            ordered.Count(t => t.Bucket == "Upcoming"),
            ordered);
    }

    public async Task<bool> CompleteFollowUpAsync(
        Guid actorId,
        bool canViewAll,
        Guid clientId,
        CompleteFollowUpRequest request,
        CancellationToken cancellationToken)
    {
        var client = await db.Clients.SingleOrDefaultAsync(c => c.Id == clientId, cancellationToken);
        if (client is null) return false;
        if (!canViewAll && client.ResponsibleUserId != actorId)
            throw new UnauthorizedAccessException("Você só pode concluir follow-ups da sua própria carteira.");

        var summary = request.Summary?.Trim();
        if (string.IsNullOrWhiteSpace(summary) || summary.Length > 4000)
            throw new SellerTasksValidationException("Informe o resumo do contato realizado (até 4.000 caracteres).");

        var channelRaw = string.IsNullOrWhiteSpace(request.Channel) ? "WhatsApp" : request.Channel.Trim();
        if (!Enum.TryParse<OpportunityContactChannel>(channelRaw, ignoreCase: true, out var channel) ||
            !Enum.IsDefined(channel))
            throw new SellerTasksValidationException("Canal de contato inválido.");

        var now = DateTimeOffset.UtcNow;
        var today = DateOnly.FromDateTime(now.UtcDateTime);

        db.ClientInteractions.Add(new ClientInteraction
        {
            ClientId = client.Id,
            UserId = actorId,
            Channel = channel,
            ContactDate = today,
            Notes = summary,
            CreatedAt = now
        });

        client.NextAction = string.IsNullOrWhiteSpace(request.NextAction) ? null : request.NextAction.Trim();
        client.NextContactDate = request.NextContactDate;
        client.UpdatedAt = now;

        var openOpps = await db.Opportunities
            .Where(o => o.ClientId == client.Id && o.Stage != OpportunityStage.Won && o.Stage != OpportunityStage.Closed)
            .ToListAsync(cancellationToken);
        foreach (var opp in openOpps)
        {
            opp.FollowUpDate = request.NextContactDate;
            opp.UpdatedAt = now;
        }

        db.AuditLogs.Add(new AuditLog
        {
            UserId = actorId,
            Entity = "cliente",
            EntityId = client.Id,
            Action = "followup_concluido",
            NewData = JsonDocument.Parse(JsonSerializer.Serialize(new
            {
                channel = channel.ToString(),
                summary,
                nextAction = client.NextAction,
                nextContactDate = client.NextContactDate
            }, new JsonSerializerOptions(JsonSerializerDefaults.Web)))
        });

        await db.SaveChangesAsync(cancellationToken);
        return true;
    }

    private static SellerSettingsView ToView(SellerSettings s) => new(
        s.UserId,
        s.DisplayName,
        s.Department,
        s.DailyNewContactsTarget,
        s.FollowUpHorizonDays,
        s.UpdatedAt);
}

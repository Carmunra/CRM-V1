using System.Globalization;
using System.Text;
using Microsoft.EntityFrameworkCore;
using Renaissance.Api.Data;

namespace Renaissance.Api.Reports;

public sealed record DraftCommercialReportRequest(
    string? Kind,
    DateOnly? ReportDate = null,
    DateOnly? PeriodEnd = null);

public sealed record SaveCommercialReportRequest(
    string? Kind,
    string? Title,
    DateOnly? ReportDate,
    DateOnly? PeriodEnd,
    string? Content,
    string? PreparedBy = null,
    string? Department = null);

public sealed record CommercialReportRevisionView(
    Guid Id,
    Guid OwnerUserId,
    string OwnerName,
    DateTimeOffset SavedAt,
    string Snapshot);

public sealed record CommercialReportSummaryView(
    Guid Id,
    Guid OwnerUserId,
    string OwnerName,
    string Kind,
    string Title,
    string? PreparedBy,
    string? Department,
    DateOnly ReportDate,
    DateOnly? PeriodEnd,
    int RevisionCount,
    DateTimeOffset? ArchivedAt,
    DateTimeOffset CreatedAt,
    DateTimeOffset UpdatedAt);

public sealed record CommercialReportDetailView(
    Guid Id,
    Guid OwnerUserId,
    string OwnerName,
    string Kind,
    string Title,
    string? PreparedBy,
    string? Department,
    DateOnly ReportDate,
    DateOnly? PeriodEnd,
    string Content,
    DateTimeOffset? ArchivedAt,
    DateTimeOffset CreatedAt,
    DateTimeOffset UpdatedAt,
    IReadOnlyList<CommercialReportRevisionView> Revisions);

public sealed record CommercialReportDraftView(
    string Kind,
    string Title,
    DateOnly ReportDate,
    DateOnly? PeriodEnd,
    string PreparedBy,
    string Department,
    string Content);

public sealed class CommercialReportValidationException(string message) : Exception(message);

public sealed class CommercialReportService(CrmDbContext db)
{
    private static readonly string[] ValidKinds = ["Daily", "Weekly", "Executive", "Salesperson", "Visit"];

    public async Task<IReadOnlyList<CommercialReportSummaryView>> ListAsync(
        Guid actorId,
        bool canViewAll,
        string? kind,
        bool includeArchived,
        CancellationToken cancellationToken)
    {
        var query = db.CommercialReports.AsNoTracking()
            .Include(r => r.OwnerUser)
            .Include(r => r.Revisions)
            .AsQueryable();

        if (!canViewAll)
            query = query.Where(r => r.OwnerUserId == actorId);
        if (!includeArchived)
            query = query.Where(r => r.ArchivedAt == null);
        if (!string.IsNullOrWhiteSpace(kind))
        {
            var normalized = NormalizeKind(kind);
            query = query.Where(r => r.Kind == normalized);
        }

        var items = await query
            .OrderByDescending(r => r.ReportDate)
            .ThenByDescending(r => r.UpdatedAt)
            .ToListAsync(cancellationToken);

        return items.Select(r => new CommercialReportSummaryView(
            r.Id, r.OwnerUserId, r.OwnerUser?.Name ?? string.Empty,
            r.Kind, r.Title, r.PreparedBy, r.Department,
            r.ReportDate, r.PeriodEnd, r.Revisions.Count,
            r.ArchivedAt, r.CreatedAt, r.UpdatedAt)).ToArray();
    }

    public async Task<CommercialReportDetailView?> GetAsync(
        Guid actorId,
        bool canViewAll,
        Guid id,
        CancellationToken cancellationToken)
    {
        var report = await db.CommercialReports.AsNoTracking()
            .Include(r => r.OwnerUser)
            .Include(r => r.Revisions).ThenInclude(rev => rev.OwnerUser)
            .SingleOrDefaultAsync(r => r.Id == id, cancellationToken);
        if (report is null) return null;
        if (!canViewAll && report.OwnerUserId != actorId)
            throw new UnauthorizedAccessException("Você só pode visualizar relatórios da sua própria autoria.");

        return ToDetail(report);
    }

    public async Task<CommercialReportDraftView> BuildDraftAsync(
        Guid actorId,
        bool canViewAll,
        DraftCommercialReportRequest request,
        CancellationToken cancellationToken)
    {
        var kind = NormalizeKind(request.Kind ?? "Daily");
        var reportDate = request.ReportDate ?? DateOnly.FromDateTime(DateTime.UtcNow);
        var periodEnd = request.PeriodEnd ?? (kind == "Weekly" ? reportDate.AddDays(6) : reportDate);
        if (periodEnd < reportDate)
            throw new CommercialReportValidationException("A data final do período não pode ser anterior à data inicial.");

        var user = await db.Users.AsNoTracking().SingleAsync(u => u.Id == actorId, cancellationToken);
        var settings = await db.SellerSettings.AsNoTracking().SingleOrDefaultAsync(s => s.UserId == actorId, cancellationToken);
        var preparedBy = settings?.DisplayName ?? user.Name;
        var department = settings?.Department ?? user.Department;

        var startUtc = new DateTimeOffset(reportDate.ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc));
        var endUtc = new DateTimeOffset(periodEnd.AddDays(1).ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc));

        var scopeAll = canViewAll && kind is "Executive" or "Weekly";

        var interactionsQuery = db.ClientInteractions.AsNoTracking()
            .Include(i => i.Client)
            .Include(i => i.User)
            .Where(i => i.ContactDate >= reportDate && i.ContactDate <= periodEnd);
        if (!scopeAll)
            interactionsQuery = interactionsQuery.Where(i => i.UserId == actorId);
        var interactions = await interactionsQuery
            .OrderBy(i => i.ContactDate).ThenBy(i => i.CreatedAt)
            .ToListAsync(cancellationToken);

        var ordersQuery = db.SalesOrders.AsNoTracking()
            .Include(o => o.Client)
            .Where(o => o.CreatedAt >= startUtc && o.CreatedAt < endUtc);
        if (!scopeAll)
            ordersQuery = ordersQuery.Where(o => o.ResponsibleUserId == actorId);
        var orders = await ordersQuery.OrderBy(o => o.CreatedAt).ToListAsync(cancellationToken);

        var followUpsQuery = db.Clients.AsNoTracking()
            .Where(c => c.ArchivedAt == null && c.NextContactDate != null && c.NextContactDate >= reportDate && c.NextContactDate <= periodEnd.AddDays(7));
        if (!scopeAll)
            followUpsQuery = followUpsQuery.Where(c => c.ResponsibleUserId == actorId);
        var followUps = await followUpsQuery
            .OrderBy(c => c.NextContactDate).ThenBy(c => c.Priority)
            .Take(25)
            .ToListAsync(cancellationToken);

        var sb = new StringBuilder();
        sb.AppendLine($"# Resumo ({kind})");
        sb.AppendLine($"- Período: {reportDate:yyyy-MM-dd}" + (periodEnd != reportDate ? $" a {periodEnd:yyyy-MM-dd}" : string.Empty));
        sb.AppendLine($"- Contatos registrados: {interactions.Count}");
        sb.AppendLine($"- Pedidos gerados: {orders.Count} (Total USD {orders.Sum(o => o.Total).ToString("N2", CultureInfo.InvariantCulture)})");
        sb.AppendLine($"- Próximos follow-ups/reuniões: {followUps.Count}");
        sb.AppendLine();

        sb.AppendLine("# Contatos e Notas do Período");
        if (interactions.Count == 0)
        {
            sb.AppendLine("- Nenhum contato registrado neste período.");
        }
        else
        {
            foreach (var item in interactions)
            {
                var company = item.Client?.CompanyName ?? "Cliente";
                sb.AppendLine($"- [{item.ContactDate:yyyy-MM-dd} · {item.Channel}] {company}: {item.Notes}");
            }
        }
        sb.AppendLine();

        sb.AppendLine("# Agenda e Próximas Ações");
        if (followUps.Count == 0)
        {
            sb.AppendLine("- Nenhum follow-up agendado para os próximos 7 dias.");
        }
        else
        {
            foreach (var fu in followUps)
            {
                sb.AppendLine($"- [{fu.NextContactDate:yyyy-MM-dd} · P{fu.Priority}] {fu.CompanyName}: {fu.NextAction ?? "Retorno comercial"}");
            }
        }

        if (orders.Count > 0)
        {
            sb.AppendLine();
            sb.AppendLine("# Pedidos Confirmados no Período");
            foreach (var order in orders)
            {
                sb.AppendLine($"- {order.OrderNumber} · {order.Client?.CompanyName ?? "Cliente"} · USD {order.Total.ToString("N2", CultureInfo.InvariantCulture)}");
            }
        }

        var title = $"{kind} Report — {reportDate:yyyy-MM-dd}" + (periodEnd != reportDate ? $" a {periodEnd:yyyy-MM-dd}" : string.Empty);
        return new CommercialReportDraftView(kind, title, reportDate, periodEnd == reportDate ? null : periodEnd, preparedBy, department, sb.ToString().TrimEnd());
    }

    public async Task<CommercialReportDetailView> CreateAsync(
        Guid actorId,
        SaveCommercialReportRequest request,
        CancellationToken cancellationToken)
    {
        var validated = Validate(request);
        var user = await db.Users.AsNoTracking().SingleAsync(u => u.Id == actorId, cancellationToken);
        var now = DateTimeOffset.UtcNow;

        var report = new CommercialReport
        {
            OwnerUserId = actorId,
            Kind = validated.Kind,
            Title = validated.Title,
            PreparedBy = validated.PreparedBy ?? user.Name,
            Department = validated.Department ?? user.Department,
            ReportDate = validated.ReportDate,
            PeriodEnd = validated.PeriodEnd,
            Content = validated.Content,
            CreatedAt = now,
            UpdatedAt = now
        };
        report.Revisions.Add(new CommercialReportRevision
        {
            ReportId = report.Id,
            OwnerUserId = actorId,
            SavedAt = now,
            Snapshot = validated.Content
        });

        db.CommercialReports.Add(report);
        await db.SaveChangesAsync(cancellationToken);
        return (await GetAsync(actorId, true, report.Id, cancellationToken))!;
    }

    public async Task<CommercialReportDetailView?> UpdateAsync(
        Guid actorId,
        bool canViewAll,
        Guid id,
        SaveCommercialReportRequest request,
        CancellationToken cancellationToken)
    {
        var validated = Validate(request);
        var report = await db.CommercialReports.SingleOrDefaultAsync(r => r.Id == id, cancellationToken);
        if (report is null) return null;
        if (!canViewAll && report.OwnerUserId != actorId)
            throw new UnauthorizedAccessException("Você só pode editar relatórios da sua própria autoria.");

        var now = DateTimeOffset.UtcNow;
        report.Kind = validated.Kind;
        report.Title = validated.Title;
        if (validated.PreparedBy is not null) report.PreparedBy = validated.PreparedBy;
        if (validated.Department is not null) report.Department = validated.Department;
        report.ReportDate = validated.ReportDate;
        report.PeriodEnd = validated.PeriodEnd;
        report.Content = validated.Content;
        report.UpdatedAt = now;

        db.CommercialReportRevisions.Add(new CommercialReportRevision
        {
            ReportId = report.Id,
            OwnerUserId = actorId,
            SavedAt = now,
            Snapshot = validated.Content
        });

        await db.SaveChangesAsync(cancellationToken);
        return await GetAsync(actorId, canViewAll, report.Id, cancellationToken);
    }

    public async Task<CommercialReportDetailView?> RebuildAsync(
        Guid actorId,
        bool canViewAll,
        Guid id,
        CancellationToken cancellationToken)
    {
        var report = await db.CommercialReports.SingleOrDefaultAsync(r => r.Id == id, cancellationToken);
        if (report is null) return null;
        if (!canViewAll && report.OwnerUserId != actorId)
            throw new UnauthorizedAccessException("Você só pode reconstruir relatórios da sua própria autoria.");

        var draft = await BuildDraftAsync(
            actorId,
            canViewAll,
            new DraftCommercialReportRequest(report.Kind, report.ReportDate, report.PeriodEnd),
            cancellationToken);

        var now = DateTimeOffset.UtcNow;
        report.Content = draft.Content;
        report.UpdatedAt = now;
        db.CommercialReportRevisions.Add(new CommercialReportRevision
        {
            ReportId = report.Id,
            OwnerUserId = actorId,
            SavedAt = now,
            Snapshot = draft.Content
        });

        await db.SaveChangesAsync(cancellationToken);
        return await GetAsync(actorId, canViewAll, report.Id, cancellationToken);
    }

    public async Task<bool> ArchiveAsync(
        Guid actorId,
        bool canViewAll,
        Guid id,
        CancellationToken cancellationToken)
    {
        var report = await db.CommercialReports.SingleOrDefaultAsync(r => r.Id == id, cancellationToken);
        if (report is null) return false;
        if (!canViewAll && report.OwnerUserId != actorId)
            throw new UnauthorizedAccessException("Você só pode arquivar relatórios da sua própria autoria.");

        report.ArchivedAt = DateTimeOffset.UtcNow;
        report.UpdatedAt = DateTimeOffset.UtcNow;
        await db.SaveChangesAsync(cancellationToken);
        return true;
    }

    public async Task<(byte[] Bytes, string FileName)?> ExportAsync(
        Guid actorId,
        bool canViewAll,
        Guid id,
        string format,
        CancellationToken cancellationToken)
    {
        var report = await db.CommercialReports.AsNoTracking()
            .SingleOrDefaultAsync(r => r.Id == id, cancellationToken);
        if (report is null) return null;
        if (!canViewAll && report.OwnerUserId != actorId)
            throw new UnauthorizedAccessException("Você só pode exportar relatórios da sua própria autoria.");

        var slug = $"{report.Kind.ToLowerInvariant()}-report-{report.ReportDate:yyyy-MM-dd}";
        return format switch
        {
            "pdf" => (CommercialReportExportRenderer.RenderPdf(report), $"{slug}.pdf"),
            "docx" => (CommercialReportExportRenderer.RenderDocx(report), $"{slug}.docx"),
            _ => throw new CommercialReportValidationException("Formato inválido.")
        };
    }

    private static string NormalizeKind(string kind)
    {
        var match = ValidKinds.FirstOrDefault(k => string.Equals(k, kind.Trim(), StringComparison.OrdinalIgnoreCase));
        if (match is null)
            throw new CommercialReportValidationException("Tipo de relatório inválido. Use Daily, Weekly, Executive, Salesperson ou Visit.");
        return match;
    }

    private static (string Kind, string Title, DateOnly ReportDate, DateOnly? PeriodEnd, string Content, string? PreparedBy, string? Department) Validate(
        SaveCommercialReportRequest request)
    {
        var kind = NormalizeKind(request.Kind ?? "Daily");
        var title = request.Title?.Trim();
        if (string.IsNullOrWhiteSpace(title) || title.Length > 200)
            throw new CommercialReportValidationException("Informe um título com até 200 caracteres.");

        var content = request.Content?.Trim();
        if (string.IsNullOrWhiteSpace(content) || content.Length > 100_000)
            throw new CommercialReportValidationException("Informe o conteúdo do relatório.");

        var reportDate = request.ReportDate ?? DateOnly.FromDateTime(DateTime.UtcNow);
        if (request.PeriodEnd.HasValue && request.PeriodEnd.Value < reportDate)
            throw new CommercialReportValidationException("A data final do período não pode ser anterior à data inicial.");

        var preparedBy = string.IsNullOrWhiteSpace(request.PreparedBy) ? null : request.PreparedBy.Trim();
        var department = string.IsNullOrWhiteSpace(request.Department) ? null : request.Department.Trim();
        return (kind, title, reportDate, request.PeriodEnd, content, preparedBy, department);
    }

    private static CommercialReportDetailView ToDetail(CommercialReport report) => new(
        report.Id,
        report.OwnerUserId,
        report.OwnerUser?.Name ?? string.Empty,
        report.Kind,
        report.Title,
        report.PreparedBy,
        report.Department,
        report.ReportDate,
        report.PeriodEnd,
        report.Content,
        report.ArchivedAt,
        report.CreatedAt,
        report.UpdatedAt,
        report.Revisions
            .OrderByDescending(rev => rev.SavedAt)
            .Select(rev => new CommercialReportRevisionView(
                rev.Id, rev.OwnerUserId, rev.OwnerUser?.Name ?? string.Empty, rev.SavedAt, rev.Snapshot))
            .ToArray());
}

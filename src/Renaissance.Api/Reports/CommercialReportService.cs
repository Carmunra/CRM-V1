using System.Globalization;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Renaissance.Api.Company;
using Renaissance.Api.Data;

namespace Renaissance.Api.Reports;

public sealed record DraftCommercialReportRequest(
    string? Kind,
    DateOnly? ReportDate = null,
    DateOnly? PeriodEnd = null,
    string? Country = null);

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
    int CompaniesCount,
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

public sealed class CommercialReportService(CrmDbContext db, BrandResolver? brandResolver = null)
{
    private static readonly string[] ValidKinds = ["Daily", "Weekly", "Tasks", "Executive", "Salesperson", "Visit"];
    private static readonly JsonSerializerOptions JsonOpts = new(JsonSerializerDefaults.Web);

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
            CountCompaniesInContent(r.Content),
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
        DateOnly periodStart = reportDate;
        DateOnly periodEnd = request.PeriodEnd ?? reportDate;

        if (kind == "Weekly" && request.PeriodEnd is null)
        {
            var dow = (int)reportDate.DayOfWeek;
            var offsetToMonday = dow == 0 ? -6 : -(dow - 1);
            periodStart = reportDate.AddDays(offsetToMonday);
            periodEnd = periodStart.AddDays(6);
        }

        if (periodEnd < periodStart)
            throw new CommercialReportValidationException("A data final do período não pode ser anterior à data inicial.");

        var user = await db.Users.AsNoTracking().SingleAsync(u => u.Id == actorId, cancellationToken);
        var settings = await db.SellerSettings.AsNoTracking().SingleOrDefaultAsync(s => s.UserId == actorId, cancellationToken);
        var preparedBy = settings?.DisplayName ?? user.Name;
        var department = string.IsNullOrWhiteSpace(settings?.Department) ? "Business Development / Sales" : settings.Department!;

        var scopeAll = canViewAll;

        if (kind == "Visit")
        {
            return await BuildVisitDraftAsync(actorId, scopeAll, reportDate, request.Country, preparedBy, department, cancellationToken);
        }

        if (kind == "Tasks")
        {
            return await BuildTasksDraftAsync(actorId, scopeAll, reportDate, preparedBy, department, cancellationToken);
        }

        if (kind == "Weekly")
        {
            return await BuildWeeklyDraftAsync(actorId, scopeAll, periodStart, periodEnd, preparedBy, department, cancellationToken);
        }

        return await BuildDailyDraftAsync(actorId, scopeAll, kind, reportDate, preparedBy, department, cancellationToken);
    }

    private async Task<CommercialReportDraftView> BuildDailyDraftAsync(
        Guid actorId,
        bool scopeAll,
        string kind,
        DateOnly reportDate,
        string preparedBy,
        string department,
        CancellationToken cancellationToken)
    {
        var interactionsQuery = db.ClientInteractions.AsNoTracking()
            .Include(i => i.Client)
            .Where(i => i.ContactDate == reportDate);
        if (!scopeAll)
            interactionsQuery = interactionsQuery.Where(i => i.UserId == actorId);

        var interactions = await interactionsQuery
            .OrderBy(i => i.Client != null ? i.Client.Country : string.Empty)
            .ThenBy(i => i.Client != null ? i.Client.CompanyName : string.Empty)
            .ThenBy(i => i.CreatedAt)
            .ToListAsync(cancellationToken);

        var sections = interactions
            .Where(i => i.Client is not null)
            .GroupBy(i => string.IsNullOrWhiteSpace(i.Client!.Country) ? "Other" : i.Client!.Country!.Trim())
            .OrderBy(g => g.Key)
            .Select(countryGroup => new
            {
                country = countryGroup.Key,
                entries = countryGroup
                    .GroupBy(i => i.ClientId)
                    .OrderBy(cg => cg.First().Client!.CompanyName)
                    .Select(cg =>
                    {
                        var c = cg.First().Client!;
                        var handle = ExtractHandle(c.Instagram);
                        var followersStr = c.InstagramFollowers > 0 ? FormatFollowers(c.InstagramFollowers) : string.Empty;
                        var social = string.Join(" · ", new[] { handle, followersStr }.Where(x => !string.IsNullOrWhiteSpace(x)));
                        var nextText = c.NextContactDate.HasValue
                            ? $"{c.NextContactDate.Value.ToString("MM/dd", CultureInfo.InvariantCulture)} - {c.NextAction ?? "Follow up"}"
                            : (c.NextAction ?? string.Empty);

                        return new
                        {
                            company = c.CompanyName,
                            category = c.SupplierType?.ToString() ?? string.Empty,
                            social,
                            theirProducts = c.ProductsWorked ?? string.Empty,
                            label = "Next:",
                            labelText = nextText,
                            body = string.Join("\n\n", cg.Select(x => $"{x.ContactDate.ToString("MM/dd", CultureInfo.InvariantCulture)} - {x.Notes}"))
                        };
                    }).ToArray()
            }).ToArray();

        var upcomingQuery = db.Clients.AsNoTracking()
            .Where(c => c.ArchivedAt == null && c.NextContactDate != null &&
                        c.NextContactDate >= reportDate && c.NextContactDate <= reportDate.AddDays(7));
        if (!scopeAll)
            upcomingQuery = upcomingQuery.Where(c => c.ResponsibleUserId == actorId);
        var upcoming = await upcomingQuery
            .OrderBy(c => c.NextContactDate).ThenBy(c => c.Priority).ThenBy(c => c.CompanyName)
            .Take(20)
            .ToListAsync(cancellationToken);

        var scheduledLines = upcoming.Select(c =>
            $"{c.NextContactDate!.Value.ToString("MM/dd/yy", CultureInfo.InvariantCulture)} - {c.CompanyName.ToUpperInvariant()}: {c.NextAction ?? "Follow-up comercial"}");

        var generalLines = interactions.Count > 0
            ? interactions.Select(i => $"{i.ContactDate.ToString("MM/dd/yy", CultureInfo.InvariantCulture)} - {(i.Client?.CompanyName ?? "CLIENT").ToUpperInvariant()}: {i.Notes}")
            : scheduledLines.Take(3);

        var payload = new
        {
            sections,
            generalActivities = string.Join("\n", generalLines),
            scheduledMeetings = string.Join("\n", scheduledLines),
            improvementPoints = string.Empty,
            assistanceNeeded = string.Empty
        };

        var ordinal = OrdinalDay(reportDate.Day);
        var monthUpper = reportDate.ToString("MMMM", CultureInfo.InvariantCulture).ToUpperInvariant();
        var title = kind == "Daily"
            ? $"{ordinal} {monthUpper} REPORT"
            : $"{kind} Report — {reportDate:yyyy-MM-dd}";

        return new CommercialReportDraftView(
            kind, title, reportDate, null, preparedBy, department,
            JsonSerializer.Serialize(payload, JsonOpts));
    }

    private async Task<CommercialReportDraftView> BuildTasksDraftAsync(
        Guid actorId,
        bool scopeAll,
        DateOnly reportDate,
        string preparedBy,
        string department,
        CancellationToken cancellationToken)
    {
        var clientsQuery = db.Clients.AsNoTracking()
            .Where(c => c.ArchivedAt == null && c.NextContactDate != null && c.NextContactDate <= reportDate);
        if (!scopeAll)
            clientsQuery = clientsQuery.Where(c => c.ResponsibleUserId == actorId);

        var dueClients = await clientsQuery
            .OrderBy(c => c.NextContactDate).ThenBy(c => c.Priority).ThenBy(c => c.CompanyName)
            .ToListAsync(cancellationToken);

        var tasks = dueClients.Select(c => new
        {
            company = c.CompanyName,
            country = c.Country ?? string.Empty,
            due = c.NextContactDate!.Value.ToString("MM/dd", CultureInfo.InvariantCulture),
            action = c.NextAction ?? "Follow-up comercial"
        }).ToArray();

        var activitiesAndMeetings = string.Join("\n\n", dueClients
            .Where(c => !string.IsNullOrWhiteSpace(c.NextAction))
            .Take(10)
            .Select(c => $"{c.NextContactDate!.Value.ToString("MM/dd/yy", CultureInfo.InvariantCulture)} - {c.CompanyName.ToUpperInvariant()}: {c.NextAction}"));

        var payload = new
        {
            tasksDate = reportDate.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
            tasks,
            activitiesAndMeetings,
            agenda = string.Empty,
            sections = Array.Empty<object>()
        };

        var title = $"Daily Task Report ({reportDate.ToString("MM/dd/yy", CultureInfo.InvariantCulture)})";
        return new CommercialReportDraftView(
            "Tasks", title, reportDate, null, preparedBy, department,
            JsonSerializer.Serialize(payload, JsonOpts));
    }

    private async Task<CommercialReportDraftView> BuildWeeklyDraftAsync(
        Guid actorId,
        bool scopeAll,
        DateOnly periodStart,
        DateOnly periodEnd,
        string preparedBy,
        string department,
        CancellationToken cancellationToken)
    {
        var interactionsQuery = db.ClientInteractions.AsNoTracking()
            .Include(i => i.Client)
            .Where(i => i.ContactDate >= periodStart && i.ContactDate <= periodEnd);
        if (!scopeAll)
            interactionsQuery = interactionsQuery.Where(i => i.UserId == actorId);

        var interactions = await interactionsQuery
            .OrderBy(i => i.ContactDate).ThenBy(i => i.CreatedAt)
            .ToListAsync(cancellationToken);

        var sections = interactions
            .Where(i => i.Client is not null)
            .GroupBy(i => string.IsNullOrWhiteSpace(i.Client!.Country) ? "Other" : i.Client!.Country!.Trim())
            .OrderBy(g => g.Key)
            .Select(countryGroup => new
            {
                country = countryGroup.Key,
                entries = countryGroup
                    .GroupBy(i => i.ClientId)
                    .OrderBy(cg => cg.First().Client!.CompanyName)
                    .Select(cg =>
                    {
                        var c = cg.First().Client!;
                        var itemLines = new List<string>();
                        if (!string.IsNullOrWhiteSpace(c.OfferedProducts))
                        {
                            itemLines.Add(c.OfferedProducts.Trim());
                            itemLines.Add(string.Empty);
                        }
                        itemLines.Add($"Telephone: {c.ContactPhone}");
                        itemLines.Add($"Email: {(string.IsNullOrWhiteSpace(c.ContactEmail) ? "—" : c.ContactEmail)}");
                        if (!string.IsNullOrWhiteSpace(c.ProductsWorked))
                        {
                            itemLines.Add(string.Empty);
                            itemLines.Add("Products they already have");
                            foreach (var pl in c.ProductsWorked.Replace("\r\n", "\n").Split('\n', StringSplitOptions.RemoveEmptyEntries))
                            {
                                var trimmed = pl.Trim();
                                itemLines.Add(trimmed.StartsWith('-') ? trimmed : $"- {trimmed}");
                            }
                        }

                        var situation = string.Join("\n\n", cg.Select(x =>
                            $"{x.ContactDate.ToString("MM/dd", CultureInfo.InvariantCulture)} - {x.Notes}"));

                        var plan = c.NextContactDate.HasValue
                            ? $"{c.NextContactDate.Value.ToString("MM/dd", CultureInfo.InvariantCulture)} - {c.NextAction ?? "Follow up"}"
                            : (c.NextAction ?? string.Empty);

                        var etcLines = new List<string>();
                        if (!string.IsNullOrWhiteSpace(c.Website)) etcLines.Add(c.Website.Trim());
                        if (!string.IsNullOrWhiteSpace(c.Instagram))
                        {
                            var ig = c.Instagram.Trim();
                            etcLines.Add(ig);
                        }
                        if (c.InstagramFollowers > 0)
                        {
                            etcLines.Add(FormatFollowers(c.InstagramFollowers));
                        }

                        return new
                        {
                            company = c.CompanyName,
                            category = c.SupplierType?.ToString() ?? string.Empty,
                            item = string.Join("\n", itemLines),
                            situation,
                            plan,
                            etc = string.Join("\n", etcLines)
                        };
                    }).ToArray()
            }).ToArray();

        var payload = new { sections };
        var startLabel = periodStart.ToString("MMM d", CultureInfo.InvariantCulture);
        var endLabel = periodStart.Month == periodEnd.Month
            ? periodEnd.ToString("d, yyyy", CultureInfo.InvariantCulture)
            : periodEnd.ToString("MMM d, yyyy", CultureInfo.InvariantCulture);
        var title = $"Weekly Report ({startLabel}–{endLabel})";

        return new CommercialReportDraftView(
            "Weekly", title, periodStart, periodEnd, preparedBy, department,
            JsonSerializer.Serialize(payload, JsonOpts));
    }

    private async Task<CommercialReportDraftView> BuildVisitDraftAsync(
        Guid actorId,
        bool scopeAll,
        DateOnly reportDate,
        string? country,
        string preparedBy,
        string department,
        CancellationToken cancellationToken)
    {
        var targetCountry = country?.Trim();
        if (string.IsNullOrWhiteSpace(targetCountry))
            throw new CommercialReportValidationException("Selecione um país para gerar o relatório de visita.");

        var clientsQuery = db.Clients.AsNoTracking()
            .Where(c => c.ArchivedAt == null && c.Country != null && c.Country.ToLower() == targetCountry.ToLower());
        if (!scopeAll)
            clientsQuery = clientsQuery.Where(c => c.ResponsibleUserId == actorId);

        var clients = await clientsQuery
            .OrderBy(c => c.Priority).ThenBy(c => c.CompanyName)
            .ToListAsync(cancellationToken);

        var clientIds = clients.Select(c => c.Id).ToArray();
        var latestInteractions = await db.ClientInteractions.AsNoTracking()
            .Where(i => clientIds.Contains(i.ClientId))
            .OrderByDescending(i => i.ContactDate).ThenByDescending(i => i.CreatedAt)
            .ToListAsync(cancellationToken);
        var lastByClient = latestInteractions
            .GroupBy(i => i.ClientId)
            .ToDictionary(g => g.Key, g => g.First());

        var rows = clients.Select(c =>
        {
            lastByClient.TryGetValue(c.Id, out var last);
            return new
            {
                customerId = c.Id,
                company = c.CompanyName,
                country = c.Country ?? targetCountry,
                category = c.SupplierType?.ToString() ?? string.Empty,
                phone = c.ContactPhone,
                instagram = c.Instagram ?? string.Empty,
                followers = c.InstagramFollowers > 0 ? FormatFollowers(c.InstagramFollowers) : string.Empty,
                theirProducts = c.ProductsWorked ?? string.Empty,
                offeredProducts = c.OfferedProducts ?? string.Empty,
                lastContact = last is null ? string.Empty : $"{last.ContactDate.ToString("dd/MM/yyyy", CultureInfo.InvariantCulture)} — {last.Notes}",
                observations = c.Notes ?? string.Empty
            };
        }).ToArray();

        var payload = new
        {
            country = targetCountry,
            rows,
            sections = Array.Empty<object>()
        };

        var title = $"{targetCountry} Visit — Meeting Shortlist";
        return new CommercialReportDraftView(
            "Visit", title, reportDate, null, preparedBy, department,
            JsonSerializer.Serialize(payload, JsonOpts));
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
            Department = validated.Department ?? "Business Development / Sales",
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

        string? visitCountry = null;
        if (report.Kind == "Visit")
        {
            try
            {
                using var doc = JsonDocument.Parse(report.Content);
                if (doc.RootElement.TryGetProperty("country", out var cEl))
                    visitCountry = cEl.GetString();
            }
            catch { }
        }

        var draft = await BuildDraftAsync(
            actorId,
            canViewAll,
            new DraftCommercialReportRequest(report.Kind, report.ReportDate, report.PeriodEnd, visitCountry),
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

        var brandName = brandResolver is null
            ? BrandResolver.DefaultBrandName
            : (await brandResolver.ResolveAsync(cancellationToken)).BrandName;

        var slug = $"{report.Kind.ToLowerInvariant()}-report-{report.ReportDate:yyyy-MM-dd}";
        return format switch
        {
            "pdf" => (CommercialReportExportRenderer.RenderPdf(report, brandName), $"{slug}.pdf"),
            "docx" => (CommercialReportExportRenderer.RenderDocx(report), $"{slug}.docx"),
            _ => throw new CommercialReportValidationException("Formato inválido.")
        };
    }

    private static string NormalizeKind(string kind)
    {
        var match = ValidKinds.FirstOrDefault(k => string.Equals(k, kind.Trim(), StringComparison.OrdinalIgnoreCase));
        if (match is null)
            throw new CommercialReportValidationException("Tipo de relatório inválido. Use Daily, Weekly, Tasks, Executive, Salesperson ou Visit.");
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
        if (string.IsNullOrWhiteSpace(content) || content.Length > 500_000)
            throw new CommercialReportValidationException("Informe o conteúdo do relatório.");

        var reportDate = request.ReportDate ?? DateOnly.FromDateTime(DateTime.UtcNow);
        if (request.PeriodEnd.HasValue && request.PeriodEnd.Value < reportDate)
            throw new CommercialReportValidationException("A data final do período não pode ser anterior à data inicial.");

        var preparedBy = string.IsNullOrWhiteSpace(request.PreparedBy) ? null : request.PreparedBy.Trim();
        var department = string.IsNullOrWhiteSpace(request.Department) ? null : request.Department.Trim();
        return (kind, title, reportDate, request.PeriodEnd, content, preparedBy, department);
    }

    private static int CountCompaniesInContent(string content)
    {
        try
        {
            using var doc = JsonDocument.Parse(content);
            var root = doc.RootElement;
            var count = 0;
            if (root.TryGetProperty("sections", out var secs) && secs.ValueKind == JsonValueKind.Array)
            {
                foreach (var sec in secs.EnumerateArray())
                {
                    if (sec.TryGetProperty("entries", out var entries) && entries.ValueKind == JsonValueKind.Array)
                        count += entries.GetArrayLength();
                }
            }
            if (root.TryGetProperty("rows", out var rows) && rows.ValueKind == JsonValueKind.Array)
                count += rows.GetArrayLength();
            if (root.TryGetProperty("tasks", out var tasks) && tasks.ValueKind == JsonValueKind.Array)
                count += tasks.GetArrayLength();
            return count;
        }
        catch
        {
            return 0;
        }
    }

    private static string OrdinalDay(int day) => day switch
    {
        1 or 21 or 31 => $"{day}ST",
        2 or 22 => $"{day}ND",
        3 or 23 => $"{day}RD",
        _ => $"{day}TH"
    };

    private static string FormatFollowers(long count) =>
        count >= 1000 ? $"{(count / 1000.0).ToString("0.#", CultureInfo.InvariantCulture)}k followers" : $"{count} followers";

    private static string ExtractHandle(string? instagram)
    {
        if (string.IsNullOrWhiteSpace(instagram)) return string.Empty;
        var s = instagram.Trim();
        if (s.StartsWith('@')) return s;
        var idx = s.IndexOf("instagram.com/", StringComparison.OrdinalIgnoreCase);
        if (idx >= 0)
        {
            var rest = s[(idx + "instagram.com/".Length)..].Trim('/');
            return string.IsNullOrWhiteSpace(rest) ? string.Empty : $"@{rest}";
        }
        return s;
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

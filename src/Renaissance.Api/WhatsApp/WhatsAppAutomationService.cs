using System.Globalization;
using System.Text;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Renaissance.Api.Company;
using Renaissance.Api.Data;
using Renaissance.Api.Proposals;

namespace Renaissance.Api.WhatsApp;

public sealed record SaveWhatsAppSettingsRequest(
    bool Enabled,
    string? TargetPhone,
    bool SendOnOrderCreated,
    bool SendDailyDigest,
    int DailyDigestHour,
    int DailyDigestMinute,
    string? TimeZoneId = null);

public sealed record WhatsAppSettingsView(
    bool Enabled,
    string? TargetPhone,
    bool SendOnOrderCreated,
    bool SendDailyDigest,
    int DailyDigestHour,
    int DailyDigestMinute,
    string TimeZoneId,
    DateOnly? LastDigestSentDate,
    bool GatewayConfigured,
    string InstanceName);

public sealed record CreateSalesOrderRequest(string? Notes = null);

public sealed record SalesOrderView(
    Guid Id,
    string OrderNumber,
    Guid OpportunityId,
    Guid ProposalVersionId,
    Guid ClientId,
    string ClientName,
    string? Country,
    Guid ResponsibleUserId,
    string ResponsibleUserName,
    decimal Total,
    string Currency,
    string? Notes,
    DateTimeOffset? WhatsAppSentAt,
    string? WhatsAppStatus,
    DateTimeOffset CreatedAt,
    string PaymentStatus = "Pending",
    DateTimeOffset? PaymentConfirmedAt = null,
    string? PaymentReference = null);

public sealed record DigestDispatchResult(
    bool Sent,
    int OverdueCount,
    int TodayCount,
    string Message,
    string Preview);

public sealed class WhatsAppValidationException(string message) : Exception(message);

public sealed class WhatsAppAutomationService(CrmDbContext db, IWhatsAppGateway gateway, BrandResolver brandResolver)
{
    private static readonly JsonSerializerOptions SnapshotJsonOptions = new(JsonSerializerDefaults.Web);
    private static readonly CultureInfo UsdCulture = CultureInfo.GetCultureInfo("en-US");

    public async Task<WhatsAppSettingsView> GetSettingsAsync(CancellationToken cancellationToken)
    {
        var cfg = await db.WhatsAppSettings.AsNoTracking().OrderBy(x => x.Id).FirstOrDefaultAsync(cancellationToken);
        return ToView(cfg);
    }

    public async Task<WhatsAppSettingsView> SaveSettingsAsync(
        Guid actorId,
        SaveWhatsAppSettingsRequest request,
        CancellationToken cancellationToken)
    {
        if (request.DailyDigestHour is < 0 or > 23)
            throw new WhatsAppValidationException("A hora do resumo diário deve estar entre 0 e 23.");
        if (request.DailyDigestMinute is < 0 or > 59)
            throw new WhatsAppValidationException("O minuto do resumo diário deve estar entre 0 e 59.");

        var digits = NormalizePhoneDigits(request.TargetPhone);
        if (request.Enabled && string.IsNullOrEmpty(digits))
            throw new WhatsAppValidationException("Informe o número do WhatsApp de destino com DDI + DDD (ex.: 5511999999999).");
        if (!string.IsNullOrEmpty(digits) && (digits.Length < 10 || digits.Length > 15))
            throw new WhatsAppValidationException("O telefone do WhatsApp deve ter entre 10 e 15 dígitos (DDI + DDD + número).");

        var tz = string.IsNullOrWhiteSpace(request.TimeZoneId) ? "America/Sao_Paulo" : request.TimeZoneId.Trim();
        if (tz.Length > 80)
            throw new WhatsAppValidationException("Fuso horário inválido.");

        var cfg = await db.WhatsAppSettings.OrderBy(x => x.Id).FirstOrDefaultAsync(cancellationToken);
        if (cfg is null)
        {
            cfg = new WhatsAppSettings();
            db.WhatsAppSettings.Add(cfg);
        }

        cfg.Enabled = request.Enabled;
        cfg.TargetPhone = string.IsNullOrEmpty(digits) ? null : digits;
        cfg.SendOnOrderCreated = request.SendOnOrderCreated;
        cfg.SendDailyDigest = request.SendDailyDigest;
        cfg.DailyDigestHour = request.DailyDigestHour;
        cfg.DailyDigestMinute = request.DailyDigestMinute;
        cfg.TimeZoneId = tz;
        cfg.UpdatedAt = DateTimeOffset.UtcNow;

        db.AuditLogs.Add(new AuditLog
        {
            UserId = actorId,
            Entity = "configuracao_whatsapp",
            EntityId = cfg.Id,
            Action = "atualizado",
            NewData = JsonDocument.Parse(JsonSerializer.Serialize(new
            {
                cfg.Enabled,
                cfg.TargetPhone,
                cfg.SendOnOrderCreated,
                cfg.SendDailyDigest,
                cfg.DailyDigestHour,
                cfg.DailyDigestMinute,
                cfg.TimeZoneId
            }, SnapshotJsonOptions))
        });

        await db.SaveChangesAsync(cancellationToken);
        return ToView(cfg);
    }

    public async Task<IReadOnlyList<SalesOrderView>> ListOrdersAsync(
        Guid actorId,
        bool canViewAll,
        CancellationToken cancellationToken)
    {
        var query = db.SalesOrders.AsNoTracking()
            .Include(o => o.Client)
            .Include(o => o.ResponsibleUser)
            .AsQueryable();

        if (!canViewAll)
            query = query.Where(o => o.ResponsibleUserId == actorId);

        var rows = await query
            .OrderByDescending(o => o.CreatedAt)
            .Take(200)
            .ToListAsync(cancellationToken);

        return rows.Select(ToOrderView).ToArray();
    }

    public async Task<SalesOrderView?> CreateOrderFromProposalVersionAsync(
        Guid proposalVersionId,
        Guid actorId,
        bool canViewAll,
        string? notes,
        CancellationToken cancellationToken)
    {
        var version = await db.ProposalVersions.AsNoTracking()
            .SingleOrDefaultAsync(v => v.Id == proposalVersionId, cancellationToken);
        if (version is null) return null;

        var proposal = await db.Proposals.AsNoTracking()
            .SingleAsync(p => p.Id == version.ProposalId, cancellationToken);
        if (!canViewAll && proposal.ResponsibleUserId != actorId)
            throw new UnauthorizedAccessException("Você só pode gerar pedidos das propostas da sua carteira.");

        var opportunity = await db.Opportunities
            .Include(o => o.Client)
            .Include(o => o.ResponsibleUser)
            .SingleAsync(o => o.Id == proposal.OpportunityId, cancellationToken);

        var normalizedNotes = string.IsNullOrWhiteSpace(notes) ? null : notes.Trim();
        if (normalizedNotes?.Length > 1000)
            throw new WhatsAppValidationException("As observações do pedido devem ter até 1000 caracteres.");

        var now = DateTimeOffset.UtcNow;
        var datePrefix = $"PED-{now:yyyyMMdd}-";
        var todayCount = await db.SalesOrders.AsNoTracking()
            .CountAsync(o => o.OrderNumber.StartsWith(datePrefix), cancellationToken);
        var orderNumber = $"{datePrefix}{todayCount + 1:D4}";
        while (await db.SalesOrders.AsNoTracking().AnyAsync(o => o.OrderNumber == orderNumber, cancellationToken))
        {
            todayCount++;
            orderNumber = $"{datePrefix}{todayCount + 1:D4}";
        }

        var order = new SalesOrder
        {
            OrderNumber = orderNumber,
            OpportunityId = opportunity.Id,
            ProposalVersionId = version.Id,
            ClientId = opportunity.ClientId,
            ResponsibleUserId = opportunity.ResponsibleUserId,
            Total = version.Total,
            Currency = version.Currency,
            Notes = normalizedNotes,
            CreatedByUserId = actorId,
            CreatedAt = now
        };

        db.SalesOrders.Add(order);
        db.AuditLogs.Add(new AuditLog
        {
            UserId = actorId,
            Entity = "pedido",
            EntityId = order.Id,
            Action = "criado",
            NewData = JsonDocument.Parse(JsonSerializer.Serialize(new
            {
                order.OrderNumber,
                order.ProposalVersionId,
                order.OpportunityId,
                order.ClientId,
                order.Total,
                order.Currency
            }, SnapshotJsonOptions))
        });
        await db.SaveChangesAsync(cancellationToken);

        var cfg = await db.WhatsAppSettings.AsNoTracking().OrderBy(x => x.Id).FirstOrDefaultAsync(cancellationToken);
        if (cfg is { Enabled: true, SendOnOrderCreated: true } && !string.IsNullOrWhiteSpace(cfg.TargetPhone))
        {
            await DispatchOrderToWhatsAppAsync(order, version, cfg.TargetPhone, cancellationToken);
        }
        else
        {
            order.WhatsAppStatus = "WhatsApp não configurado ou envio automático desativado.";
            await db.SaveChangesAsync(cancellationToken);
        }

        order.Client = opportunity.Client;
        order.ResponsibleUser = opportunity.ResponsibleUser;
        return ToOrderView(order);
    }

    public async Task<SalesOrderView?> ResendOrderWhatsAppAsync(
        Guid orderId,
        Guid actorId,
        bool canViewAll,
        CancellationToken cancellationToken)
    {
        var order = await db.SalesOrders
            .Include(o => o.Client)
            .Include(o => o.ResponsibleUser)
            .SingleOrDefaultAsync(o => o.Id == orderId, cancellationToken);
        if (order is null) return null;

        if (!canViewAll && order.ResponsibleUserId != actorId)
            throw new UnauthorizedAccessException("Você só pode reenviar pedidos da sua carteira.");

        var cfg = await db.WhatsAppSettings.AsNoTracking().OrderBy(x => x.Id).FirstOrDefaultAsync(cancellationToken);
        if (cfg is null || string.IsNullOrWhiteSpace(cfg.TargetPhone))
            throw new WhatsAppValidationException("Configure o número de WhatsApp de destino na aba WhatsApp & Automação antes de enviar.");

        var version = await db.ProposalVersions.AsNoTracking()
            .SingleAsync(v => v.Id == order.ProposalVersionId, cancellationToken);

        await DispatchOrderToWhatsAppAsync(order, version, cfg.TargetPhone, cancellationToken);
        return ToOrderView(order);
    }

    public async Task<WhatsAppDeliveryResult> SendTestMessageAsync(CancellationToken cancellationToken)
    {
        var cfg = await db.WhatsAppSettings.AsNoTracking().OrderBy(x => x.Id).FirstOrDefaultAsync(cancellationToken);
        if (cfg is null || string.IsNullOrWhiteSpace(cfg.TargetPhone))
            throw new WhatsAppValidationException("Salve um número de WhatsApp de destino antes de enviar o teste.");

        var brand = await brandResolver.ResolveAsync(cancellationToken);
        var localNow = GetLocalNow(cfg.TimeZoneId);
        var text = $"✅ *Teste de conexão — {brand.BrandName} CRM*\n\n" +
                   $"WhatsApp integrado com sucesso em {localNow:dd/MM/yyyy HH:mm}!\n" +
                   $"• Pedidos automáticos (descrição + PDF): {(cfg.SendOnOrderCreated ? "Ativo" : "Desativado")}\n" +
                   $"• Resumo diário de prospects ({cfg.DailyDigestHour:D2}:{cfg.DailyDigestMinute:D2}): {(cfg.SendDailyDigest ? "Ativo" : "Desativado")}";

        return await gateway.SendTextAsync(cfg.TargetPhone, text, cancellationToken);
    }

    public async Task<DigestDispatchResult> SendDailyDigestNowAsync(
        bool markAsSentToday,
        CancellationToken cancellationToken)
    {
        var cfg = await db.WhatsAppSettings.OrderBy(x => x.Id).FirstOrDefaultAsync(cancellationToken);
        var tz = cfg?.TimeZoneId ?? "America/Sao_Paulo";
        var today = DateOnly.FromDateTime(GetLocalNow(tz).DateTime);

        var (preview, overdueCount, todayCount) = await BuildDailyProspectsDigestAsync(today, cancellationToken);

        if (cfg is null || string.IsNullOrWhiteSpace(cfg.TargetPhone))
            throw new WhatsAppValidationException("Configure o número de WhatsApp de destino antes de disparar o resumo diário.");

        var sendResult = await gateway.SendTextAsync(cfg.TargetPhone, preview, cancellationToken);
        if (sendResult.Succeeded && markAsSentToday)
        {
            cfg.LastDigestSentDate = today;
            cfg.UpdatedAt = DateTimeOffset.UtcNow;
            await db.SaveChangesAsync(cancellationToken);
        }

        return new DigestDispatchResult(sendResult.Succeeded, overdueCount, todayCount, sendResult.Message, preview);
    }

    public async Task<(string Text, int OverdueCount, int TodayCount)> BuildDailyProspectsDigestAsync(
        DateOnly today,
        CancellationToken cancellationToken)
    {
        var clients = await db.Clients.AsNoTracking()
            .Include(c => c.ResponsibleUser)
            .Where(c => c.NextContactDate != null && c.NextContactDate <= today)
            .ToListAsync(cancellationToken);

        var openOpps = await db.Opportunities.AsNoTracking()
            .Include(o => o.Client)
            .Include(o => o.ResponsibleUser)
            .Where(o => o.Stage != OpportunityStage.Won && o.Stage != OpportunityStage.Closed &&
                        o.FollowUpDate != null && o.FollowUpDate <= today)
            .ToListAsync(cancellationToken);

        var combined = new Dictionary<Guid, (string Priority, string Company, string? Country, string Phone, string Owner, DateOnly DueDate, string? NextAction)>();
        foreach (var c in clients)
        {
            combined[c.Id] = (
                c.Priority,
                c.CompanyName,
                c.Country,
                c.ContactPhone,
                c.ResponsibleUser?.Name ?? "—",
                c.NextContactDate!.Value,
                c.NextAction);
        }
        foreach (var o in openOpps)
        {
            if (combined.ContainsKey(o.ClientId) || o.Client is null) continue;
            combined[o.ClientId] = (
                o.Client.Priority,
                o.Client.CompanyName,
                o.DestinationCountry ?? o.Client.Country,
                o.Client.ContactPhone,
                o.ResponsibleUser?.Name ?? "—",
                o.FollowUpDate!.Value,
                o.Client.NextAction ?? o.Title);
        }

        var overdue = combined.Values
            .Where(x => x.DueDate < today)
            .OrderBy(x => x.Priority, StringComparer.Ordinal)
            .ThenBy(x => x.DueDate)
            .ToList();
        var dueToday = combined.Values
            .Where(x => x.DueDate == today)
            .OrderBy(x => x.Priority, StringComparer.Ordinal)
            .ThenBy(x => x.Company, StringComparer.OrdinalIgnoreCase)
            .ToList();

        var brand = await brandResolver.ResolveAsync(cancellationToken);
        var sb = new StringBuilder();
        sb.AppendLine($"☀️ *{brand.BrandName.ToUpperInvariant()} CRM — Prospects do Dia ({today:dd/MM/yyyy})*");
        sb.AppendLine();

        if (overdue.Count == 0 && dueToday.Count == 0)
        {
            sb.AppendLine("✅ Nenhum follow-up atrasado ou agendado para hoje. Carteira em dia!");
            return (sb.ToString().TrimEnd(), 0, 0);
        }

        sb.AppendLine($"📊 Resumo: *{overdue.Count} atrasado(s)* · *{dueToday.Count} para hoje*");

        if (overdue.Count > 0)
        {
            sb.AppendLine();
            sb.AppendLine("🔴 *ATRASADOS (Prioridade máxima):*");
            foreach (var item in overdue.Take(20))
            {
                var daysLate = today.DayNumber - item.DueDate.DayNumber;
                var country = string.IsNullOrWhiteSpace(item.Country) ? "" : $" ({item.Country})";
                sb.AppendLine($"• *[{item.Priority}] {item.Company}*{country} — atrasado {daysLate}d ({item.DueDate:dd/MM})");
                sb.AppendLine($"  📞 {item.Phone} · 👤 {item.Owner}");
                if (!string.IsNullOrWhiteSpace(item.NextAction))
                    sb.AppendLine($"  📝 {item.NextAction}");
            }
            if (overdue.Count > 20)
                sb.AppendLine($"  _...e mais {overdue.Count - 20} atrasado(s) no CRM._");
        }

        if (dueToday.Count > 0)
        {
            sb.AppendLine();
            sb.AppendLine("🟡 *AGENDADOS PARA HOJE:*");
            foreach (var item in dueToday.Take(20))
            {
                var country = string.IsNullOrWhiteSpace(item.Country) ? "" : $" ({item.Country})";
                sb.AppendLine($"• *[{item.Priority}] {item.Company}*{country}");
                sb.AppendLine($"  📞 {item.Phone} · 👤 {item.Owner}");
                if (!string.IsNullOrWhiteSpace(item.NextAction))
                    sb.AppendLine($"  📝 {item.NextAction}");
            }
            if (dueToday.Count > 20)
                sb.AppendLine($"  _...e mais {dueToday.Count - 20} agendado(s) no CRM._");
        }

        return (sb.ToString().TrimEnd(), overdue.Count, dueToday.Count);
    }

    public static string BuildOrderWhatsAppSummary(SalesOrder order, ProposalVersionSnapshot snapshot)
    {
        var sb = new StringBuilder();
        sb.AppendLine($"📦 *NOVO PEDIDO GERADO — {order.OrderNumber}*");
        sb.AppendLine();
        sb.AppendLine($"🏢 *Cliente:* {snapshot.Client.CompanyName}");
        if (!string.IsNullOrWhiteSpace(snapshot.Opportunity.DestinationCountry ?? snapshot.Client.Country))
            sb.AppendLine($"🌎 *País:* {snapshot.Opportunity.DestinationCountry ?? snapshot.Client.Country}");
        var contact = string.Join(" · ", new[] { snapshot.Client.ContactName, snapshot.Client.ContactPhone }.Where(v => !string.IsNullOrWhiteSpace(v)));
        if (!string.IsNullOrWhiteSpace(contact))
            sb.AppendLine($"📞 *Contato:* {contact}");
        sb.AppendLine($"💼 *Vendedor:* {snapshot.Opportunity.ResponsibleUserName}");
        sb.AppendLine($"📄 *Proposta:* {snapshot.PublicCode} (v{snapshot.VersionNumber} · {snapshot.Language})");
        sb.AppendLine();
        sb.AppendLine("*Itens do Pedido:*");
        foreach (var item in snapshot.Items)
        {
            sb.AppendLine($"• {item.Quantity}x {item.Description} — {FormatUsd(item.UnitPrice)}/un = *{FormatUsd(item.LineTotal)}*");
        }
        sb.AppendLine();
        sb.AppendLine($"Subtotal: {FormatUsd(snapshot.Subtotal)}");
        if (snapshot.DiscountAmount > 0)
            sb.AppendLine($"Desconto: - {FormatUsd(snapshot.DiscountAmount)}");
        if (snapshot.FreightAmount > 0)
            sb.AppendLine($"Frete: {FormatUsd(snapshot.FreightAmount)}");
        sb.AppendLine($"💰 *TOTAL DO PEDIDO: {FormatUsd(snapshot.Total)} ({snapshot.Currency})*");
        if (snapshot.ValidUntil is { } validUntil)
            sb.AppendLine($"📅 *Validade:* {validUntil:dd/MM/yyyy}");
        if (!string.IsNullOrWhiteSpace(snapshot.CommercialTerms))
            sb.AppendLine($"📋 *Condições:* {snapshot.CommercialTerms}");
        if (!string.IsNullOrWhiteSpace(order.Notes))
            sb.AppendLine($"📝 *Obs. do pedido:* {order.Notes}");
        return sb.ToString().TrimEnd();
    }

    public static DateTimeOffset GetLocalNow(string? timeZoneId)
    {
        var tz = ResolveTimeZone(timeZoneId);
        return TimeZoneInfo.ConvertTime(DateTimeOffset.UtcNow, tz);
    }

    private async Task DispatchOrderToWhatsAppAsync(
        SalesOrder order,
        ProposalVersion version,
        string targetPhone,
        CancellationToken cancellationToken)
    {
        var snapshot = JsonSerializer.Deserialize<ProposalVersionSnapshot>(version.SnapshotJson, SnapshotJsonOptions)
            ?? throw new InvalidOperationException("Snapshot da proposta inválido.");

        var summaryText = BuildOrderWhatsAppSummary(order, snapshot);
        var pdfBytes = ProposalPdfRenderer.Render(snapshot);
        var fileName = $"{order.OrderNumber}.pdf";

        var textResult = await gateway.SendTextAsync(targetPhone, summaryText, cancellationToken);
        if (!textResult.Succeeded)
        {
            order.WhatsAppStatus = Truncate(textResult.Message, 200);
            await db.SaveChangesAsync(cancellationToken);
            return;
        }

        var pdfResult = await gateway.SendPdfDocumentAsync(
            targetPhone,
            pdfBytes,
            fileName,
            $"PDF oficial do pedido {order.OrderNumber} — {snapshot.Client.CompanyName}",
            cancellationToken);

        if (pdfResult.Succeeded)
        {
            order.WhatsAppSentAt = DateTimeOffset.UtcNow;
            order.WhatsAppStatus = "Enviado (descrição + PDF)";
        }
        else
        {
            order.WhatsAppStatus = Truncate($"Descrição enviada; erro no PDF: {pdfResult.Message}", 200);
        }

        await db.SaveChangesAsync(cancellationToken);
    }

    private WhatsAppSettingsView ToView(WhatsAppSettings? cfg) => new(
        Enabled: cfg?.Enabled ?? false,
        TargetPhone: cfg?.TargetPhone,
        SendOnOrderCreated: cfg?.SendOnOrderCreated ?? true,
        SendDailyDigest: cfg?.SendDailyDigest ?? true,
        DailyDigestHour: cfg?.DailyDigestHour ?? 8,
        DailyDigestMinute: cfg?.DailyDigestMinute ?? 30,
        TimeZoneId: cfg?.TimeZoneId ?? "America/Sao_Paulo",
        LastDigestSentDate: cfg?.LastDigestSentDate,
        GatewayConfigured: gateway.IsConfigured,
        InstanceName: gateway.InstanceName);

    private static SalesOrderView ToOrderView(SalesOrder order) => new(
        order.Id,
        order.OrderNumber,
        order.OpportunityId,
        order.ProposalVersionId,
        order.ClientId,
        order.Client?.CompanyName ?? string.Empty,
        order.Client?.Country,
        order.ResponsibleUserId,
        order.ResponsibleUser?.Name ?? string.Empty,
        order.Total,
        order.Currency,
        order.Notes,
        order.WhatsAppSentAt,
        order.WhatsAppStatus,
        order.CreatedAt,
        order.PaymentStatus.ToString(),
        order.PaymentConfirmedAt,
        order.PaymentReference);

    private static string NormalizePhoneDigits(string? raw)
    {
        if (string.IsNullOrWhiteSpace(raw)) return string.Empty;
        var sb = new StringBuilder(raw.Length);
        foreach (var ch in raw)
        {
            if (char.IsAsciiDigit(ch)) sb.Append(ch);
        }
        return sb.ToString();
    }

    private static TimeZoneInfo ResolveTimeZone(string? id)
    {
        var candidates = new[] { id, "America/Sao_Paulo", "E. South America Standard Time" }
            .Where(v => !string.IsNullOrWhiteSpace(v))
            .Distinct(StringComparer.OrdinalIgnoreCase);

        foreach (var candidate in candidates)
        {
            try { return TimeZoneInfo.FindSystemTimeZoneById(candidate!); }
            catch { }
        }
        return TimeZoneInfo.Utc;
    }

    private static string FormatUsd(decimal amount) => amount.ToString("C2", UsdCulture);
    private static string Truncate(string s, int max) => s.Length <= max ? s : s[..max];
}

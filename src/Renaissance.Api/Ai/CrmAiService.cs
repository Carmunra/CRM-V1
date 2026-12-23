using System.Globalization;
using System.Text;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Renaissance.Api.Company;
using Renaissance.Api.Data;

namespace Renaissance.Api.Ai;

public sealed record WeeklyPlanAiRequest(
    string? Company,
    string? Category,
    string? Item,
    string? Situation,
    DateOnly? ReferenceDate = null);

public sealed record DailyClosingAiRequest(
    DateOnly? ReportDate,
    string? GeneralActivities,
    string? ScheduledMeetings,
    string? CountryEntriesSummary);

public sealed record AskAiRequest(string? Question);

public sealed record DailyClosingAiResponse(string ImprovementPoints, string AssistanceNeeded);

public sealed class CrmAiValidationException(string message) : Exception(message);

public sealed class CrmAiService(CrmDbContext db, IGeminiClient gemini, BrandResolver brandResolver)
{
    public object GetStatus() => new
    {
        configured = gemini.IsConfigured,
        model = gemini.Model
    };

    public async Task<string> SuggestWeeklyPlanAsync(WeeklyPlanAiRequest request, CancellationToken cancellationToken)
    {
        var company = request.Company?.Trim();
        var situation = request.Situation?.Trim();
        if (string.IsNullOrWhiteSpace(company) && string.IsNullOrWhiteSpace(situation))
            throw new CrmAiValidationException("Informe ao menos o nome da empresa ou a situação atual para gerar o plano.");

        var refDate = request.ReferenceDate ?? DateOnly.FromDateTime(DateTime.UtcNow);
        var suggestedDue = refDate.AddDays(2).ToString("MM/dd", CultureInfo.InvariantCulture);
        var brand = await brandResolver.ResolveAsync(cancellationToken);

        var systemPrompt = $"""
You are a senior wholesale export sales assistant for {brand.BrandName} ({brand.AiBusinessContext}).
Write ONLY the concise next-step plan for the Weekly Report "PLAN" column in English (matching the company's commercial style).
Format: start with "MM/DD - " followed by 1 to 3 concrete, actionable sentences referencing the contact name, products, pricing/logistics/payment next steps mentioned in Situation/Item.
Do NOT include markdown, bullet points, or extra commentary — output only the plain plan paragraph.
""";

        var userPrompt = $"""
Suggested next follow-up date: {suggestedDue}
Company: {company ?? "Unknown"} ({request.Category ?? "Wholesale"})
Item / Offer / Products:
{request.Item ?? "-"}

Recent Situation:
{situation ?? "No recent contact logged yet."}
""";

        return await gemini.GenerateTextAsync(systemPrompt, userPrompt, cancellationToken);
    }

    public async Task<DailyClosingAiResponse> DraftDailyClosingAsync(
        DailyClosingAiRequest request,
        CancellationToken cancellationToken)
    {
        var refDate = request.ReportDate ?? DateOnly.FromDateTime(DateTime.UtcNow);
        var brand = await brandResolver.ResolveAsync(cancellationToken);

        var systemPrompt = $"""
You are an export sales operations assistant for {brand.BrandName} ({brand.AiBusinessContext}).
Given today's daily prospect report notes, draft two short, practical closing sections in English:
1. "improvementPoints": 1 to 3 concise action points to improve conversion, response speed, or follow-up discipline.
2. "assistanceNeeded": specific internal blockers or requests formatted strictly as:
   1- Responsible / Country / Company / Request / Deadline: DD/MM/YYYY
Return ONLY valid JSON with keys "improvementPoints" and "assistanceNeeded" (string values). No markdown code fences.
""";

        var userPrompt = $"""
Report Date: {refDate:yyyy-MM-dd}
General Activities Completed:
{request.GeneralActivities ?? "(none)"}

Scheduled Meetings:
{request.ScheduledMeetings ?? "(none)"}

Country Contacts:
{request.CountryEntriesSummary ?? "(none)"}
""";

        var raw = await gemini.GenerateTextAsync(systemPrompt, userPrompt, cancellationToken);
        var cleaned = StripCodeFences(raw);
        try
        {
            using var doc = JsonDocument.Parse(cleaned);
            var root = doc.RootElement;
            var imp = root.TryGetProperty("improvementPoints", out var impEl) ? impEl.GetString() ?? string.Empty : string.Empty;
            var ass = root.TryGetProperty("assistanceNeeded", out var assEl) ? assEl.GetString() ?? string.Empty : string.Empty;
            return new DailyClosingAiResponse(imp.Trim(), ass.Trim());
        }
        catch
        {
            return new DailyClosingAiResponse(cleaned, string.Empty);
        }
    }

    public async Task<string> AskAsync(
        Guid actorId,
        bool canViewAll,
        AskAiRequest request,
        CancellationToken cancellationToken)
    {
        var question = request.Question?.Trim();
        if (string.IsNullOrWhiteSpace(question) || question.Length > 2000)
            throw new CrmAiValidationException("Digite uma pergunta com até 2.000 caracteres.");

        // Build compact, RBAC-scoped CRM context
        var clientsQuery = db.Clients.AsNoTracking().Where(c => c.ArchivedAt == null);
        if (!canViewAll) clientsQuery = clientsQuery.Where(c => c.ResponsibleUserId == actorId);

        var totalClients = await clientsQuery.CountAsync(cancellationToken);
        var keywords = question.Split([' ', ',', '.', '?', '!', ':', ';', '\n'], StringSplitOptions.RemoveEmptyEntries)
            .Select(w => w.Trim().ToLowerInvariant())
            .Where(w => w.Length >= 3)
            .Distinct()
            .Take(8)
            .ToArray();

        var allClients = await clientsQuery
            .OrderBy(c => c.Priority).ThenByDescending(c => c.UpdatedAt)
            .Take(120)
            .ToListAsync(cancellationToken);

        var matchedClients = keywords.Length == 0
            ? allClients.Take(10).ToList()
            : allClients
                .Where(c => keywords.Any(k =>
                    c.CompanyName.ToLowerInvariant().Contains(k) ||
                    (c.Country != null && c.Country.ToLowerInvariant().Contains(k)) ||
                    (c.ProductsWorked != null && c.ProductsWorked.ToLowerInvariant().Contains(k)) ||
                    (c.OfferedProducts != null && c.OfferedProducts.ToLowerInvariant().Contains(k))))
                .Take(12)
                .ToList();
        if (matchedClients.Count == 0) matchedClients = allClients.Take(8).ToList();

        var products = await db.CatalogProducts.AsNoTracking()
            .Where(p => p.IsActive)
            .OrderBy(p => p.SortOrder).ThenBy(p => p.Name)
            .Take(85)
            .ToListAsync(cancellationToken);

        var matchedProducts = keywords.Length == 0
            ? products.Take(15).ToList()
            : products.Where(p => keywords.Any(k =>
                p.Name.ToLowerInvariant().Contains(k) ||
                (p.Category != null && p.Category.ToLowerInvariant().Contains(k)) ||
                (p.Presentation != null && p.Presentation.ToLowerInvariant().Contains(k)))).Take(20).ToList();
        if (matchedProducts.Count == 0) matchedProducts = products.Take(15).ToList();

        var ctx = new StringBuilder();
        ctx.AppendLine($"CRM Summary: {totalClients} active clients visible to this user, {products.Count} active catalog products.");
        ctx.AppendLine("\nRelevant Clients:");
        foreach (var c in matchedClients)
        {
            ctx.AppendLine($"- {c.CompanyName} ({c.Country ?? "-"}, {c.Status}, P{c.Priority}, {c.SupplierType?.ToString() ?? "-"}) | Offered: {c.OfferedProducts ?? "-"} | Their products: {Trunc(c.ProductsWorked, 140)} | Next action: {c.NextContactDate?.ToString("yyyy-MM-dd") ?? "-"} {c.NextAction ?? ""}");
        }
        ctx.AppendLine("\nRelevant Catalog Products (USD):");
        foreach (var p in matchedProducts)
        {
            ctx.AppendLine($"- {p.Name} {p.Presentation ?? ""} ({p.Category ?? "-"}): 1st=${p.FirstOffer ?? p.ReferencePrice:0.00}, 2nd=${p.SecondOffer?.ToString("0.00") ?? "-"}, 3rd/Min=${p.SpecialOffer ?? p.MinimumPrice:0.00} | {p.Note ?? ""}");
        }

        var brand = await brandResolver.ResolveAsync(cancellationToken);
        var systemPrompt = $"""
You are the built-in AI assistant for {brand.BrandName} CRM ({brand.AiBusinessContext}).
Answer in the same language as the user's question (Portuguese, English, or Spanish).
Use ONLY the provided CRM context for company/price facts; never invent prices or client commitments. Be concise, practical and commercial.
""";

        return await gemini.GenerateTextAsync(systemPrompt, $"{ctx}\n\nUser question:\n{question}", cancellationToken);
    }

    private static string StripCodeFences(string text)
    {
        var trimmed = text.Trim();
        if (trimmed.StartsWith("```"))
        {
            var firstNl = trimmed.IndexOf('\n');
            if (firstNl > 0) trimmed = trimmed[(firstNl + 1)..];
            if (trimmed.EndsWith("```")) trimmed = trimmed[..^3];
        }
        return trimmed.Trim();
    }

    private static string Trunc(string? s, int max) =>
        string.IsNullOrWhiteSpace(s) ? "-" : (s.Length <= max ? s : s[..max] + "...");
}

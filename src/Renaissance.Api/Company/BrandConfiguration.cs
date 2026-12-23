using Microsoft.EntityFrameworkCore;
using Renaissance.Api.Data;

namespace Renaissance.Api.Company;

public sealed record PublicBrandView(
    string BrandName,
    string ShortName,
    string Tagline,
    string EmailPlaceholder,
    string? LogoUrl);

public sealed record ResolvedBrand(
    string BrandName,
    string ShortName,
    string Tagline,
    string EmailPlaceholder,
    string AiBusinessContext,
    string LegendTitle,
    string WhatsAppInstanceName,
    string? LogoUrl)
{
    public PublicBrandView ToPublicView() => new(
        BrandName,
        ShortName,
        Tagline,
        EmailPlaceholder,
        LogoUrl);
}

public sealed class BrandResolver(IConfiguration configuration, CrmDbContext db)
{
    public const string DefaultBrandName = "Renaissance Bio";
    public const string DefaultShortName = "RENAISSANCE";
    public const string DefaultTagline = "LATAM Wholesale CRM";
    public const string DefaultEmailPlaceholder = "ana@renaissancebio.com";
    public const string DefaultRenaissanceAiContext =
        "Korean aesthetic/medical injectables: toxins, HA fillers, skin boosters, exosomes";
    public const string DefaultGenericAiContext =
        "B2B wholesale cosmetics and aesthetics export";
    public const string DefaultWhatsAppInstanceName = "renaissance-crm";

    public async Task<ResolvedBrand> ResolveAsync(CancellationToken cancellationToken)
    {
        var company = await db.CompanySettings.AsNoTracking()
            .OrderBy(item => item.Id)
            .FirstOrDefaultAsync(cancellationToken);

        return Build(company);
    }

    public ResolvedBrand ResolveFromConfigOnly() => Build(company: null);

    public static string ResolveWhatsAppInstanceName(IConfiguration configuration)
    {
        var explicitInstance = Normalize(configuration["WhatsApp:InstanceName"])
            ?? Normalize(configuration["Branding:WhatsAppInstanceName"]);
        if (explicitInstance is not null)
            return explicitInstance;

        var brandName = Normalize(configuration["Branding:BrandName"]);
        if (brandName is null || string.Equals(brandName, DefaultBrandName, StringComparison.OrdinalIgnoreCase))
            return DefaultWhatsAppInstanceName;

        var slug = Slugify(brandName);
        return string.IsNullOrEmpty(slug) ? DefaultWhatsAppInstanceName : $"{slug}-crm";
    }

    private ResolvedBrand Build(CompanySettings? company)
    {
        var envBrandName = Normalize(configuration["Branding:BrandName"]);
        var companyBrandName = Normalize(company?.TradeName) ?? Normalize(company?.LegalName);
        var brandName = companyBrandName ?? envBrandName ?? DefaultBrandName;
        var isDefaultBrand = string.Equals(brandName, DefaultBrandName, StringComparison.OrdinalIgnoreCase);

        var envShortName = Normalize(configuration["Branding:ShortName"]);
        var shortName = envShortName ?? (isDefaultBrand ? DefaultShortName : brandName.ToUpperInvariant());

        var tagline = Normalize(configuration["Branding:Tagline"]) ?? DefaultTagline;

        var envEmail = Normalize(configuration["Branding:EmailPlaceholder"]);
        var emailPlaceholder = envEmail ?? (isDefaultBrand
            ? DefaultEmailPlaceholder
            : $"contato@{Slugify(brandName)}.com");

        var envAiContext = Normalize(configuration["Branding:AiBusinessContext"]);
        var aiBusinessContext = envAiContext ?? (isDefaultBrand
            ? DefaultRenaissanceAiContext
            : DefaultGenericAiContext);

        var envLegendTitle = Normalize(configuration["Branding:LegendTitle"]);
        var legendTitle = envLegendTitle ?? (isDefaultBrand
            ? "Renaissance Legend"
            : $"{brandName} Legend");

        var whatsAppInstance = ResolveWhatsAppInstanceName(configuration);
        var logoUrl = Normalize(company?.LogoUrl) ?? Normalize(configuration["Branding:LogoUrl"]);

        return new ResolvedBrand(
            brandName,
            shortName,
            tagline,
            emailPlaceholder,
            aiBusinessContext,
            legendTitle,
            whatsAppInstance,
            logoUrl);
    }

    private static string? Normalize(string? value) =>
        string.IsNullOrWhiteSpace(value) ? null : value.Trim();

    private static string Slugify(string value)
    {
        var chars = value.ToLowerInvariant()
            .Where(ch => (ch >= 'a' && ch <= 'z') || (ch >= '0' && ch <= '9'))
            .ToArray();
        return chars.Length == 0 ? "crm" : new string(chars);
    }
}

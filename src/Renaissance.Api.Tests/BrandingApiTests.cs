using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Renaissance.Api.Data;

namespace Renaissance.Api.Tests;

public sealed class BrandingApiTests
{
    [Fact]
    public async Task Branding_and_health_use_default_brand_when_unconfigured()
    {
        await using var factory = new BrandingApiFactory();
        using var client = factory.CreateClient();

        using var brandingResponse = await client.GetAsync("/api/branding");
        Assert.Equal(HttpStatusCode.OK, brandingResponse.StatusCode);
        var branding = await brandingResponse.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("Renaissance Bio", branding.GetProperty("brandName").GetString());
        Assert.Equal("RENAISSANCE", branding.GetProperty("shortName").GetString());
        Assert.Equal("LATAM Wholesale CRM", branding.GetProperty("tagline").GetString());
        Assert.False(branding.TryGetProperty("taxId", out _));
        Assert.False(branding.TryGetProperty("internationalBankDetails", out _));
        Assert.False(branding.TryGetProperty("address", out _));

        var health = await client.GetFromJsonAsync<JsonElement>("/api/health");
        Assert.Equal("ok", health.GetProperty("status").GetString());
        Assert.Equal("Renaissance Bio CRM", health.GetProperty("application").GetString());
    }

    [Fact]
    public async Task Branding_and_health_reflect_configured_environment_brand()
    {
        await using var factory = new BrandingApiFactory(new Dictionary<string, string?>
        {
            ["Branding:BrandName"] = "Prime Beauty",
            ["Branding:ShortName"] = "PRIME BEAUTY",
            ["Branding:Tagline"] = "Global Wholesale CRM",
            ["Branding:EmailPlaceholder"] = "vendas@primebeauty.com"
        });
        using var client = factory.CreateClient();

        var branding = await client.GetFromJsonAsync<JsonElement>("/api/branding");
        Assert.Equal("Prime Beauty", branding.GetProperty("brandName").GetString());
        Assert.Equal("PRIME BEAUTY", branding.GetProperty("shortName").GetString());
        Assert.Equal("Global Wholesale CRM", branding.GetProperty("tagline").GetString());
        Assert.Equal("vendas@primebeauty.com", branding.GetProperty("emailPlaceholder").GetString());

        var health = await client.GetFromJsonAsync<JsonElement>("/api/health");
        Assert.Equal("Prime Beauty CRM", health.GetProperty("application").GetString());
    }

    [Fact]
    public async Task Company_settings_override_public_brand_name_and_logo_without_leaking_sensitive_fields()
    {
        await using var factory = new BrandingApiFactory(new Dictionary<string, string?>
        {
            ["Branding:BrandName"] = "Prime Beauty"
        });
        await factory.SeedCompanySettingsAsync(new CompanySettings
        {
            LegalName = "Prime Beauty Cosmeticos LTDA",
            TradeName = "Prime Beauty Global",
            TaxId = "99.888.777/0001-66",
            Address = "Rua Secreta 123",
            InternationalBankDetails = "SWIFT: SECRET99",
            LogoUrl = "https://primebeauty.example/logo.png"
        });

        using var client = factory.CreateClient();
        var branding = await client.GetFromJsonAsync<JsonElement>("/api/branding");
        Assert.Equal("Prime Beauty Global", branding.GetProperty("brandName").GetString());
        Assert.Equal("https://primebeauty.example/logo.png", branding.GetProperty("logoUrl").GetString());
        Assert.False(branding.TryGetProperty("taxId", out _));
        Assert.False(branding.TryGetProperty("internationalBankDetails", out _));
        Assert.False(branding.TryGetProperty("address", out _));
        Assert.False(branding.TryGetProperty("contactEmail", out _));
    }

    private sealed class BrandingApiFactory(Dictionary<string, string?>? extraConfig = null)
        : WebApplicationFactory<Program>
    {
        private readonly string databaseName = Guid.NewGuid().ToString("N");

        protected override void ConfigureWebHost(IWebHostBuilder builder)
        {
            var repositoryDirectory = new DirectoryInfo(AppContext.BaseDirectory);
            while (repositoryDirectory is not null &&
                   !File.Exists(Path.Combine(repositoryDirectory.FullName, "Renaissance.Crm.sln")))
                repositoryDirectory = repositoryDirectory.Parent;
            if (repositoryDirectory is null)
                throw new InvalidOperationException("Could not locate Renaissance.Crm.sln from the test output directory.");

            builder.UseContentRoot(Path.Combine(repositoryDirectory.FullName, "src", "Renaissance.Api"));
            builder.UseEnvironment("Development");
            builder.UseSetting("Auth:JwtSigningKey", "branding-test-signing-key-at-least-32-bytes");
            builder.UseSetting("ConnectionStrings:DefaultConnection", "Host=127.0.0.1;Database=unused;Username=test");
            if (extraConfig is not null)
            {
                builder.ConfigureAppConfiguration((_, cfg) => cfg.AddInMemoryCollection(extraConfig));
            }

            builder.ConfigureServices(services =>
            {
                services.AddDataProtection().UseEphemeralDataProtectionProvider();
                services.RemoveAll<IDbContextOptionsConfiguration<CrmDbContext>>();
                services.RemoveAll<DbContextOptions<CrmDbContext>>();
                services.RemoveAll<CrmDbContext>();
                services.AddDbContext<CrmDbContext>(options => options.UseInMemoryDatabase(databaseName));
            });
        }

        public async Task SeedCompanySettingsAsync(CompanySettings settings)
        {
            using var scope = Services.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<CrmDbContext>();
            db.CompanySettings.Add(settings);
            await db.SaveChangesAsync();
        }
    }
}

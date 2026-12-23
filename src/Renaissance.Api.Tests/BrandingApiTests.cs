using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Renaissance.Api.Ai;
using Renaissance.Api.Auth;
using Renaissance.Api.Data;
using Renaissance.Api.Gamification;
using Renaissance.Api.WhatsApp;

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

    [Fact]
    public async Task Pdfs_whatsapp_ai_and_gamification_use_configured_brand_without_renaissance_hardcode()
    {
        var fakeGemini = new CapturingGeminiClient();
        await using var factory = new BrandingApiFactory(
            new Dictionary<string, string?>
            {
                ["Branding:BrandName"] = "Prime Beauty",
                ["Branding:AiBusinessContext"] = "Brazilian hair care and skincare distribution",
                ["Branding:LegendTitle"] = "Prime Beauty Legend"
            },
            fakeGemini);

        var manager = await factory.AddUserAsync("pb.manager@primebeauty.test", UserDepartments.Sales, UserProfiles.CommercialManager);
        using var client = factory.CreateClient();
        await LoginAsync(client, manager.Email);

        // 1. Catalog datasheet PDF
        using var createdProduct = await client.PostAsJsonAsync("/api/catalog/products", new
        {
            name = "Prime Serum",
            presentation = "50ml",
            category = "Skincare",
            referencePrice = 45.00m,
            minimumPrice = 30.00m,
            isActive = true
        });
        Assert.Equal(HttpStatusCode.Created, createdProduct.StatusCode);
        var productId = (await createdProduct.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid();

        var datasheetBytes = await client.GetByteArrayAsync($"/api/catalog/products/{productId}/datasheet.pdf");
        var datasheetText = Encoding.ASCII.GetString(datasheetBytes);
        Assert.Contains("PRIME BEAUTY", datasheetText);
        Assert.Contains("Prime Beauty | Technical Datasheet", datasheetText);
        Assert.DoesNotContain("RENAISSANCE BIO", datasheetText, StringComparison.OrdinalIgnoreCase);

        // 2. Commercial report PDF
        using var createdReport = await client.PostAsJsonAsync("/api/reports", new
        {
            kind = "Daily",
            reportDate = "2026-12-23",
            title = "Daily Report",
            content = "Prospecting Prime Beauty leads"
        });
        Assert.Equal(HttpStatusCode.Created, createdReport.StatusCode);
        var reportId = (await createdReport.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid();

        var reportBytes = await client.GetByteArrayAsync($"/api/reports/{reportId}/pdf");
        var reportText = Encoding.ASCII.GetString(reportBytes);
        Assert.Contains("Prime Beauty | Daily Prospect Contact Report", reportText);
        Assert.DoesNotContain("Renaissance Bio", reportText, StringComparison.OrdinalIgnoreCase);

        // 3. WhatsApp digest & Evolution instance name
        using (var scope = factory.Services.CreateScope())
        {
            var wa = scope.ServiceProvider.GetRequiredService<WhatsAppAutomationService>();
            var (digestText, _, _) = await wa.BuildDailyProspectsDigestAsync(new DateOnly(2026, 12, 23), CancellationToken.None);
            Assert.Contains("PRIME BEAUTY CRM", digestText);
            Assert.DoesNotContain("RENAISSANCE BIO", digestText, StringComparison.OrdinalIgnoreCase);

            var gateway = scope.ServiceProvider.GetRequiredService<IWhatsAppGateway>();
            Assert.Equal("primebeauty-crm", gateway.InstanceName);

            // 4. AI system prompt
            var ai = scope.ServiceProvider.GetRequiredService<CrmAiService>();
            await ai.SuggestWeeklyPlanAsync(
                new WeeklyPlanAiRequest("Salon Prime", "Skincare", "Prime Serum", "Requested quote"),
                CancellationToken.None);
            Assert.Contains("Prime Beauty", fakeGemini.LastSystemPrompt);
            Assert.Contains("Brazilian hair care and skincare distribution", fakeGemini.LastSystemPrompt);
            Assert.DoesNotContain("Renaissance Bio", fakeGemini.LastSystemPrompt, StringComparison.OrdinalIgnoreCase);

            // 5. Gamification level 10 title
            var gamification = scope.ServiceProvider.GetRequiredService<GamificationService>();
            Assert.Equal("Prime Beauty Legend", await gamification.GetLegendTitleAsync(CancellationToken.None));
        }
    }

    [Fact]
    public async Task Static_ui_loads_dynamic_branding_without_hardcoded_renaissance_labels()
    {
        await using var factory = new BrandingApiFactory();
        using var client = factory.CreateClient();

        var html = await client.GetStringAsync("/");
        Assert.Contains("/api/branding", html);
        Assert.Contains("data-brand-wordmark", html);
        Assert.Contains("data-brand-tagline", html);
        Assert.DoesNotContain("Ask AI — Renaissance Bio CRM", html);
        Assert.DoesNotContain("RENAISSANCE AI", html);
        Assert.DoesNotContain("ana@renaissancebio.com", html);
        Assert.DoesNotContain("Renaissance Bio Global LTDA", html);
    }

    [Fact]
    public async Task Branding_theme_returns_valid_hex_colors_and_ignores_invalid_css_values()
    {
        await using var factory = new BrandingApiFactory(new Dictionary<string, string?>
        {
            ["Branding:BrandName"] = "Prime Beauty",
            ["Branding:LogoUrl"] = "https://primebeauty.store/assets/prime-beauty-lotus.png",
            ["Branding:Theme:Primary"] = "#1749B5",
            ["Branding:Theme:SidebarBg"] = "#102743",
            ["Branding:Theme:Accent"] = "red; background:url(evil)"
        });
        using var client = factory.CreateClient();

        var branding = await client.GetFromJsonAsync<JsonElement>("/api/branding");
        Assert.Equal("https://primebeauty.store/assets/prime-beauty-lotus.png", branding.GetProperty("logoUrl").GetString());
        var theme = branding.GetProperty("theme");
        Assert.Equal("#1749b5", theme.GetProperty("primary").GetString());
        Assert.Equal("#102743", theme.GetProperty("sidebarBg").GetString());
        Assert.Equal(JsonValueKind.Null, theme.GetProperty("accent").ValueKind);
    }

    private static async Task LoginAsync(HttpClient client, string email)
    {
        var csrfPayload = await client.GetFromJsonAsync<JsonElement>("/api/auth/login-csrf");
        client.DefaultRequestHeaders.Add("X-CSRF-TOKEN", csrfPayload.GetProperty("csrfToken").GetString()!);
        using var login = await client.PostAsJsonAsync("/api/auth/login", new { Email = email, Password = BrandingApiFactory.Password });
        Assert.Equal(HttpStatusCode.OK, login.StatusCode);
        client.DefaultRequestHeaders.Remove("X-CSRF-TOKEN");
        var authedCsrf = await client.GetFromJsonAsync<JsonElement>("/api/auth/csrf");
        client.DefaultRequestHeaders.Add("X-CSRF-TOKEN", authedCsrf.GetProperty("csrfToken").GetString()!);
    }

    private sealed class CapturingGeminiClient : IGeminiClient
    {
        public bool IsConfigured => true;
        public string Model => "fake-model";
        public string LastSystemPrompt { get; private set; } = string.Empty;

        public Task<string> GenerateTextAsync(string systemPrompt, string userPrompt, CancellationToken cancellationToken)
        {
            LastSystemPrompt = systemPrompt;
            return Task.FromResult("12/25 - Follow up with Salon Prime.");
        }
    }

    private sealed class BrandingApiFactory(
        Dictionary<string, string?>? extraConfig = null,
        IGeminiClient? geminiOverride = null)
        : WebApplicationFactory<Program>
    {
        public const string Password = "Branding-test-password-2026";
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
                if (geminiOverride is not null)
                {
                    services.RemoveAll<IGeminiClient>();
                    services.AddSingleton(geminiOverride);
                }
            });
        }

        public async Task<User> AddUserAsync(string email, string department, string profile)
        {
            using var scope = Services.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<CrmDbContext>();
            var user = new User
            {
                Name = $"User {profile}",
                Email = email,
                PasswordHash = string.Empty,
                Department = department,
                Profile = profile,
                IsActive = true
            };
            user.PasswordHash = scope.ServiceProvider.GetRequiredService<IPasswordHasher<User>>().HashPassword(user, Password);
            db.Users.Add(user);
            await db.SaveChangesAsync();
            return user;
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

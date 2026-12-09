using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Renaissance.Api.Ai;
using Renaissance.Api.Auth;
using Renaissance.Api.Data;

namespace Renaissance.Api.Tests;

public sealed class CrmAiApiTests
{
    [Fact]
    public async Task Ai_endpoints_return_503_when_key_missing_and_work_with_configured_gemini_client()
    {
        // 1. Sem chave configurada -> 503 ServiceUnavailable
        await using (var unconfigured = new AiApiFactory(fakeClient: null))
        {
            var seller = await unconfigured.AddUserAsync("ai.unconf@example.test", UserDepartments.Sales, UserProfiles.Commercial);
            var admin = await unconfigured.AddUserAsync("ai.adm@example.test", UserDepartments.Admin, UserProfiles.Administrator);
            using var sellerClient = unconfigured.CreateClient();
            using var adminClient = unconfigured.CreateClient();
            await LoginAsync(sellerClient, seller.Email);
            await LoginAsync(adminClient, admin.Email);

            Assert.Equal(HttpStatusCode.Forbidden, (await adminClient.GetAsync("/api/ai/status")).StatusCode);

            var status = await sellerClient.GetFromJsonAsync<JsonElement>("/api/ai/status");
            Assert.False(status.GetProperty("configured").GetBoolean());

            using var noKeyResp = await sellerClient.PostAsJsonAsync("/api/ai/weekly-plan", new
            {
                company = "PINK PHARMACY",
                situation = "Camila checking Kamomis version."
            });
            Assert.Equal(HttpStatusCode.ServiceUnavailable, noKeyResp.StatusCode);
        }

        // 2. Com IGeminiClient configurado -> weekly-plan, daily-closing e ask funcionam
        var fake = new FakeGeminiClient();
        await using var configured = new AiApiFactory(fake);
        var user = await configured.AddUserAsync("ai.ok@example.test", UserDepartments.Sales, UserProfiles.Commercial);
        using var client = configured.CreateClient();
        await LoginAsync(client, user.Email);

        fake.NextResponse = "12/11 - Follow up with Camila to confirm Kamomis version and payment terms.";
        using var planResp = await client.PostAsJsonAsync("/api/ai/weekly-plan", new
        {
            company = "PINK PHARMACY",
            category = "Wholesaler",
            item = "Inhilo+, Toxins",
            situation = "12/08 - Camila asked about Kamomis."
        });
        Assert.Equal(HttpStatusCode.OK, planResp.StatusCode);
        Assert.Contains("Camila", (await planResp.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("plan").GetString());

        fake.NextResponse = "{\"improvementPoints\":\"Follow up within 24h.\",\"assistanceNeeded\":\"1- Soojoo / Paraguay / Pink Pharmacy / Confirm Kamomis price / Deadline: 12/12/2026\"}";
        using var closingResp = await client.PostAsJsonAsync("/api/ai/daily-closing", new
        {
            generalActivities = "Contacted Pink Pharmacy.",
            scheduledMeetings = "12/10 - Pharma Arte"
        });
        Assert.Equal(HttpStatusCode.OK, closingResp.StatusCode);
        var closingJson = await closingResp.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("Follow up within 24h.", closingJson.GetProperty("improvementPoints").GetString());
        Assert.Contains("Pink Pharmacy", closingJson.GetProperty("assistanceNeeded").GetString());

        fake.NextResponse = "Botulax 100U special offer is USD 26.00.";
        using var askResp = await client.PostAsJsonAsync("/api/ai/ask", new { question = "Qual o preço especial de Botulax 100U?" });
        Assert.Equal(HttpStatusCode.OK, askResp.StatusCode);
        Assert.Contains("26.00", (await askResp.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("answer").GetString());
    }

    private sealed class FakeGeminiClient : IGeminiClient
    {
        public bool IsConfigured => true;
        public string Model => "gemini-test";
        public string NextResponse { get; set; } = "ok";
        public Task<string> GenerateTextAsync(string systemInstruction, string userPrompt, CancellationToken cancellationToken) =>
            Task.FromResult(NextResponse);
    }

    private static async Task LoginAsync(HttpClient client, string email)
    {
        client.DefaultRequestHeaders.Add("X-CSRF-TOKEN", await GetCsrfAsync(client, "/api/auth/login-csrf"));
        using var login = await client.PostAsJsonAsync("/api/auth/login", new { Email = email, Password = AiApiFactory.Password });
        Assert.Equal(HttpStatusCode.OK, login.StatusCode);
        client.DefaultRequestHeaders.Remove("X-CSRF-TOKEN");
        client.DefaultRequestHeaders.Add("X-CSRF-TOKEN", await GetCsrfAsync(client, "/api/auth/csrf"));
    }

    private static async Task<string> GetCsrfAsync(HttpClient client, string path)
    {
        var payload = await client.GetFromJsonAsync<JsonElement>(path);
        return payload.GetProperty("csrfToken").GetString()!;
    }

    private sealed class AiApiFactory(IGeminiClient? fakeClient) : WebApplicationFactory<Program>
    {
        public const string Password = "Ai-test-password-2026";
        private readonly string databaseName = Guid.NewGuid().ToString("N");

        protected override void ConfigureWebHost(IWebHostBuilder builder)
        {
            var repositoryDirectory = new DirectoryInfo(AppContext.BaseDirectory);
            while (repositoryDirectory is not null &&
                   !File.Exists(Path.Combine(repositoryDirectory.FullName, "Renaissance.Crm.sln")))
                repositoryDirectory = repositoryDirectory.Parent;
            builder.UseContentRoot(Path.Combine(repositoryDirectory!.FullName, "src", "Renaissance.Api"));
            builder.UseEnvironment("Development");
            builder.UseSetting("Auth:JwtSigningKey", "ai-test-signing-key-at-least-32-bytes");
            builder.UseSetting("ConnectionStrings:DefaultConnection", "Host=127.0.0.1;Database=unused;Username=test");
            builder.UseSetting("Gemini:ApiKey", "");
            builder.ConfigureServices(services =>
            {
                services.AddDataProtection().UseEphemeralDataProtectionProvider();
                services.RemoveAll<IDbContextOptionsConfiguration<CrmDbContext>>();
                services.RemoveAll<DbContextOptions<CrmDbContext>>();
                services.RemoveAll<CrmDbContext>();
                services.AddDbContext<CrmDbContext>(options => options.UseInMemoryDatabase(databaseName));
                if (fakeClient is not null)
                {
                    services.RemoveAll<IGeminiClient>();
                    services.AddSingleton(fakeClient);
                }
            });
        }

        public async Task<User> AddUserAsync(string email, string department, string profile, bool isGlobalMaster = false)
        {
            using var scope = Services.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<CrmDbContext>();
            var user = new User
            {
                Name = $"Usuário {profile}",
                Email = email,
                PasswordHash = string.Empty,
                Department = department,
                Profile = profile,
                IsActive = true,
                IsGlobalMaster = isGlobalMaster
            };
            user.PasswordHash = scope.ServiceProvider.GetRequiredService<IPasswordHasher<User>>().HashPassword(user, Password);
            db.Users.Add(user);
            await db.SaveChangesAsync();
            return user;
        }
    }
}

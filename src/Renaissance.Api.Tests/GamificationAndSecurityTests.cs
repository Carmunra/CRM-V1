using System.Net;
using System.Net.Http.Json;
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
using Renaissance.Api.Auth;
using Renaissance.Api.Data;

namespace Renaissance.Api.Tests;

public sealed class GamificationAndSecurityTests
{
    [Fact]
    public async Task Portfolio_isolation_and_manager_transfer_propagate_across_client_opportunity_and_proposal()
    {
        await using var factory = new FeatureTestFactory();
        var sellerA = await factory.AddUserAsync("seller.a@example.test", UserDepartments.Sales, UserProfiles.Commercial);
        var sellerB = await factory.AddUserAsync("seller.b@example.test", UserDepartments.Sales, UserProfiles.Commercial);
        var manager = await factory.AddUserAsync("manager.sales@example.test", UserDepartments.Sales, UserProfiles.CommercialManager);

        using var clientA = factory.CreateClient();
        using var clientB = factory.CreateClient();
        using var clientMgr = factory.CreateClient();
        await LoginAsync(clientA, sellerA.Email);
        await LoginAsync(clientB, sellerB.Email);
        await LoginAsync(clientMgr, manager.Email);

        // Seller A creates a client with priority A, products worked, next action & follow-up date
        using var createClientRes = await clientA.PostAsJsonAsync("/api/clients", new
        {
            companyName = "Clinica Aurora Med",
            contactPhone = "+595 981 000 111",
            country = "Paraguay",
            priority = "A",
            productsWorked = "BOTULAX, PDRN",
            nextAction = "Enviar tabela atualizada",
            nextContactDate = "2026-12-10",
            responsibleUserId = sellerA.Id
        });
        Assert.Equal(HttpStatusCode.Created, createClientRes.StatusCode);
        var createdClient = await createClientRes.Content.ReadFromJsonAsync<JsonElement>();
        var clientId = createdClient.GetProperty("id").GetGuid();
        Assert.Equal("A", createdClient.GetProperty("priority").GetString());
        Assert.Equal("BOTULAX, PDRN", createdClient.GetProperty("productsWorked").GetString());

        // Primary opportunity creation is idempotent
        using var primary1Res = await clientA.PostAsync($"/api/clients/{clientId}/primary-opportunity", null);
        Assert.Equal(HttpStatusCode.OK, primary1Res.StatusCode);
        var oppId1 = (await primary1Res.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("opportunityId").GetGuid();

        using var primary2Res = await clientA.PostAsync($"/api/clients/{clientId}/primary-opportunity", null);
        Assert.Equal(HttpStatusCode.OK, primary2Res.StatusCode);
        var oppId2 = (await primary2Res.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("opportunityId").GetGuid();
        Assert.Equal(oppId1, oppId2);

        // Seller A creates two proposals on the single opportunity (unlimited proposals per client)
        using var prop1Res = await clientA.PostAsJsonAsync($"/api/opportunities/{oppId1}/proposals", new
        {
            items = new[] { new { description = "Botulax 100U", quantity = 10, unitPrice = 25m } }
        });
        Assert.Equal(HttpStatusCode.Created, prop1Res.StatusCode);
        var prop1Id = (await prop1Res.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid();

        using var prop2Res = await clientA.PostAsJsonAsync($"/api/opportunities/{oppId1}/proposals", new
        {
            items = new[] { new { description = "PDRN Kit", quantity = 5, unitPrice = 40m } }
        });
        Assert.Equal(HttpStatusCode.Created, prop2Res.StatusCode);

        // Seller B cannot see or touch Seller A's client, opportunity, interactions, followup, or proposals
        Assert.Equal(HttpStatusCode.Forbidden, (await clientB.GetAsync($"/api/clients/{clientId}")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await clientB.GetAsync($"/api/clients/{clientId}/interactions")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await clientB.PutAsJsonAsync($"/api/clients/{clientId}/followup", new { priority = "B" })).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await clientB.GetAsync($"/api/opportunities/{oppId1}")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await clientB.GetAsync($"/api/opportunities/{oppId1}/proposals")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await clientB.GetAsync($"/api/proposals/{prop1Id}")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await clientB.GetAsync("/api/commercial/sellers")).StatusCode);

        var bClients = await clientB.GetFromJsonAsync<JsonElement>("/api/clients");
        Assert.Equal(0, bClients.GetArrayLength());
        var bOpps = await clientB.GetFromJsonAsync<JsonElement>("/api/opportunities");
        Assert.Equal(0, bOpps.GetArrayLength());

        // Commercial Manager lists sellers and transfers client from Seller A to Seller B
        var sellers = await clientMgr.GetFromJsonAsync<JsonElement>("/api/commercial/sellers");
        Assert.True(sellers.GetArrayLength() >= 3);

        using var transferRes = await clientMgr.PostAsJsonAsync($"/api/clients/{clientId}/transfer", new
        {
            responsibleUserId = sellerB.Id
        });
        Assert.Equal(HttpStatusCode.OK, transferRes.StatusCode);
        var transferred = await transferRes.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(sellerB.Id, transferred.GetProperty("responsibleUserId").GetGuid());

        // Now Seller B owns client, opportunity, and proposals; Seller A loses access
        Assert.Equal(HttpStatusCode.OK, (await clientB.GetAsync($"/api/clients/{clientId}")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await clientB.GetAsync($"/api/opportunities/{oppId1}")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await clientB.GetAsync($"/api/proposals/{prop1Id}")).StatusCode);

        Assert.Equal(HttpStatusCode.Forbidden, (await clientA.GetAsync($"/api/clients/{clientId}")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await clientA.GetAsync($"/api/opportunities/{oppId1}")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await clientA.GetAsync($"/api/proposals/{prop1Id}")).StatusCode);

        // Seller B updates follow-up and priority directly via PUT /api/clients/{id}/followup
        using var fuRes = await clientB.PutAsJsonAsync($"/api/clients/{clientId}/followup", new
        {
            priority = "B",
            productsWorked = "BOTULAX, PDRN, CELOSOME",
            nextAction = "Fechar pedido de 200 frascos",
            nextContactDate = "2026-12-15"
        });
        Assert.Equal(HttpStatusCode.OK, fuRes.StatusCode);
        var updatedClient = await fuRes.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("B", updatedClient.GetProperty("priority").GetString());
        Assert.Equal("2026-12-15", updatedClient.GetProperty("nextContactDate").GetString());
    }

    [Fact]
    public async Task Gamification_computes_real_xp_and_enforces_manager_policy_on_rewards()
    {
        await using var factory = new FeatureTestFactory();
        var seller = await factory.AddUserAsync("gam.seller@example.test", UserDepartments.Sales, UserProfiles.Commercial);
        var manager = await factory.AddUserAsync("gam.manager@example.test", UserDepartments.Sales, UserProfiles.CommercialManager);

        using var sellerClient = factory.CreateClient();
        using var managerClient = factory.CreateClient();
        await LoginAsync(sellerClient, seller.Email);
        await LoginAsync(managerClient, manager.Email);

        // Seller cannot create rewards
        using var forbiddenReward = await sellerClient.PostAsJsonAsync("/api/gamification/rewards", new
        {
            title = "Bonus 100",
            description = "Teste",
            requiredXp = 100
        });
        Assert.Equal(HttpStatusCode.Forbidden, forbiddenReward.StatusCode);

        // Manager creates a reward
        using var createdRewardRes = await managerClient.PostAsJsonAsync("/api/gamification/rewards", new
        {
            title = "Almoço Executivo",
            description = "Ao atingir 30 XP",
            requiredXp = 30
        });
        Assert.Equal(HttpStatusCode.Created, createdRewardRes.StatusCode);
        var rewardId = (await createdRewardRes.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid();

        // Seller creates 1 client (+25 XP) and logs 1 contact (+10 XP) => 35 XP total
        using var createClientRes = await sellerClient.PostAsJsonAsync("/api/clients", new
        {
            companyName = "Beauty Labs",
            contactPhone = "+55 11 98888-7777",
            responsibleUserId = seller.Id
        });
        Assert.Equal(HttpStatusCode.Created, createClientRes.StatusCode);
        var clientId = (await createClientRes.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid();

        using var logRes = await sellerClient.PostAsJsonAsync($"/api/clients/{clientId}/interactions", new
        {
            channel = "WhatsApp",
            contactDate = "2026-12-03",
            notes = "Contato inicial positivo"
        });
        Assert.Equal(HttpStatusCode.Created, logRes.StatusCode);

        var summary = await sellerClient.GetFromJsonAsync<JsonElement>("/api/gamification/summary");
        Assert.Equal(35, summary.GetProperty("totalXp").GetInt32());
        Assert.Equal(1, summary.GetProperty("clientsOwned").GetInt32());
        Assert.Equal(1, summary.GetProperty("contactsLogged").GetInt32());
        Assert.True(summary.GetProperty("todayXp").GetInt32() >= 35);

        var rewards = summary.GetProperty("rewards").EnumerateArray().ToArray();
        var reward = Assert.Single(rewards);
        Assert.Equal("Almoço Executivo", reward.GetProperty("title").GetString());
        Assert.True(reward.GetProperty("unlocked").GetBoolean());

        // Seller cannot delete reward; manager can
        Assert.Equal(HttpStatusCode.Forbidden, (await sellerClient.DeleteAsync($"/api/gamification/rewards/{rewardId}")).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await managerClient.DeleteAsync($"/api/gamification/rewards/{rewardId}")).StatusCode);
    }

    [Fact]
    public async Task Non_master_admin_cannot_modify_global_master_and_security_headers_are_enforced()
    {
        await using var factory = new FeatureTestFactory();
        var master = await factory.AddUserAsync("master.sec@example.test", UserDepartments.Admin, UserProfiles.Administrator, isGlobalMaster: true);
        var regularAdmin = await factory.AddUserAsync("admin.sec@example.test", UserDepartments.Admin, UserProfiles.Administrator, isGlobalMaster: false);

        using var adminClient = factory.CreateClient();
        using var masterClient = factory.CreateClient();
        await LoginAsync(adminClient, regularAdmin.Email);
        await LoginAsync(masterClient, master.Email);

        // Regular admin attempting to reset Global Master password or disable Global Master must receive 403 Forbidden
        using var takeoverAttempt = await adminClient.PutAsJsonAsync($"/api/admin/users/{master.Id}", new
        {
            name = master.Name,
            email = master.Email,
            department = UserDepartments.Admin,
            profile = UserProfiles.Administrator,
            isActive = true,
            password = "Hijacked-Password-2026!"
        });
        Assert.Equal(HttpStatusCode.Forbidden, takeoverAttempt.StatusCode);

        // Even Global Master cannot deactivate the last active Global Master
        using var selfDisableAttempt = await masterClient.PutAsJsonAsync($"/api/admin/users/{master.Id}", new
        {
            name = master.Name,
            email = master.Email,
            department = UserDepartments.Admin,
            profile = UserProfiles.Administrator,
            isActive = false,
            password = (string?)null
        });
        Assert.Equal(HttpStatusCode.Conflict, selfDisableAttempt.StatusCode);

        // Oversized password (>128 chars) is rejected on user creation (PBKDF2 DoS protection)
        using var oversizedPwd = await masterClient.PostAsJsonAsync("/api/admin/users", new
        {
            name = "Dos Test",
            email = "dos.test@example.test",
            password = new string('A', 200),
            department = UserDepartments.Sales,
            profile = UserProfiles.Commercial
        });
        Assert.Equal(HttpStatusCode.BadRequest, oversizedPwd.StatusCode);

        // Security headers present on responses
        using var health = await masterClient.GetAsync("/api/health");
        Assert.Equal(HttpStatusCode.OK, health.StatusCode);
        Assert.True(health.Headers.TryGetValues("Cross-Origin-Opener-Policy", out var coop));
        Assert.Contains("same-origin", coop);
        Assert.True(health.Headers.TryGetValues("Cross-Origin-Resource-Policy", out var corp));
        Assert.Contains("same-origin", corp);
        Assert.False(health.Headers.Contains("Server"));
    }

    private static async Task LoginAsync(HttpClient client, string email)
    {
        var csrfRes = await client.GetFromJsonAsync<JsonElement>("/api/auth/login-csrf");
        var csrfToken = csrfRes.GetProperty("csrfToken").GetString()!;
        client.DefaultRequestHeaders.Remove("X-CSRF-TOKEN");
        client.DefaultRequestHeaders.Add("X-CSRF-TOKEN", csrfToken);

        using var login = await client.PostAsJsonAsync("/api/auth/login", new { Email = email, Password = FeatureTestFactory.Password });
        Assert.Equal(HttpStatusCode.OK, login.StatusCode);
        var authCsrfRes = await client.GetFromJsonAsync<JsonElement>("/api/auth/csrf");
        client.DefaultRequestHeaders.Remove("X-CSRF-TOKEN");
        client.DefaultRequestHeaders.Add("X-CSRF-TOKEN", authCsrfRes.GetProperty("csrfToken").GetString()!);
    }

    private sealed class FeatureTestFactory : WebApplicationFactory<Program>
    {
        public const string Password = "Correct-password-2026";
        private readonly string _databaseName = $"feature_security_{Guid.NewGuid():N}";

        protected override void ConfigureWebHost(IWebHostBuilder builder)
        {
            builder.UseEnvironment("Development");
            builder.UseSetting("ConnectionStrings:DefaultConnection", "Host=127.0.0.1;Database=unused;Username=test;Password=test");
            builder.UseSetting("Auth:JwtSigningKey", "feature-security-test-signing-key-with-32-bytes");
            builder.ConfigureAppConfiguration((_, config) => config.AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["ConnectionStrings:DefaultConnection"] = "Host=127.0.0.1;Database=unused;Username=test;Password=test",
                ["Auth:JwtSigningKey"] = "feature-security-test-signing-key-with-32-bytes",
                ["Security:LoginRateLimitPermitLimit"] = "100",
                ["Security:LoginCsrfRateLimitPermitLimit"] = "100",
                ["Security:PdfRateLimitPermitLimit"] = "100"
            }));
            builder.ConfigureServices(services =>
            {
                services.RemoveAll<DbContextOptions<CrmDbContext>>();
                services.RemoveAll<IDbContextOptionsConfiguration<CrmDbContext>>();
                services.RemoveAll<CrmDbContext>();
                services.AddDbContext<CrmDbContext>(options => options.UseInMemoryDatabase(_databaseName));
                services.AddDataProtection().UseEphemeralDataProtectionProvider();
            });
        }

        public async Task<User> AddUserAsync(string email, string department, string profile, bool isGlobalMaster = false)
        {
            using var scope = Services.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<CrmDbContext>();
            var hasher = scope.ServiceProvider.GetRequiredService<IPasswordHasher<User>>();
            var user = new User
            {
                Name = email.Split('@')[0],
                Email = email.ToLowerInvariant(),
                Department = department,
                Profile = profile,
                IsGlobalMaster = isGlobalMaster,
                IsActive = true,
                PasswordHash = string.Empty
            };
            user.PasswordHash = hasher.HashPassword(user, Password);
            db.Users.Add(user);
            await db.SaveChangesAsync();
            return user;
        }
    }
}

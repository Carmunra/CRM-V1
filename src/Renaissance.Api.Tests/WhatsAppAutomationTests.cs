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
using Renaissance.Api.WhatsApp;

namespace Renaissance.Api.Tests;

public sealed class WhatsAppAutomationTests
{
    [Fact]
    public async Task Order_creation_dispatches_description_and_pdf_and_daily_digest_lists_prospects()
    {
        await using var factory = new WhatsAppTestFactory();
        var sellerA = await factory.AddUserAsync("wa.sellera@example.test", UserDepartments.Sales, UserProfiles.Commercial);
        var sellerB = await factory.AddUserAsync("wa.sellerb@example.test", UserDepartments.Sales, UserProfiles.Commercial);
        var manager = await factory.AddUserAsync("wa.manager@example.test", UserDepartments.Sales, UserProfiles.CommercialManager, isGlobalMaster: true);

        using var clientA = factory.CreateClient();
        using var clientB = factory.CreateClient();
        using var clientMgr = factory.CreateClient();
        await LoginAsync(clientA, sellerA.Email);
        await LoginAsync(clientB, sellerB.Email);
        await LoginAsync(clientMgr, manager.Email);

        // Regular seller cannot access WhatsApp admin endpoints
        Assert.Equal(HttpStatusCode.Forbidden, (await clientA.GetAsync("/api/whatsapp/settings")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await clientA.PostAsync("/api/whatsapp/connect", null)).StatusCode);

        // Manager saves issuer settings + WhatsApp automation settings
        using var issuerRes = await clientMgr.PutAsJsonAsync("/api/company-settings", new
        {
            legalName = "Renaissance Bio Global LTDA",
            tradeName = "Renaissance Bio"
        });
        Assert.Equal(HttpStatusCode.OK, issuerRes.StatusCode);

        using var waSave = await clientMgr.PutAsJsonAsync("/api/whatsapp/settings", new
        {
            enabled = true,
            targetPhone = "+55 (11) 99999-8888",
            sendOnOrderCreated = true,
            sendDailyDigest = true,
            dailyDigestHour = 8,
            dailyDigestMinute = 30,
            timeZoneId = "America/Sao_Paulo"
        });
        Assert.Equal(HttpStatusCode.OK, waSave.StatusCode);
        var savedCfg = await waSave.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("5511999998888", savedCfg.GetProperty("targetPhone").GetString());

        // Seller A creates a client due today/overdue, primary opp, proposal, issues PDF version, then creates an Order
        var today = DateOnly.FromDateTime(WhatsAppAutomationService.GetLocalNow("America/Sao_Paulo").DateTime);
        using var cliRes = await clientA.PostAsJsonAsync("/api/clients", new
        {
            companyName = "Clinica Vida Estetica",
            contactPhone = "+595 981 222 333",
            country = "Paraguay",
            priority = "A",
            nextAction = "Confirmar pedido de 100 frascos",
            nextContactDate = today.AddDays(-1).ToString("yyyy-MM-dd"),
            responsibleUserId = sellerA.Id
        });
        Assert.Equal(HttpStatusCode.Created, cliRes.StatusCode);
        var clientId = (await cliRes.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid();

        using var oppRes = await clientA.PostAsync($"/api/clients/{clientId}/primary-opportunity", null);
        Assert.Equal(HttpStatusCode.OK, oppRes.StatusCode);
        var oppId = (await oppRes.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("opportunityId").GetGuid();

        using var propRes = await clientA.PostAsJsonAsync($"/api/opportunities/{oppId}/proposals", new
        {
            items = new[] { new { description = "Botulax 100U", quantity = 10, unitPrice = 25m } },
            discountAmount = 10m,
            freightAmount = 20m,
            language = "PT"
        });
        Assert.Equal(HttpStatusCode.Created, propRes.StatusCode);
        var propJson = await propRes.Content.ReadFromJsonAsync<JsonElement>();
        var propId = propJson.GetProperty("id").GetGuid();
        var rev = propJson.GetProperty("revision").GetInt32();

        using var verRes = await clientA.PostAsJsonAsync($"/api/proposals/{propId}/versions", new
        {
            revision = rev,
            idempotencyKey = "order-test-v1"
        });
        Assert.Equal(HttpStatusCode.Created, verRes.StatusCode);
        var versionId = (await verRes.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid();

        // Seller B cannot generate order from Seller A's proposal version
        using var forbiddenOrder = await clientB.PostAsJsonAsync($"/api/proposal-versions/{versionId}/order", new { notes = "Invasao" });
        Assert.Equal(HttpStatusCode.Forbidden, forbiddenOrder.StatusCode);

        // Seller A generates order -> dispatches description + PDF automatically to WhatsApp
        using var orderRes = await clientA.PostAsJsonAsync($"/api/proposal-versions/{versionId}/order", new { notes = "Urgente despacho" });
        Assert.Equal(HttpStatusCode.Created, orderRes.StatusCode);
        var order = await orderRes.Content.ReadFromJsonAsync<JsonElement>();
        var orderNumber = order.GetProperty("orderNumber").GetString()!;
        Assert.StartsWith("PED-", orderNumber, StringComparison.Ordinal);
        Assert.Equal("Enviado (descrição + PDF)", order.GetProperty("whatsAppStatus").GetString());

        Assert.Single(factory.Gateway.SentTexts);
        Assert.Contains(orderNumber, factory.Gateway.SentTexts[0].Text, StringComparison.Ordinal);
        Assert.Contains("Clinica Vida Estetica", factory.Gateway.SentTexts[0].Text, StringComparison.Ordinal);
        Assert.Contains("Botulax 100U", factory.Gateway.SentTexts[0].Text, StringComparison.Ordinal);
        Assert.Equal("5511999998888", factory.Gateway.SentTexts[0].Phone);

        Assert.Single(factory.Gateway.SentPdfs);
        Assert.Equal($"{orderNumber}.pdf", factory.Gateway.SentPdfs[0].FileName);
        Assert.StartsWith("%PDF-1.4", System.Text.Encoding.Latin1.GetString(factory.Gateway.SentPdfs[0].Bytes), StringComparison.Ordinal);

        // Seller B cannot see Seller A's orders
        var ordersB = await clientB.GetFromJsonAsync<JsonElement>("/api/orders");
        Assert.Equal(0, ordersB.GetArrayLength());
        var ordersA = await clientA.GetFromJsonAsync<JsonElement>("/api/orders");
        Assert.Equal(1, ordersA.GetArrayLength());

        // Manager triggers daily prospects digest -> includes overdue Clinica Vida Estetica
        using var digestRes = await clientMgr.PostAsync("/api/whatsapp/send-daily-digest", null);
        Assert.Equal(HttpStatusCode.OK, digestRes.StatusCode);
        var digest = await digestRes.Content.ReadFromJsonAsync<JsonElement>();
        Assert.True(digest.GetProperty("sent").GetBoolean());
        Assert.Equal(1, digest.GetProperty("overdueCount").GetInt32());
        Assert.Contains("Clinica Vida Estetica", digest.GetProperty("preview").GetString()!, StringComparison.Ordinal);
        Assert.Contains("Confirmar pedido de 100 frascos", digest.GetProperty("preview").GetString()!, StringComparison.Ordinal);
    }

    private static async Task LoginAsync(HttpClient client, string email)
    {
        var csrfRes = await client.GetFromJsonAsync<JsonElement>("/api/auth/login-csrf");
        client.DefaultRequestHeaders.Remove("X-CSRF-TOKEN");
        client.DefaultRequestHeaders.Add("X-CSRF-TOKEN", csrfRes.GetProperty("csrfToken").GetString()!);
        using var login = await client.PostAsJsonAsync("/api/auth/login", new { Email = email, Password = WhatsAppTestFactory.Password });
        Assert.Equal(HttpStatusCode.OK, login.StatusCode);
        var authCsrf = await client.GetFromJsonAsync<JsonElement>("/api/auth/csrf");
        client.DefaultRequestHeaders.Remove("X-CSRF-TOKEN");
        client.DefaultRequestHeaders.Add("X-CSRF-TOKEN", authCsrf.GetProperty("csrfToken").GetString()!);
    }

    private sealed class FakeWhatsAppGateway : IWhatsAppGateway
    {
        public bool IsConfigured => true;
        public string InstanceName => "renaissance-crm";
        public List<(string Phone, string Text)> SentTexts { get; } = [];
        public List<(string Phone, string FileName, byte[] Bytes)> SentPdfs { get; } = [];

        public Task<WhatsAppConnectionStatus> GetConnectionStatusAsync(CancellationToken ct) =>
            Task.FromResult(new WhatsAppConnectionStatus(true, "open", InstanceName));

        public Task<WhatsAppConnectResult> ConnectAndGetQrCodeAsync(CancellationToken ct) =>
            Task.FromResult(new WhatsAppConnectResult("open", null, null, "Conectado"));

        public Task<WhatsAppDeliveryResult> DisconnectAsync(CancellationToken ct) =>
            Task.FromResult(new WhatsAppDeliveryResult(true, "Desconectado"));

        public Task<WhatsAppDeliveryResult> SendTextAsync(string phoneDigits, string text, CancellationToken ct)
        {
            SentTexts.Add((phoneDigits, text));
            return Task.FromResult(new WhatsAppDeliveryResult(true, "OK"));
        }

        public Task<WhatsAppDeliveryResult> SendPdfDocumentAsync(string phoneDigits, byte[] pdfBytes, string fileName, string caption, CancellationToken ct)
        {
            SentPdfs.Add((phoneDigits, fileName, pdfBytes));
            return Task.FromResult(new WhatsAppDeliveryResult(true, "OK"));
        }
    }

    private sealed class WhatsAppTestFactory : WebApplicationFactory<Program>
    {
        public const string Password = "Correct-password-2026";
        private readonly string _databaseName = $"whatsapp_test_{Guid.NewGuid():N}";
        public FakeWhatsAppGateway Gateway { get; } = new();

        protected override void ConfigureWebHost(IWebHostBuilder builder)
        {
            builder.UseEnvironment("Development");
            builder.UseSetting("ConnectionStrings:DefaultConnection", "Host=127.0.0.1;Database=unused;Username=test;Password=test");
            builder.UseSetting("Auth:JwtSigningKey", "whatsapp-automation-test-signing-key-32-bytes");
            builder.ConfigureAppConfiguration((_, config) => config.AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["ConnectionStrings:DefaultConnection"] = "Host=127.0.0.1;Database=unused;Username=test;Password=test",
                ["Auth:JwtSigningKey"] = "whatsapp-automation-test-signing-key-32-bytes",
                ["Security:LoginRateLimitPermitLimit"] = "100",
                ["Security:LoginCsrfRateLimitPermitLimit"] = "100"
            }));
            builder.ConfigureServices(services =>
            {
                services.RemoveAll<DbContextOptions<CrmDbContext>>();
                services.RemoveAll<IDbContextOptionsConfiguration<CrmDbContext>>();
                services.RemoveAll<CrmDbContext>();
                services.AddDbContext<CrmDbContext>(options => options.UseInMemoryDatabase(_databaseName));
                services.AddDataProtection().UseEphemeralDataProtectionProvider();
                services.RemoveAll<IWhatsAppGateway>();
                services.AddSingleton<IWhatsAppGateway>(Gateway);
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

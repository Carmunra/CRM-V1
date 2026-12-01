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
using Renaissance.Api.Auth;
using Renaissance.Api.Data;

namespace Renaissance.Api.Tests;

public sealed class CompanySettingsApiTests
{
    [Fact]
    public async Task Draft_commercial_terms_and_company_settings_are_validated_and_persisted()
    {
        await using var factory = new CompanySettingsApiFactory();
        var (seller, opportunity) = await factory.SeedCommercialAsync();
        var manager = await factory.AddUserAsync("terms.manager@example.test", UserDepartments.Sales, UserProfiles.CommercialManager);
        var admin = await factory.AddUserAsync("terms.admin@example.test", UserDepartments.Admin, UserProfiles.Administrator);
        var master = await factory.AddUserAsync("terms.master@example.test", UserDepartments.Admin, UserProfiles.Administrator, isGlobalMaster: true);

        using var anonymousClient = factory.CreateClient();
        using var sellerClient = factory.CreateClient();
        using var managerClient = factory.CreateClient();
        using var adminClient = factory.CreateClient();
        using var masterClient = factory.CreateClient();
        await LoginAsync(sellerClient, seller.Email);
        await LoginAsync(managerClient, manager.Email);
        await LoginAsync(adminClient, admin.Email);
        await LoginAsync(masterClient, master.Email);

        Assert.Equal(HttpStatusCode.Unauthorized, (await anonymousClient.GetAsync("/api/company-settings")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await adminClient.GetAsync("/api/company-settings")).StatusCode);

        var validIssuer = new
        {
            legalName = "Renaissance Beauty Export LTDA",
            tradeName = "Renaissance Beauty",
            taxId = "12.345.678/0001-99",
            stateRegistration = "123456789",
            address = "Av. Paulista 1000, Sao Paulo - SP",
            phone = "+55 11 99999-0000",
            contactEmail = "export@renaissance.test",
            internationalBankDetails = "SWIFT: TESTBRSP",
            logoUrl = "https://renaissance.test/logo.png"
        };

        using var sellerPut = await sellerClient.PutAsJsonAsync("/api/company-settings", validIssuer);
        Assert.Equal(HttpStatusCode.Forbidden, sellerPut.StatusCode);
        using var managerPut = await managerClient.PutAsJsonAsync("/api/company-settings", validIssuer);
        Assert.Equal(HttpStatusCode.Forbidden, managerPut.StatusCode);

        using var invalidIssuer = await adminClient.PutAsJsonAsync("/api/company-settings", new { legalName = "   " });
        Assert.Equal(HttpStatusCode.BadRequest, invalidIssuer.StatusCode);

        using var savedByAdmin = await adminClient.PutAsJsonAsync("/api/company-settings", validIssuer);
        Assert.Equal(HttpStatusCode.OK, savedByAdmin.StatusCode);
        var issuer = await savedByAdmin.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("Renaissance Beauty Export LTDA", issuer.GetProperty("legalName").GetString());
        Assert.Equal("Renaissance Beauty", issuer.GetProperty("tradeName").GetString());

        var readBySeller = await sellerClient.GetFromJsonAsync<JsonElement>("/api/company-settings");
        Assert.Equal("export@renaissance.test", readBySeller.GetProperty("contactEmail").GetString());

        using var updatedByMaster = await masterClient.PutAsJsonAsync("/api/company-settings", new
        {
            legalName = "Renaissance Beauty Global LTDA",
            tradeName = "Renaissance",
            taxId = "12.345.678/0001-99",
            address = "Av. Paulista 1000, Sao Paulo - SP",
            phone = "+55 11 99999-0000",
            contactEmail = "global@renaissance.test"
        });
        Assert.Equal(HttpStatusCode.OK, updatedByMaster.StatusCode);

        var auditCount = await factory.CountAuditLogsAsync("configuracao_empresa");
        Assert.Equal(2, auditCount);

        var collection = $"/api/opportunities/{opportunity.Id}/proposals";
        using var created = await sellerClient.PostAsJsonAsync(collection, new
        {
            items = new[] { new { description = "Linha Exportacao", quantity = 10, unitPrice = 10.00m } },
            discountAmount = 15.00m,
            freightAmount = 25.00m,
            validUntil = "2026-12-31",
            commercialTerms = "FOB Miami · 50% advance",
            language = "EN"
        });
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        var draft = await created.Content.ReadFromJsonAsync<JsonElement>();
        var proposalId = draft.GetProperty("id").GetGuid();
        var itemId = Assert.Single(draft.GetProperty("items").EnumerateArray()).GetProperty("id").GetGuid();
        var revision = draft.GetProperty("revision").GetInt32();
        Assert.Equal(100.00m, draft.GetProperty("subtotal").GetDecimal());
        Assert.Equal(15.00m, draft.GetProperty("discountAmount").GetDecimal());
        Assert.Equal(25.00m, draft.GetProperty("freightAmount").GetDecimal());
        Assert.Equal(110.00m, draft.GetProperty("total").GetDecimal());
        Assert.Equal("2026-12-31", draft.GetProperty("validUntil").GetString());
        Assert.Equal("FOB Miami · 50% advance", draft.GetProperty("commercialTerms").GetString());
        Assert.Equal("EN", draft.GetProperty("language").GetString());

        var route = $"/api/proposals/{proposalId}";
        foreach (var (discount, freight, language) in new (decimal, decimal, string)[]
                 {
                     (-1m, 0m, "EN"),
                     (100.01m, 0m, "EN"),
                     (10.001m, 0m, "EN"),
                     (0m, -0.01m, "EN"),
                     (0m, 5.001m, "EN"),
                     (0m, 0m, "FR")
                 })
        {
            using var invalid = await sellerClient.PutAsJsonAsync(route, new
            {
                revision,
                items = new[] { new { id = itemId, description = "Linha Exportacao", quantity = 10, unitPrice = 10.00m } },
                discountAmount = discount,
                freightAmount = freight,
                language
            });
            Assert.Equal(HttpStatusCode.BadRequest, invalid.StatusCode);
        }

        var reloaded = await sellerClient.GetFromJsonAsync<JsonElement>(route);
        Assert.Equal(100.00m, reloaded.GetProperty("subtotal").GetDecimal());
        Assert.Equal(15.00m, reloaded.GetProperty("discountAmount").GetDecimal());
        Assert.Equal(25.00m, reloaded.GetProperty("freightAmount").GetDecimal());
        Assert.Equal(110.00m, reloaded.GetProperty("total").GetDecimal());
        Assert.Equal("2026-12-31", reloaded.GetProperty("validUntil").GetString());
        Assert.Equal("FOB Miami · 50% advance", reloaded.GetProperty("commercialTerms").GetString());
        Assert.Equal("EN", reloaded.GetProperty("language").GetString());
    }

    private static async Task LoginAsync(HttpClient client, string email)
    {
        client.DefaultRequestHeaders.Add("X-CSRF-TOKEN", await GetCsrfAsync(client, "/api/auth/login-csrf"));
        using var login = await client.PostAsJsonAsync("/api/auth/login", new { Email = email, Password = CompanySettingsApiFactory.Password });
        Assert.Equal(HttpStatusCode.OK, login.StatusCode);
        client.DefaultRequestHeaders.Remove("X-CSRF-TOKEN");
        client.DefaultRequestHeaders.Add("X-CSRF-TOKEN", await GetCsrfAsync(client, "/api/auth/csrf"));
    }

    private static async Task<string> GetCsrfAsync(HttpClient client, string path)
    {
        var payload = await client.GetFromJsonAsync<JsonElement>(path);
        return payload.GetProperty("csrfToken").GetString()!;
    }

    private sealed class CompanySettingsApiFactory : WebApplicationFactory<Program>
    {
        public const string Password = "Company-test-password-2026";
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
            builder.UseSetting("Auth:JwtSigningKey", "company-test-signing-key-at-least-32-bytes");
            builder.UseSetting("ConnectionStrings:DefaultConnection", "Host=127.0.0.1;Database=unused;Username=test");
            builder.ConfigureServices(services =>
            {
                services.AddDataProtection().UseEphemeralDataProtectionProvider();
                services.RemoveAll<IDbContextOptionsConfiguration<CrmDbContext>>();
                services.RemoveAll<DbContextOptions<CrmDbContext>>();
                services.RemoveAll<CrmDbContext>();
                services.AddDbContext<CrmDbContext>(options => options.UseInMemoryDatabase(databaseName));
            });
        }

        public async Task<(User Seller, Opportunity Opportunity)> SeedCommercialAsync()
        {
            var seller = await AddUserAsync("terms.seller@example.test", UserDepartments.Sales, UserProfiles.Commercial);
            using var scope = Services.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<CrmDbContext>();
            var customer = new Client
            {
                CompanyName = "Cliente Export",
                ContactName = "Contato",
                ContactEmail = "contact@export.test",
                ContactPhone = "+595991123456",
                Instagram = "https://instagram.com/exporttest",
                Website = "https://export.test",
                SupplierType = SupplierType.Distributor,
                ResponsibleUserId = seller.Id
            };
            var opportunity = new Opportunity
            {
                Title = "Pedido internacional",
                ClientId = customer.Id,
                ResponsibleUserId = seller.Id
            };
            db.AddRange(customer, opportunity);
            await db.SaveChangesAsync();
            return (seller, opportunity);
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

        public async Task<int> CountAuditLogsAsync(string entity)
        {
            using var scope = Services.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<CrmDbContext>();
            return await db.AuditLogs.CountAsync(log => log.Entity == entity);
        }
    }
}

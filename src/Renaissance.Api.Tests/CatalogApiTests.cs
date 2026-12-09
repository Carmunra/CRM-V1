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

public sealed class CatalogApiTests
{
    [Fact]
    public async Task Catalog_prices_can_be_changed_only_by_authorized_managers()
    {
        await using var factory = new CatalogApiFactory();
        var manager = await factory.AddUserAsync("catalog.manager@example.test", UserDepartments.Sales, UserProfiles.CommercialManager);
        var seller = await factory.AddUserAsync("catalog.seller@example.test", UserDepartments.Sales, UserProfiles.Commercial);
        var admin = await factory.AddUserAsync("catalog.admin@example.test", UserDepartments.Admin, UserProfiles.Administrator);
        var master = await factory.AddUserAsync("catalog.master@example.test", UserDepartments.Admin, UserProfiles.Administrator, isGlobalMaster: true);

        using var managerClient = factory.CreateClient();
        using var sellerClient = factory.CreateClient();
        using var adminClient = factory.CreateClient();
        using var masterClient = factory.CreateClient();
        await LoginAsync(managerClient, manager.Email);
        await LoginAsync(sellerClient, seller.Email);
        await LoginAsync(adminClient, admin.Email);
        await LoginAsync(masterClient, master.Email);

        using var created = await managerClient.PostAsJsonAsync("/api/catalog/products", new
        {
            name = "Botulax 100U",
            referencePrice = 45.00m,
            minimumPrice = 38.50m
        });
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        var product = await created.Content.ReadFromJsonAsync<JsonElement>();
        var productId = product.GetProperty("id").GetGuid();
        Assert.Equal("Botulax 100U", product.GetProperty("name").GetString());
        Assert.Equal(45.00m, product.GetProperty("referencePrice").GetDecimal());
        Assert.Equal(38.50m, product.GetProperty("minimumPrice").GetDecimal());

        var sellerList = await sellerClient.GetFromJsonAsync<JsonElement>("/api/catalog/products");
        var listed = Assert.Single(sellerList.EnumerateArray());
        Assert.Equal(productId, listed.GetProperty("id").GetGuid());
        Assert.Equal(45.00m, listed.GetProperty("referencePrice").GetDecimal());
        Assert.Equal(38.50m, listed.GetProperty("minimumPrice").GetDecimal());

        using var sellerCreate = await sellerClient.PostAsJsonAsync("/api/catalog/products", new
        {
            name = "Produto sem permissão",
            referencePrice = 10m,
            minimumPrice = 8m
        });
        Assert.Equal(HttpStatusCode.Forbidden, sellerCreate.StatusCode);

        using var sellerUpdate = await sellerClient.PutAsJsonAsync($"/api/catalog/products/{productId}", new
        {
            name = "Botulax adulterado",
            referencePrice = 1m,
            minimumPrice = 1m
        });
        Assert.Equal(HttpStatusCode.Forbidden, sellerUpdate.StatusCode);

        using var adminGet = await adminClient.GetAsync("/api/catalog/products");
        Assert.Equal(HttpStatusCode.Forbidden, adminGet.StatusCode);
        using var adminCreate = await adminClient.PostAsJsonAsync("/api/catalog/products", new
        {
            name = "Produto ADM",
            referencePrice = 10m,
            minimumPrice = 8m
        });
        Assert.Equal(HttpStatusCode.Forbidden, adminCreate.StatusCode);
        using var adminUpdate = await adminClient.PutAsJsonAsync($"/api/catalog/products/{productId}", new
        {
            name = "Botulax ADM",
            referencePrice = 10m,
            minimumPrice = 8m
        });
        Assert.Equal(HttpStatusCode.Forbidden, adminUpdate.StatusCode);

        foreach (var (name, referencePrice, minimumPrice) in new (string, decimal, decimal)[]
                 {
                     ("", 40m, 30m),
                     ("Botulax 100U", 0m, 30m),
                     ("Botulax 100U", 40m, 0m),
                     ("Botulax 100U", 40.001m, 30m),
                     ("Botulax 100U", 40m, 30.001m),
                     ("Botulax 100U", 30m, 35m)
                 })
        {
            using var invalid = await managerClient.PutAsJsonAsync($"/api/catalog/products/{productId}", new
            {
                name,
                referencePrice,
                minimumPrice
            });
            Assert.Equal(HttpStatusCode.BadRequest, invalid.StatusCode);
        }

        using var missingUpdate = await managerClient.PutAsJsonAsync($"/api/catalog/products/{Guid.NewGuid()}", new
        {
            name = "Inexistente",
            referencePrice = 20m,
            minimumPrice = 15m
        });
        Assert.Equal(HttpStatusCode.NotFound, missingUpdate.StatusCode);

        using var managerUpdate = await managerClient.PutAsJsonAsync($"/api/catalog/products/{productId}", new
        {
            name = "Botulax 100U Export",
            referencePrice = 48.00m,
            minimumPrice = 40.00m
        });
        Assert.Equal(HttpStatusCode.OK, managerUpdate.StatusCode);

        var afterManagerUpdate = await sellerClient.GetFromJsonAsync<JsonElement>($"/api/catalog/products/{productId}");
        Assert.Equal("Botulax 100U Export", afterManagerUpdate.GetProperty("name").GetString());
        Assert.Equal(48.00m, afterManagerUpdate.GetProperty("referencePrice").GetDecimal());
        Assert.Equal(40.00m, afterManagerUpdate.GetProperty("minimumPrice").GetDecimal());

        using var masterCreate = await masterClient.PostAsJsonAsync("/api/catalog/products", new
        {
            name = "Revolax Deep",
            referencePrice = 25.00m,
            minimumPrice = 20.00m
        });
        Assert.Equal(HttpStatusCode.Created, masterCreate.StatusCode);
        var masterProductId = (await masterCreate.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid();

        using var masterUpdate = await masterClient.PutAsJsonAsync($"/api/catalog/products/{masterProductId}", new
        {
            name = "Revolax Deep Lidocaine",
            referencePrice = 27.50m,
            minimumPrice = 22.00m
        });
        Assert.Equal(HttpStatusCode.OK, masterUpdate.StatusCode);

        var finalList = await sellerClient.GetFromJsonAsync<JsonElement>("/api/catalog/products");
        var products = finalList.EnumerateArray().ToDictionary(item => item.GetProperty("id").GetGuid());
        Assert.Equal(2, products.Count);
        Assert.Equal(48.00m, products[productId].GetProperty("referencePrice").GetDecimal());
        Assert.Equal(40.00m, products[productId].GetProperty("minimumPrice").GetDecimal());
        Assert.Equal("Revolax Deep Lidocaine", products[masterProductId].GetProperty("name").GetString());
        Assert.Equal(27.50m, products[masterProductId].GetProperty("referencePrice").GetDecimal());
        Assert.Equal(22.00m, products[masterProductId].GetProperty("minimumPrice").GetDecimal());
    }

    [Fact]
    public async Task Catalog_supports_three_offer_pricing_tiers_presentation_and_validates_order()
    {
        await using var factory = new CatalogApiFactory();
        var manager = await factory.AddUserAsync("tiers.manager@example.test", UserDepartments.Sales, UserProfiles.CommercialManager);
        using var managerClient = factory.CreateClient();
        await LoginAsync(managerClient, manager.Email);

        // Ordem invalida das faixas deve retornar 400
        using var invalidTiers = await managerClient.PostAsJsonAsync("/api/catalog/products", new
        {
            name = "Botulax",
            presentation = "100U",
            referencePrice = 30m,
            minimumPrice = 26m,
            firstOffer = 28m,
            secondOffer = 30m,
            specialOffer = 26m
        });
        Assert.Equal(HttpStatusCode.BadRequest, invalidTiers.StatusCode);

        // Criacao usando apenas as 3 faixas (auto-preenche referencePrice e minimumPrice)
        using var created = await managerClient.PostAsJsonAsync("/api/catalog/products", new
        {
            name = "Botulax",
            presentation = "100U",
            category = "Toxins",
            referencePrice = 0m,
            minimumPrice = 0m,
            firstOffer = 30.00m,
            secondOffer = 28.00m,
            specialOffer = 26.00m,
            unitsPerBox = 50,
            unitLabel = "vial",
            note = "Special price from at least 100 vials",
            description = "Botulinum toxin type A",
            sortOrder = 1
        });
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        var product = await created.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("100U", product.GetProperty("presentation").GetString());
        Assert.Equal("Toxins", product.GetProperty("category").GetString());
        Assert.Equal(30.00m, product.GetProperty("referencePrice").GetDecimal());
        Assert.Equal(26.00m, product.GetProperty("minimumPrice").GetDecimal());
        Assert.Equal(30.00m, product.GetProperty("firstOffer").GetDecimal());
        Assert.Equal(28.00m, product.GetProperty("secondOffer").GetDecimal());
        Assert.Equal(26.00m, product.GetProperty("specialOffer").GetDecimal());
        Assert.Equal(50, product.GetProperty("unitsPerBox").GetInt32());
        Assert.Equal("vial", product.GetProperty("unitLabel").GetString());
        Assert.Equal("Special price from at least 100 vials", product.GetProperty("note").GetString());

        var productId = product.GetProperty("id").GetGuid();
        using var pdfResp = await managerClient.GetAsync($"/api/catalog/products/{productId}/datasheet.pdf");
        Assert.Equal(HttpStatusCode.OK, pdfResp.StatusCode);
        Assert.Equal("application/pdf", pdfResp.Content.Headers.ContentType?.MediaType);
        var pdfBytes = await pdfResp.Content.ReadAsByteArrayAsync();
        Assert.StartsWith("%PDF-1.4", System.Text.Encoding.ASCII.GetString(pdfBytes, 0, 8));
    }

    private static async Task LoginAsync(HttpClient client, string email)
    {
        client.DefaultRequestHeaders.Add("X-CSRF-TOKEN", await GetCsrfAsync(client, "/api/auth/login-csrf"));
        using var login = await client.PostAsJsonAsync("/api/auth/login", new { Email = email, Password = CatalogApiFactory.Password });
        Assert.Equal(HttpStatusCode.OK, login.StatusCode);
        client.DefaultRequestHeaders.Remove("X-CSRF-TOKEN");
        client.DefaultRequestHeaders.Add("X-CSRF-TOKEN", await GetCsrfAsync(client, "/api/auth/csrf"));
    }

    private static async Task<string> GetCsrfAsync(HttpClient client, string path)
    {
        var payload = await client.GetFromJsonAsync<JsonElement>(path);
        return payload.GetProperty("csrfToken").GetString()!;
    }

    private sealed class CatalogApiFactory : WebApplicationFactory<Program>
    {
        public const string Password = "Catalog-test-password-2026";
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
            builder.UseSetting("Auth:JwtSigningKey", "catalog-test-signing-key-at-least-32-bytes");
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

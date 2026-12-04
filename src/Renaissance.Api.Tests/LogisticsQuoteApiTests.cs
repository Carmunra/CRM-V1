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

public sealed class LogisticsQuoteApiTests
{
    [Fact]
    public async Task Proposal_logistics_assessment_computes_stock_cubage_lead_time_and_enforces_ownership()
    {
        await using var factory = new QuoteApiFactory();
        var manager = await factory.AddUserAsync("q1.manager@example.test", UserDepartments.Sales, UserProfiles.CommercialManager);
        var seller1 = await factory.AddUserAsync("q1.seller1@example.test", UserDepartments.Sales, UserProfiles.Commercial);
        var seller2 = await factory.AddUserAsync("q1.seller2@example.test", UserDepartments.Sales, UserProfiles.Commercial);
        var logistics = await factory.AddUserAsync("q1.log@example.test", UserDepartments.Logistics, UserProfiles.Logistics);

        using var managerClient = factory.CreateClient();
        using var seller1Client = factory.CreateClient();
        using var seller2Client = factory.CreateClient();
        using var logisticsClient = factory.CreateClient();
        await LoginAsync(managerClient, manager.Email);
        await LoginAsync(seller1Client, seller1.Email);
        await LoginAsync(seller2Client, seller2.Email);
        await LoginAsync(logisticsClient, logistics.Email);

        var p1Id = await CreateCatalogProductAsync(managerClient, "Aurora PN 2ml", 50m, 40m);
        var p2Id = await CreateCatalogProductAsync(managerClient, "Botulax 100U", 40m, 32m);

        Assert.Equal(HttpStatusCode.OK, (await logisticsClient.PutAsJsonAsync($"/api/logistics/products/{p1Id}/specs", new
        {
            sku = "AUR-2ML",
            unitsPerBox = 12,
            boxLengthCm = 30m,
            boxWidthCm = 20m,
            boxHeightCm = 25m,
            boxGrossWeightKg = 4.5m,
            isActive = true
        })).StatusCode);

        Assert.Equal(HttpStatusCode.OK, (await logisticsClient.PutAsJsonAsync($"/api/logistics/products/{p2Id}/specs", new
        {
            sku = "BOT-100U",
            unitsPerBox = 10,
            boxLengthCm = 25m,
            boxWidthCm = 20m,
            boxHeightCm = 20m,
            boxGrossWeightKg = 3.0m,
            isActive = true
        })).StatusCode);

        Assert.Equal(HttpStatusCode.Created, (await logisticsClient.PostAsJsonAsync("/api/logistics/inventory/lots", new
        {
            productId = p1Id,
            lotNumber = "LOT-P1",
            initialQuantity = 100,
            reason = "Estoque inicial P1"
        })).StatusCode);

        Assert.Equal(HttpStatusCode.Created, (await logisticsClient.PostAsJsonAsync("/api/logistics/inventory/lots", new
        {
            productId = p2Id,
            lotNumber = "LOT-P2",
            initialQuantity = 10,
            reason = "Estoque inicial P2"
        })).StatusCode);

        Assert.Equal(HttpStatusCode.Created, (await logisticsClient.PostAsJsonAsync("/api/logistics/lead-times", new
        {
            destinationCountry = "US",
            modal = "Air",
            estimatedBusinessDays = 7,
            notes = "Expresso aéreo"
        })).StatusCode);

        var (oppId, _) = await CreateClientAndOpportunityAsync(seller1Client, seller1.Id, "Clinic Miami", "United States");

        using var draft1Res = await seller1Client.PostAsJsonAsync($"/api/opportunities/{oppId}/proposals", new
        {
            items = new object[]
            {
                new { catalogProductId = p1Id, quantity = 25, unitPrice = 50m },
                new { catalogProductId = p2Id, quantity = 25, unitPrice = 40m },
                new { description = "Material promocional", quantity = 5, unitPrice = 10m }
            }
        });
        Assert.Equal(HttpStatusCode.Created, draft1Res.StatusCode);
        var draft1Id = (await draft1Res.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid();

        // Another seller cannot read assessment
        using var forbiddenRes = await seller2Client.GetAsync($"/api/proposals/{draft1Id}/logistics-assessment?country=US&modal=Air");
        Assert.Equal(HttpStatusCode.Forbidden, forbiddenRes.StatusCode);

        // Owner reads full assessment
        using var assessRes = await seller1Client.GetAsync($"/api/proposals/{draft1Id}/logistics-assessment?country=US&modal=Air");
        Assert.Equal(HttpStatusCode.OK, assessRes.StatusCode);
        var assess = await assessRes.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("US", assess.GetProperty("destinationCountry").GetString());
        Assert.Equal("Air", assess.GetProperty("modal").GetString());
        Assert.Equal(7, assess.GetProperty("standardLeadTimeDays").GetInt32());
        Assert.True(assess.GetProperty("hasOutOfStockItems").GetBoolean());
        Assert.True(assess.GetProperty("needsLogisticsQuote").GetBoolean());
        Assert.Equal(6, assess.GetProperty("totalEstimatedBoxes").GetInt32());
        Assert.Equal(0.075m, assess.GetProperty("totalVolumeM3").GetDecimal());
        Assert.Equal(22.5m, assess.GetProperty("totalGrossWeightKg").GetDecimal());

        var items = assess.GetProperty("items").EnumerateArray().ToArray();
        Assert.Equal(3, items.Length);
        Assert.Equal("InStock", items[0].GetProperty("stockStatus").GetString());
        Assert.Equal(0, items[0].GetProperty("shortfallQuantity").GetInt32());
        Assert.Equal("OutOfStock", items[1].GetProperty("stockStatus").GetString());
        Assert.Equal(15, items[1].GetProperty("shortfallQuantity").GetInt32());
        Assert.Equal("FreeItem", items[2].GetProperty("stockStatus").GetString());

        // Proposal with only in-stock item and configured route does not require quote
        using var draft2Res = await seller1Client.PostAsJsonAsync($"/api/opportunities/{oppId}/proposals", new
        {
            items = new object[]
            {
                new { catalogProductId = p1Id, quantity = 25, unitPrice = 50m }
            }
        });
        Assert.Equal(HttpStatusCode.Created, draft2Res.StatusCode);
        var draft2Id = (await draft2Res.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid();

        var assess2 = await seller1Client.GetFromJsonAsync<JsonElement>($"/api/proposals/{draft2Id}/logistics-assessment?country=US&modal=Air");
        Assert.False(assess2.GetProperty("hasOutOfStockItems").GetBoolean());
        Assert.False(assess2.GetProperty("needsLogisticsQuote").GetBoolean());
        Assert.Equal(7, assess2.GetProperty("standardLeadTimeDays").GetInt32());
    }

    [Fact]
    public async Task Logistics_quote_lifecycle_enforces_conditional_trigger_rbac_and_hides_commercial_prices()
    {
        await using var factory = new QuoteApiFactory();
        var manager = await factory.AddUserAsync("q2.manager@example.test", UserDepartments.Sales, UserProfiles.CommercialManager);
        var seller1 = await factory.AddUserAsync("q2.seller1@example.test", UserDepartments.Sales, UserProfiles.Commercial);
        var seller2 = await factory.AddUserAsync("q2.seller2@example.test", UserDepartments.Sales, UserProfiles.Commercial);
        var admin = await factory.AddUserAsync("q2.admin@example.test", UserDepartments.Admin, UserProfiles.Administrator);
        var logistics = await factory.AddUserAsync("q2.log@example.test", UserDepartments.Logistics, UserProfiles.Logistics);

        using var managerClient = factory.CreateClient();
        using var seller1Client = factory.CreateClient();
        using var seller2Client = factory.CreateClient();
        using var adminClient = factory.CreateClient();
        using var logisticsClient = factory.CreateClient();
        await LoginAsync(managerClient, manager.Email);
        await LoginAsync(seller1Client, seller1.Email);
        await LoginAsync(seller2Client, seller2.Email);
        await LoginAsync(adminClient, admin.Email);
        await LoginAsync(logisticsClient, logistics.Email);

        var pInStock = await CreateCatalogProductAsync(managerClient, "Produto Em Estoque", 50m, 40m);
        var pShort = await CreateCatalogProductAsync(managerClient, "Produto Sem Estoque", 80m, 65m);

        Assert.Equal(HttpStatusCode.Created, (await logisticsClient.PostAsJsonAsync("/api/logistics/inventory/lots", new
        {
            productId = pInStock,
            lotNumber = "LOT-OK",
            initialQuantity = 100,
            reason = "Saldo inicial"
        })).StatusCode);

        Assert.Equal(HttpStatusCode.Created, (await logisticsClient.PostAsJsonAsync("/api/logistics/inventory/lots", new
        {
            productId = pShort,
            lotNumber = "LOT-LOW",
            initialQuantity = 5,
            reason = "Saldo baixo"
        })).StatusCode);

        var (oppId, _) = await CreateClientAndOpportunityAsync(seller1Client, seller1.Id, "Distribuidora Bogota", "Colombia");

        using var inStockDraftRes = await seller1Client.PostAsJsonAsync($"/api/opportunities/{oppId}/proposals", new
        {
            items = new object[] { new { catalogProductId = pInStock, quantity = 10, unitPrice = 50m } }
        });
        var inStockDraftId = (await inStockDraftRes.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid();

        using var outDraftRes = await seller1Client.PostAsJsonAsync($"/api/opportunities/{oppId}/proposals", new
        {
            items = new object[] { new { catalogProductId = pShort, quantity = 20, unitPrice = 80m } }
        });
        var outDraftId = (await outDraftRes.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid();

        // In stock + not special freight -> 400 Bad Request
        using var rejectedQuote = await seller1Client.PostAsJsonAsync($"/api/proposals/{inStockDraftId}/logistics-quotes", new
        {
            destinationCountry = "CO",
            modal = "Air",
            specialFreight = false
        });
        Assert.Equal(HttpStatusCode.BadRequest, rejectedQuote.StatusCode);

        // In stock + specialFreight = true -> 201 Created, then seller cancels
        using var specialRes = await seller1Client.PostAsJsonAsync($"/api/proposals/{inStockDraftId}/logistics-quotes", new
        {
            destinationCountry = "CO",
            modal = "Courier",
            specialFreight = true,
            notes = "Cadeia fria dedicada"
        });
        Assert.Equal(HttpStatusCode.Created, specialRes.StatusCode);
        var specialQuote = await specialRes.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("SpecialFreight", specialQuote.GetProperty("triggerReason").GetString());
        var specialQuoteId = specialQuote.GetProperty("id").GetGuid();

        using var cancelRes = await seller1Client.PostAsync($"/api/proposals/{inStockDraftId}/logistics-quotes/{specialQuoteId}/cancel", null);
        Assert.Equal(HttpStatusCode.OK, cancelRes.StatusCode);
        Assert.Equal("Cancelled", (await cancelRes.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("status").GetString());

        // Out of stock -> 201 Created
        using var outQuoteRes = await seller1Client.PostAsJsonAsync($"/api/proposals/{outDraftId}/logistics-quotes", new
        {
            destinationCountry = "co",
            modal = "Air",
            specialFreight = false,
            notes = "Urgente para cliente"
        });
        Assert.Equal(HttpStatusCode.Created, outQuoteRes.StatusCode);
        var outQuote = await outQuoteRes.Content.ReadFromJsonAsync<JsonElement>();
        var outQuoteId = outQuote.GetProperty("id").GetGuid();
        Assert.Equal("CO", outQuote.GetProperty("destinationCountry").GetString());
        Assert.Equal("OutOfStock", outQuote.GetProperty("triggerReason").GetString());
        Assert.Equal("Pending", outQuote.GetProperty("status").GetString());

        // Second pending quote for same proposal -> 409 Conflict
        using var dupQuote = await seller1Client.PostAsJsonAsync($"/api/proposals/{outDraftId}/logistics-quotes", new
        {
            destinationCountry = "CO",
            modal = "Sea",
            specialFreight = true
        });
        Assert.Equal(HttpStatusCode.Conflict, dupQuote.StatusCode);

        // Ownership & RBAC checks
        Assert.Equal(HttpStatusCode.Forbidden, (await seller2Client.GetAsync($"/api/proposals/{outDraftId}/logistics-quotes")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await seller2Client.PostAsync($"/api/proposals/{outDraftId}/logistics-quotes/{outQuoteId}/cancel", null)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await seller1Client.GetAsync("/api/logistics/quotes?status=Pending")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await managerClient.GetAsync("/api/logistics/quotes?status=Pending")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await adminClient.GetAsync("/api/logistics/quotes?status=Pending")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await seller1Client.PostAsJsonAsync($"/api/logistics/quotes/{outQuoteId}/respond", new
        {
            estimatedLeadTimeDays = 10
        })).StatusCode);

        // Logistics lists queue without commercial prices
        using var queueRes = await logisticsClient.GetAsync("/api/logistics/quotes?status=Pending");
        Assert.Equal(HttpStatusCode.OK, queueRes.StatusCode);
        var queueRaw = await queueRes.Content.ReadAsStringAsync();
        Assert.DoesNotContain("unitPrice", queueRaw, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("subtotal", queueRaw, StringComparison.OrdinalIgnoreCase);
        var queueJson = JsonDocument.Parse(queueRaw).RootElement;
        var pendingItem = Assert.Single(queueJson.EnumerateArray());
        Assert.Equal(outQuoteId, pendingItem.GetProperty("id").GetGuid());
        Assert.Equal(15, pendingItem.GetProperty("items")[0].GetProperty("shortfallQuantity").GetInt32());

        // Logistics responds
        using var respondRes = await logisticsClient.PostAsJsonAsync($"/api/logistics/quotes/{outQuoteId}/respond", new
        {
            estimatedLeadTimeDays = 14,
            estimatedFreightUsd = 380.00m,
            notes = "Reposição em 7d + 7d aéreo"
        });
        Assert.Equal(HttpStatusCode.OK, respondRes.StatusCode);
        var answered = await respondRes.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("Answered", answered.GetProperty("status").GetString());
        Assert.Equal(14, answered.GetProperty("estimatedLeadTimeDays").GetInt32());
        Assert.Equal(380.00m, answered.GetProperty("estimatedFreightUsd").GetDecimal());

        // Re-responding answered quote -> 409 Conflict
        using var repeatRespond = await logisticsClient.PostAsJsonAsync($"/api/logistics/quotes/{outQuoteId}/respond", new
        {
            estimatedLeadTimeDays = 20
        });
        Assert.Equal(HttpStatusCode.Conflict, repeatRespond.StatusCode);

        // Seller sees answered quote
        var sellerQuotes = await seller1Client.GetFromJsonAsync<JsonElement>($"/api/proposals/{outDraftId}/logistics-quotes");
        var listed = Assert.Single(sellerQuotes.EnumerateArray());
        Assert.Equal("Answered", listed.GetProperty("status").GetString());
        Assert.Equal(14, listed.GetProperty("estimatedLeadTimeDays").GetInt32());
        Assert.Equal(380.00m, listed.GetProperty("estimatedFreightUsd").GetDecimal());
    }

    [Fact]
    public async Task Pending_logistics_quote_blocks_proposal_issuance_and_draft_edit_marks_quote_stale()
    {
        await using var factory = new QuoteApiFactory();
        var admin = await factory.AddUserAsync("q3.admin@example.test", UserDepartments.Admin, UserProfiles.Administrator);
        var manager = await factory.AddUserAsync("q3.manager@example.test", UserDepartments.Sales, UserProfiles.CommercialManager);
        var seller = await factory.AddUserAsync("q3.seller@example.test", UserDepartments.Sales, UserProfiles.Commercial);
        var logistics = await factory.AddUserAsync("q3.log@example.test", UserDepartments.Logistics, UserProfiles.Logistics);

        using var adminClient = factory.CreateClient();
        using var managerClient = factory.CreateClient();
        using var sellerClient = factory.CreateClient();
        using var logisticsClient = factory.CreateClient();
        await LoginAsync(adminClient, admin.Email);
        await LoginAsync(managerClient, manager.Email);
        await LoginAsync(sellerClient, seller.Email);
        await LoginAsync(logisticsClient, logistics.Email);

        Assert.Equal(HttpStatusCode.OK, (await adminClient.PutAsJsonAsync("/api/company-settings", new
        {
            legalName = "Renaissance Bio Global LTDA"
        })).StatusCode);

        var pId = await CreateCatalogProductAsync(managerClient, "Produto Sob Encomenda", 60m, 50m);
        var (oppId, _) = await CreateClientAndOpportunityAsync(sellerClient, seller.Id, "Clinica Lisboa", "Portugal");

        using var draftRes = await sellerClient.PostAsJsonAsync($"/api/opportunities/{oppId}/proposals", new
        {
            items = new object[] { new { catalogProductId = pId, quantity = 10, unitPrice = 60m } }
        });
        Assert.Equal(HttpStatusCode.Created, draftRes.StatusCode);
        var draft = await draftRes.Content.ReadFromJsonAsync<JsonElement>();
        var draftId = draft.GetProperty("id").GetGuid();

        using var quoteRes = await sellerClient.PostAsJsonAsync($"/api/proposals/{draftId}/logistics-quotes", new
        {
            destinationCountry = "PT",
            modal = "Air",
            specialFreight = false
        });
        Assert.Equal(HttpStatusCode.Created, quoteRes.StatusCode);
        var quoteId = (await quoteRes.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid();

        // Issuance must be blocked while quote is Pending for current revision
        using var blockedIssue = await sellerClient.PostAsJsonAsync($"/api/proposals/{draftId}/versions", new
        {
            revision = 1,
            idempotencyKey = "issue-blocked-1"
        });
        Assert.Equal(HttpStatusCode.BadRequest, blockedIssue.StatusCode);

        // Logistics answers -> issuance succeeds
        using var respondRes = await logisticsClient.PostAsJsonAsync($"/api/logistics/quotes/{quoteId}/respond", new
        {
            estimatedLeadTimeDays = 10,
            estimatedFreightUsd = 200.00m,
            notes = "Confirmado"
        });
        Assert.Equal(HttpStatusCode.OK, respondRes.StatusCode);

        using var okIssue = await sellerClient.PostAsJsonAsync($"/api/proposals/{draftId}/versions", new
        {
            revision = 1,
            idempotencyKey = "issue-ok-1"
        });
        Assert.Equal(HttpStatusCode.Created, okIssue.StatusCode);

        // Editing proposal advances revision to 2 -> previous quote becomes stale
        using var editRes = await sellerClient.PutAsJsonAsync($"/api/proposals/{draftId}", new
        {
            revision = 1,
            freightAmount = 200.00m,
            items = new object[] { new { catalogProductId = pId, quantity = 10, unitPrice = 60m } }
        });
        Assert.Equal(HttpStatusCode.OK, editRes.StatusCode);

        var assessment = await sellerClient.GetFromJsonAsync<JsonElement>($"/api/proposals/{draftId}/logistics-assessment?country=PT&modal=Air");
        Assert.Equal(2, assessment.GetProperty("proposalRevision").GetInt32());
        Assert.True(assessment.GetProperty("latestQuote").GetProperty("isStale").GetBoolean());
    }

    private static async Task<Guid> CreateCatalogProductAsync(HttpClient client, string name, decimal refPrice, decimal minPrice)
    {
        using var res = await client.PostAsJsonAsync("/api/catalog/products", new
        {
            name,
            referencePrice = refPrice,
            minimumPrice = minPrice
        });
        Assert.Equal(HttpStatusCode.Created, res.StatusCode);
        return (await res.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid();
    }

    private static async Task<(Guid OpportunityId, Guid ClientId)> CreateClientAndOpportunityAsync(HttpClient client, Guid responsibleUserId, string companyName, string country)
    {
        using var cRes = await client.PostAsJsonAsync("/api/clients", new
        {
            companyName,
            country,
            contactPhone = "+1 305 555 0100",
            responsibleUserId
        });
        Assert.Equal(HttpStatusCode.Created, cRes.StatusCode);
        var clientId = (await cRes.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid();

        using var oRes = await client.PostAsJsonAsync("/api/opportunities", new
        {
            clientId,
            title = $"Exportação {companyName}",
            destinationCountry = country
        });
        Assert.Equal(HttpStatusCode.Created, oRes.StatusCode);
        var oppId = (await oRes.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid();
        return (oppId, clientId);
    }

    private static async Task LoginAsync(HttpClient client, string email)
    {
        client.DefaultRequestHeaders.Remove("X-CSRF-TOKEN");
        client.DefaultRequestHeaders.Add("X-CSRF-TOKEN", await GetCsrfAsync(client, "/api/auth/login-csrf"));
        using var login = await client.PostAsJsonAsync("/api/auth/login", new { Email = email, Password = QuoteApiFactory.Password });
        Assert.Equal(HttpStatusCode.OK, login.StatusCode);
        client.DefaultRequestHeaders.Remove("X-CSRF-TOKEN");
        client.DefaultRequestHeaders.Add("X-CSRF-TOKEN", await GetCsrfAsync(client, "/api/auth/csrf"));
    }

    private static async Task<string> GetCsrfAsync(HttpClient client, string path)
    {
        var payload = await client.GetFromJsonAsync<JsonElement>(path);
        return payload.GetProperty("csrfToken").GetString()!;
    }

    private sealed class QuoteApiFactory : WebApplicationFactory<Program>
    {
        public const string Password = "Logistics-quote-password-2026";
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
            builder.UseSetting("Auth:JwtSigningKey", "logistics-quote-signing-key-at-least-32-bytes");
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

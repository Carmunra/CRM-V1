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
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Renaissance.Api.Auth;
using Renaissance.Api.Data;

namespace Renaissance.Api.Tests;

public sealed class MvpEndToEndTests
{
    [Fact]
    public async Task Mvp_commercial_end_to_end_flow_succeeds_from_login_to_pdf_and_outcome()
    {
        await using var factory = new MvpFactory();
        var admin = await factory.AddUserAsync("mvp.admin@renaissance.test", UserDepartments.Admin, UserProfiles.Administrator, isGlobalMaster: true);
        var manager = await factory.AddUserAsync("mvp.manager@renaissance.test", UserDepartments.Sales, UserProfiles.CommercialManager);
        var seller = await factory.AddUserAsync("mvp.seller@renaissance.test", UserDepartments.Sales, UserProfiles.Commercial);

        using var adminClient = factory.CreateClient();
        using var managerClient = factory.CreateClient();
        using var sellerClient = factory.CreateClient();
        await LoginAsync(adminClient, admin.Email);
        await LoginAsync(managerClient, manager.Email);
        await LoginAsync(sellerClient, seller.Email);

        // 0. Configure issuer (ADM/master) and commercial catalog (Commercial Manager)
        using var issuerSave = await adminClient.PutAsJsonAsync("/api/company-settings", new
        {
            legalName = "Renaissance Bio Global LTDA",
            tradeName = "Renaissance Bio Global",
            taxId = "12.345.678/0001-99",
            address = "Av. Paulista 1000, Sao Paulo - SP",
            phone = "+55 11 99999-0000",
            contactEmail = "export@renaissancebio.test",
            internationalBankDetails = "SWIFT: RBIOBRSP"
        });
        Assert.Equal(HttpStatusCode.OK, issuerSave.StatusCode);

        using var catalogSave = await managerClient.PostAsJsonAsync("/api/catalog/products", new
        {
            name = "AURORA PN PRO",
            referencePrice = 89.00m,
            minimumPrice = 75.00m
        });
        Assert.Equal(HttpStatusCode.Created, catalogSave.StatusCode);
        var productId = (await catalogSave.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid();

        // 1. Commercial user registers a client and creates an opportunity linked to it
        var me = await sellerClient.GetFromJsonAsync<JsonElement>("/api/auth/me");
        Assert.Equal("VENDAS", me.GetProperty("department").GetString());

        using var clientCreate = await sellerClient.PostAsJsonAsync("/api/clients", new
        {
            companyName = "Andes Medical Partners",
            contactName = "Camila Torres",
            contactEmail = "camila@andesmedical.test",
            contactPhone = "+57 300 555 0101",
            instagram = "@andesmedical",
            website = "andesmedical.test",
            instagramFollowers = 14200,
            supplierType = "Distributor",
            responsibleUserId = seller.Id,
            country = "Colombia"
        });
        Assert.Equal(HttpStatusCode.Created, clientCreate.StatusCode);
        var clientId = (await clientCreate.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid();

        using var opportunityCreate = await sellerClient.PostAsJsonAsync("/api/opportunities", new
        {
            clientId,
            title = "Distribuicao linha AURORA PN",
            destinationCountry = "Colombia"
        });
        Assert.Equal(HttpStatusCode.Created, opportunityCreate.StatusCode);
        var opportunity = await opportunityCreate.Content.ReadFromJsonAsync<JsonElement>();
        var opportunityId = opportunity.GetProperty("id").GetGuid();
        Assert.Equal("Prospecting", opportunity.GetProperty("stage").GetString());

        // 2. Move opportunity in Kanban and record an interaction
        Assert.Equal(HttpStatusCode.OK, (await sellerClient.PostAsJsonAsync($"/api/opportunities/{opportunityId}/stage", new { stage = "Outreach" })).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await sellerClient.PostAsJsonAsync($"/api/opportunities/{opportunityId}/stage", new { stage = "Conversation" })).StatusCode);

        using var interaction = await sellerClient.PostAsJsonAsync($"/api/opportunities/{opportunityId}/interactions", new
        {
            channel = "Meeting",
            feedbackText = "Reuniao de apresentacao concluida; cliente solicitou cotacao para 10 caixas."
        });
        Assert.Equal(HttpStatusCode.Created, interaction.StatusCode);

        // 3. Build proposal combining catalog item (below floor) + free item, get manager approval, issue v1 PDF & v2 PDF
        using var draftCreate = await sellerClient.PostAsJsonAsync($"/api/opportunities/{opportunityId}/proposals", new
        {
            items = new object[]
            {
                new { catalogProductId = (Guid?)productId, description = "AURORA PN PRO", quantity = 10, unitPrice = 70.00m },
                new { catalogProductId = (Guid?)null, description = "Kit material de apoio", quantity = 1, unitPrice = 50.00m }
            },
            discountAmount = 20.00m,
            freightAmount = 70.00m,
            validUntil = "2026-12-31",
            commercialTerms = "FOB Miami · 50% antecipado",
            language = "PT"
        });
        Assert.Equal(HttpStatusCode.Created, draftCreate.StatusCode);
        var draft = await draftCreate.Content.ReadFromJsonAsync<JsonElement>();
        var proposalId = draft.GetProperty("id").GetGuid();
        var draftRevision = draft.GetProperty("revision").GetInt32();
        var items = draft.GetProperty("items").EnumerateArray().ToArray();
        Assert.True(draft.GetProperty("pendingApproval").GetBoolean());
        Assert.Equal(750.00m, draft.GetProperty("subtotal").GetDecimal());
        Assert.Equal(800.00m, draft.GetProperty("total").GetDecimal());

        using var blockedEmit = await sellerClient.PostAsJsonAsync($"/api/proposals/{proposalId}/versions", new
        {
            revision = draftRevision,
            idempotencyKey = "mvp-v1-blocked"
        });
        Assert.Equal(HttpStatusCode.BadRequest, blockedEmit.StatusCode);

        using var approval = await managerClient.PostAsJsonAsync($"/api/proposals/{proposalId}/approval", new
        {
            decision = "Approved",
            notes = "Aprovado para abertura do mercado Colombia.",
            revision = draftRevision
        });
        Assert.Equal(HttpStatusCode.OK, approval.StatusCode);
        var approvedRevision = (await approval.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("revision").GetInt32();

        using var emitV1 = await sellerClient.PostAsJsonAsync($"/api/proposals/{proposalId}/versions", new
        {
            revision = approvedRevision,
            idempotencyKey = "mvp-v1"
        });
        Assert.Equal(HttpStatusCode.Created, emitV1.StatusCode);
        var v1 = await emitV1.Content.ReadFromJsonAsync<JsonElement>();
        var v1Id = v1.GetProperty("id").GetGuid();
        var v1Code = v1.GetProperty("publicCode").GetString()!;

        using var v1PdfResp = await sellerClient.GetAsync($"/api/proposal-versions/{v1Id}/pdf");
        Assert.Equal(HttpStatusCode.OK, v1PdfResp.StatusCode);
        Assert.Equal("application/pdf", v1PdfResp.Content.Headers.ContentType?.MediaType);
        var v1PdfText = Encoding.Latin1.GetString(await v1PdfResp.Content.ReadAsByteArrayAsync());
        Assert.StartsWith("%PDF-1.4", v1PdfText, StringComparison.Ordinal);
        Assert.Contains("PROPOSTA COMERCIAL", v1PdfText, StringComparison.Ordinal);
        Assert.Contains(v1Code, v1PdfText, StringComparison.Ordinal);
        Assert.Contains("$800.00", v1PdfText, StringComparison.Ordinal);

        // Emit v2 with updated price above floor & EN language; confirm v1 PDF remains immutable
        using var draftV2 = await sellerClient.PutAsJsonAsync($"/api/proposals/{proposalId}", new
        {
            revision = approvedRevision,
            items = new object[]
            {
                new { id = items[0].GetProperty("id").GetGuid(), catalogProductId = (Guid?)productId, description = "AURORA PN PRO", quantity = 10, unitPrice = 89.00m }
            },
            discountAmount = 0m,
            freightAmount = 60.00m,
            validUntil = "2027-01-15",
            commercialTerms = "FOB Miami · Wire transfer",
            language = "EN"
        });
        Assert.Equal(HttpStatusCode.OK, draftV2.StatusCode);
        var v2Revision = (await draftV2.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("revision").GetInt32();

        using var emitV2 = await sellerClient.PostAsJsonAsync($"/api/proposals/{proposalId}/versions", new
        {
            revision = v2Revision,
            idempotencyKey = "mvp-v2"
        });
        Assert.Equal(HttpStatusCode.Created, emitV2.StatusCode);
        var v2Id = (await emitV2.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid();

        var v1PdfAgain = Encoding.Latin1.GetString(await (await sellerClient.GetAsync($"/api/proposal-versions/{v1Id}/pdf")).Content.ReadAsByteArrayAsync());
        Assert.Contains("$800.00", v1PdfAgain, StringComparison.Ordinal);
        var v2PdfText = Encoding.Latin1.GetString(await (await sellerClient.GetAsync($"/api/proposal-versions/{v2Id}/pdf")).Content.ReadAsByteArrayAsync());
        Assert.Contains("COMMERCIAL PROPOSAL", v2PdfText, StringComparison.Ordinal);
        Assert.Contains("$950.00", v2PdfText, StringComparison.Ordinal);

        // 4. Record manual send and commercial outcome, then complete Kanban & convert Lead -> Customer
        using var send = await sellerClient.PostAsJsonAsync($"/api/proposal-versions/{v1Id}/send", new
        {
            sentAt = "2026-12-01T15:00:00Z",
            channel = "Email",
            notes = "Proposta v1 enviada por e-mail"
        });
        Assert.Equal(HttpStatusCode.OK, send.StatusCode);

        using var outcome = await sellerClient.PostAsJsonAsync($"/api/proposal-versions/{v1Id}/outcome", new
        {
            outcome = "Accepted",
            notes = "Cliente aceitou a proposta v1"
        });
        Assert.Equal(HttpStatusCode.OK, outcome.StatusCode);

        Assert.Equal(HttpStatusCode.OK, (await sellerClient.PostAsJsonAsync($"/api/opportunities/{opportunityId}/stage", new { stage = "ProposalSent" })).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await sellerClient.PostAsJsonAsync($"/api/opportunities/{opportunityId}/stage", new { stage = "Negotiation" })).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await sellerClient.PostAsJsonAsync($"/api/opportunities/{opportunityId}/stage", new { stage = "Won" })).StatusCode);

        using var convertClient = await sellerClient.PutAsJsonAsync($"/api/clients/{clientId}", new
        {
            companyName = "Andes Medical Partners",
            contactName = "Camila Torres",
            contactEmail = "camila@andesmedical.test",
            contactPhone = "+57 300 555 0101",
            instagram = "@andesmedical",
            website = "andesmedical.test",
            instagramFollowers = 14500,
            supplierType = "Distributor",
            responsibleUserId = seller.Id,
            country = "Colombia",
            status = "Customer"
        });
        Assert.Equal(HttpStatusCode.OK, convertClient.StatusCode);
        Assert.Equal("Customer", (await convertClient.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("status").GetString());

        // 5. Verify full persisted opportunity timeline
        var timeline = await sellerClient.GetFromJsonAsync<JsonElement>($"/api/opportunities/{opportunityId}/timeline");
        var timelineTypes = timeline.EnumerateArray().Select(item => item.GetProperty("type").GetString()).ToArray();
        Assert.Contains("StageChanged", timelineTypes);
        Assert.Contains("Interaction", timelineTypes);
        Assert.Contains("ProposalSent", timelineTypes);
        Assert.Contains("ProposalOutcome", timelineTypes);
    }

    private static async Task LoginAsync(HttpClient client, string email)
    {
        client.DefaultRequestHeaders.Add("X-CSRF-TOKEN", await GetCsrfAsync(client, "/api/auth/login-csrf"));
        using var login = await client.PostAsJsonAsync("/api/auth/login", new { Email = email, Password = MvpFactory.Password });
        Assert.Equal(HttpStatusCode.OK, login.StatusCode);
        client.DefaultRequestHeaders.Remove("X-CSRF-TOKEN");
        client.DefaultRequestHeaders.Add("X-CSRF-TOKEN", await GetCsrfAsync(client, "/api/auth/csrf"));
    }

    private static async Task<string> GetCsrfAsync(HttpClient client, string path)
    {
        var payload = await client.GetFromJsonAsync<JsonElement>(path);
        return payload.GetProperty("csrfToken").GetString()!;
    }

    private sealed class MvpFactory : WebApplicationFactory<Program>
    {
        public const string Password = "Mvp-e2e-test-password-2026";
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
            builder.UseSetting("Auth:JwtSigningKey", "mvp-e2e-signing-key-at-least-32-bytes");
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
                Name = $"MVP {profile}",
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

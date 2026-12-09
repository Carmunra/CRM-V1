using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Renaissance.Api.Auth;
using Renaissance.Api.Data;

namespace Renaissance.Api.Tests;

public sealed class ClientApiTests
{
    [Fact]
    public async Task Public_page_contains_customer_directory_and_registration_form()
    {
        await using var factory = new ClientApiFactory();
        using var client = factory.CreateClient(new WebApplicationFactoryClientOptions { HandleCookies = false });

        var response = await client.GetAsync("/");
        var html = await response.Content.ReadAsStringAsync();

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Contains("id=\"client-form\"", html, StringComparison.Ordinal);
        Assert.Contains("name=\"companyName\"", html, StringComparison.Ordinal);
        Assert.Contains("id=\"client-rows\"", html, StringComparison.Ordinal);
        Assert.Contains("user.isGlobalMaster || user.department === 'VENDAS'", html, StringComparison.Ordinal);
        Assert.Contains("id=\"responsible-field\"", html, StringComparison.Ordinal);
        Assert.Contains("loadSalesUsers", html, StringComparison.Ordinal);
        Assert.Contains("id=\"pipeline-tab\"", html, StringComparison.Ordinal);
        Assert.Contains("id=\"opportunity-form\"", html, StringComparison.Ordinal);
        Assert.Contains("id=\"prospecting-cards\"", html, StringComparison.Ordinal);
        Assert.Contains("id=\"paused-cards\"", html, StringComparison.Ordinal);
        Assert.Contains("id=\"pause-dialog\"", html, StringComparison.Ordinal);
        Assert.Contains("function openPauseDialog", html, StringComparison.Ordinal);
        Assert.Contains("id=\"close-dialog\"", html, StringComparison.Ordinal);
        Assert.Contains("id=\"closed-cards\"", html, StringComparison.Ordinal);
        Assert.Contains("function openCloseDialog", html, StringComparison.Ordinal);
        Assert.Contains("id=\"opportunity-details-dialog\"", html, StringComparison.Ordinal);
        Assert.Contains("id=\"interaction-form\"", html, StringComparison.Ordinal);
        Assert.Contains("function renderOpportunityTimeline", html, StringComparison.Ordinal);
        Assert.Contains("text.textContent = item.text", html, StringComparison.Ordinal);
        Assert.Contains("id=\"outreach-cards\"", html, StringComparison.Ordinal);
        Assert.Contains("id=\"pipeline-filter-form\"", html, StringComparison.Ordinal);
        Assert.Contains("id=\"previous-pipeline-page\"", html, StringComparison.Ordinal);
        Assert.Contains("id=\"next-pipeline-page\"", html, StringComparison.Ordinal);
        Assert.Contains("id=\"won-cards\"", html, StringComparison.Ordinal);
        Assert.Contains("function moveOpportunity", html, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Client_routes_require_sales_policy_and_authentication()
    {
        await using var factory = new ClientApiFactory();
        using var client = factory.CreateClient(new WebApplicationFactoryClientOptions { HandleCookies = false });

        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync("/api/clients")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync($"/api/clients/{Guid.NewGuid()}")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized,
            (await client.PostAsJsonAsync("/api/clients", ValidPayload(Guid.NewGuid()))).StatusCode);

        var admin = await factory.AddUserAsync(UserDepartments.Admin, UserProfiles.Administrator);
        var session = await LoginAsync(client, admin.Email, "Correct-password-2026");
        using var forbidden = new HttpRequestMessage(HttpMethod.Get, "/api/clients");
        forbidden.Headers.TryAddWithoutValidation("Cookie", session.CookieHeader);
        Assert.Equal(HttpStatusCode.Forbidden, (await client.SendAsync(forbidden)).StatusCode);
    }

    [Fact]
    public async Task Sales_user_can_create_read_update_and_convert_client_with_audit()
    {
        await using var factory = new ClientApiFactory();
        var sales = await factory.AddUserAsync(UserDepartments.Sales, UserProfiles.Commercial);
        using var client = factory.CreateClient(new WebApplicationFactoryClientOptions { HandleCookies = false });
        var session = await LoginAsync(client, sales.Email, "Correct-password-2026");

        using var create = AuthorizedRequest(HttpMethod.Post, "/api/clients", session,
            ValidPayload(sales.Id));
        var created = await client.SendAsync(create);
        Assert.True(created.StatusCode == HttpStatusCode.Created,
            $"Esperava Created, recebeu {(int)created.StatusCode}: {await created.Content.ReadAsStringAsync()}");
        using var createdJson = JsonDocument.Parse(await created.Content.ReadAsStringAsync());
        var clientId = createdJson.RootElement.GetProperty("id").GetGuid();
        Assert.Equal("Lead", createdJson.RootElement.GetProperty("status").GetString());
        Assert.Equal("example@client.test", createdJson.RootElement.GetProperty("contactEmail").GetString());

        using var get = AuthorizedRequest(HttpMethod.Get, $"/api/clients/{clientId}", session);
        Assert.Equal(HttpStatusCode.OK, (await client.SendAsync(get)).StatusCode);

        var editedPayload = ValidPayload(sales.Id, "Customer");
        editedPayload["companyName"] = "Cliente atualizado";
        using var update = AuthorizedRequest(HttpMethod.Put, $"/api/clients/{clientId}", session, editedPayload);
        var updated = await client.SendAsync(update);
        Assert.Equal(HttpStatusCode.OK, updated.StatusCode);
        using var updatedJson = JsonDocument.Parse(await updated.Content.ReadAsStringAsync());
        Assert.Equal("Cliente atualizado", updatedJson.RootElement.GetProperty("companyName").GetString());
        Assert.Equal("Customer", updatedJson.RootElement.GetProperty("status").GetString());

        var downgradePayload = ValidPayload(sales.Id, "Lead");
        using var downgrade = AuthorizedRequest(HttpMethod.Put, $"/api/clients/{clientId}", session, downgradePayload);
        Assert.Equal(HttpStatusCode.BadRequest, (await client.SendAsync(downgrade)).StatusCode);

        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<CrmDbContext>();
        var audit = await db.AuditLogs.AsNoTracking().Where(log => log.Entity == "cliente" && log.EntityId == clientId)
            .OrderBy(log => log.CreatedAt).ToListAsync();
        Assert.Equal(2, audit.Count);
        Assert.Equal("criado", audit[0].Action);
        Assert.Equal("status_alterado", audit[1].Action);
        Assert.Equal("Lead", audit[1].PreviousData!.RootElement.GetProperty("status").GetString());
        Assert.Equal("Customer", audit[1].NewData!.RootElement.GetProperty("status").GetString());
    }

    [Fact]
    public async Task Global_master_can_create_client_assigned_to_an_active_sales_user()
    {
        await using var factory = new ClientApiFactory();
        var master = await factory.AddUserAsync(UserDepartments.Admin, UserProfiles.Administrator,
            isGlobalMaster: true);
        var sales = await factory.AddUserAsync(UserDepartments.Sales, UserProfiles.Commercial);
        using var client = factory.CreateClient(new WebApplicationFactoryClientOptions { HandleCookies = false });
        var session = await LoginAsync(client, master.Email, "Correct-password-2026");

        using var create = AuthorizedRequest(HttpMethod.Post, "/api/clients", session, ValidPayload(sales.Id));
        var response = await client.SendAsync(create);

        Assert.True(response.StatusCode == HttpStatusCode.Created,
            $"Esperava Created, recebeu {(int)response.StatusCode}: {await response.Content.ReadAsStringAsync()}");
        using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        Assert.Equal(sales.Id, json.RootElement.GetProperty("responsibleUserId").GetGuid());
    }

    [Fact]
    public async Task Global_master_can_assign_self_as_responsible_while_regular_admin_is_rejected()
    {
        await using var factory = new ClientApiFactory();
        var master = await factory.AddUserAsync(UserDepartments.Admin, UserProfiles.Administrator,
            isGlobalMaster: true);
        var regularAdmin = await factory.AddUserAsync(UserDepartments.Admin, UserProfiles.Administrator,
            isGlobalMaster: false);
        using var client = factory.CreateClient(new WebApplicationFactoryClientOptions { HandleCookies = false });
        var session = await LoginAsync(client, master.Email, "Correct-password-2026");

        using var assignRegularAdmin = AuthorizedRequest(HttpMethod.Post, "/api/clients", session,
            ValidPayload(regularAdmin.Id));
        Assert.Equal(HttpStatusCode.BadRequest, (await client.SendAsync(assignRegularAdmin)).StatusCode);

        using var assignSelf = AuthorizedRequest(HttpMethod.Post, "/api/clients", session, ValidPayload(master.Id));
        var clientRes = await client.SendAsync(assignSelf);
        Assert.Equal(HttpStatusCode.Created, clientRes.StatusCode);
        using var clientJson = JsonDocument.Parse(await clientRes.Content.ReadAsStringAsync());
        var clientId = clientJson.RootElement.GetProperty("id").GetGuid();
        Assert.Equal(master.Id, clientJson.RootElement.GetProperty("responsibleUserId").GetGuid());

        using var createOpp = AuthorizedRequest(HttpMethod.Post, "/api/opportunities", session,
            new { clientId, title = "Operação direta do master", destinationCountry = "Brazil" });
        var oppRes = await client.SendAsync(createOpp);
        Assert.Equal(HttpStatusCode.Created, oppRes.StatusCode);
        using var oppJson = JsonDocument.Parse(await oppRes.Content.ReadAsStringAsync());
        Assert.Equal(master.Id, oppJson.RootElement.GetProperty("responsibleUserId").GetGuid());
    }

    [Fact]
    public async Task Client_can_be_created_with_only_company_name_and_phone()
    {
        await using var factory = new ClientApiFactory();
        var master = await factory.AddUserAsync(UserDepartments.Admin, UserProfiles.Administrator,
            isGlobalMaster: true);
        using var client = factory.CreateClient(new WebApplicationFactoryClientOptions { HandleCookies = false });
        var session = await LoginAsync(client, master.Email, "Correct-password-2026");

        var minimalPayload = new Dictionary<string, object?>
        {
            ["companyName"] = "Dra. Perla Arguello - Medicina Estetica",
            ["contactPhone"] = "+595 981 000 000",
            ["responsibleUserId"] = master.Id
        };

        using var create = AuthorizedRequest(HttpMethod.Post, "/api/clients", session, minimalPayload);
        var response = await client.SendAsync(create);
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);

        using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        Assert.Equal("Dra. Perla Arguello - Medicina Estetica", json.RootElement.GetProperty("companyName").GetString());
        Assert.Equal("+595 981 000 000", json.RootElement.GetProperty("contactPhone").GetString());
        Assert.Equal(JsonValueKind.Null, json.RootElement.GetProperty("contactEmail").ValueKind);
        Assert.Equal(JsonValueKind.Null, json.RootElement.GetProperty("contactName").ValueKind);
        Assert.Equal(JsonValueKind.Null, json.RootElement.GetProperty("supplierType").ValueKind);

        using var list = AuthorizedRequest(HttpMethod.Get, "/api/clients?q=Perla", session);
        var listRes = await client.SendAsync(list);
        Assert.Equal(HttpStatusCode.OK, listRes.StatusCode);

        var clientId = json.RootElement.GetProperty("id").GetGuid();
        using var logReq = AuthorizedRequest(HttpMethod.Post, $"/api/clients/{clientId}/interactions", session,
            new { channel = "Phone", contactDate = "2026-12-02", notes = "Falei com ela hoje e pediu catalogo." });
        var logRes = await client.SendAsync(logReq);
        Assert.Equal(HttpStatusCode.Created, logRes.StatusCode);

        using var historyReq = AuthorizedRequest(HttpMethod.Get, $"/api/clients/{clientId}/interactions", session);
        var historyRes = await client.SendAsync(historyReq);
        Assert.Equal(HttpStatusCode.OK, historyRes.StatusCode);
        using var historyJson = JsonDocument.Parse(await historyRes.Content.ReadAsStringAsync());
        var entry = Assert.Single(historyJson.RootElement.EnumerateArray());
        Assert.Equal("Phone", entry.GetProperty("channel").GetString());
        Assert.Equal("2026-12-02", entry.GetProperty("contactDate").GetString());
        Assert.Equal("Falei com ela hoje e pediu catalogo.", entry.GetProperty("notes").GetString());
    }

    [Fact]
    public async Task Invalid_payload_and_missing_client_are_rejected_without_partial_writes()
    {
        await using var factory = new ClientApiFactory();
        var sales = await factory.AddUserAsync(UserDepartments.Sales, UserProfiles.Commercial);
        using var client = factory.CreateClient(new WebApplicationFactoryClientOptions { HandleCookies = false });
        var session = await LoginAsync(client, sales.Email, "Correct-password-2026");

        var invalid = ValidPayload(sales.Id);
        invalid["instagramFollowers"] = -1;
        using var badCreate = AuthorizedRequest(HttpMethod.Post, "/api/clients", session, invalid);
        Assert.Equal(HttpStatusCode.BadRequest, (await client.SendAsync(badCreate)).StatusCode);

        invalid = ValidPayload(sales.Id);
        invalid["supplierType"] = "Unknown";
        using var invalidType = AuthorizedRequest(HttpMethod.Post, "/api/clients", session, invalid);
        Assert.Equal(HttpStatusCode.BadRequest, (await client.SendAsync(invalidType)).StatusCode);

        using var missing = AuthorizedRequest(HttpMethod.Put, $"/api/clients/{Guid.NewGuid()}", session,
            ValidPayload(sales.Id));
        Assert.Equal(HttpStatusCode.NotFound, (await client.SendAsync(missing)).StatusCode);

        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<CrmDbContext>();
        Assert.Empty(await db.Clients.ToListAsync());
        Assert.Empty(await db.AuditLogs.Where(log => log.Entity == "cliente").ToListAsync());
    }

    [Fact]
    public async Task Regular_seller_cannot_access_other_sellers_client_and_manager_can_transfer_portfolio()
    {
        await using var factory = new ClientApiFactory();
        var owner = await factory.AddUserAsync(UserDepartments.Sales, UserProfiles.Commercial);
        var otherSeller = await factory.AddUserAsync(UserDepartments.Sales, UserProfiles.Commercial);
        var manager = await factory.AddUserAsync(UserDepartments.Sales, UserProfiles.CommercialManager);
        var inactive = await factory.AddUserAsync(UserDepartments.Sales, UserProfiles.Commercial, active: false);
        using var client = factory.CreateClient(new WebApplicationFactoryClientOptions { HandleCookies = false });
        var ownerSession = await LoginAsync(client, owner.Email, "Correct-password-2026");
        using var create = AuthorizedRequest(HttpMethod.Post, "/api/clients", ownerSession, ValidPayload(owner.Id));
        var response = await client.SendAsync(create);
        Assert.True(response.StatusCode == HttpStatusCode.Created,
            $"Esperava Created, recebeu {(int)response.StatusCode}: {await response.Content.ReadAsStringAsync()}");
        using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        var clientId = json.RootElement.GetProperty("id").GetGuid();

        var otherSession = await LoginAsync(client, otherSeller.Email, "Correct-password-2026");
        using var otherGet = AuthorizedRequest(HttpMethod.Get, $"/api/clients/{clientId}", otherSession);
        Assert.Equal(HttpStatusCode.Forbidden, (await client.SendAsync(otherGet)).StatusCode);
        using var otherList = AuthorizedRequest(HttpMethod.Get, "/api/clients", otherSession);
        var otherListJson = await (await client.SendAsync(otherList)).Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(0, otherListJson.GetArrayLength());
        using var otherEdit = AuthorizedRequest(HttpMethod.Put, $"/api/clients/{clientId}", otherSession, ValidPayload(otherSeller.Id));
        Assert.Equal(HttpStatusCode.Forbidden, (await client.SendAsync(otherEdit)).StatusCode);
        using var otherTransfer = AuthorizedRequest(HttpMethod.Post, $"/api/clients/{clientId}/transfer", otherSession, new { responsibleUserId = otherSeller.Id });
        Assert.Equal(HttpStatusCode.Forbidden, (await client.SendAsync(otherTransfer)).StatusCode);

        var managerSession = await LoginAsync(client, manager.Email, "Correct-password-2026");
        var reassignment = ValidPayload(inactive.Id);
        using var invalidOwner = AuthorizedRequest(HttpMethod.Put, $"/api/clients/{clientId}", managerSession, reassignment);
        Assert.Equal(HttpStatusCode.BadRequest, (await client.SendAsync(invalidOwner)).StatusCode);

        reassignment["responsibleUserId"] = otherSeller.Id;
        using var validEdit = AuthorizedRequest(HttpMethod.Put, $"/api/clients/{clientId}", managerSession, reassignment);
        Assert.Equal(HttpStatusCode.OK, (await client.SendAsync(validEdit)).StatusCode);

        using var afterTransferOther = AuthorizedRequest(HttpMethod.Get, $"/api/clients/{clientId}", otherSession);
        Assert.Equal(HttpStatusCode.OK, (await client.SendAsync(afterTransferOther)).StatusCode);
        using var afterTransferOldOwner = AuthorizedRequest(HttpMethod.Get, $"/api/clients/{clientId}", ownerSession);
        Assert.Equal(HttpStatusCode.Forbidden, (await client.SendAsync(afterTransferOldOwner)).StatusCode);
    }

    [Fact]
    public async Task Clients_support_account_tier_offered_products_notes_lifecycle_and_archiving()
    {
        await using var factory = new ClientApiFactory();
        var seller = await factory.AddUserAsync(UserDepartments.Sales, UserProfiles.Commercial);
        using var client = factory.CreateClient(new WebApplicationFactoryClientOptions { HandleCookies = false });
        var session = await LoginAsync(client, seller.Email, "Correct-password-2026");

        var payload = ValidPayload(seller.Id);
        payload["accountTier"] = "Key";
        payload["offeredProducts"] = "Botulax 100U, Rentox 200U";
        payload["notes"] = "Distribuidor prioritario LATAM";

        using var create = AuthorizedRequest(HttpMethod.Post, "/api/clients", session, payload);
        var createdResponse = await client.SendAsync(create);
        Assert.Equal(HttpStatusCode.Created, createdResponse.StatusCode);
        var createdJson = await createdResponse.Content.ReadFromJsonAsync<JsonElement>();
        var clientId = createdJson.GetProperty("id").GetGuid();
        Assert.Equal("Key", createdJson.GetProperty("accountTier").GetString());
        Assert.Equal("Botulax 100U, Rentox 200U", createdJson.GetProperty("offeredProducts").GetString());
        Assert.Equal("Distribuidor prioritario LATAM", createdJson.GetProperty("notes").GetString());

        // Atualizar status para Paused
        payload["status"] = "Paused";
        using var pauseReq = AuthorizedRequest(HttpMethod.Put, $"/api/clients/{clientId}", session, payload);
        var pauseResp = await client.SendAsync(pauseReq);
        Assert.Equal(HttpStatusCode.OK, pauseResp.StatusCode);
        Assert.Equal("Paused", (await pauseResp.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("status").GetString());

        // Arquivar: some da listagem padrao, aparece com includeArchived=true
        using var archiveReq = AuthorizedRequest(HttpMethod.Post, $"/api/clients/{clientId}/archive", session);
        var archiveResp = await client.SendAsync(archiveReq);
        Assert.Equal(HttpStatusCode.OK, archiveResp.StatusCode);
        Assert.True((await archiveResp.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("archivedAt").ValueKind != JsonValueKind.Null);

        using var listDefault = AuthorizedRequest(HttpMethod.Get, "/api/clients", session);
        var defaultItems = await (await client.SendAsync(listDefault)).Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(0, defaultItems.GetArrayLength());

        using var listAll = AuthorizedRequest(HttpMethod.Get, "/api/clients?includeArchived=true", session);
        var allItems = await (await client.SendAsync(listAll)).Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(1, allItems.GetArrayLength());

        // Restaurar
        using var restoreReq = AuthorizedRequest(HttpMethod.Post, $"/api/clients/{clientId}/restore", session);
        var restoreResp = await client.SendAsync(restoreReq);
        Assert.Equal(HttpStatusCode.OK, restoreResp.StatusCode);
        Assert.Equal(JsonValueKind.Null, (await restoreResp.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("archivedAt").ValueKind);
    }

    [Fact]
    public async Task Sales_user_can_create_opportunity_and_read_it_after_requery()
    {
        await using var factory = new ClientApiFactory();
        var sales = await factory.AddUserAsync(UserDepartments.Sales, UserProfiles.Commercial);
        using var client = factory.CreateClient(new WebApplicationFactoryClientOptions { HandleCookies = false });
        var session = await LoginAsync(client, sales.Email, "Correct-password-2026");

        using var createClient = AuthorizedRequest(HttpMethod.Post, "/api/clients", session, ValidPayload(sales.Id));
        var clientResponse = await client.SendAsync(createClient);
        Assert.Equal(HttpStatusCode.Created, clientResponse.StatusCode);
        using var clientJson = JsonDocument.Parse(await clientResponse.Content.ReadAsStringAsync());
        var clientId = clientJson.RootElement.GetProperty("id").GetGuid();

        using var createOpportunity = AuthorizedRequest(HttpMethod.Post, "/api/opportunities", session,
            new { clientId, title = "Avaliar catálogo", destinationCountry = "Paraguay" });
        var opportunityResponse = await client.SendAsync(createOpportunity);
        Assert.True(opportunityResponse.StatusCode == HttpStatusCode.Created,
            $"Esperava Created, recebeu {(int)opportunityResponse.StatusCode}: {await opportunityResponse.Content.ReadAsStringAsync()}");
        using var opportunityJson = JsonDocument.Parse(await opportunityResponse.Content.ReadAsStringAsync());
        var opportunityId = opportunityJson.RootElement.GetProperty("id").GetGuid();
        Assert.Equal(clientId, opportunityJson.RootElement.GetProperty("clientId").GetGuid());
        Assert.Equal(sales.Id, opportunityJson.RootElement.GetProperty("responsibleUserId").GetGuid());
        Assert.Equal("Prospecting", opportunityJson.RootElement.GetProperty("stage").GetString());

        using var requery = AuthorizedRequest(HttpMethod.Get, "/api/opportunities", session);
        var listResponse = await client.SendAsync(requery);
        Assert.Equal(HttpStatusCode.OK, listResponse.StatusCode);
        using var listJson = JsonDocument.Parse(await listResponse.Content.ReadAsStringAsync());
        var card = Assert.Single(listJson.RootElement.EnumerateArray());
        Assert.Equal(opportunityId, card.GetProperty("id").GetGuid());
        Assert.Equal("Cliente de teste", card.GetProperty("clientName").GetString());
        Assert.Equal("Avaliar catálogo", card.GetProperty("title").GetString());
    }

    [Fact]
    public async Task Opportunity_routes_require_sales_and_reject_a_missing_client()
    {
        await using var factory = new ClientApiFactory();
        using var client = factory.CreateClient(new WebApplicationFactoryClientOptions { HandleCookies = false });
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync("/api/opportunities")).StatusCode);

        var admin = await factory.AddUserAsync(UserDepartments.Admin, UserProfiles.Administrator);
        var adminSession = await LoginAsync(client, admin.Email, "Correct-password-2026");
        using var forbidden = AuthorizedRequest(HttpMethod.Get, "/api/opportunities", adminSession);
        Assert.Equal(HttpStatusCode.Forbidden, (await client.SendAsync(forbidden)).StatusCode);
        using var forbiddenSearch = AuthorizedRequest(HttpMethod.Get, "/api/opportunities/search", adminSession);
        Assert.Equal(HttpStatusCode.Forbidden, (await client.SendAsync(forbiddenSearch)).StatusCode);

        var sales = await factory.AddUserAsync(UserDepartments.Sales, UserProfiles.Commercial);
        var salesSession = await LoginAsync(client, sales.Email, "Correct-password-2026");
        using var missingClient = AuthorizedRequest(HttpMethod.Post, "/api/opportunities", salesSession,
            new { clientId = Guid.NewGuid(), title = "Cliente ausente" });
        Assert.Equal(HttpStatusCode.BadRequest, (await client.SendAsync(missingClient)).StatusCode);

        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<CrmDbContext>();
        Assert.Empty(await db.Opportunities.ToListAsync());
        Assert.Empty(await db.AuditLogs.Where(log => log.Entity == "oportunidade").ToListAsync());
    }

    [Fact]
    public async Task Sales_user_can_move_opportunity_one_stage_and_invalid_skip_does_not_persist()
    {
        await using var factory = new ClientApiFactory();
        var sales = await factory.AddUserAsync(UserDepartments.Sales, UserProfiles.Commercial);
        using var client = factory.CreateClient(new WebApplicationFactoryClientOptions { HandleCookies = false });
        var session = await LoginAsync(client, sales.Email, "Correct-password-2026");

        using var createClient = AuthorizedRequest(HttpMethod.Post, "/api/clients", session, ValidPayload(sales.Id));
        var clientResponse = await client.SendAsync(createClient);
        Assert.Equal(HttpStatusCode.Created, clientResponse.StatusCode);
        using var clientJson = JsonDocument.Parse(await clientResponse.Content.ReadAsStringAsync());
        var clientId = clientJson.RootElement.GetProperty("id").GetGuid();

        using var createOpportunity = AuthorizedRequest(HttpMethod.Post, "/api/opportunities", session,
            new { clientId, title = "Testar novo estágio" });
        var opportunityResponse = await client.SendAsync(createOpportunity);
        Assert.Equal(HttpStatusCode.Created, opportunityResponse.StatusCode);
        using var opportunityJson = JsonDocument.Parse(await opportunityResponse.Content.ReadAsStringAsync());
        var opportunityId = opportunityJson.RootElement.GetProperty("id").GetGuid();

        using var move = AuthorizedRequest(HttpMethod.Post, $"/api/opportunities/{opportunityId}/stage", session,
            new { stage = "Outreach" });
        var moveResponse = await client.SendAsync(move);
        Assert.Equal(HttpStatusCode.OK, moveResponse.StatusCode);

        using var skip = AuthorizedRequest(HttpMethod.Post, $"/api/opportunities/{opportunityId}/stage", session,
            new { stage = "Negotiation" });
        Assert.Equal(HttpStatusCode.BadRequest, (await client.SendAsync(skip)).StatusCode);

        foreach (var stage in new[] { "Conversation", "ProposalSent", "Negotiation", "Won" })
        {
            using var next = AuthorizedRequest(HttpMethod.Post, $"/api/opportunities/{opportunityId}/stage", session,
                new { stage });
            Assert.Equal(HttpStatusCode.OK, (await client.SendAsync(next)).StatusCode);
        }
        using var terminal = AuthorizedRequest(HttpMethod.Post, $"/api/opportunities/{opportunityId}/stage", session,
            new { stage = "Closed" });
        Assert.Equal(HttpStatusCode.BadRequest, (await client.SendAsync(terminal)).StatusCode);

        using var reload = AuthorizedRequest(HttpMethod.Get, "/api/opportunities", session);
        var listResponse = await client.SendAsync(reload);
        Assert.Equal(HttpStatusCode.OK, listResponse.StatusCode);
        using var listJson = JsonDocument.Parse(await listResponse.Content.ReadAsStringAsync());
        Assert.Equal("Won", Assert.Single(listJson.RootElement.EnumerateArray()).GetProperty("stage").GetString());

        await using var verify = new CrmDbContext(new DbContextOptionsBuilder<CrmDbContext>()
            .UseInMemoryDatabase(factory.DatabaseName)
            .Options);
        var persisted = await verify.Opportunities.SingleAsync(item => item.Id == opportunityId);
        var history = await verify.OpportunityStageEvents.OrderBy(item => item.OccurredAt).ToListAsync();
        Assert.Equal(OpportunityStage.Won, persisted.Stage);
        Assert.Equal(5, history.Count);
        var transition = history[0];
        Assert.Equal(OpportunityStage.Prospecting, transition.FromStage);
        Assert.Equal(OpportunityStage.Outreach, transition.ToStage);
        Assert.Equal(sales.Id, transition.UserId);
        Assert.Equal(OpportunityStage.Negotiation, history[^1].FromStage);
        Assert.Equal(OpportunityStage.Won, history[^1].ToStage);
    }
    [Fact]
    public async Task Sales_user_can_pause_with_follow_up_and_resume_to_previous_stage()
    {
        await using var factory = new ClientApiFactory();
        var sales = await factory.AddUserAsync(UserDepartments.Sales, UserProfiles.Commercial);
        using var client = factory.CreateClient(new WebApplicationFactoryClientOptions { HandleCookies = false });
        var session = await LoginAsync(client, sales.Email, "Correct-password-2026");
        using var createClient = AuthorizedRequest(HttpMethod.Post, "/api/clients", session, ValidPayload(sales.Id));
        var clientResponse = await client.SendAsync(createClient);
        Assert.Equal(HttpStatusCode.Created, clientResponse.StatusCode);
        using var clientJson = JsonDocument.Parse(await clientResponse.Content.ReadAsStringAsync());
        var clientId = clientJson.RootElement.GetProperty("id").GetGuid();
        using var createOpportunity = AuthorizedRequest(HttpMethod.Post, "/api/opportunities", session,
            new { clientId, title = "Aguardar retorno" });
        var opportunityResponse = await client.SendAsync(createOpportunity);
        Assert.Equal(HttpStatusCode.Created, opportunityResponse.StatusCode);
        using var opportunityJson = JsonDocument.Parse(await opportunityResponse.Content.ReadAsStringAsync());
        var opportunityId = opportunityJson.RootElement.GetProperty("id").GetGuid();

        var today = DateOnly.FromDateTime(DateTime.Now);
        using var invalidPause = AuthorizedRequest(HttpMethod.Post, $"/api/opportunities/{opportunityId}/pause", session,
            new { followUpDate = today.AddDays(-1), feedback = "Data passada" });
        Assert.Equal(HttpStatusCode.BadRequest, (await client.SendAsync(invalidPause)).StatusCode);
        await using (var unchanged = new CrmDbContext(new DbContextOptionsBuilder<CrmDbContext>()
            .UseInMemoryDatabase(factory.DatabaseName).Options))
        {
            Assert.Equal(OpportunityStage.Prospecting,
                (await unchanged.Opportunities.SingleAsync(item => item.Id == opportunityId)).Stage);
            Assert.Empty(await unchanged.OpportunityStageEvents.ToListAsync());
        }

        using var pause = AuthorizedRequest(HttpMethod.Post, $"/api/opportunities/{opportunityId}/pause", session,
            new { followUpDate = today, feedback = "Retomar contato na próxima semana" });
        Assert.Equal(HttpStatusCode.OK, (await client.SendAsync(pause)).StatusCode);
        using var pausedReload = AuthorizedRequest(HttpMethod.Get, $"/api/opportunities/{opportunityId}", session);
        using var pausedResponse = await client.SendAsync(pausedReload);
        Assert.Equal(HttpStatusCode.OK, pausedResponse.StatusCode);
        using var pausedJson = JsonDocument.Parse(await pausedResponse.Content.ReadAsStringAsync());
        Assert.Equal("Paused", pausedJson.RootElement.GetProperty("stage").GetString());
        Assert.Equal(today.ToString("yyyy-MM-dd"), pausedJson.RootElement.GetProperty("followUpDate").GetString());

        using var resume = AuthorizedRequest(HttpMethod.Post, $"/api/opportunities/{opportunityId}/resume", session);
        Assert.Equal(HttpStatusCode.OK, (await client.SendAsync(resume)).StatusCode);
        using var resumedReload = AuthorizedRequest(HttpMethod.Get, $"/api/opportunities/{opportunityId}", session);
        using var resumedResponse = await client.SendAsync(resumedReload);
        using var resumedJson = JsonDocument.Parse(await resumedResponse.Content.ReadAsStringAsync());
        Assert.Equal("Prospecting", resumedJson.RootElement.GetProperty("stage").GetString());
        Assert.Equal(today.ToString("yyyy-MM-dd"), resumedJson.RootElement.GetProperty("followUpDate").GetString());

        await using var verify = new CrmDbContext(new DbContextOptionsBuilder<CrmDbContext>()
            .UseInMemoryDatabase(factory.DatabaseName).Options);
        var history = await verify.OpportunityStageEvents.OrderBy(item => item.OccurredAt).ToListAsync();
        Assert.Equal(2, history.Count);
        Assert.Equal("Paused", history[0].Action);
        Assert.Equal("Retomar contato na próxima semana", history[0].Feedback);
        Assert.Equal("Resumed", history[1].Action);
    }
    [Fact]
    public async Task Sales_user_can_close_opportunity_with_reason_and_terminal_history()
    {
        await using var factory = new ClientApiFactory();
        var sales = await factory.AddUserAsync(UserDepartments.Sales, UserProfiles.Commercial);
        using var client = factory.CreateClient(new WebApplicationFactoryClientOptions { HandleCookies = false });
        var session = await LoginAsync(client, sales.Email, "Correct-password-2026");
        using var createClient = AuthorizedRequest(HttpMethod.Post, "/api/clients", session, ValidPayload(sales.Id));
        var clientResponse = await client.SendAsync(createClient);
        Assert.Equal(HttpStatusCode.Created, clientResponse.StatusCode);
        using var clientJson = JsonDocument.Parse(await clientResponse.Content.ReadAsStringAsync());
        var clientId = clientJson.RootElement.GetProperty("id").GetGuid();
        using var createOpportunity = AuthorizedRequest(HttpMethod.Post, "/api/opportunities", session,
            new { clientId, title = "Encerrar oportunidade" });
        var opportunityResponse = await client.SendAsync(createOpportunity);
        Assert.Equal(HttpStatusCode.Created, opportunityResponse.StatusCode);
        using var opportunityJson = JsonDocument.Parse(await opportunityResponse.Content.ReadAsStringAsync());
        var opportunityId = opportunityJson.RootElement.GetProperty("id").GetGuid();

        using var invalidClose = AuthorizedRequest(HttpMethod.Post, $"/api/opportunities/{opportunityId}/close", session,
            new { reason = " ", feedback = " " });
        Assert.Equal(HttpStatusCode.BadRequest, (await client.SendAsync(invalidClose)).StatusCode);
        await using (var unchanged = new CrmDbContext(new DbContextOptionsBuilder<CrmDbContext>()
            .UseInMemoryDatabase(factory.DatabaseName).Options))
        {
            Assert.Equal(OpportunityStage.Prospecting,
                (await unchanged.Opportunities.SingleAsync(item => item.Id == opportunityId)).Stage);
            Assert.Empty(await unchanged.OpportunityStageEvents.ToListAsync());
        }

        using var close = AuthorizedRequest(HttpMethod.Post, $"/api/opportunities/{opportunityId}/close", session,
            new { reason = "Cliente optou por outro fornecedor", feedback = "Proposta recusada após revisão" });
        Assert.Equal(HttpStatusCode.OK, (await client.SendAsync(close)).StatusCode);
        using var reload = AuthorizedRequest(HttpMethod.Get, $"/api/opportunities/{opportunityId}", session);
        using var reloadResponse = await client.SendAsync(reload);
        Assert.Equal(HttpStatusCode.OK, reloadResponse.StatusCode);
        using var reloaded = JsonDocument.Parse(await reloadResponse.Content.ReadAsStringAsync());
        Assert.Equal("Closed", reloaded.RootElement.GetProperty("stage").GetString());
        Assert.Equal("Cliente optou por outro fornecedor", reloaded.RootElement.GetProperty("closedReason").GetString());

        using var repeated = AuthorizedRequest(HttpMethod.Post, $"/api/opportunities/{opportunityId}/close", session,
            new { reason = "Outro motivo", feedback = "Repetição" });
        Assert.Equal(HttpStatusCode.BadRequest, (await client.SendAsync(repeated)).StatusCode);
        using var move = AuthorizedRequest(HttpMethod.Post, $"/api/opportunities/{opportunityId}/stage", session,
            new { stage = "Outreach" });
        Assert.Equal(HttpStatusCode.BadRequest, (await client.SendAsync(move)).StatusCode);

        await using var verify = new CrmDbContext(new DbContextOptionsBuilder<CrmDbContext>()
            .UseInMemoryDatabase(factory.DatabaseName).Options);
        var history = Assert.Single(await verify.OpportunityStageEvents.ToListAsync());
        Assert.Equal("Closed", history.Action);
        Assert.Equal("Proposta recusada após revisão", history.Feedback);
        Assert.Equal("Cliente optou por outro fornecedor", history.ClosureReason);
    }

    [Fact]
    public async Task Sales_user_can_record_immutable_contacts_and_reload_combined_timeline()
    {
        await using var factory = new ClientApiFactory();
        var sales = await factory.AddUserAsync(UserDepartments.Sales, UserProfiles.Commercial);
        using var client = factory.CreateClient(new WebApplicationFactoryClientOptions { HandleCookies = false });
        var session = await LoginAsync(client, sales.Email, "Correct-password-2026");
        using var createClient = AuthorizedRequest(HttpMethod.Post, "/api/clients", session, ValidPayload(sales.Id));
        using var clientResponse = await client.SendAsync(createClient);
        using var clientJson = JsonDocument.Parse(await clientResponse.Content.ReadAsStringAsync());
        var clientId = clientJson.RootElement.GetProperty("id").GetGuid();
        using var createOpportunity = AuthorizedRequest(HttpMethod.Post, "/api/opportunities", session,
            new { clientId, title = "Registrar histórico" });
        using var opportunityResponse = await client.SendAsync(createOpportunity);
        using var opportunityJson = JsonDocument.Parse(await opportunityResponse.Content.ReadAsStringAsync());
        var opportunityId = opportunityJson.RootElement.GetProperty("id").GetGuid();

        using var invalidChannel = AuthorizedRequest(HttpMethod.Post,
            $"/api/opportunities/{opportunityId}/interactions", session,
            new { channel = "SMS", feedbackText = "Canal inválido" });
        Assert.Equal(HttpStatusCode.BadRequest, (await client.SendAsync(invalidChannel)).StatusCode);
        using var numericChannel = AuthorizedRequest(HttpMethod.Post,
            $"/api/opportunities/{opportunityId}/interactions", session,
            new { channel = "0", feedbackText = "Canal numérico não permitido" });
        Assert.Equal(HttpStatusCode.BadRequest, (await client.SendAsync(numericChannel)).StatusCode);
        using var tooLong = AuthorizedRequest(HttpMethod.Post,
            $"/api/opportunities/{opportunityId}/interactions", session,
            new { channel = "Email", feedbackText = new string('x', 4001) });
        Assert.Equal(HttpStatusCode.BadRequest, (await client.SendAsync(tooLong)).StatusCode);

        using var firstContact = AuthorizedRequest(HttpMethod.Post,
            $"/api/opportunities/{opportunityId}/interactions", session,
            new { channel = "Email", feedbackText = "Primeiro contato por e-mail" });
        Assert.Equal(HttpStatusCode.Created, (await client.SendAsync(firstContact)).StatusCode);
        using var move = AuthorizedRequest(HttpMethod.Post, $"/api/opportunities/{opportunityId}/stage", session,
            new { stage = "Outreach" });
        Assert.Equal(HttpStatusCode.OK, (await client.SendAsync(move)).StatusCode);

        using var secondContact = AuthorizedRequest(HttpMethod.Post,
            $"/api/opportunities/{opportunityId}/interactions", session,
            new { channel = "WhatsApp", feedbackText = "Retorno registrado no WhatsApp" });
        Assert.Equal(HttpStatusCode.Created, (await client.SendAsync(secondContact)).StatusCode);

        using var timelineRequest = AuthorizedRequest(HttpMethod.Get,
            $"/api/opportunities/{opportunityId}/timeline", session);
        using var timelineResponse = await client.SendAsync(timelineRequest);
        Assert.Equal(HttpStatusCode.OK, timelineResponse.StatusCode);
        using var timeline = JsonDocument.Parse(await timelineResponse.Content.ReadAsStringAsync());
        var entries = timeline.RootElement.EnumerateArray().ToArray();
        Assert.Equal(3, entries.Length);
        Assert.Equal("Interaction", entries[0].GetProperty("type").GetString());
        Assert.Equal("Email", entries[0].GetProperty("channel").GetString());
        Assert.Equal("Primeiro contato por e-mail", entries[0].GetProperty("text").GetString());
        Assert.Equal("Prospecting", entries[0].GetProperty("stageAtMoment").GetString());
        Assert.Equal("Test user", entries[0].GetProperty("author").GetString());
        Assert.Equal("StageChanged", entries[1].GetProperty("type").GetString());
        Assert.Equal("Prospecting", entries[1].GetProperty("fromStage").GetString());
        Assert.Equal("Outreach", entries[1].GetProperty("toStage").GetString());
        Assert.Equal("WhatsApp", entries[2].GetProperty("channel").GetString());
        Assert.Equal("Outreach", entries[2].GetProperty("stageAtMoment").GetString());
        var times = entries.Select(entry => entry.GetProperty("occurredAt").GetDateTimeOffset()).ToArray();
        Assert.Equal(times.Order().ToArray(), times);

        using var close = AuthorizedRequest(HttpMethod.Post, $"/api/opportunities/{opportunityId}/close", session,
            new { reason = "Sem interesse", feedback = "Encerrado após follow-up" });
        Assert.Equal(HttpStatusCode.OK, (await client.SendAsync(close)).StatusCode);
        using var forbiddenAfterClose = AuthorizedRequest(HttpMethod.Post,
            $"/api/opportunities/{opportunityId}/interactions", session,
            new { channel = "Other", feedbackText = "Não deve ser gravado" });
        Assert.Equal(HttpStatusCode.BadRequest, (await client.SendAsync(forbiddenAfterClose)).StatusCode);

        using var reloadedTimelineRequest = AuthorizedRequest(HttpMethod.Get,
            $"/api/opportunities/{opportunityId}/timeline", session);
        using var reloadedTimelineResponse = await client.SendAsync(reloadedTimelineRequest);
        using var reloadedTimeline = JsonDocument.Parse(await reloadedTimelineResponse.Content.ReadAsStringAsync());
        var allEntries = reloadedTimeline.RootElement.EnumerateArray().ToArray();
        Assert.Equal(4, allEntries.Length);
        Assert.Equal("Closed", allEntries[^1].GetProperty("type").GetString());
        Assert.Equal("Sem interesse", allEntries[^1].GetProperty("closureReason").GetString());
        await using var verify = new CrmDbContext(new DbContextOptionsBuilder<CrmDbContext>()
            .UseInMemoryDatabase(factory.DatabaseName).Options);
        Assert.Equal(2, await verify.OpportunityInteractions.CountAsync());
        Assert.Equal(4, allEntries.Length);
    }

    [Fact]
    public async Task Opportunity_timeline_requires_sales_authorization()
    {
        await using var factory = new ClientApiFactory();
        using var client = factory.CreateClient(new WebApplicationFactoryClientOptions { HandleCookies = false });
        Assert.Equal(HttpStatusCode.Unauthorized,
            (await client.GetAsync($"/api/opportunities/{Guid.NewGuid()}/timeline")).StatusCode);
        var admin = await factory.AddUserAsync(UserDepartments.Admin, UserProfiles.Administrator);
        var session = await LoginAsync(client, admin.Email, "Correct-password-2026");
        using var request = AuthorizedRequest(HttpMethod.Get,
            $"/api/opportunities/{Guid.NewGuid()}/timeline", session);
        Assert.Equal(HttpStatusCode.Forbidden, (await client.SendAsync(request)).StatusCode);
    }

    [Fact]
    public async Task Sales_user_can_filter_pipeline_with_validated_server_pagination()
    {
        await using var factory = new ClientApiFactory();
        var sales = await factory.AddUserAsync(UserDepartments.Sales, UserProfiles.Commercial);
        using var client = factory.CreateClient(new WebApplicationFactoryClientOptions { HandleCookies = false });
        var session = await LoginAsync(client, sales.Email, "Correct-password-2026");
        var opportunityIds = new List<Guid>();
        foreach (var (company, country) in new[]
                 {
                     ("Cliente PY 1", "Paraguay"),
                     ("Cliente BR", "Brazil"),
                     ("Cliente PY 2", "Paraguay")
                 })
        {
            var payload = ValidPayload(sales.Id);
            payload["companyName"] = company;
            payload["country"] = country;
            using var createClient = AuthorizedRequest(HttpMethod.Post, "/api/clients", session, payload);
            using var createdClient = await client.SendAsync(createClient);
            Assert.Equal(HttpStatusCode.Created, createdClient.StatusCode);
            using var clientJson = JsonDocument.Parse(await createdClient.Content.ReadAsStringAsync());
            var clientId = clientJson.RootElement.GetProperty("id").GetGuid();
            using var createOpportunity = AuthorizedRequest(HttpMethod.Post, "/api/opportunities", session,
                new { clientId, title = $"Contato {company}" });
            using var createdOpportunity = await client.SendAsync(createOpportunity);
            Assert.Equal(HttpStatusCode.Created, createdOpportunity.StatusCode);
            using var opportunityJson = JsonDocument.Parse(await createdOpportunity.Content.ReadAsStringAsync());
            opportunityIds.Add(opportunityJson.RootElement.GetProperty("id").GetGuid());
        }

        using var move = AuthorizedRequest(HttpMethod.Post,
            $"/api/opportunities/{opportunityIds[1]}/stage", session, new { stage = "Outreach" });
        Assert.Equal(HttpStatusCode.OK, (await client.SendAsync(move)).StatusCode);

        var today = DateOnly.FromDateTime(DateTime.UtcNow).ToString("yyyy-MM-dd");
        using var filtered = AuthorizedRequest(HttpMethod.Get,
            $"/api/opportunities/search?country=parag&createdFrom={today}&createdTo={today}&stage=Prospecting&page=1&pageSize=1",
            session);
        using var filteredResponse = await client.SendAsync(filtered);
        Assert.Equal(HttpStatusCode.OK, filteredResponse.StatusCode);
        using var firstPage = JsonDocument.Parse(await filteredResponse.Content.ReadAsStringAsync());
        Assert.Equal(2, firstPage.RootElement.GetProperty("totalCount").GetInt32());
        Assert.Equal(1, firstPage.RootElement.GetProperty("page").GetInt32());
        Assert.Equal(1, firstPage.RootElement.GetProperty("pageSize").GetInt32());
        Assert.Equal("Paraguay", Assert.Single(firstPage.RootElement.GetProperty("items").EnumerateArray())
            .GetProperty("country").GetString());

        using var secondPageRequest = AuthorizedRequest(HttpMethod.Get,
            $"/api/opportunities/search?country=parag&createdFrom={today}&createdTo={today}&stage=Prospecting&page=2&pageSize=1",
            session);
        using var secondPageResponse = await client.SendAsync(secondPageRequest);
        Assert.Equal(HttpStatusCode.OK, secondPageResponse.StatusCode);
        using var secondPage = JsonDocument.Parse(await secondPageResponse.Content.ReadAsStringAsync());
        Assert.Equal(2, secondPage.RootElement.GetProperty("totalCount").GetInt32());
        Assert.Single(secondPage.RootElement.GetProperty("items").EnumerateArray());

        var filteredClientId = await GetClientIdForOpportunityAsync(factory.DatabaseName, opportunityIds[2]);
        using var byClient = AuthorizedRequest(HttpMethod.Get,
            $"/api/opportunities/search?clientId={filteredClientId}", session);
        using var byClientResponse = await client.SendAsync(byClient);
        using var byClientJson = JsonDocument.Parse(await byClientResponse.Content.ReadAsStringAsync());
        Assert.Equal(1, byClientJson.RootElement.GetProperty("totalCount").GetInt32());
        Assert.Equal(opportunityIds[2], Assert.Single(byClientJson.RootElement.GetProperty("items")
            .EnumerateArray()).GetProperty("id").GetGuid());

        foreach (var invalidQuery in new[]
                 {
                     "?createdFrom=2026-12-01&createdTo=2026-11-01",
                     "?stage=Unknown",
                     "?stage=0",
                     "?page=0",
                     "?pageSize=101",
                     "?page=2147483647&pageSize=100"
                 })
        {
            using var invalid = AuthorizedRequest(HttpMethod.Get, $"/api/opportunities/search{invalidQuery}", session);
            Assert.Equal(HttpStatusCode.BadRequest, (await client.SendAsync(invalid)).StatusCode);
        }
    }

    private static async Task<Guid> GetClientIdForOpportunityAsync(string databaseName, Guid opportunityId)
    {
        await using var db = new CrmDbContext(new DbContextOptionsBuilder<CrmDbContext>()
            .UseInMemoryDatabase(databaseName).Options);
        return await db.Opportunities.AsNoTracking().Where(item => item.Id == opportunityId)
            .Select(item => item.ClientId).SingleAsync();
    }
    private static Dictionary<string, object?> ValidPayload(Guid responsibleUserId, string status = "Lead") => new()
    {
        ["companyName"] = "Cliente de teste",
        ["contactName"] = "Contato de teste",
        ["contactEmail"] = " Example@Client.Test ",
        ["contactPhone"] = "+595 991 123456",
        ["instagram"] = "@cliente_teste",
        ["website"] = "cliente.test",
        ["instagramFollowers"] = 0,
        ["supplierType"] = "Clinic",
        ["status"] = status,
        ["responsibleUserId"] = responsibleUserId,
        ["country"] = null,
        ["taxId"] = null,
        ["billingAddress"] = null,
        ["shippingAddress"] = null
    };

    private static HttpRequestMessage AuthorizedRequest(
        HttpMethod method, string uri, LoginSession session, object? body = null)
    {
        var request = new HttpRequestMessage(method, uri);
        request.Headers.TryAddWithoutValidation("Cookie", session.CookieHeader);
        if (!string.IsNullOrEmpty(session.CsrfToken))
            request.Headers.TryAddWithoutValidation("X-CSRF-TOKEN", session.CsrfToken);
        if (body is not null) request.Content = JsonContent.Create(body);
        return request;
    }

    private static async Task<LoginSession> LoginAsync(HttpClient client, string email, string password)
    {
        var csrfResponse = await client.GetAsync("/api/auth/login-csrf");
        using var csrfJson = JsonDocument.Parse(await csrfResponse.Content.ReadAsStringAsync());
        var loginCsrf = csrfJson.RootElement.GetProperty("csrfToken").GetString()!;
        var initialCookies = csrfResponse.Headers.TryGetValues("Set-Cookie", out var csrfSetCookies)
            ? csrfSetCookies.ToArray()
            : [];
        var initialCookieHeader = string.Join("; ", initialCookies.Select(value => value.Split(';', 2)[0]));
        using var loginRequest = new HttpRequestMessage(HttpMethod.Post, "/api/auth/login")
        {
            Content = JsonContent.Create(new LoginRequest(email, password))
        };
        loginRequest.Headers.TryAddWithoutValidation("Cookie", initialCookieHeader);
        loginRequest.Headers.TryAddWithoutValidation("X-CSRF-TOKEN", loginCsrf);
        var response = await client.SendAsync(loginRequest);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var cookieValues = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        var loginSetCookies = response.Headers.TryGetValues("Set-Cookie", out var loginCookies)
            ? loginCookies.ToArray()
            : [];
        foreach (var cookie in initialCookies.Concat(loginSetCookies))
        {
            var pair = cookie.Split(';', 2)[0];
            cookieValues[pair.Split('=', 2)[0]] = pair;
        }

        using var csrfRequest = new HttpRequestMessage(HttpMethod.Get, "/api/auth/csrf");
        csrfRequest.Headers.TryAddWithoutValidation("Cookie", string.Join("; ", cookieValues.Values));
        var authenticatedCsrf = await client.SendAsync(csrfRequest);
        Assert.Equal(HttpStatusCode.OK, authenticatedCsrf.StatusCode);
        using var authenticatedCsrfJson = JsonDocument.Parse(await authenticatedCsrf.Content.ReadAsStringAsync());
        var csrfToken = authenticatedCsrfJson.RootElement.GetProperty("csrfToken").GetString()!;
        if (authenticatedCsrf.Headers.TryGetValues("Set-Cookie", out var refreshedCookies))
        {
            foreach (var cookie in refreshedCookies)
            {
                var pair = cookie.Split(';', 2)[0];
                cookieValues[pair.Split('=', 2)[0]] = pair;
            }
        }

        return new LoginSession(string.Join("; ", cookieValues.Values), csrfToken);
    }

    private sealed record LoginSession(string CookieHeader, string CsrfToken);

    private sealed class ClientApiFactory : WebApplicationFactory<Program>
    {
        private readonly string _databaseName = Guid.NewGuid().ToString("N");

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
            builder.UseSetting("Auth:JwtSigningKey", "test-only-signing-key-with-at-least-32-bytes");
            builder.UseSetting("ConnectionStrings:DefaultConnection", "Host=127.0.0.1;Database=unused;Username=test;Password=test");
            builder.ConfigureAppConfiguration((_, configuration) => configuration.AddInMemoryCollection(
                new Dictionary<string, string?>
                {
                    ["Auth:JwtSigningKey"] = "test-only-signing-key-with-at-least-32-bytes",
                    ["ConnectionStrings:DefaultConnection"] = "Host=127.0.0.1;Database=unused;Username=test;Password=test"
                }));
            builder.ConfigureServices(services =>
            {
                services.AddDataProtection().UseEphemeralDataProtectionProvider();
                services.RemoveAll<IDbContextOptionsConfiguration<CrmDbContext>>();
                services.RemoveAll<DbContextOptions<CrmDbContext>>();
                services.RemoveAll<CrmDbContext>();
                services.AddDbContext<CrmDbContext>(options => options.UseInMemoryDatabase(_databaseName));
            });
        }

        public string DatabaseName => _databaseName;

        public async Task<User> AddUserAsync(string department, string profile, bool active = true, bool isGlobalMaster = false)
        {
            var user = new User
            {
                Name = "Test user",
                Email = $"{Guid.NewGuid():N}@example.test",
                PasswordHash = string.Empty,
                Department = department,
                Profile = profile,
                IsActive = active,
                IsGlobalMaster = isGlobalMaster
            };
            using var scope = Services.CreateScope();
            var hasher = scope.ServiceProvider.GetRequiredService<IPasswordHasher<User>>();
            user.PasswordHash = hasher.HashPassword(user, "Correct-password-2026");
            var db = scope.ServiceProvider.GetRequiredService<CrmDbContext>();
            db.Users.Add(user);
            await db.SaveChangesAsync();
            return user;
        }
    }
}

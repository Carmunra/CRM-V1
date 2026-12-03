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

public sealed class ProposalApiTests
{
    [Fact]
    public async Task Draft_item_prices_are_calculated_and_invalid_edits_preserve_the_draft()
    {
        await using var factory = new ProposalApiFactory();
        var (owner, opportunity) = await factory.SeedAsync();
        using var client = factory.CreateClient();

        await LoginAsync(client, owner.Email);

        var collection = $"/api/opportunities/{opportunity.Id}/proposals";
        using var created = await client.PostAsJsonAsync(collection, new
        {
            items = new[] { new { description = "Item livre", quantity = 2, unitPrice = 10m } }
        });
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        var draft = await created.Content.ReadFromJsonAsync<JsonElement>();
        var proposalId = draft.GetProperty("id").GetGuid();
        Assert.Equal(opportunity.Id, draft.GetProperty("opportunityId").GetGuid());
        Assert.Equal(opportunity.ClientId, draft.GetProperty("clientId").GetGuid());
        Assert.Equal("USD", draft.GetProperty("currency").GetString());
        Assert.Equal(20m, draft.GetProperty("total").GetDecimal());
        var itemId = Assert.Single(draft.GetProperty("items").EnumerateArray()).GetProperty("id").GetGuid();

        var listing = await client.GetFromJsonAsync<JsonElement>(collection);
        Assert.Equal(proposalId, Assert.Single(listing.EnumerateArray()).GetProperty("id").GetGuid());

        var route = $"/api/proposals/{proposalId}";
        using var changed = await client.PutAsJsonAsync(route, new
        {
            revision = draft.GetProperty("revision").GetInt32(),
            items = new[] { new { id = itemId, description = "Item livre", quantity = 3, unitPrice = 10m } }
        });
        Assert.Equal(HttpStatusCode.OK, changed.StatusCode);
        var current = await changed.Content.ReadFromJsonAsync<JsonElement>();
        var currentRevision = current.GetProperty("revision").GetInt32();

        foreach (var (quantity, unitPrice) in new (decimal, decimal)[]
                 { (0, 10), (-1, 10), (1.5m, 10), (3, 0), (3, -1), (3, 10.001m) })
        {
            using var invalid = await client.PutAsJsonAsync(route, new
            {
                revision = currentRevision,
                items = new[] { new { id = itemId, description = "Alteração inválida", quantity, unitPrice } }
            });
            Assert.Equal(HttpStatusCode.BadRequest, invalid.StatusCode);
        }

        var reloaded = await client.GetFromJsonAsync<JsonElement>(route);
        Assert.Equal(30m, reloaded.GetProperty("subtotal").GetDecimal());
        Assert.Equal(30m, reloaded.GetProperty("total").GetDecimal());
        var item = Assert.Single(reloaded.GetProperty("items").EnumerateArray());
        Assert.Equal(itemId, item.GetProperty("id").GetGuid());
        Assert.Equal("Item livre", item.GetProperty("description").GetString());
        Assert.Equal(3, item.GetProperty("quantity").GetInt32());
        Assert.Equal(10m, item.GetProperty("unitPrice").GetDecimal());
    }

    [Fact]
    public async Task Proposal_edits_respect_ownership_and_reject_stale_versions()
    {
        await using var factory = new ProposalApiFactory();
        var (owner, opportunity) = await factory.SeedAsync();
        var otherSales = await factory.AddSalesUserAsync("proposal.other@example.test", UserProfiles.Commercial);
        var manager = await factory.AddSalesUserAsync("proposal.manager@example.test", UserProfiles.CommercialManager);
        using var ownerClient = factory.CreateClient();
        using var otherClient = factory.CreateClient();
        using var managerClient = factory.CreateClient();
        await LoginAsync(ownerClient, owner.Email);
        await LoginAsync(otherClient, otherSales.Email);
        await LoginAsync(managerClient, manager.Email);

        var collection = $"/api/opportunities/{opportunity.Id}/proposals";
        var proposals = new JsonElement[2];
        for (var index = 0; index < proposals.Length; index++)
        {
            using var created = await ownerClient.PostAsJsonAsync(collection, new
            {
                items = new[] { new { description = $"Item {index}", quantity = index + 1, unitPrice = 10m } }
            });
            Assert.Equal(HttpStatusCode.Created, created.StatusCode);
            proposals[index] = await created.Content.ReadFromJsonAsync<JsonElement>();
        }

        var first = proposals[0];
        var route = $"/api/proposals/{first.GetProperty("id").GetGuid()}";
        Assert.Equal(HttpStatusCode.Forbidden, (await otherClient.GetAsync(route)).StatusCode);
        var readable = await managerClient.GetFromJsonAsync<JsonElement>(route);
        Assert.Equal(10m, readable.GetProperty("total").GetDecimal());
        var initialRevision = first.TryGetProperty("revision", out var revision) ? revision.GetInt32() : 1;
        var itemId = Assert.Single(first.GetProperty("items").EnumerateArray()).GetProperty("id").GetGuid();
        var changes = new
        {
            revision = initialRevision,
            items = new[]
            {
                new { id = (Guid?)itemId, description = "Item ajustado", quantity = 2, unitPrice = 10m },
                new { id = (Guid?)null, description = "Item novo", quantity = 4, unitPrice = 6.25m }
            }
        };
        using var denied = await otherClient.PutAsJsonAsync(route, changes);
        Assert.Equal(HttpStatusCode.Forbidden, denied.StatusCode);
        using var allowed = await managerClient.PutAsJsonAsync(route, changes);
        Assert.Equal(HttpStatusCode.OK, allowed.StatusCode);
        var updated = await allowed.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(initialRevision + 1, updated.GetProperty("revision").GetInt32());
        Assert.Equal(45m, updated.GetProperty("total").GetDecimal());
        Assert.Equal(owner.Id, updated.GetProperty("responsibleUserId").GetGuid());

        using var stale = await ownerClient.PutAsJsonAsync(route, new
        {
            revision = initialRevision,
            items = new[] { new { id = itemId, description = "Revisão vencida", quantity = 1, unitPrice = 1m } }
        });
        Assert.Equal(HttpStatusCode.Conflict, stale.StatusCode);

        var reloaded = await ownerClient.GetFromJsonAsync<JsonElement>(collection);
        var totals = reloaded.EnumerateArray().ToDictionary(item => item.GetProperty("id").GetGuid(),
            item => item.GetProperty("total").GetDecimal());
        Assert.Equal(2, totals.Count);
        Assert.Equal(45m, totals[first.GetProperty("id").GetGuid()]);
        Assert.Equal(20m, totals[proposals[1].GetProperty("id").GetGuid()]);
    }

    [Fact]
    public async Task Catalog_quote_below_floor_persists_pending_and_preserves_prices()
    {
        await using var factory = new ProposalApiFactory();
        var (owner, opportunity) = await factory.SeedAsync();
        var manager = await factory.AddSalesUserAsync("proposal.catalog.manager@example.test", UserProfiles.CommercialManager);
        using var ownerClient = factory.CreateClient();
        using var managerClient = factory.CreateClient();
        await LoginAsync(ownerClient, owner.Email);
        await LoginAsync(managerClient, manager.Email);

        using var createdProduct = await managerClient.PostAsJsonAsync("/api/catalog/products", new
        {
            name = "Bioestimulador 150mg",
            referencePrice = 15.00m,
            minimumPrice = 10.00m
        });
        Assert.Equal(HttpStatusCode.Created, createdProduct.StatusCode);
        var productId = (await createdProduct.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid();

        var catalogList = await ownerClient.GetFromJsonAsync<JsonElement>("/api/catalog/products");
        Assert.Equal(productId, Assert.Single(catalogList.EnumerateArray()).GetProperty("id").GetGuid());

        var collection = $"/api/opportunities/{opportunity.Id}/proposals";
        using var created = await ownerClient.PostAsJsonAsync(collection, new
        {
            items = new object[]
            {
                new { catalogProductId = (Guid?)productId, quantity = 2 },
                new { catalogProductId = (Guid?)null, description = "Amostra livre", quantity = 1, unitPrice = (decimal?)5.00m }
            }
        });
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        var draft = await created.Content.ReadFromJsonAsync<JsonElement>();
        var proposalId = draft.GetProperty("id").GetGuid();
        var route = $"/api/proposals/{proposalId}";
        Assert.False(draft.GetProperty("pendingApproval").GetBoolean());
        Assert.Equal(35.00m, draft.GetProperty("total").GetDecimal());
        var items = draft.GetProperty("items").EnumerateArray().ToArray();
        Assert.Equal(2, items.Length);
        var catalogItemId = items[0].GetProperty("id").GetGuid();
        var freeItemId = items[1].GetProperty("id").GetGuid();
        Assert.Equal(productId, items[0].GetProperty("catalogProductId").GetGuid());
        Assert.Equal("Bioestimulador 150mg", items[0].GetProperty("description").GetString());
        Assert.Equal(15.00m, items[0].GetProperty("unitPrice").GetDecimal());
        Assert.Equal(10.00m, items[0].GetProperty("evaluatedMinimumPrice").GetDecimal());
        Assert.Equal(JsonValueKind.Null, items[1].GetProperty("catalogProductId").ValueKind);
        Assert.Equal(5.00m, items[1].GetProperty("unitPrice").GetDecimal());

        using var atFloor = await ownerClient.PutAsJsonAsync(route, new
        {
            revision = draft.GetProperty("revision").GetInt32(),
            items = new object[]
            {
                new { id = catalogItemId, catalogProductId = (Guid?)productId, description = "Bioestimulador 150mg", quantity = 2, unitPrice = 10.00m },
                new { id = freeItemId, catalogProductId = (Guid?)null, description = "Amostra livre", quantity = 1, unitPrice = 5.00m }
            }
        });
        Assert.Equal(HttpStatusCode.OK, atFloor.StatusCode);
        var atFloorDraft = await atFloor.Content.ReadFromJsonAsync<JsonElement>();
        Assert.False(atFloorDraft.GetProperty("pendingApproval").GetBoolean());
        Assert.Equal(25.00m, atFloorDraft.GetProperty("total").GetDecimal());

        using var belowFloor = await ownerClient.PutAsJsonAsync(route, new
        {
            revision = atFloorDraft.GetProperty("revision").GetInt32(),
            items = new object[]
            {
                new { id = catalogItemId, catalogProductId = (Guid?)productId, description = "Bioestimulador 150mg", quantity = 2, unitPrice = 9.00m },
                new { id = freeItemId, catalogProductId = (Guid?)null, description = "Amostra livre", quantity = 1, unitPrice = 5.00m }
            }
        });
        Assert.Equal(HttpStatusCode.OK, belowFloor.StatusCode);
        var belowFloorDraft = await belowFloor.Content.ReadFromJsonAsync<JsonElement>();
        Assert.True(belowFloorDraft.GetProperty("pendingApproval").GetBoolean());
        Assert.Equal(23.00m, belowFloorDraft.GetProperty("total").GetDecimal());

        using var catalogUpdate = await managerClient.PutAsJsonAsync($"/api/catalog/products/{productId}", new
        {
            name = "Bioestimulador 150mg v2",
            referencePrice = 20.00m,
            minimumPrice = 12.00m
        });
        Assert.Equal(HttpStatusCode.OK, catalogUpdate.StatusCode);

        var reloadedPending = await ownerClient.GetFromJsonAsync<JsonElement>(route);
        Assert.True(reloadedPending.GetProperty("pendingApproval").GetBoolean());
        Assert.Equal(23.00m, reloadedPending.GetProperty("total").GetDecimal());
        var reloadedItems = reloadedPending.GetProperty("items").EnumerateArray().ToArray();
        Assert.Equal(9.00m, reloadedItems[0].GetProperty("unitPrice").GetDecimal());
        Assert.Equal(10.00m, reloadedItems[0].GetProperty("evaluatedMinimumPrice").GetDecimal());
        Assert.Equal(5.00m, reloadedItems[1].GetProperty("unitPrice").GetDecimal());

        using var invalidProduct = await ownerClient.PutAsJsonAsync(route, new
        {
            revision = reloadedPending.GetProperty("revision").GetInt32(),
            items = new object[]
            {
                new { id = catalogItemId, catalogProductId = (Guid?)Guid.NewGuid(), description = "Inexistente", quantity = 1, unitPrice = 20.00m }
            }
        });
        Assert.Equal(HttpStatusCode.BadRequest, invalidProduct.StatusCode);

        using var backToNewFloor = await ownerClient.PutAsJsonAsync(route, new
        {
            revision = reloadedPending.GetProperty("revision").GetInt32(),
            items = new object[]
            {
                new { id = catalogItemId, catalogProductId = (Guid?)productId, description = "Bioestimulador 150mg", quantity = 2, unitPrice = 12.00m },
                new { id = freeItemId, catalogProductId = (Guid?)null, description = "Amostra livre", quantity = 1, unitPrice = 5.00m }
            }
        });
        Assert.Equal(HttpStatusCode.OK, backToNewFloor.StatusCode);
        var cleared = await ownerClient.GetFromJsonAsync<JsonElement>(route);
        Assert.False(cleared.GetProperty("pendingApproval").GetBoolean());
        Assert.Equal(29.00m, cleared.GetProperty("total").GetDecimal());
        Assert.Equal(12.00m, cleared.GetProperty("items").EnumerateArray().First().GetProperty("evaluatedMinimumPrice").GetDecimal());
    }

    [Fact]
    public async Task Manager_approval_requires_notes_and_edits_invalidate_prior_approval()
    {
        await using var factory = new ProposalApiFactory();
        var (owner, opportunity) = await factory.SeedAsync();
        var manager = await factory.AddSalesUserAsync("approval.manager@example.test", UserProfiles.CommercialManager);
        using var ownerClient = factory.CreateClient();
        using var managerClient = factory.CreateClient();
        await LoginAsync(ownerClient, owner.Email);
        await LoginAsync(managerClient, manager.Email);

        using var createdProduct = await managerClient.PostAsJsonAsync("/api/catalog/products", new
        {
            name = "Toxina 200U",
            referencePrice = 100.00m,
            minimumPrice = 80.00m
        });
        Assert.Equal(HttpStatusCode.Created, createdProduct.StatusCode);
        var productId = (await createdProduct.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid();

        using var created = await ownerClient.PostAsJsonAsync($"/api/opportunities/{opportunity.Id}/proposals", new
        {
            items = new[]
            {
                new { catalogProductId = (Guid?)productId, description = "Toxina 200U", quantity = 2, unitPrice = 70.00m }
            }
        });
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        var draft = await created.Content.ReadFromJsonAsync<JsonElement>();
        var proposalId = draft.GetProperty("id").GetGuid();
        var itemId = Assert.Single(draft.GetProperty("items").EnumerateArray()).GetProperty("id").GetGuid();
        var revision = draft.GetProperty("revision").GetInt32();
        Assert.True(draft.GetProperty("pendingApproval").GetBoolean());
        Assert.Equal("Pending", draft.GetProperty("approvalStatus").GetString());

        var approvalRoute = $"/api/proposals/{proposalId}/approval";
        using var sellerDenied = await ownerClient.PostAsJsonAsync(approvalRoute, new
        {
            decision = "Approved",
            notes = "Tentativa do vendedor",
            revision
        });
        Assert.Equal(HttpStatusCode.Forbidden, sellerDenied.StatusCode);

        using var blankNotes = await managerClient.PostAsJsonAsync(approvalRoute, new
        {
            decision = "Approved",
            notes = "   ",
            revision
        });
        Assert.Equal(HttpStatusCode.BadRequest, blankNotes.StatusCode);

        using var rejected = await managerClient.PostAsJsonAsync(approvalRoute, new
        {
            decision = "Rejected",
            notes = "Margem insuficiente para este lote.",
            revision
        });
        Assert.Equal(HttpStatusCode.OK, rejected.StatusCode);
        var rejectedDraft = await rejected.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("Rejected", rejectedDraft.GetProperty("approvalStatus").GetString());
        Assert.True(rejectedDraft.GetProperty("pendingApproval").GetBoolean());
        Assert.Equal(manager.Id, rejectedDraft.GetProperty("approvalDecidedByUserId").GetGuid());
        Assert.Equal("Margem insuficiente para este lote.", rejectedDraft.GetProperty("approvalNotes").GetString());
        var rejectedRevision = rejectedDraft.GetProperty("revision").GetInt32();

        using var staleApproval = await managerClient.PostAsJsonAsync(approvalRoute, new
        {
            decision = "Approved",
            notes = "Revisao vencida",
            revision
        });
        Assert.Equal(HttpStatusCode.Conflict, staleApproval.StatusCode);

        using var approved = await managerClient.PostAsJsonAsync(approvalRoute, new
        {
            decision = "Approved",
            notes = "Aprovado para cliente estrategico.",
            revision = rejectedRevision
        });
        Assert.Equal(HttpStatusCode.OK, approved.StatusCode);
        var approvedDraft = await approved.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("Approved", approvedDraft.GetProperty("approvalStatus").GetString());
        Assert.False(approvedDraft.GetProperty("pendingApproval").GetBoolean());
        Assert.Equal(manager.Id, approvedDraft.GetProperty("approvalDecidedByUserId").GetGuid());
        Assert.Equal("Aprovado para cliente estrategico.", approvedDraft.GetProperty("approvalNotes").GetString());
        var approvedRevision = approvedDraft.GetProperty("revision").GetInt32();

        using var editedAfterApproval = await ownerClient.PutAsJsonAsync($"/api/proposals/{proposalId}", new
        {
            revision = approvedRevision,
            items = new[]
            {
                new { id = itemId, catalogProductId = (Guid?)productId, description = "Toxina 200U", quantity = 3, unitPrice = 75.00m }
            }
        });
        Assert.Equal(HttpStatusCode.OK, editedAfterApproval.StatusCode);
        var invalidated = await ownerClient.GetFromJsonAsync<JsonElement>($"/api/proposals/{proposalId}");
        Assert.Equal("Pending", invalidated.GetProperty("approvalStatus").GetString());
        Assert.True(invalidated.GetProperty("pendingApproval").GetBoolean());
        Assert.Equal(JsonValueKind.Null, invalidated.GetProperty("approvalDecidedByUserId").ValueKind);
        Assert.Equal(JsonValueKind.Null, invalidated.GetProperty("approvalNotes").ValueKind);
    }

    [Fact]
    public async Task Issued_proposal_versions_freeze_snapshots_block_unapproved_drafts_and_prevent_duplicates()
    {
        await using var factory = new ProposalApiFactory();
        var (owner, opportunity) = await factory.SeedAsync();
        var otherSeller = await factory.AddSalesUserAsync("version.other@example.test", UserProfiles.Commercial);
        var manager = await factory.AddSalesUserAsync("version.manager@example.test", UserProfiles.CommercialManager);
        var master = await factory.AddMasterUserAsync("version.master@example.test");
        using var ownerClient = factory.CreateClient();
        using var otherClient = factory.CreateClient();
        using var managerClient = factory.CreateClient();
        using var masterClient = factory.CreateClient();
        await LoginAsync(ownerClient, owner.Email);
        await LoginAsync(otherClient, otherSeller.Email);
        await LoginAsync(managerClient, manager.Email);
        await LoginAsync(masterClient, master.Email);

        using var productResponse = await managerClient.PostAsJsonAsync("/api/catalog/products", new
        {
            name = "Filler HA 1ml",
            referencePrice = 50.00m,
            minimumPrice = 40.00m
        });
        Assert.Equal(HttpStatusCode.Created, productResponse.StatusCode);
        var productId = (await productResponse.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid();

        using var created = await ownerClient.PostAsJsonAsync($"/api/opportunities/{opportunity.Id}/proposals", new
        {
            items = new[]
            {
                new { catalogProductId = (Guid?)productId, description = "Filler HA 1ml", quantity = 2, unitPrice = 35.00m }
            },
            discountAmount = 5.00m,
            freightAmount = 15.00m,
            validUntil = "2026-12-20",
            commercialTerms = "Pagamento antecipado",
            language = "PT"
        });
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        var draft = await created.Content.ReadFromJsonAsync<JsonElement>();
        var proposalId = draft.GetProperty("id").GetGuid();
        var itemId = Assert.Single(draft.GetProperty("items").EnumerateArray()).GetProperty("id").GetGuid();
        var revision = draft.GetProperty("revision").GetInt32();

        var versionsRoute = $"/api/proposals/{proposalId}/versions";
        using var blockedUnapproved = await ownerClient.PostAsJsonAsync(versionsRoute, new
        {
            revision,
            idempotencyKey = "blocked-unapproved"
        });
        Assert.Equal(HttpStatusCode.BadRequest, blockedUnapproved.StatusCode);

        using var approved = await managerClient.PostAsJsonAsync($"/api/proposals/{proposalId}/approval", new
        {
            decision = "Approved",
            notes = "Aprovado para primeiro lote.",
            revision
        });
        Assert.Equal(HttpStatusCode.OK, approved.StatusCode);
        var approvedRevision = (await approved.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("revision").GetInt32();

        using var missingIssuer = await ownerClient.PostAsJsonAsync(versionsRoute, new
        {
            revision = approvedRevision,
            idempotencyKey = "missing-issuer"
        });
        Assert.Equal(HttpStatusCode.BadRequest, missingIssuer.StatusCode);

        using var saveIssuer = await masterClient.PutAsJsonAsync("/api/company-settings", new
        {
            legalName = "Renaissance Original LTDA",
            tradeName = "Renaissance",
            taxId = "11.111.111/0001-11",
            address = "Rua Original 10",
            phone = "+55 11 1111-1111",
            contactEmail = "v1@renaissance.test"
        });
        Assert.Equal(HttpStatusCode.OK, saveIssuer.StatusCode);

        using var otherDenied = await otherClient.PostAsJsonAsync(versionsRoute, new
        {
            revision = approvedRevision,
            idempotencyKey = "other-seller"
        });
        Assert.Equal(HttpStatusCode.Forbidden, otherDenied.StatusCode);

        using var emitV1 = await ownerClient.PostAsJsonAsync(versionsRoute, new
        {
            revision = approvedRevision,
            idempotencyKey = "issue-v1-key"
        });
        Assert.Equal(HttpStatusCode.Created, emitV1.StatusCode);
        var v1 = await emitV1.Content.ReadFromJsonAsync<JsonElement>();
        var v1Id = v1.GetProperty("id").GetGuid();
        Assert.Equal(1, v1.GetProperty("versionNumber").GetInt32());
        Assert.Equal(80.00m, v1.GetProperty("total").GetDecimal());
        Assert.Equal("PT", v1.GetProperty("language").GetString());
        Assert.False(string.IsNullOrWhiteSpace(v1.GetProperty("publicCode").GetString()));

        using var replayV1 = await ownerClient.PostAsJsonAsync(versionsRoute, new
        {
            revision = approvedRevision,
            idempotencyKey = "issue-v1-key"
        });
        Assert.Equal(HttpStatusCode.OK, replayV1.StatusCode);
        var replayed = await replayV1.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(v1Id, replayed.GetProperty("id").GetGuid());
        Assert.Equal(1, replayed.GetProperty("versionNumber").GetInt32());

        using var updateIssuer = await masterClient.PutAsJsonAsync("/api/company-settings", new
        {
            legalName = "Renaissance Atualizada SA",
            tradeName = "Renaissance V2",
            taxId = "22.222.222/0001-22",
            address = "Av. Nova 200",
            phone = "+55 11 2222-2222",
            contactEmail = "v2@renaissance.test"
        });
        Assert.Equal(HttpStatusCode.OK, updateIssuer.StatusCode);

        using var updateClient = await ownerClient.PutAsJsonAsync($"/api/clients/{opportunity.ClientId}", new
        {
            companyName = "Cliente Renomeado V2",
            contactName = "Contato V2",
            contactEmail = "v2@example.test",
            contactPhone = "+595999999999",
            instagram = "https://instagram.com/v2",
            website = "https://v2.example.test",
            instagramFollowers = 500,
            supplierType = "Clinic",
            responsibleUserId = owner.Id
        });
        Assert.Equal(HttpStatusCode.OK, updateClient.StatusCode);

        using var updateCatalog = await managerClient.PutAsJsonAsync($"/api/catalog/products/{productId}", new
        {
            name = "Filler HA 1ml Plus",
            referencePrice = 60.00m,
            minimumPrice = 50.00m
        });
        Assert.Equal(HttpStatusCode.OK, updateCatalog.StatusCode);

        using var updateDraft = await ownerClient.PutAsJsonAsync($"/api/proposals/{proposalId}", new
        {
            revision = approvedRevision,
            items = new[]
            {
                new { id = itemId, catalogProductId = (Guid?)productId, description = "Filler HA 1ml Plus", quantity = 3, unitPrice = 60.00m }
            },
            discountAmount = 10.00m,
            freightAmount = 20.00m,
            validUntil = "2026-12-31",
            commercialTerms = "Condiciones V2",
            language = "ES"
        });
        Assert.Equal(HttpStatusCode.OK, updateDraft.StatusCode);
        var updatedRevision = (await updateDraft.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("revision").GetInt32();

        using var emitV2 = await ownerClient.PostAsJsonAsync(versionsRoute, new
        {
            revision = updatedRevision,
            idempotencyKey = "issue-v2-key"
        });
        Assert.Equal(HttpStatusCode.Created, emitV2.StatusCode);
        var v2 = await emitV2.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(2, v2.GetProperty("versionNumber").GetInt32());
        Assert.Equal(190.00m, v2.GetProperty("total").GetDecimal());
        Assert.Equal("ES", v2.GetProperty("language").GetString());

        Assert.Equal(HttpStatusCode.Forbidden, (await otherClient.GetAsync(versionsRoute)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await otherClient.GetAsync($"/api/proposal-versions/{v1Id}")).StatusCode);

        var list = await managerClient.GetFromJsonAsync<JsonElement>(versionsRoute);
        Assert.Equal(2, list.GetArrayLength());

        var fetchedV1 = await managerClient.GetFromJsonAsync<JsonElement>($"/api/proposal-versions/{v1Id}");
        var v1Snapshot = fetchedV1.GetProperty("snapshot");
        Assert.Equal("Renaissance Original LTDA", v1Snapshot.GetProperty("issuer").GetProperty("legalName").GetString());
        Assert.Equal("Cliente de proposta", v1Snapshot.GetProperty("client").GetProperty("companyName").GetString());
        Assert.Equal(80.00m, v1Snapshot.GetProperty("total").GetDecimal());
        Assert.Equal(35.00m, Assert.Single(v1Snapshot.GetProperty("items").EnumerateArray()).GetProperty("unitPrice").GetDecimal());
        Assert.Equal("Aprovado para primeiro lote.", v1Snapshot.GetProperty("approval").GetProperty("notes").GetString());

        var v2Snapshot = v2.GetProperty("snapshot");
        Assert.Equal("Renaissance Atualizada SA", v2Snapshot.GetProperty("issuer").GetProperty("legalName").GetString());
        Assert.Equal("Cliente Renomeado V2", v2Snapshot.GetProperty("client").GetProperty("companyName").GetString());
        Assert.Equal(190.00m, v2Snapshot.GetProperty("total").GetDecimal());
    }

    [Fact]
    public async Task Proposal_version_pdf_renders_immutable_snapshot_in_selected_language_for_authorized_users()
    {
        await using var factory = new ProposalApiFactory();
        var (owner, opportunity) = await factory.SeedAsync();
        var otherSeller = await factory.AddSalesUserAsync("pdf.other@example.test", UserProfiles.Commercial);
        var admin = await factory.AddAdminUserAsync("pdf.admin@example.test");
        var master = await factory.AddMasterUserAsync("pdf.master@example.test");
        using var anonymousClient = factory.CreateClient();
        using var ownerClient = factory.CreateClient();
        using var otherClient = factory.CreateClient();
        using var adminClient = factory.CreateClient();
        using var masterClient = factory.CreateClient();
        await LoginAsync(ownerClient, owner.Email);
        await LoginAsync(otherClient, otherSeller.Email);
        await LoginAsync(adminClient, admin.Email);
        await LoginAsync(masterClient, master.Email);

        using var saveIssuer = await masterClient.PutAsJsonAsync("/api/company-settings", new
        {
            legalName = "Renaissance Bio Global LTDA",
            tradeName = "Renaissance Bio Global",
            taxId = "12.345.678/0001-99",
            address = "Av. Paulista 1000, Sao Paulo",
            phone = "+55 11 99999-0000",
            contactEmail = "export@renaissancebio.test",
            internationalBankDetails = "SWIFT: RBIOBRSP"
        });
        Assert.Equal(HttpStatusCode.OK, saveIssuer.StatusCode);

        using var created = await ownerClient.PostAsJsonAsync($"/api/opportunities/{opportunity.Id}/proposals", new
        {
            items = new[] { new { description = "AURORA PN PRO", quantity = 10, unitPrice = 10.00m } },
            discountAmount = 10.00m,
            freightAmount = 20.00m,
            validUntil = "2026-12-31",
            commercialTerms = "FOB Miami · Wire transfer",
            language = "EN"
        });
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        var draft = await created.Content.ReadFromJsonAsync<JsonElement>();
        var proposalId = draft.GetProperty("id").GetGuid();
        var itemId = Assert.Single(draft.GetProperty("items").EnumerateArray()).GetProperty("id").GetGuid();
        var revision = draft.GetProperty("revision").GetInt32();

        using var emitV1 = await ownerClient.PostAsJsonAsync($"/api/proposals/{proposalId}/versions", new
        {
            revision,
            idempotencyKey = "pdf-v1"
        });
        Assert.Equal(HttpStatusCode.Created, emitV1.StatusCode);
        var v1 = await emitV1.Content.ReadFromJsonAsync<JsonElement>();
        var v1Id = v1.GetProperty("id").GetGuid();
        var v1Code = v1.GetProperty("publicCode").GetString()!;

        Assert.Equal(HttpStatusCode.Unauthorized, (await anonymousClient.GetAsync($"/api/proposal-versions/{v1Id}/pdf")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await adminClient.GetAsync($"/api/proposal-versions/{v1Id}/pdf")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await otherClient.GetAsync($"/api/proposal-versions/{v1Id}/pdf")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await ownerClient.GetAsync($"/api/proposal-versions/{Guid.NewGuid()}/pdf")).StatusCode);

        using var v1PdfResponse = await ownerClient.GetAsync($"/api/proposal-versions/{v1Id}/pdf");
        Assert.Equal(HttpStatusCode.OK, v1PdfResponse.StatusCode);
        Assert.Equal("application/pdf", v1PdfResponse.Content.Headers.ContentType?.MediaType);
        var v1Bytes = await v1PdfResponse.Content.ReadAsByteArrayAsync();
        var v1Text = System.Text.Encoding.Latin1.GetString(v1Bytes);
        Assert.StartsWith("%PDF-1.4", v1Text, StringComparison.Ordinal);
        Assert.Contains("%%EOF", v1Text, StringComparison.Ordinal);
        Assert.Contains("COMMERCIAL PROPOSAL", v1Text, StringComparison.Ordinal);
        Assert.Contains(v1Code, v1Text, StringComparison.Ordinal);
        Assert.Contains("Renaissance Bio Global", v1Text, StringComparison.Ordinal);
        Assert.Contains("Cliente de proposta", v1Text, StringComparison.Ordinal);
        Assert.Contains("$110.00", v1Text, StringComparison.Ordinal);

        using var updateIssuer = await masterClient.PutAsJsonAsync("/api/company-settings", new
        {
            legalName = "Prime Beauty International SA",
            tradeName = "Prime Beauty",
            contactEmail = "prime@example.test"
        });
        Assert.Equal(HttpStatusCode.OK, updateIssuer.StatusCode);

        using var updateDraft = await ownerClient.PutAsJsonAsync($"/api/proposals/{proposalId}", new
        {
            revision,
            items = new[] { new { id = itemId, description = "EXOCEAN Kit", quantity = 2, unitPrice = 135.00m } },
            discountAmount = 0m,
            freightAmount = 30.00m,
            validUntil = "2027-01-15",
            commercialTerms = "Pago 50% adelantado",
            language = "ES"
        });
        Assert.Equal(HttpStatusCode.OK, updateDraft.StatusCode);
        var v2Revision = (await updateDraft.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("revision").GetInt32();

        using var emitV2 = await ownerClient.PostAsJsonAsync($"/api/proposals/{proposalId}/versions", new
        {
            revision = v2Revision,
            idempotencyKey = "pdf-v2"
        });
        Assert.Equal(HttpStatusCode.Created, emitV2.StatusCode);
        var v2 = await emitV2.Content.ReadFromJsonAsync<JsonElement>();
        var v2Id = v2.GetProperty("id").GetGuid();

        var v1AgainText = System.Text.Encoding.Latin1.GetString(
            await (await masterClient.GetAsync($"/api/proposal-versions/{v1Id}/pdf")).Content.ReadAsByteArrayAsync());
        Assert.Contains("Renaissance Bio Global", v1AgainText, StringComparison.Ordinal);
        Assert.Contains("$110.00", v1AgainText, StringComparison.Ordinal);
        Assert.DoesNotContain("Prime Beauty", v1AgainText, StringComparison.Ordinal);

        var v2PdfText = System.Text.Encoding.Latin1.GetString(
            await (await masterClient.GetAsync($"/api/proposal-versions/{v2Id}/pdf")).Content.ReadAsByteArrayAsync());
        Assert.StartsWith("%PDF-1.4", v2PdfText, StringComparison.Ordinal);
        Assert.Contains("PROPUESTA COMERCIAL", v2PdfText, StringComparison.Ordinal);
        Assert.Contains("Prime Beauty", v2PdfText, StringComparison.Ordinal);
        Assert.Contains("EXOCEAN Kit", v2PdfText, StringComparison.Ordinal);
        Assert.Contains("$300.00", v2PdfText, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Proposal_send_and_commercial_outcome_persist_and_appear_in_opportunity_timeline()
    {
        await using var factory = new ProposalApiFactory();
        var (owner, opportunity) = await factory.SeedAsync();
        var otherSeller = await factory.AddSalesUserAsync("track.other@example.test", UserProfiles.Commercial);
        var manager = await factory.AddSalesUserAsync("track.manager@example.test", UserProfiles.CommercialManager);
        var master = await factory.AddMasterUserAsync("track.master@example.test");
        using var ownerClient = factory.CreateClient();
        using var otherClient = factory.CreateClient();
        using var managerClient = factory.CreateClient();
        using var masterClient = factory.CreateClient();
        await LoginAsync(ownerClient, owner.Email);
        await LoginAsync(otherClient, otherSeller.Email);
        await LoginAsync(managerClient, manager.Email);
        await LoginAsync(masterClient, master.Email);

        using var saveIssuer = await masterClient.PutAsJsonAsync("/api/company-settings", new
        {
            legalName = "Renaissance Bio Global LTDA",
            tradeName = "Renaissance Bio Global"
        });
        Assert.Equal(HttpStatusCode.OK, saveIssuer.StatusCode);

        using var created = await ownerClient.PostAsJsonAsync($"/api/opportunities/{opportunity.Id}/proposals", new
        {
            items = new[] { new { description = "Bellacoll", quantity = 4, unitPrice = 98.00m } },
            language = "PT"
        });
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        var draft = await created.Content.ReadFromJsonAsync<JsonElement>();
        var proposalId = draft.GetProperty("id").GetGuid();
        var revision = draft.GetProperty("revision").GetInt32();

        using var emit = await ownerClient.PostAsJsonAsync($"/api/proposals/{proposalId}/versions", new
        {
            revision,
            idempotencyKey = "track-v1"
        });
        Assert.Equal(HttpStatusCode.Created, emit.StatusCode);
        var version = await emit.Content.ReadFromJsonAsync<JsonElement>();
        var versionId = version.GetProperty("id").GetGuid();
        var publicCode = version.GetProperty("publicCode").GetString()!;

        var sendRoute = $"/api/proposal-versions/{versionId}/send";
        var outcomeRoute = $"/api/proposal-versions/{versionId}/outcome";

        using var otherSend = await otherClient.PostAsJsonAsync(sendRoute, new
        {
            sentAt = "2026-12-01T14:00:00Z",
            channel = "Email",
            notes = "Sem permissao"
        });
        Assert.Equal(HttpStatusCode.Forbidden, otherSend.StatusCode);

        using var otherOutcome = await otherClient.PostAsJsonAsync(outcomeRoute, new
        {
            outcome = "Accepted",
            notes = "Sem permissao"
        });
        Assert.Equal(HttpStatusCode.Forbidden, otherOutcome.StatusCode);

        using var missingSend = await ownerClient.PostAsJsonAsync($"/api/proposal-versions/{Guid.NewGuid()}/send", new
        {
            sentAt = "2026-12-01T14:00:00Z",
            channel = "Email"
        });
        Assert.Equal(HttpStatusCode.NotFound, missingSend.StatusCode);

        using var invalidChannel = await ownerClient.PostAsJsonAsync(sendRoute, new
        {
            sentAt = "2026-12-01T14:00:00Z",
            channel = "Fax"
        });
        Assert.Equal(HttpStatusCode.BadRequest, invalidChannel.StatusCode);

        using var missingSentAt = await ownerClient.PostAsJsonAsync(sendRoute, new
        {
            channel = "WhatsApp"
        });
        Assert.Equal(HttpStatusCode.BadRequest, missingSentAt.StatusCode);

        using var invalidOutcome = await ownerClient.PostAsJsonAsync(outcomeRoute, new
        {
            outcome = "Cancelled"
        });
        Assert.Equal(HttpStatusCode.BadRequest, invalidOutcome.StatusCode);

        using var recordedSend = await ownerClient.PostAsJsonAsync(sendRoute, new
        {
            sentAt = "2026-12-01T14:30:00Z",
            channel = "WhatsApp",
            notes = "PDF enviado ao diretor comercial"
        });
        Assert.Equal(HttpStatusCode.OK, recordedSend.StatusCode);
        var afterSend = await recordedSend.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("WhatsApp", afterSend.GetProperty("lastSentChannel").GetString());
        Assert.Equal(JsonValueKind.String, afterSend.GetProperty("lastSentAt").ValueKind);

        var opportunityAfterSend = await ownerClient.GetFromJsonAsync<JsonElement>($"/api/opportunities/{opportunity.Id}");
        Assert.Equal("Prospecting", opportunityAfterSend.GetProperty("stage").GetString());

        using var recordedOutcome = await managerClient.PostAsJsonAsync(outcomeRoute, new
        {
            outcome = "Accepted",
            notes = "Cliente aceitou os termos da v1"
        });
        Assert.Equal(HttpStatusCode.OK, recordedOutcome.StatusCode);
        var afterOutcome = await recordedOutcome.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("Accepted", afterOutcome.GetProperty("commercialOutcome").GetString());
        Assert.Equal(2, afterOutcome.GetProperty("trackingEvents").GetArrayLength());

        Assert.Equal(HttpStatusCode.Forbidden, (await otherClient.GetAsync($"/api/proposal-versions/{versionId}")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await otherClient.GetAsync($"/api/opportunities/{opportunity.Id}/timeline")).StatusCode);

        var reloadedVersion = await managerClient.GetFromJsonAsync<JsonElement>($"/api/proposal-versions/{versionId}");
        Assert.Equal("WhatsApp", reloadedVersion.GetProperty("lastSentChannel").GetString());
        Assert.Equal("Accepted", reloadedVersion.GetProperty("commercialOutcome").GetString());

        var timeline = await managerClient.GetFromJsonAsync<JsonElement>($"/api/opportunities/{opportunity.Id}/timeline");
        var timelineItems = timeline.EnumerateArray().ToArray();
        Assert.Contains(timelineItems, item =>
            item.GetProperty("type").GetString() == "ProposalSent" &&
            item.GetProperty("channel").GetString() == "WhatsApp" &&
            item.GetProperty("text").GetString()!.Contains(publicCode, StringComparison.Ordinal) &&
            item.GetProperty("text").GetString()!.Contains("PDF enviado ao diretor comercial", StringComparison.Ordinal));
        Assert.Contains(timelineItems, item =>
            item.GetProperty("type").GetString() == "ProposalOutcome" &&
            item.GetProperty("text").GetString()!.Contains(publicCode, StringComparison.Ordinal) &&
            item.GetProperty("text").GetString()!.Contains("Accepted", StringComparison.Ordinal) &&
            item.GetProperty("text").GetString()!.Contains("Cliente aceitou os termos da v1", StringComparison.Ordinal));
    }

    private static async Task LoginAsync(HttpClient client, string email)
    {
        client.DefaultRequestHeaders.Add("X-CSRF-TOKEN", await GetCsrfAsync(client, "/api/auth/login-csrf"));
        using var login = await client.PostAsJsonAsync("/api/auth/login", new { Email = email, Password = ProposalApiFactory.Password });
        Assert.Equal(HttpStatusCode.OK, login.StatusCode);
        client.DefaultRequestHeaders.Remove("X-CSRF-TOKEN");
        client.DefaultRequestHeaders.Add("X-CSRF-TOKEN", await GetCsrfAsync(client, "/api/auth/csrf"));
    }

    private static async Task<string> GetCsrfAsync(HttpClient client, string path)
    {
        var payload = await client.GetFromJsonAsync<JsonElement>(path);
        return payload.GetProperty("csrfToken").GetString()!;
    }

    private sealed class ProposalApiFactory : WebApplicationFactory<Program>
    {
        public const string Password = "Proposal-test-password-2026";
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
            builder.UseSetting("Auth:JwtSigningKey", "proposal-test-signing-key-at-least-32-bytes");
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

        public async Task<(User Owner, Opportunity Opportunity)> SeedAsync()
        {
            var owner = await AddSalesUserAsync("proposal.owner@example.test", UserProfiles.Commercial);
            using var scope = Services.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<CrmDbContext>();

            var customer = new Client
            {
                CompanyName = "Cliente de proposta",
                ContactName = "Contato",
                ContactEmail = "contact@example.test",
                ContactPhone = "+595991123456",
                Instagram = "https://instagram.com/proposaltest",
                Website = "https://proposal.example.test",
                SupplierType = SupplierType.Clinic,
                ResponsibleUserId = owner.Id
            };
            var opportunity = new Opportunity
            {
                Title = "Cotação com item livre",
                ClientId = customer.Id,
                ResponsibleUserId = owner.Id
            };
            db.AddRange(customer, opportunity);
            await db.SaveChangesAsync();
            return (owner, opportunity);
        }

        public async Task<User> AddSalesUserAsync(string email, string profile)
        {
            using var scope = Services.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<CrmDbContext>();
            var user = new User
            {
                Name = "Usuário Comercial",
                Email = email,
                PasswordHash = string.Empty,
                Department = UserDepartments.Sales,
                Profile = profile,
                IsActive = true
            };
            user.PasswordHash = scope.ServiceProvider.GetRequiredService<IPasswordHasher<User>>().HashPassword(user, Password);
            db.Users.Add(user);
            await db.SaveChangesAsync();
            return user;
        }

        public async Task<User> AddAdminUserAsync(string email)
        {
            using var scope = Services.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<CrmDbContext>();
            var user = new User
            {
                Name = "Administrador Comum",
                Email = email,
                PasswordHash = string.Empty,
                Department = UserDepartments.Admin,
                Profile = UserProfiles.Administrator,
                IsActive = true,
                IsGlobalMaster = false
            };
            user.PasswordHash = scope.ServiceProvider.GetRequiredService<IPasswordHasher<User>>().HashPassword(user, Password);
            db.Users.Add(user);
            await db.SaveChangesAsync();
            return user;
        }

        public async Task<User> AddMasterUserAsync(string email)
        {
            using var scope = Services.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<CrmDbContext>();
            var user = new User
            {
                Name = "Master Global",
                Email = email,
                PasswordHash = string.Empty,
                Department = UserDepartments.Admin,
                Profile = UserProfiles.Administrator,
                IsActive = true,
                IsGlobalMaster = true
            };
            user.PasswordHash = scope.ServiceProvider.GetRequiredService<IPasswordHasher<User>>().HashPassword(user, Password);
            db.Users.Add(user);
            await db.SaveChangesAsync();
            return user;
        }
    }
}

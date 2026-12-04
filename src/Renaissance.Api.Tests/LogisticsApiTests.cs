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
using Renaissance.Api.Logistics;

namespace Renaissance.Api.Tests;

public sealed class LogisticsApiTests
{
    [Fact]
    public void Cubage_calculator_computes_boxes_volume_and_gross_weight_and_rejects_invalid_inputs()
    {
        var estimate = CubageCalculator.Calculate(25, 12, 30m, 20m, 25m, 4.5m);
        Assert.Equal(25, estimate.Quantity);
        Assert.Equal(12, estimate.UnitsPerBox);
        Assert.Equal(3, estimate.EstimatedBoxes);
        Assert.Equal(2.08m, estimate.ExactBoxes);
        Assert.Equal(0.015m, estimate.SingleBoxVolumeM3);
        Assert.Equal(0.045m, estimate.TotalVolumeM3);
        Assert.Equal(13.5m, estimate.TotalGrossWeightKg);

        Assert.Throws<LogisticsValidationException>(() => CubageCalculator.Calculate(0, 12, 30m, 20m, 25m, 4.5m));
        Assert.Throws<LogisticsValidationException>(() => CubageCalculator.Calculate(-5, 12, 30m, 20m, 25m, 4.5m));
        Assert.Throws<LogisticsValidationException>(() => CubageCalculator.Calculate(10, null, 30m, 20m, 25m, 4.5m));
        Assert.Throws<LogisticsValidationException>(() => CubageCalculator.Calculate(10, 12, 30m, null, 25m, 4.5m));
    }
    [Fact]
    public async Task Logistics_user_can_be_created_authenticate_read_catalog_and_is_blocked_from_sales_and_admin()
    {
        await using var factory = new LogisticsApiFactory();
        var admin = await factory.AddUserAsync("log.admin@example.test", UserDepartments.Admin, UserProfiles.Administrator);
        var manager = await factory.AddUserAsync("log.manager@example.test", UserDepartments.Sales, UserProfiles.CommercialManager);

        using var adminClient = factory.CreateClient();
        using var managerClient = factory.CreateClient();
        using var logisticsClient = factory.CreateClient();

        await LoginAsync(adminClient, admin.Email);
        await LoginAsync(managerClient, manager.Email);

        using var createUser = await adminClient.PostAsJsonAsync("/api/admin/users", new
        {
            name = "Operador Galpão",
            email = "operador.logistica@example.test",
            password = LogisticsApiFactory.Password,
            department = "LOGISTICA",
            profile = "LOGISTICA"
        });
        Assert.Equal(HttpStatusCode.Created, createUser.StatusCode);

        using var createProduct = await managerClient.PostAsJsonAsync("/api/catalog/products", new
        {
            name = "Serum Vitamina C 30ml",
            referencePrice = 22.00m,
            minimumPrice = 18.00m
        });
        Assert.Equal(HttpStatusCode.Created, createProduct.StatusCode);
        var productId = (await createProduct.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid();

        await LoginAsync(logisticsClient, "operador.logistica@example.test");

        var me = await logisticsClient.GetFromJsonAsync<JsonElement>("/api/auth/me");
        Assert.Equal("LOGISTICA", me.GetProperty("department").GetString());
        Assert.Equal("LOGISTICA", me.GetProperty("profile").GetString());

        using var catalogGet = await logisticsClient.GetAsync("/api/catalog/products");
        Assert.Equal(HttpStatusCode.OK, catalogGet.StatusCode);

        using var catalogById = await logisticsClient.GetAsync($"/api/catalog/products/{productId}");
        Assert.Equal(HttpStatusCode.OK, catalogById.StatusCode);

        using var catalogPriceUpdate = await logisticsClient.PutAsJsonAsync($"/api/catalog/products/{productId}", new
        {
            name = "Tentativa Alterar Preco",
            referencePrice = 1.00m,
            minimumPrice = 1.00m
        });
        Assert.Equal(HttpStatusCode.Forbidden, catalogPriceUpdate.StatusCode);

        using var clientsGet = await logisticsClient.GetAsync("/api/clients");
        Assert.Equal(HttpStatusCode.Forbidden, clientsGet.StatusCode);

        using var opportunitiesGet = await logisticsClient.GetAsync("/api/opportunities");
        Assert.Equal(HttpStatusCode.Forbidden, opportunitiesGet.StatusCode);

        using var adminUsersGet = await logisticsClient.GetAsync("/api/admin/users");
        Assert.Equal(HttpStatusCode.Forbidden, adminUsersGet.StatusCode);
    }

    [Fact]
    public async Task Logistics_product_specs_and_cubage_enforce_rbac_uniqueness_and_preserve_prices()
    {
        await using var factory = new LogisticsApiFactory();
        var manager = await factory.AddUserAsync("specs.manager@example.test", UserDepartments.Sales, UserProfiles.CommercialManager);
        var seller = await factory.AddUserAsync("specs.seller@example.test", UserDepartments.Sales, UserProfiles.Commercial);
        var admin = await factory.AddUserAsync("specs.admin@example.test", UserDepartments.Admin, UserProfiles.Administrator);
        var logistics = await factory.AddUserAsync("specs.log@example.test", UserDepartments.Logistics, UserProfiles.Logistics);

        using var managerClient = factory.CreateClient();
        using var sellerClient = factory.CreateClient();
        using var adminClient = factory.CreateClient();
        using var logisticsClient = factory.CreateClient();
        await LoginAsync(managerClient, manager.Email);
        await LoginAsync(sellerClient, seller.Email);
        await LoginAsync(adminClient, admin.Email);
        await LoginAsync(logisticsClient, logistics.Email);

        using var p1Res = await managerClient.PostAsJsonAsync("/api/catalog/products", new
        {
            name = "Aurora PN 2ml",
            referencePrice = 55.00m,
            minimumPrice = 44.00m
        });
        Assert.Equal(HttpStatusCode.Created, p1Res.StatusCode);
        var p1Id = (await p1Res.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid();

        using var p2Res = await managerClient.PostAsJsonAsync("/api/catalog/products", new
        {
            name = "Botulax 200U",
            referencePrice = 70.00m,
            minimumPrice = 58.00m
        });
        Assert.Equal(HttpStatusCode.Created, p2Res.StatusCode);
        var p2Id = (await p2Res.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid();

        // Incomplete dimensions must return 400 on cubage calculation
        using var cubageBefore = await logisticsClient.GetAsync($"/api/logistics/products/{p1Id}/cubage?quantity=25");
        Assert.Equal(HttpStatusCode.BadRequest, cubageBefore.StatusCode);

        // Non-logistics roles cannot update specs
        var specPayload = new
        {
            sku = "  aur-pn-2ml ",
            internationalDescription = "Aurora Polynucleotide 2ml Box",
            category = "Skinboosters",
            ncm = "3304.99.90",
            netWeightGrams = 15.5m,
            unitsPerBox = 12,
            boxLengthCm = 30.0m,
            boxWidthCm = 20.0m,
            boxHeightCm = 25.0m,
            boxGrossWeightKg = 4.5m,
            isActive = true
        };
        Assert.Equal(HttpStatusCode.Forbidden, (await sellerClient.PutAsJsonAsync($"/api/logistics/products/{p1Id}/specs", specPayload)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await managerClient.PutAsJsonAsync($"/api/logistics/products/{p1Id}/specs", specPayload)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await adminClient.PutAsJsonAsync($"/api/logistics/products/{p1Id}/specs", specPayload)).StatusCode);

        // Logistics updates specs without altering commercial prices
        using var updateRes = await logisticsClient.PutAsJsonAsync($"/api/logistics/products/{p1Id}/specs", specPayload);
        Assert.Equal(HttpStatusCode.OK, updateRes.StatusCode);
        var updated = await updateRes.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("AUR-PN-2ML", updated.GetProperty("sku").GetString());
        Assert.Equal("3304.99.90", updated.GetProperty("ncm").GetString());
        Assert.Equal(12, updated.GetProperty("unitsPerBox").GetInt32());
        Assert.Equal(55.00m, updated.GetProperty("referencePrice").GetDecimal());
        Assert.Equal(44.00m, updated.GetProperty("minimumPrice").GetDecimal());

        // Duplicate SKU (case-insensitive) must return 409 Conflict
        using var dupSkuRes = await logisticsClient.PutAsJsonAsync($"/api/logistics/products/{p2Id}/specs", new
        {
            sku = "aur-pn-2ml",
            isActive = true
        });
        Assert.Equal(HttpStatusCode.Conflict, dupSkuRes.StatusCode);

        // Cubage calculation for 25 units (12/box -> 3 boxes, 0.045 m3, 13.5 kg)
        using var cubageRes = await sellerClient.GetAsync($"/api/logistics/products/{p1Id}/cubage?quantity=25");
        Assert.Equal(HttpStatusCode.OK, cubageRes.StatusCode);
        var cubage = await cubageRes.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(25, cubage.GetProperty("quantity").GetInt32());
        Assert.Equal(3, cubage.GetProperty("estimatedBoxes").GetInt32());
        Assert.Equal(0.045m, cubage.GetProperty("totalVolumeM3").GetDecimal());
        Assert.Equal(13.5m, cubage.GetProperty("totalGrossWeightKg").GetDecimal());

        // Invalid quantity returns 400
        using var invalidQty = await logisticsClient.GetAsync($"/api/logistics/products/{p1Id}/cubage?quantity=0");
        Assert.Equal(HttpStatusCode.BadRequest, invalidQty.StatusCode);
    }

    [Fact]
    public async Task Warehouse_stock_lots_movements_fefo_audit_and_rbac_work_end_to_end()
    {
        await using var factory = new LogisticsApiFactory();
        var manager = await factory.AddUserAsync("inv.manager@example.test", UserDepartments.Sales, UserProfiles.CommercialManager);
        var seller = await factory.AddUserAsync("inv.seller@example.test", UserDepartments.Sales, UserProfiles.Commercial);
        var logistics = await factory.AddUserAsync("inv.log@example.test", UserDepartments.Logistics, UserProfiles.Logistics);

        using var managerClient = factory.CreateClient();
        using var sellerClient = factory.CreateClient();
        using var logisticsClient = factory.CreateClient();
        await LoginAsync(managerClient, manager.Email);
        await LoginAsync(sellerClient, seller.Email);
        await LoginAsync(logisticsClient, logistics.Email);

        using var productRes = await managerClient.PostAsJsonAsync("/api/catalog/products", new
        {
            name = "Celosome Strong 1.1ml",
            referencePrice = 32.00m,
            minimumPrice = 26.00m
        });
        Assert.Equal(HttpStatusCode.Created, productRes.StatusCode);
        var productId = (await productRes.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid();

        // Commercial cannot create lots
        using var sellerLotAttempt = await sellerClient.PostAsJsonAsync("/api/logistics/inventory/lots", new
        {
            productId,
            lotNumber = "LOT-BLOCKED",
            initialQuantity = 10,
            reason = "Teste"
        });
        Assert.Equal(HttpStatusCode.Forbidden, sellerLotAttempt.StatusCode);

        // Create three lots out of FEFO order
        using var lateRes = await logisticsClient.PostAsJsonAsync("/api/logistics/inventory/lots", new
        {
            productId,
            lotNumber = "lot-late",
            expirationDate = "2028-06-01",
            initialQuantity = 40,
            reason = "Recebimento lote 2028"
        });
        Assert.Equal(HttpStatusCode.Created, lateRes.StatusCode);

        using var earlyRes = await logisticsClient.PostAsJsonAsync("/api/logistics/inventory/lots", new
        {
            productId,
            lotNumber = "LOT-EARLY",
            expirationDate = "2027-01-15",
            initialQuantity = 100,
            reason = "Recebimento lote 2027"
        });
        Assert.Equal(HttpStatusCode.Created, earlyRes.StatusCode);
        var earlyLotId = (await earlyRes.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid();

        using var noDateRes = await logisticsClient.PostAsJsonAsync("/api/logistics/inventory/lots", new
        {
            productId,
            lotNumber = "LOT-NODATE",
            initialQuantity = 10,
            reason = "Amostras sem validade"
        });
        Assert.Equal(HttpStatusCode.Created, noDateRes.StatusCode);

        // Duplicate lot for same product -> 409 Conflict
        using var dupLotRes = await logisticsClient.PostAsJsonAsync("/api/logistics/inventory/lots", new
        {
            productId,
            lotNumber = "  lot-early ",
            initialQuantity = 5,
            reason = "Duplicado"
        });
        Assert.Equal(HttpStatusCode.Conflict, dupLotRes.StatusCode);

        // Commercial can read consolidated inventory in FEFO order
        var sellerInventory = await sellerClient.GetFromJsonAsync<JsonElement>($"/api/logistics/inventory?productId={productId}");
        var item = Assert.Single(sellerInventory.EnumerateArray());
        Assert.Equal(150, item.GetProperty("totalPhysical").GetInt32());
        Assert.Equal(0, item.GetProperty("totalReserved").GetInt32());
        Assert.Equal(150, item.GetProperty("totalAvailable").GetInt32());
        var lots = item.GetProperty("lots").EnumerateArray().ToArray();
        Assert.Equal(3, lots.Length);
        Assert.Equal("LOT-EARLY", lots[0].GetProperty("lotNumber").GetString());
        Assert.Equal("LOT-LATE", lots[1].GetProperty("lotNumber").GetString());
        Assert.Equal("LOT-NODATE", lots[2].GetProperty("lotNumber").GetString());

        // Inbound +50 on LOT-EARLY -> 150
        using var inboundRes = await logisticsClient.PostAsJsonAsync($"/api/logistics/inventory/lots/{earlyLotId}/movements", new
        {
            movementType = "Inbound",
            quantity = 50,
            reason = "Reposição fornecedor NF 123"
        });
        Assert.Equal(HttpStatusCode.OK, inboundRes.StatusCode);
        Assert.Equal(150, (await inboundRes.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("physicalQuantity").GetInt32());

        // Simulate reserved = 20 on LOT-EARLY to test invariant physical >= reserved
        using (var scope = factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<CrmDbContext>();
            var trackedLot = await db.WarehouseStockLots.SingleAsync(l => l.Id == earlyLotId);
            trackedLot.ReservedQuantity = 20;
            await db.SaveChangesAsync();
        }

        // Outbound 135 would leave 15 < 20 reserved -> 400 BadRequest
        using var blockedOutbound = await logisticsClient.PostAsJsonAsync($"/api/logistics/inventory/lots/{earlyLotId}/movements", new
        {
            movementType = "Outbound",
            quantity = 135,
            reason = "Tentativa abaixo do reservado"
        });
        Assert.Equal(HttpStatusCode.BadRequest, blockedOutbound.StatusCode);

        // Blank reason -> 400 BadRequest
        using var blankReason = await logisticsClient.PostAsJsonAsync($"/api/logistics/inventory/lots/{earlyLotId}/movements", new
        {
            movementType = "Outbound",
            quantity = 5,
            reason = "   "
        });
        Assert.Equal(HttpStatusCode.BadRequest, blankReason.StatusCode);

        // Valid Outbound 30 -> physical 120, available 100
        using var okOutbound = await logisticsClient.PostAsJsonAsync($"/api/logistics/inventory/lots/{earlyLotId}/movements", new
        {
            movementType = "Outbound",
            quantity = 30,
            reason = "Amostras feira internacional"
        });
        Assert.Equal(HttpStatusCode.OK, okOutbound.StatusCode);
        var afterOutbound = await okOutbound.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(120, afterOutbound.GetProperty("physicalQuantity").GetInt32());
        Assert.Equal(20, afterOutbound.GetProperty("reservedQuantity").GetInt32());
        Assert.Equal(100, afterOutbound.GetProperty("availableQuantity").GetInt32());

        // Adjustment to target 125 -> physical 125, delta +5
        using var okAdjust = await logisticsClient.PostAsJsonAsync($"/api/logistics/inventory/lots/{earlyLotId}/movements", new
        {
            movementType = "Adjustment",
            quantity = 125,
            reason = "Inventário cíclico de galpão"
        });
        Assert.Equal(HttpStatusCode.OK, okAdjust.StatusCode);
        Assert.Equal(125, (await okAdjust.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("physicalQuantity").GetInt32());

        // Adjustment to same value (125) -> 400 BadRequest
        using var noopAdjust = await logisticsClient.PostAsJsonAsync($"/api/logistics/inventory/lots/{earlyLotId}/movements", new
        {
            movementType = "Adjustment",
            quantity = 125,
            reason = "Sem mudança"
        });
        Assert.Equal(HttpStatusCode.BadRequest, noopAdjust.StatusCode);

        // Commercial cannot post movement
        using var sellerMove = await sellerClient.PostAsJsonAsync($"/api/logistics/inventory/lots/{earlyLotId}/movements", new
        {
            movementType = "Inbound",
            quantity = 1,
            reason = "Invasão"
        });
        Assert.Equal(HttpStatusCode.Forbidden, sellerMove.StatusCode);

        // Movements history & audit log verified
        var movements = await logisticsClient.GetFromJsonAsync<JsonElement>($"/api/logistics/inventory/movements?lotId={earlyLotId}");
        var movementList = movements.EnumerateArray().ToArray();
        Assert.Equal(4, movementList.Length); // initial + inbound + outbound + adjustment
        Assert.Equal("Adjustment", movementList[0].GetProperty("movementType").GetString());
        Assert.Equal(5, movementList[0].GetProperty("quantityDelta").GetInt32());
        Assert.Equal("Inventário cíclico de galpão", movementList[0].GetProperty("reason").GetString());

        using (var scope = factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<CrmDbContext>();
            var auditCount = await db.AuditLogs.CountAsync(a => a.Entity == "estoque_lote");
            Assert.True(auditCount >= 6);
        }
    }

    [Fact]
    public async Task Stock_movements_are_append_only_in_db_context()
    {
        var options = new DbContextOptionsBuilder<CrmDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString("N"))
            .Options;
        await using var db = new CrmDbContext(options);

        var movement = new StockMovement
        {
            LotId = Guid.NewGuid(),
            ProductId = Guid.NewGuid(),
            MovementType = StockMovementType.Inbound,
            QuantityDelta = 10,
            PreviousQuantity = 0,
            NewQuantity = 10,
            Reason = "Entrada inicial",
            UserId = Guid.NewGuid()
        };
        db.StockMovements.Add(movement);
        await db.SaveChangesAsync();

        movement.Reason = "Tentativa de adulteração";
        await Assert.ThrowsAsync<InvalidOperationException>(() => db.SaveChangesAsync());

        db.Entry(movement).State = EntityState.Deleted;
        await Assert.ThrowsAsync<InvalidOperationException>(() => db.SaveChangesAsync());
    }

    [Fact]
    public async Task Standard_lead_times_crud_lookup_uniqueness_validation_and_rbac_work()
    {
        await using var factory = new LogisticsApiFactory();
        var seller = await factory.AddUserAsync("lt.seller@example.test", UserDepartments.Sales, UserProfiles.Commercial);
        var logistics = await factory.AddUserAsync("lt.log@example.test", UserDepartments.Logistics, UserProfiles.Logistics);

        using var sellerClient = factory.CreateClient();
        using var logisticsClient = factory.CreateClient();
        await LoginAsync(sellerClient, seller.Email);
        await LoginAsync(logisticsClient, logistics.Email);

        // Commercial cannot create lead times
        using var sellerCreate = await sellerClient.PostAsJsonAsync("/api/logistics/lead-times", new
        {
            destinationCountry = "US",
            modal = "Air",
            estimatedBusinessDays = 7
        });
        Assert.Equal(HttpStatusCode.Forbidden, sellerCreate.StatusCode);

        // Invalid inputs rejected with 400
        foreach (var invalid in new object[]
                 {
                     new { destinationCountry = "USA", modal = "Air", estimatedBusinessDays = 7 },
                     new { destinationCountry = "1A", modal = "Air", estimatedBusinessDays = 7 },
                     new { destinationCountry = "US", modal = "Drone", estimatedBusinessDays = 7 },
                     new { destinationCountry = "US", modal = "Air", estimatedBusinessDays = 0 }
                 })
        {
            using var badRes = await logisticsClient.PostAsJsonAsync("/api/logistics/lead-times", invalid);
            Assert.Equal(HttpStatusCode.BadRequest, badRes.StatusCode);
        }

        // Logistics creates US + Air
        using var createdRes = await logisticsClient.PostAsJsonAsync("/api/logistics/lead-times", new
        {
            destinationCountry = "us",
            modal = "Air",
            estimatedBusinessDays = 7,
            notes = "Courier expresso"
        });
        Assert.Equal(HttpStatusCode.Created, createdRes.StatusCode);
        var created = await createdRes.Content.ReadFromJsonAsync<JsonElement>();
        var leadTimeId = created.GetProperty("id").GetGuid();
        Assert.Equal("US", created.GetProperty("destinationCountry").GetString());
        Assert.Equal("Air", created.GetProperty("modal").GetString());
        Assert.Equal(7, created.GetProperty("estimatedBusinessDays").GetInt32());

        // Duplicate (US, Air) -> 409 Conflict
        using var dupRes = await logisticsClient.PostAsJsonAsync("/api/logistics/lead-times", new
        {
            destinationCountry = "US",
            modal = "Air",
            estimatedBusinessDays = 10
        });
        Assert.Equal(HttpStatusCode.Conflict, dupRes.StatusCode);

        // Commercial can list and lookup
        var sellerList = await sellerClient.GetFromJsonAsync<JsonElement>("/api/logistics/lead-times");
        Assert.Single(sellerList.EnumerateArray());

        var lookup = await sellerClient.GetFromJsonAsync<JsonElement>("/api/logistics/lead-times/lookup?country=us&modal=Air");
        Assert.Equal(7, lookup.GetProperty("estimatedBusinessDays").GetInt32());

        using var missingLookup = await sellerClient.GetAsync("/api/logistics/lead-times/lookup?country=PT&modal=Sea");
        Assert.Equal(HttpStatusCode.NotFound, missingLookup.StatusCode);

        // Commercial cannot update or delete
        Assert.Equal(HttpStatusCode.Forbidden, (await sellerClient.PutAsJsonAsync($"/api/logistics/lead-times/{leadTimeId}", new
        {
            destinationCountry = "US",
            modal = "Air",
            estimatedBusinessDays = 5
        })).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await sellerClient.DeleteAsync($"/api/logistics/lead-times/{leadTimeId}")).StatusCode);

        // Logistics updates and then deletes
        using var updatedRes = await logisticsClient.PutAsJsonAsync($"/api/logistics/lead-times/{leadTimeId}", new
        {
            destinationCountry = "US",
            modal = "Air",
            estimatedBusinessDays = 5,
            notes = "Rota otimizada"
        });
        Assert.Equal(HttpStatusCode.OK, updatedRes.StatusCode);
        Assert.Equal(5, (await updatedRes.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("estimatedBusinessDays").GetInt32());

        using var deletedRes = await logisticsClient.DeleteAsync($"/api/logistics/lead-times/{leadTimeId}");
        Assert.Equal(HttpStatusCode.NoContent, deletedRes.StatusCode);

        using var afterDeleteLookup = await logisticsClient.GetAsync("/api/logistics/lead-times/lookup?country=US&modal=Air");
        Assert.Equal(HttpStatusCode.NotFound, afterDeleteLookup.StatusCode);
    }

    private static async Task LoginAsync(HttpClient client, string email)
    {
        client.DefaultRequestHeaders.Remove("X-CSRF-TOKEN");
        client.DefaultRequestHeaders.Add("X-CSRF-TOKEN", await GetCsrfAsync(client, "/api/auth/login-csrf"));
        using var login = await client.PostAsJsonAsync("/api/auth/login", new { Email = email, Password = LogisticsApiFactory.Password });
        Assert.Equal(HttpStatusCode.OK, login.StatusCode);
        client.DefaultRequestHeaders.Remove("X-CSRF-TOKEN");
        client.DefaultRequestHeaders.Add("X-CSRF-TOKEN", await GetCsrfAsync(client, "/api/auth/csrf"));
    }

    private static async Task<string> GetCsrfAsync(HttpClient client, string path)
    {
        var payload = await client.GetFromJsonAsync<JsonElement>(path);
        return payload.GetProperty("csrfToken").GetString()!;
    }

    private sealed class LogisticsApiFactory : WebApplicationFactory<Program>
    {
        public const string Password = "Logistics-test-password-2026";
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
            builder.UseSetting("Auth:JwtSigningKey", "logistics-test-signing-key-at-least-32-bytes");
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

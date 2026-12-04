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

public sealed class LogisticsOrderApiTests
{
    [Fact]
    public async Task Payment_confirmation_enforces_rbac_atomic_fefo_reservation_and_single_logistics_order()
    {
        await using var factory = new LogisticsOrderApiFactory();
        var admin = await factory.AddUserAsync("ord1.admin@example.test", UserDepartments.Admin, UserProfiles.Administrator);
        var manager = await factory.AddUserAsync("ord1.manager@example.test", UserDepartments.Sales, UserProfiles.CommercialManager);
        var seller = await factory.AddUserAsync("ord1.seller@example.test", UserDepartments.Sales, UserProfiles.Commercial);
        var logistics = await factory.AddUserAsync("ord1.log@example.test", UserDepartments.Logistics, UserProfiles.Logistics);

        using var adminClient = factory.CreateClient();
        using var managerClient = factory.CreateClient();
        using var sellerClient = factory.CreateClient();
        using var logisticsClient = factory.CreateClient();
        using var financeClient = factory.CreateClient();
        await LoginAsync(adminClient, admin.Email);
        await LoginAsync(managerClient, manager.Email);
        await LoginAsync(sellerClient, seller.Email);
        await LoginAsync(logisticsClient, logistics.Email);

        // Admin creates FINANCEIRO account
        using var createFinance = await adminClient.PostAsJsonAsync("/api/admin/users", new
        {
            name = "Analista Financeiro",
            email = "ord1.finance@example.test",
            password = LogisticsOrderApiFactory.Password,
            department = "FINANCEIRO",
            profile = "FINANCEIRO"
        });
        Assert.Equal(HttpStatusCode.Created, createFinance.StatusCode);
        await LoginAsync(financeClient, "ord1.finance@example.test");

        // Financeiro is isolated from commercial/logistics/admin routes
        Assert.Equal(HttpStatusCode.Forbidden, (await financeClient.GetAsync("/api/clients")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await financeClient.GetAsync("/api/logistics/orders")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await financeClient.GetAsync("/api/admin/users")).StatusCode);

        var (orderId, productId, earlyLotId, lateLotId) = await SetupOrderWithTwoLotsAsync(
            adminClient, managerClient, sellerClient, logisticsClient, seller.Id,
            orderQuantity: 30, earlyLotQty: 12, lateLotQty: 15);

        // RN-F01: Pending order is NOT in logistics queue
        var emptyQueue = await logisticsClient.GetFromJsonAsync<JsonElement>("/api/logistics/orders");
        Assert.Empty(emptyQueue.EnumerateArray());

        // RBAC: Sales and Logistics cannot confirm payment
        var paymentPayload = new { paymentReference = "SWIFT-BR-2026-001", amountReceived = 1500.00m };
        Assert.Equal(HttpStatusCode.Forbidden, (await sellerClient.PostAsJsonAsync($"/api/finance/orders/{orderId}/confirm-payment", paymentPayload)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await managerClient.PostAsJsonAsync($"/api/finance/orders/{orderId}/confirm-payment", paymentPayload)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await logisticsClient.PostAsJsonAsync($"/api/finance/orders/{orderId}/confirm-payment", paymentPayload)).StatusCode);

        // Shortage (needs 30, only 27 available) fails atomically without reserving or creating logistics order
        using var shortageRes = await financeClient.PostAsJsonAsync($"/api/finance/orders/{orderId}/confirm-payment", paymentPayload);
        Assert.Equal(HttpStatusCode.BadRequest, shortageRes.StatusCode);

        var invAfterShortage = await logisticsClient.GetFromJsonAsync<JsonElement>($"/api/logistics/inventory?productId={productId}");
        Assert.Equal(0, invAfterShortage[0].GetProperty("totalReserved").GetInt32());
        Assert.Empty((await logisticsClient.GetFromJsonAsync<JsonElement>("/api/logistics/orders")).EnumerateArray());

        // Logistics adds +10 to lateLot -> total 37 available
        Assert.Equal(HttpStatusCode.OK, (await logisticsClient.PostAsJsonAsync($"/api/logistics/inventory/lots/{lateLotId}/movements", new
        {
            movementType = "Inbound",
            quantity = 10,
            reason = "Chegada NF 778"
        })).StatusCode);

        // Financeiro confirms payment -> FEFO reserves 12 from earlyLot + 18 from lateLot and creates LogisticsOrder
        using var confirmRes = await financeClient.PostAsJsonAsync($"/api/finance/orders/{orderId}/confirm-payment", paymentPayload);
        Assert.Equal(HttpStatusCode.OK, confirmRes.StatusCode);
        var logisticsOrder = await confirmRes.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("AwaitingSeparation", logisticsOrder.GetProperty("status").GetString());
        Assert.Equal(orderId, logisticsOrder.GetProperty("salesOrderId").GetGuid());

        // Duplicate confirmation -> 409 Conflict
        using var dupConfirm = await financeClient.PostAsJsonAsync($"/api/finance/orders/{orderId}/confirm-payment", paymentPayload);
        Assert.Equal(HttpStatusCode.Conflict, dupConfirm.StatusCode);

        // Verify FEFO reservation across both lots
        var invAfterConfirm = await logisticsClient.GetFromJsonAsync<JsonElement>($"/api/logistics/inventory?productId={productId}");
        var lots = invAfterConfirm[0].GetProperty("lots").EnumerateArray().ToArray();
        Assert.Equal(earlyLotId, lots[0].GetProperty("id").GetGuid());
        Assert.Equal(12, lots[0].GetProperty("physicalQuantity").GetInt32());
        Assert.Equal(12, lots[0].GetProperty("reservedQuantity").GetInt32());
        Assert.Equal(0, lots[0].GetProperty("availableQuantity").GetInt32());

        Assert.Equal(lateLotId, lots[1].GetProperty("id").GetGuid());
        Assert.Equal(25, lots[1].GetProperty("physicalQuantity").GetInt32());
        Assert.Equal(18, lots[1].GetProperty("reservedQuantity").GetInt32());
        Assert.Equal(7, lots[1].GetProperty("availableQuantity").GetInt32());
    }

    [Fact]
    public async Task Separation_deducts_stock_once_and_shipment_delivery_enforce_state_machine_and_rbac()
    {
        await using var factory = new LogisticsOrderApiFactory();
        var admin = await factory.AddUserAsync("ord2.admin@example.test", UserDepartments.Admin, UserProfiles.Administrator);
        var manager = await factory.AddUserAsync("ord2.manager@example.test", UserDepartments.Sales, UserProfiles.CommercialManager);
        var seller = await factory.AddUserAsync("ord2.seller@example.test", UserDepartments.Sales, UserProfiles.Commercial);
        var logistics = await factory.AddUserAsync("ord2.log@example.test", UserDepartments.Logistics, UserProfiles.Logistics);

        using var adminClient = factory.CreateClient();
        using var managerClient = factory.CreateClient();
        using var sellerClient = factory.CreateClient();
        using var logisticsClient = factory.CreateClient();
        await LoginAsync(adminClient, admin.Email);
        await LoginAsync(managerClient, manager.Email);
        await LoginAsync(sellerClient, seller.Email);
        await LoginAsync(logisticsClient, logistics.Email);

        var (orderId, productId, earlyLotId, lateLotId) = await SetupOrderWithTwoLotsAsync(
            adminClient, managerClient, sellerClient, logisticsClient, seller.Id,
            orderQuantity: 20, earlyLotQty: 12, lateLotQty: 25);

        using var confirmRes = await adminClient.PostAsJsonAsync($"/api/finance/orders/{orderId}/confirm-payment", new
        {
            paymentReference = "SWIFT-2026-002"
        });
        Assert.Equal(HttpStatusCode.OK, confirmRes.StatusCode);
        var logOrderId = (await confirmRes.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid();

        // RBAC: non-logistics cannot start separation
        Assert.Equal(HttpStatusCode.Forbidden, (await sellerClient.PostAsync($"/api/logistics/orders/{logOrderId}/start-separation", null)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await adminClient.PostAsync($"/api/logistics/orders/{logOrderId}/start-separation", null)).StatusCode);

        // Cannot ship before separation
        using var prematureShip = await logisticsClient.PostAsJsonAsync($"/api/logistics/orders/{logOrderId}/ship", new
        {
            carrierName = "DHL Express",
            trackingCode = "AWB-123"
        });
        Assert.Equal(HttpStatusCode.Conflict, prematureShip.StatusCode);

        // Start separation -> deducts physical and reserved once
        using var sepRes = await logisticsClient.PostAsync($"/api/logistics/orders/{logOrderId}/start-separation", null);
        Assert.Equal(HttpStatusCode.OK, sepRes.StatusCode);
        var afterSep = await sepRes.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("InSeparation", afterSep.GetProperty("status").GetString());

        var invAfterSep = await logisticsClient.GetFromJsonAsync<JsonElement>($"/api/logistics/inventory?productId={productId}");
        var lots = invAfterSep[0].GetProperty("lots").EnumerateArray().ToArray();
        Assert.Equal(earlyLotId, lots[0].GetProperty("id").GetGuid());
        Assert.Equal(0, lots[0].GetProperty("physicalQuantity").GetInt32());
        Assert.Equal(0, lots[0].GetProperty("reservedQuantity").GetInt32());
        Assert.Equal(lateLotId, lots[1].GetProperty("id").GetGuid());
        Assert.Equal(17, lots[1].GetProperty("physicalQuantity").GetInt32());
        Assert.Equal(0, lots[1].GetProperty("reservedQuantity").GetInt32());

        // Second separation call -> 409 Conflict, no double deduction
        Assert.Equal(HttpStatusCode.Conflict, (await logisticsClient.PostAsync($"/api/logistics/orders/{logOrderId}/start-separation", null)).StatusCode);
        var invStillSame = await logisticsClient.GetFromJsonAsync<JsonElement>($"/api/logistics/inventory?productId={productId}");
        Assert.Equal(17, invStillSame[0].GetProperty("totalPhysical").GetInt32());

        // Ship validation: carrier and tracking required
        Assert.Equal(HttpStatusCode.BadRequest, (await logisticsClient.PostAsJsonAsync($"/api/logistics/orders/{logOrderId}/ship", new
        {
            carrierName = "",
            trackingCode = "AWB-998877"
        })).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await logisticsClient.PostAsJsonAsync($"/api/logistics/orders/{logOrderId}/ship", new
        {
            carrierName = "DHL Express",
            trackingCode = "   "
        })).StatusCode);

        // Valid ship
        using var shipRes = await logisticsClient.PostAsJsonAsync($"/api/logistics/orders/{logOrderId}/ship", new
        {
            carrierName = "DHL Express",
            trackingCode = "AWB-998877",
            modal = "Air",
            estimatedDeliveryDate = "2026-12-20"
        });
        Assert.Equal(HttpStatusCode.OK, shipRes.StatusCode);
        var shipped = await shipRes.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("Shipped", shipped.GetProperty("status").GetString());
        Assert.Equal("DHL Express", shipped.GetProperty("carrierName").GetString());
        Assert.Equal("AWB-998877", shipped.GetProperty("trackingCode").GetString());

        // Deliver validation: POD and date required
        Assert.Equal(HttpStatusCode.BadRequest, (await logisticsClient.PostAsJsonAsync($"/api/logistics/orders/{logOrderId}/deliver", new
        {
            deliveredDate = "2026-12-18",
            podReference = ""
        })).StatusCode);

        // Valid deliver
        using var delRes = await logisticsClient.PostAsJsonAsync($"/api/logistics/orders/{logOrderId}/deliver", new
        {
            deliveredDate = "2026-12-18",
            podReference = "Recebido por Dr. Smith · POD #441"
        });
        Assert.Equal(HttpStatusCode.OK, delRes.StatusCode);
        var delivered = await delRes.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("Delivered", delivered.GetProperty("status").GetString());
        Assert.Equal("Recebido por Dr. Smith · POD #441", delivered.GetProperty("podReference").GetString());

        // Post-delivery mutations blocked with 409
        Assert.Equal(HttpStatusCode.Conflict, (await logisticsClient.PostAsJsonAsync($"/api/logistics/orders/{logOrderId}/ship", new
        {
            carrierName = "FedEx",
            trackingCode = "AWB-000"
        })).StatusCode);
    }

    [Fact]
    public async Task Delivery_incidents_raise_alerts_block_delivery_and_return_to_shipped_when_resolved()
    {
        await using var factory = new LogisticsOrderApiFactory();
        var admin = await factory.AddUserAsync("ord3.admin@example.test", UserDepartments.Admin, UserProfiles.Administrator);
        var manager = await factory.AddUserAsync("ord3.manager@example.test", UserDepartments.Sales, UserProfiles.CommercialManager);
        var seller = await factory.AddUserAsync("ord3.seller@example.test", UserDepartments.Sales, UserProfiles.Commercial);
        var logistics = await factory.AddUserAsync("ord3.log@example.test", UserDepartments.Logistics, UserProfiles.Logistics);

        using var adminClient = factory.CreateClient();
        using var managerClient = factory.CreateClient();
        using var sellerClient = factory.CreateClient();
        using var logisticsClient = factory.CreateClient();
        await LoginAsync(adminClient, admin.Email);
        await LoginAsync(managerClient, manager.Email);
        await LoginAsync(sellerClient, seller.Email);
        await LoginAsync(logisticsClient, logistics.Email);

        var (orderId, _, _, _) = await SetupOrderWithTwoLotsAsync(
            adminClient, managerClient, sellerClient, logisticsClient, seller.Id,
            orderQuantity: 10, earlyLotQty: 15, lateLotQty: 10);

        using var confirmRes = await adminClient.PostAsJsonAsync($"/api/finance/orders/{orderId}/confirm-payment", new
        {
            paymentReference = "SWIFT-2026-003"
        });
        var logOrderId = (await confirmRes.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid();

        Assert.Equal(HttpStatusCode.OK, (await logisticsClient.PostAsync($"/api/logistics/orders/{logOrderId}/start-separation", null)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await logisticsClient.PostAsJsonAsync($"/api/logistics/orders/{logOrderId}/ship", new
        {
            carrierName = "FedEx International",
            trackingCode = "AWB-774411",
            modal = "Air"
        })).StatusCode);

        // Missing description/actionPlan -> 400
        Assert.Equal(HttpStatusCode.BadRequest, (await logisticsClient.PostAsJsonAsync($"/api/logistics/orders/{logOrderId}/incidents", new
        {
            type = "CustomsHold",
            description = "",
            actionPlan = "Enviar certificado"
        })).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await logisticsClient.PostAsJsonAsync($"/api/logistics/orders/{logOrderId}/incidents", new
        {
            type = "CustomsHold",
            description = "Retido na alfândega",
            actionPlan = "  "
        })).StatusCode);

        // Open customs incident -> DeliveryIssue
        using var incRes = await logisticsClient.PostAsJsonAsync($"/api/logistics/orders/{logOrderId}/incidents", new
        {
            type = "CustomsHold",
            description = "Carga retida na inspeção aduaneira de Miami",
            actionPlan = "Reenviar Commercial Invoice + Certificado de Livre Venda"
        });
        Assert.Equal(HttpStatusCode.Created, incRes.StatusCode);
        var afterIncident = await incRes.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("DeliveryIssue", afterIncident.GetProperty("status").GetString());
        Assert.Equal(1, afterIncident.GetProperty("openIncidentsCount").GetInt32());
        var incidentId = afterIncident.GetProperty("incidents")[0].GetProperty("id").GetGuid();

        // Active alerts visible to Logistics and Admin, forbidden to Sales
        Assert.Equal(HttpStatusCode.Forbidden, (await sellerClient.GetAsync("/api/logistics/alerts")).StatusCode);
        var adminAlerts = await adminClient.GetFromJsonAsync<JsonElement>("/api/logistics/alerts");
        Assert.Equal(1, adminAlerts.GetProperty("activeCount").GetInt32());
        var logAlerts = await logisticsClient.GetFromJsonAsync<JsonElement>("/api/logistics/alerts");
        Assert.Equal(1, logAlerts.GetProperty("activeCount").GetInt32());

        // Cannot deliver while incident is open
        Assert.Equal(HttpStatusCode.Conflict, (await logisticsClient.PostAsJsonAsync($"/api/logistics/orders/{logOrderId}/deliver", new
        {
            deliveredDate = "2026-12-19",
            podReference = "Tentativa prematura"
        })).StatusCode);

        // Blank resolution notes -> 400
        Assert.Equal(HttpStatusCode.BadRequest, (await logisticsClient.PostAsJsonAsync($"/api/logistics/orders/{logOrderId}/incidents/{incidentId}/resolve", new
        {
            resolutionNotes = "   "
        })).StatusCode);

        // Resolve incident -> returns to Shipped, active alerts = 0
        using var resolveRes = await logisticsClient.PostAsJsonAsync($"/api/logistics/orders/{logOrderId}/incidents/{incidentId}/resolve", new
        {
            resolutionNotes = "Documentação aceita pela alfândega; carga liberada para rota final"
        });
        Assert.Equal(HttpStatusCode.OK, resolveRes.StatusCode);
        var afterResolve = await resolveRes.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("Shipped", afterResolve.GetProperty("status").GetString());
        Assert.Equal(0, afterResolve.GetProperty("openIncidentsCount").GetInt32());

        var alertsAfter = await adminClient.GetFromJsonAsync<JsonElement>("/api/logistics/alerts");
        Assert.Equal(0, alertsAfter.GetProperty("activeCount").GetInt32());

        // Delivery now succeeds
        using var deliverRes = await logisticsClient.PostAsJsonAsync($"/api/logistics/orders/{logOrderId}/deliver", new
        {
            deliveredDate = "2026-12-21",
            podReference = "POD-MIAMI-2026-90"
        });
        Assert.Equal(HttpStatusCode.OK, deliverRes.StatusCode);
        Assert.Equal("Delivered", (await deliverRes.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("status").GetString());
    }

    private static async Task<(Guid OrderId, Guid ProductId, Guid EarlyLotId, Guid LateLotId)> SetupOrderWithTwoLotsAsync(
        HttpClient adminClient,
        HttpClient managerClient,
        HttpClient sellerClient,
        HttpClient logisticsClient,
        Guid sellerId,
        int orderQuantity,
        int earlyLotQty,
        int lateLotQty)
    {
        Assert.Equal(HttpStatusCode.OK, (await adminClient.PutAsJsonAsync("/api/company-settings", new
        {
            legalName = "Renaissance Bio Global LTDA"
        })).StatusCode);

        using var pRes = await managerClient.PostAsJsonAsync("/api/catalog/products", new
        {
            name = "Aurora PN Export",
            referencePrice = 50.00m,
            minimumPrice = 40.00m
        });
        Assert.Equal(HttpStatusCode.Created, pRes.StatusCode);
        var productId = (await pRes.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid();

        using var earlyRes = await logisticsClient.PostAsJsonAsync("/api/logistics/inventory/lots", new
        {
            productId,
            lotNumber = "LOT-2027",
            expirationDate = "2027-01-01",
            initialQuantity = earlyLotQty,
            reason = "Saldo inicial 2027"
        });
        Assert.Equal(HttpStatusCode.Created, earlyRes.StatusCode);
        var earlyLotId = (await earlyRes.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid();

        using var lateRes = await logisticsClient.PostAsJsonAsync("/api/logistics/inventory/lots", new
        {
            productId,
            lotNumber = "LOT-2028",
            expirationDate = "2028-01-01",
            initialQuantity = lateLotQty,
            reason = "Saldo inicial 2028"
        });
        Assert.Equal(HttpStatusCode.Created, lateRes.StatusCode);
        var lateLotId = (await lateRes.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid();

        using var cRes = await sellerClient.PostAsJsonAsync("/api/clients", new
        {
            companyName = "BioEsthetics Miami",
            country = "United States",
            shippingAddress = "100 Brickell Ave, Miami FL",
            contactPhone = "+1 305 555 0199",
            responsibleUserId = sellerId
        });
        Assert.Equal(HttpStatusCode.Created, cRes.StatusCode);
        var clientId = (await cRes.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid();

        using var oRes = await sellerClient.PostAsJsonAsync("/api/opportunities", new
        {
            clientId,
            title = "Pedido Exportação Q4",
            destinationCountry = "United States"
        });
        Assert.Equal(HttpStatusCode.Created, oRes.StatusCode);
        var oppId = (await oRes.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid();

        using var propRes = await sellerClient.PostAsJsonAsync($"/api/opportunities/{oppId}/proposals", new
        {
            items = new object[] { new { catalogProductId = productId, quantity = orderQuantity, unitPrice = 50.00m } }
        });
        Assert.Equal(HttpStatusCode.Created, propRes.StatusCode);
        var propId = (await propRes.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid();

        using var verRes = await sellerClient.PostAsJsonAsync($"/api/proposals/{propId}/versions", new
        {
            revision = 1,
            idempotencyKey = Guid.NewGuid().ToString("N")
        });
        Assert.Equal(HttpStatusCode.Created, verRes.StatusCode);
        var versionId = (await verRes.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid();

        using var orderRes = await sellerClient.PostAsJsonAsync($"/api/proposal-versions/{versionId}/order", new
        {
            notes = "Pedido aprovado pelo cliente"
        });
        Assert.Equal(HttpStatusCode.Created, orderRes.StatusCode);
        var orderId = (await orderRes.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid();

        return (orderId, productId, earlyLotId, lateLotId);
    }

    private static async Task LoginAsync(HttpClient client, string email)
    {
        client.DefaultRequestHeaders.Remove("X-CSRF-TOKEN");
        client.DefaultRequestHeaders.Add("X-CSRF-TOKEN", await GetCsrfAsync(client, "/api/auth/login-csrf"));
        using var login = await client.PostAsJsonAsync("/api/auth/login", new { Email = email, Password = LogisticsOrderApiFactory.Password });
        Assert.Equal(HttpStatusCode.OK, login.StatusCode);
        client.DefaultRequestHeaders.Remove("X-CSRF-TOKEN");
        client.DefaultRequestHeaders.Add("X-CSRF-TOKEN", await GetCsrfAsync(client, "/api/auth/csrf"));
    }

    private static async Task<string> GetCsrfAsync(HttpClient client, string path)
    {
        var payload = await client.GetFromJsonAsync<JsonElement>(path);
        return payload.GetProperty("csrfToken").GetString()!;
    }

    private sealed class LogisticsOrderApiFactory : WebApplicationFactory<Program>
    {
        public const string Password = "Logistics-order-password-2026";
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
            builder.UseSetting("Auth:JwtSigningKey", "logistics-order-signing-key-at-least-32-bytes");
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

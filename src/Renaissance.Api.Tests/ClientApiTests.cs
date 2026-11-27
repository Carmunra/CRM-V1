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
    public async Task Another_sales_user_can_edit_shared_client_and_inactive_responsible_is_rejected()
    {
        await using var factory = new ClientApiFactory();
        var owner = await factory.AddUserAsync(UserDepartments.Sales, UserProfiles.Commercial);
        var editor = await factory.AddUserAsync(UserDepartments.Sales, UserProfiles.Commercial);
        var inactive = await factory.AddUserAsync(UserDepartments.Sales, UserProfiles.Commercial, active: false);
        using var client = factory.CreateClient(new WebApplicationFactoryClientOptions { HandleCookies = false });
        var ownerSession = await LoginAsync(client, owner.Email, "Correct-password-2026");
        using var create = AuthorizedRequest(HttpMethod.Post, "/api/clients", ownerSession, ValidPayload(owner.Id));
        var response = await client.SendAsync(create);
        Assert.True(response.StatusCode == HttpStatusCode.Created,
            $"Esperava Created, recebeu {(int)response.StatusCode}: {await response.Content.ReadAsStringAsync()}");
        using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        var clientId = json.RootElement.GetProperty("id").GetGuid();

        var editorSession = await LoginAsync(client, editor.Email, "Correct-password-2026");
        var reassignment = ValidPayload(inactive.Id);
        using var invalidOwner = AuthorizedRequest(HttpMethod.Put, $"/api/clients/{clientId}", editorSession, reassignment);
        Assert.Equal(HttpStatusCode.BadRequest, (await client.SendAsync(invalidOwner)).StatusCode);

        reassignment["responsibleUserId"] = editor.Id;
        using var validEdit = AuthorizedRequest(HttpMethod.Put, $"/api/clients/{clientId}", editorSession, reassignment);
        Assert.Equal(HttpStatusCode.OK, (await client.SendAsync(validEdit)).StatusCode);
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

using System.Net;
using System.Net.Http.Json;
using System.Net.Http.Headers;
using System.Security.Claims;
using System.Text.Json;
using Microsoft.AspNetCore.Authorization;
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

public sealed class AuthenticationAuthorizationTests
{
    [Fact]
    public async Task Active_user_can_login_and_receive_http_only_session_cookie()
    {
        await using var factory = new CrmApiFactory();
        var user = await factory.AddUserAsync(UserDepartments.Sales, UserProfiles.Commercial);
        using var client = factory.CreateClient(new WebApplicationFactoryClientOptions { HandleCookies = false });

        var (response, session) = await LoginAsync(client, user.Email, "Correct-password-2026");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Contains("crm_session=", session.CookieHeader, StringComparison.Ordinal);
        Assert.Contains("httponly", session.SessionCookie, StringComparison.OrdinalIgnoreCase);
        Assert.NotEmpty(session.CsrfToken);

        using var request = new HttpRequestMessage(HttpMethod.Get, "/api/auth/me");
        request.Headers.TryAddWithoutValidation("Cookie", session.CookieHeader);
        var me = await client.SendAsync(request);
        Assert.Equal(HttpStatusCode.OK, me.StatusCode);
    }

    [Theory]
    [InlineData("wrong-password")]
    [InlineData("inactive")]
    [InlineData("unknown-user")]
    public async Task Invalid_credentials_or_inactive_account_do_not_issue_a_session(string failure)
    {
        await using var factory = new CrmApiFactory();
        var user = failure == "unknown-user"
            ? null
            : await factory.AddUserAsync(UserDepartments.Sales, UserProfiles.Commercial, active: failure != "inactive");
        using var client = factory.CreateClient(new WebApplicationFactoryClientOptions { HandleCookies = false });

        var (response, session) = await LoginAsync(
            client,
            user?.Email ?? "missing-user@example.test",
            failure == "wrong-password" ? "wrong-password" : "Correct-password-2026");

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        Assert.DoesNotContain("crm_session=", session.CookieHeader, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Login_requires_a_csrf_token_even_before_authentication()
    {
        await using var factory = new CrmApiFactory();
        var user = await factory.AddUserAsync(UserDepartments.Sales, UserProfiles.Commercial);
        using var client = factory.CreateClient(new WebApplicationFactoryClientOptions { HandleCookies = false });

        var response = await client.PostAsJsonAsync("/api/auth/login", new LoginRequest(user.Email, "Correct-password-2026"));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Direct_api_calls_enforce_administrator_policy_and_allow_admin_account_management()
    {
        await using var factory = new CrmApiFactory();
        var seller = await factory.AddUserAsync(UserDepartments.Sales, UserProfiles.Commercial);
        var admin = await factory.AddUserAsync(UserDepartments.Admin, UserProfiles.Administrator);
        using var client = factory.CreateClient(new WebApplicationFactoryClientOptions { HandleCookies = false });

        var anonymous = await client.GetAsync("/api/admin/users");
        Assert.Equal(HttpStatusCode.Unauthorized, anonymous.StatusCode);

        var (_, sellerSession) = await LoginAsync(client, seller.Email, "Correct-password-2026");
        using var sellerRequest = new HttpRequestMessage(HttpMethod.Get, "/api/admin/users");
        sellerRequest.Headers.TryAddWithoutValidation("Cookie", sellerSession.CookieHeader);
        var sellerDenied = await client.SendAsync(sellerRequest);
        Assert.Equal(HttpStatusCode.Forbidden, sellerDenied.StatusCode);

        var (_, adminSession) = await LoginAsync(client, admin.Email, "Correct-password-2026");
        using var adminRequest = new HttpRequestMessage(HttpMethod.Get, "/api/admin/users");
        adminRequest.Headers.TryAddWithoutValidation("Cookie", adminSession.CookieHeader);
        var adminAllowed = await client.SendAsync(adminRequest);
        Assert.Equal(HttpStatusCode.OK, adminAllowed.StatusCode);

        using var createWithoutCsrf = new HttpRequestMessage(HttpMethod.Post, "/api/admin/users")
        {
            Content = JsonContent.Create(new CreateUserRequest(
                "New Seller", "new-seller@example.test", "Valid-password-2026", UserDepartments.Sales, UserProfiles.Commercial))
        };
        createWithoutCsrf.Headers.TryAddWithoutValidation("Cookie", adminSession.CookieHeader);
        var csrfDenied = await client.SendAsync(createWithoutCsrf);
        Assert.Equal(HttpStatusCode.BadRequest, csrfDenied.StatusCode);

        using var createWithCsrf = new HttpRequestMessage(HttpMethod.Post, "/api/admin/users")
        {
            Content = JsonContent.Create(new CreateUserRequest(
                "New Seller", "new-seller@example.test", "Valid-password-2026", UserDepartments.Sales, UserProfiles.Commercial))
        };
        createWithCsrf.Headers.TryAddWithoutValidation("Cookie", adminSession.CookieHeader);
        createWithCsrf.Headers.Add("X-CSRF-TOKEN", adminSession.CsrfToken);
        var created = await client.SendAsync(createWithCsrf);
        var createdJson = await created.Content.ReadAsStringAsync();
        Assert.True(created.StatusCode == HttpStatusCode.Created,
            $"Esperava Created, recebeu {(int)created.StatusCode}: {createdJson}");
        Assert.DoesNotContain("PasswordHash", createdJson, StringComparison.OrdinalIgnoreCase);
        using var userJson = JsonDocument.Parse(createdJson);
        var createdId = userJson.RootElement.GetProperty("id").GetGuid();

        using var deactivate = new HttpRequestMessage(HttpMethod.Put, $"/api/admin/users/{createdId}")
        {
            Content = JsonContent.Create(new UpdateUserRequest(
                "New Seller", "new-seller@example.test", UserDepartments.Sales, UserProfiles.Commercial, false, null))
        };
        deactivate.Headers.TryAddWithoutValidation("Cookie", adminSession.CookieHeader);
        deactivate.Headers.Add("X-CSRF-TOKEN", adminSession.CsrfToken);
        var deactivated = await client.SendAsync(deactivate);
        Assert.Equal(HttpStatusCode.OK, deactivated.StatusCode);
        var (inactiveLogin, _) = await LoginAsync(client, "new-seller@example.test", "Valid-password-2026");
        Assert.Equal(HttpStatusCode.Unauthorized, inactiveLogin.StatusCode);
    }

    [Fact]
    public async Task Deactivated_user_loses_access_before_the_jwt_expires()
    {
        await using var factory = new CrmApiFactory();
        var user = await factory.AddUserAsync(UserDepartments.Sales, UserProfiles.Commercial);
        using var client = factory.CreateClient(new WebApplicationFactoryClientOptions { HandleCookies = false });
        var (_, session) = await LoginAsync(client, user.Email, "Correct-password-2026");

        await factory.SetActiveAsync(user.Id, false);
        using var request = new HttpRequestMessage(HttpMethod.Get, "/api/auth/me");
        request.Headers.TryAddWithoutValidation("Cookie", session.CookieHeader);
        var response = await client.SendAsync(request);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task Commercial_manager_policy_distinguishes_manager_from_regular_sales_user()
    {
        await using var factory = new CrmApiFactory();
        var manager = await factory.AddUserAsync(UserDepartments.Sales, UserProfiles.CommercialManager);
        var seller = await factory.AddUserAsync(UserDepartments.Sales, UserProfiles.Commercial);
        using var scope = factory.Services.CreateScope();
        var authorization = scope.ServiceProvider.GetRequiredService<IAuthorizationService>();

        var managerResult = await authorization.AuthorizeAsync(ToPrincipal(manager), AuthorizationPolicies.CommercialManager);
        var sellerResult = await authorization.AuthorizeAsync(ToPrincipal(seller), AuthorizationPolicies.CommercialManager);

        Assert.True(managerResult.Succeeded);
        Assert.False(sellerResult.Succeeded);
    }

    [Fact]
    public async Task Global_master_is_allowed_by_each_policy_and_regular_accounts_keep_their_existing_access()
    {
        await using var factory = new CrmApiFactory();
        using var scope = factory.Services.CreateScope();
        var authorization = scope.ServiceProvider.GetRequiredService<IAuthorizationService>();
        var master = new ClaimsPrincipal(new ClaimsIdentity(
            [new Claim(JwtSessionService.GlobalMasterClaim, "true")], "test"));
        var sales = new ClaimsPrincipal(new ClaimsIdentity(
            [new Claim(JwtSessionService.DepartmentClaim, UserDepartments.Sales),
             new Claim(JwtSessionService.ProfileClaim, UserProfiles.Commercial)], "test"));
        var admin = new ClaimsPrincipal(new ClaimsIdentity(
            [new Claim(JwtSessionService.DepartmentClaim, UserDepartments.Admin),
             new Claim(JwtSessionService.ProfileClaim, UserProfiles.Administrator)], "test"));
        var regularSales = new ClaimsPrincipal(new ClaimsIdentity(
            [new Claim(JwtSessionService.DepartmentClaim, UserDepartments.Sales),
             new Claim(JwtSessionService.ProfileClaim, UserProfiles.Commercial),
             new Claim(JwtSessionService.GlobalMasterClaim, "false")], "test"));
        var anonymous = new ClaimsPrincipal(new ClaimsIdentity());

        foreach (var policy in new[]
                 {
                     AuthorizationPolicies.Sales,
                     AuthorizationPolicies.CommercialManager,
                     AuthorizationPolicies.Administrator
                 })
        {
            Assert.True((await authorization.AuthorizeAsync(master, policy)).Succeeded, policy);
        }

        Assert.True((await authorization.AuthorizeAsync(sales, AuthorizationPolicies.Sales)).Succeeded);
        Assert.False((await authorization.AuthorizeAsync(sales, AuthorizationPolicies.CommercialManager)).Succeeded);
        Assert.True((await authorization.AuthorizeAsync(admin, AuthorizationPolicies.Administrator)).Succeeded);
        Assert.False((await authorization.AuthorizeAsync(admin, AuthorizationPolicies.Sales)).Succeeded);
        Assert.False((await authorization.AuthorizeAsync(regularSales, AuthorizationPolicies.Administrator)).Succeeded);
        Assert.False((await authorization.AuthorizeAsync(anonymous, AuthorizationPolicies.Sales)).Succeeded);
    }

    [Fact]
    public async Task Global_master_session_can_open_sales_and_administration_endpoints()
    {
        await using var factory = new CrmApiFactory();
        var master = await factory.AddUserAsync(UserDepartments.Admin, UserProfiles.Administrator,
            isGlobalMaster: true);
        using var client = factory.CreateClient(new WebApplicationFactoryClientOptions { HandleCookies = false });
        var (_, session) = await LoginAsync(client, master.Email, "Correct-password-2026");

        using var salesRequest = new HttpRequestMessage(HttpMethod.Get, "/api/clients");
        salesRequest.Headers.TryAddWithoutValidation("Cookie", session.CookieHeader);
        Assert.Equal(HttpStatusCode.OK, (await client.SendAsync(salesRequest)).StatusCode);

        using var adminRequest = new HttpRequestMessage(HttpMethod.Get, "/api/admin/users");
        adminRequest.Headers.TryAddWithoutValidation("Cookie", session.CookieHeader);
        Assert.Equal(HttpStatusCode.OK, (await client.SendAsync(adminRequest)).StatusCode);
    }

    private static ClaimsPrincipal ToPrincipal(User user) => new(new ClaimsIdentity(
    [
        new Claim(JwtSessionService.DepartmentClaim, user.Department),
        new Claim(JwtSessionService.ProfileClaim, user.Profile)
    ], "test"));

    private static async Task<(HttpResponseMessage Response, LoginSession Session)> LoginAsync(
        HttpClient client,
        string email,
        string password)
    {
        var csrfResponse = await client.GetAsync("/api/auth/login-csrf");
        using var csrfJson = JsonDocument.Parse(await csrfResponse.Content.ReadAsStringAsync());
        var loginCsrf = csrfJson.RootElement.GetProperty("csrfToken").GetString() ?? string.Empty;
        var csrfCookies = csrfResponse.Headers.TryGetValues("Set-Cookie", out var initialCookies) ? initialCookies.ToArray() : [];
        var initialCookieHeader = string.Join("; ", csrfCookies.Select(value => value.Split(';', 2)[0]));
        using var loginRequest = new HttpRequestMessage(HttpMethod.Post, "/api/auth/login")
        {
            Content = JsonContent.Create(new LoginRequest(email, password))
        };
        loginRequest.Headers.TryAddWithoutValidation("Cookie", initialCookieHeader);
        loginRequest.Headers.Add("X-CSRF-TOKEN", loginCsrf);
        var response = await client.SendAsync(loginRequest);
        var setCookies = response.Headers.TryGetValues("Set-Cookie", out var values) ? values.ToArray() : [];
        var cookieValues = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var cookie in csrfCookies.Concat(setCookies))
        {
            var pair = cookie.Split(';', 2)[0];
            var name = pair.Split('=', 2)[0];
            cookieValues[name] = pair;
        }
        var cookieHeader = string.Join("; ", cookieValues.Values);
        var sessionCookie = setCookies.FirstOrDefault(value => value.StartsWith("crm_session=", StringComparison.Ordinal)) ?? string.Empty;
        var csrfToken = string.Empty;
        if (response.IsSuccessStatusCode)
        {
            using var csrfRequest = new HttpRequestMessage(HttpMethod.Get, "/api/auth/csrf");
            csrfRequest.Headers.TryAddWithoutValidation("Cookie", cookieHeader);
            var authenticatedCsrf = await client.SendAsync(csrfRequest);
            Assert.Equal(HttpStatusCode.OK, authenticatedCsrf.StatusCode);
            using var json = JsonDocument.Parse(await authenticatedCsrf.Content.ReadAsStringAsync());
            csrfToken = json.RootElement.GetProperty("csrfToken").GetString() ?? string.Empty;
            if (authenticatedCsrf.Headers.TryGetValues("Set-Cookie", out var refreshedCookies))
            {
                foreach (var cookie in refreshedCookies)
                {
                    var pair = cookie.Split(';', 2)[0];
                    cookieValues[pair.Split('=', 2)[0]] = pair;
                }
                cookieHeader = string.Join("; ", cookieValues.Values);
            }
        }
        return (response, new LoginSession(cookieHeader, sessionCookie, csrfToken));
    }

    private sealed record LoginSession(string CookieHeader, string SessionCookie, string CsrfToken);

    private sealed class CrmApiFactory : WebApplicationFactory<Program>
    {
        private readonly string _databaseName = Guid.NewGuid().ToString("N");

        protected override void ConfigureWebHost(IWebHostBuilder builder)
        {
            builder.UseEnvironment("Development");
            builder.UseSetting("Auth:JwtSigningKey", "test-only-signing-key-with-at-least-32-bytes");
            builder.UseSetting("ConnectionStrings:DefaultConnection", "Host=127.0.0.1;Database=not-used;Username=test;Password=test");
            builder.ConfigureAppConfiguration((_, configuration) => configuration.AddInMemoryCollection(
                new Dictionary<string, string?>
                {
                    ["Auth:JwtSigningKey"] = "test-only-signing-key-with-at-least-32-bytes",
                    ["ConnectionStrings:DefaultConnection"] = "Host=127.0.0.1;Database=not-used;Username=test;Password=test"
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

        public async Task SetActiveAsync(Guid id, bool active)
        {
            using var scope = Services.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<CrmDbContext>();
            var user = await db.Users.SingleAsync(item => item.Id == id);
            user.IsActive = active;
            await db.SaveChangesAsync();
        }
    }
}

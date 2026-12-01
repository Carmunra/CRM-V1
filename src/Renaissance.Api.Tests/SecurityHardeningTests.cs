using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Renaissance.Api.Auth;
using Renaissance.Api.Data;

namespace Renaissance.Api.Tests;

public sealed class SecurityHardeningTests
{
    [Fact]
    public async Task Responses_include_defensive_security_headers_and_no_store_on_api()
    {
        await using var factory = new SecurityApiFactory();
        using var client = factory.CreateClient();

        using var apiResponse = await client.GetAsync("/api/health");
        Assert.Equal(HttpStatusCode.OK, apiResponse.StatusCode);
        Assert.Equal("nosniff", apiResponse.Headers.GetValues("X-Content-Type-Options").Single());
        Assert.Equal("DENY", apiResponse.Headers.GetValues("X-Frame-Options").Single());
        Assert.Equal("strict-origin-when-cross-origin", apiResponse.Headers.GetValues("Referrer-Policy").Single());
        Assert.Contains("default-src 'self'", apiResponse.Headers.GetValues("Content-Security-Policy").Single(), StringComparison.Ordinal);
        Assert.Contains("frame-ancestors 'none'", apiResponse.Headers.GetValues("Content-Security-Policy").Single(), StringComparison.Ordinal);
        Assert.True(apiResponse.Headers.CacheControl?.NoStore == true);
    }

    [Fact]
    public async Task Production_and_forwarded_https_always_issue_secure_cookies()
    {
        await using var factory = new SecurityApiFactory(environmentName: "Production");
        var user = await factory.AddUserAsync(UserDepartments.Sales, UserProfiles.Commercial);
        using var client = factory.CreateClient(new WebApplicationFactoryClientOptions { HandleCookies = false });

        using var csrfReq = new HttpRequestMessage(HttpMethod.Get, "/api/auth/login-csrf");
        csrfReq.Headers.TryAddWithoutValidation("X-Forwarded-Proto", "https");
        using var csrfRes = await client.SendAsync(csrfReq);
        Assert.Equal(HttpStatusCode.OK, csrfRes.StatusCode);
        var csrfSetCookie = csrfRes.Headers.GetValues("Set-Cookie").Single(v => v.StartsWith("crm_csrf=", StringComparison.Ordinal));
        Assert.Contains("secure", csrfSetCookie, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("httponly", csrfSetCookie, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("samesite=strict", csrfSetCookie, StringComparison.OrdinalIgnoreCase);

        var csrfToken = (await csrfRes.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("csrfToken").GetString()!;
        var csrfCookiePair = csrfSetCookie.Split(';', 2)[0];

        using var loginReq = new HttpRequestMessage(HttpMethod.Post, "/api/auth/login")
        {
            Content = JsonContent.Create(new LoginRequest(user.Email, "Correct-password-2026"))
        };
        loginReq.Headers.TryAddWithoutValidation("X-Forwarded-Proto", "https");
        loginReq.Headers.TryAddWithoutValidation("Cookie", csrfCookiePair);
        loginReq.Headers.TryAddWithoutValidation("X-CSRF-TOKEN", csrfToken);

        using var loginRes = await client.SendAsync(loginReq);
        Assert.Equal(HttpStatusCode.OK, loginRes.StatusCode);
        var sessionSetCookie = loginRes.Headers.GetValues("Set-Cookie").Single(v => v.StartsWith("crm_session=", StringComparison.Ordinal));
        Assert.Contains("secure", sessionSetCookie, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("httponly", sessionSetCookie, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("samesite=strict", sessionSetCookie, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task Login_rate_limiter_rejects_excessive_attempts_with_429()
    {
        await using var factory = new SecurityApiFactory(loginPermitLimit: 3);
        var user = await factory.AddUserAsync(UserDepartments.Sales, UserProfiles.Commercial);
        using var client = factory.CreateClient(new WebApplicationFactoryClientOptions { HandleCookies = false });

        for (var i = 0; i < 3; i++)
        {
            var (res, _) = await LoginAsync(client, user.Email, "Wrong-password-2026");
            Assert.Equal(HttpStatusCode.Unauthorized, res.StatusCode);
        }

        var (throttled, _) = await LoginAsync(client, user.Email, "Wrong-password-2026");
        Assert.Equal(HttpStatusCode.TooManyRequests, throttled.StatusCode);
    }

    [Fact]
    public async Task Account_locks_out_after_five_failed_passwords_and_unlocks_on_admin_password_reset()
    {
        await using var factory = new SecurityApiFactory(loginPermitLimit: 50);
        var admin = await factory.AddUserAsync(UserDepartments.Admin, UserProfiles.Administrator);
        var user = await factory.AddUserAsync(UserDepartments.Sales, UserProfiles.Commercial);
        using var client = factory.CreateClient(new WebApplicationFactoryClientOptions { HandleCookies = false });

        for (var i = 0; i < UserAccountService.MaxFailedLoginAttempts; i++)
        {
            var (failed, _) = await LoginAsync(client, user.Email, "Wrong-password-2026");
            Assert.Equal(HttpStatusCode.Unauthorized, failed.StatusCode);
        }

        var (blockedEvenWithValidPassword, _) = await LoginAsync(client, user.Email, "Correct-password-2026");
        Assert.Equal(HttpStatusCode.Unauthorized, blockedEvenWithValidPassword.StatusCode);

        var (adminLogin, adminSession) = await LoginAsync(client, admin.Email, "Correct-password-2026");
        Assert.Equal(HttpStatusCode.OK, adminLogin.StatusCode);

        using var unlockReq = new HttpRequestMessage(HttpMethod.Put, $"/api/admin/users/{user.Id}")
        {
            Content = JsonContent.Create(new UpdateUserRequest(
                user.Name,
                user.Email,
                user.Department,
                user.Profile,
                true,
                "Recovered-password-2026"))
        };
        unlockReq.Headers.TryAddWithoutValidation("Cookie", adminSession.CookieHeader);
        unlockReq.Headers.TryAddWithoutValidation("X-CSRF-TOKEN", adminSession.CsrfToken);
        using var unlockRes = await client.SendAsync(unlockReq);
        Assert.Equal(HttpStatusCode.OK, unlockRes.StatusCode);

        var (recoveredLogin, _) = await LoginAsync(client, user.Email, "Recovered-password-2026");
        Assert.Equal(HttpStatusCode.OK, recoveredLogin.StatusCode);
    }

    [Fact]
    public async Task Logout_and_global_master_change_revoke_existing_jwt_server_side()
    {
        await using var factory = new SecurityApiFactory();
        var user = await factory.AddUserAsync(UserDepartments.Admin, UserProfiles.Administrator, isGlobalMaster: true);
        using var client = factory.CreateClient(new WebApplicationFactoryClientOptions { HandleCookies = false });

        var (loginRes, session) = await LoginAsync(client, user.Email, "Correct-password-2026");
        Assert.Equal(HttpStatusCode.OK, loginRes.StatusCode);

        using var logoutReq = new HttpRequestMessage(HttpMethod.Post, "/api/auth/logout");
        logoutReq.Headers.TryAddWithoutValidation("Cookie", session.CookieHeader);
        logoutReq.Headers.TryAddWithoutValidation("X-CSRF-TOKEN", session.CsrfToken);
        using var logoutRes = await client.SendAsync(logoutReq);
        Assert.Equal(HttpStatusCode.NoContent, logoutRes.StatusCode);

        // Replaying the captured session cookie after logout must fail
        using var replayAfterLogout = new HttpRequestMessage(HttpMethod.Get, "/api/auth/me");
        replayAfterLogout.Headers.TryAddWithoutValidation("Cookie", session.CookieHeader);
        using var replayLogoutRes = await client.SendAsync(replayAfterLogout);
        Assert.Equal(HttpStatusCode.Unauthorized, replayLogoutRes.StatusCode);

        // Login again and revoke GlobalMaster directly in DB -> old JWT must be rejected immediately
        var (secondLogin, secondSession) = await LoginAsync(client, user.Email, "Correct-password-2026");
        Assert.Equal(HttpStatusCode.OK, secondLogin.StatusCode);

        await factory.SetGlobalMasterAsync(user.Id, false);

        using var replayAfterPrivilegeChange = new HttpRequestMessage(HttpMethod.Get, "/api/auth/me");
        replayAfterPrivilegeChange.Headers.TryAddWithoutValidation("Cookie", secondSession.CookieHeader);
        using var privilegeRes = await client.SendAsync(replayAfterPrivilegeChange);
        Assert.Equal(HttpStatusCode.Unauthorized, privilegeRes.StatusCode);
    }

    [Fact]
    public async Task Data_protection_keys_persist_in_database_and_validate_antiforgery()
    {
        await using var factory = new SecurityApiFactory(usePersistentDataProtection: true);
        var user = await factory.AddUserAsync(UserDepartments.Sales, UserProfiles.Commercial);
        using var client = factory.CreateClient(new WebApplicationFactoryClientOptions { HandleCookies = false });

        var (loginRes, _) = await LoginAsync(client, user.Email, "Correct-password-2026");
        Assert.Equal(HttpStatusCode.OK, loginRes.StatusCode);

        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<CrmDbContext>();
        var keyCount = await db.DataProtectionKeys.CountAsync();
        Assert.True(keyCount >= 1);
    }

    [Fact]
    public async Task Update_user_validates_field_lengths_and_rotates_security_stamp_on_password_change()
    {
        await using var factory = new SecurityApiFactory();
        var admin = await factory.AddUserAsync(UserDepartments.Admin, UserProfiles.Administrator);
        var seller = await factory.AddUserAsync(UserDepartments.Sales, UserProfiles.Commercial);
        using var client = factory.CreateClient(new WebApplicationFactoryClientOptions { HandleCookies = false });

        var (_, adminSession) = await LoginAsync(client, admin.Email, "Correct-password-2026");
        var (_, sellerSession) = await LoginAsync(client, seller.Email, "Correct-password-2026");

        using var oversizedReq = new HttpRequestMessage(HttpMethod.Put, $"/api/admin/users/{seller.Id}")
        {
            Content = JsonContent.Create(new UpdateUserRequest(
                new string('A', 161),
                seller.Email,
                seller.Department,
                seller.Profile,
                true,
                null))
        };
        oversizedReq.Headers.TryAddWithoutValidation("Cookie", adminSession.CookieHeader);
        oversizedReq.Headers.TryAddWithoutValidation("X-CSRF-TOKEN", adminSession.CsrfToken);
        using var oversizedRes = await client.SendAsync(oversizedReq);
        Assert.Equal(HttpStatusCode.BadRequest, oversizedRes.StatusCode);

        using var passwordResetReq = new HttpRequestMessage(HttpMethod.Put, $"/api/admin/users/{seller.Id}")
        {
            Content = JsonContent.Create(new UpdateUserRequest(
                seller.Name,
                seller.Email,
                seller.Department,
                seller.Profile,
                true,
                "Brand-new-password-2026"))
        };
        passwordResetReq.Headers.TryAddWithoutValidation("Cookie", adminSession.CookieHeader);
        passwordResetReq.Headers.TryAddWithoutValidation("X-CSRF-TOKEN", adminSession.CsrfToken);
        using var resetRes = await client.SendAsync(passwordResetReq);
        Assert.Equal(HttpStatusCode.OK, resetRes.StatusCode);

        using var oldSellerTokenReq = new HttpRequestMessage(HttpMethod.Get, "/api/auth/me");
        oldSellerTokenReq.Headers.TryAddWithoutValidation("Cookie", sellerSession.CookieHeader);
        using var oldSellerTokenRes = await client.SendAsync(oldSellerTokenReq);
        Assert.Equal(HttpStatusCode.Unauthorized, oldSellerTokenRes.StatusCode);
    }

    [Fact]
    public async Task Host_filtering_rejects_untrusted_host_header()
    {
        await using var factory = new SecurityApiFactory();
        using var client = factory.CreateClient();

        using var request = new HttpRequestMessage(HttpMethod.Get, "/api/health");
        request.Headers.Host = "evil.attacker.test";
        using var response = await client.SendAsync(request);
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    private static async Task<(HttpResponseMessage Response, LoginSession Session)> LoginAsync(
        HttpClient client, string email, string password)
    {
        using var csrfRes = await client.GetAsync("/api/auth/login-csrf");
        Assert.Equal(HttpStatusCode.OK, csrfRes.StatusCode);
        var loginCsrf = (await csrfRes.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("csrfToken").GetString()!;
        var cookieValues = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        if (csrfRes.Headers.TryGetValues("Set-Cookie", out var csrfCookies))
        {
            foreach (var cookie in csrfCookies)
            {
                var pair = cookie.Split(';', 2)[0];
                cookieValues[pair.Split('=', 2)[0]] = pair;
            }
        }

        using var req = new HttpRequestMessage(HttpMethod.Post, "/api/auth/login")
        {
            Content = JsonContent.Create(new LoginRequest(email, password))
        };
        req.Headers.TryAddWithoutValidation("Cookie", string.Join("; ", cookieValues.Values));
        req.Headers.TryAddWithoutValidation("X-CSRF-TOKEN", loginCsrf);
        var response = await client.SendAsync(req);

        if (response.Headers.TryGetValues("Set-Cookie", out var loginCookies))
        {
            foreach (var cookie in loginCookies)
            {
                var pair = cookie.Split(';', 2)[0];
                cookieValues[pair.Split('=', 2)[0]] = pair;
            }
        }

        var cookieHeader = string.Join("; ", cookieValues.Values);
        var csrfToken = string.Empty;
        if (response.IsSuccessStatusCode)
        {
            using var csrfRequest = new HttpRequestMessage(HttpMethod.Get, "/api/auth/csrf");
            csrfRequest.Headers.TryAddWithoutValidation("Cookie", cookieHeader);
            using var authenticatedCsrf = await client.SendAsync(csrfRequest);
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

        return (response, new LoginSession(cookieHeader, csrfToken));
    }

    private sealed record LoginSession(string CookieHeader, string CsrfToken);

    private sealed class SecurityApiFactory(
        string environmentName = "Development",
        int loginPermitLimit = 10,
        bool usePersistentDataProtection = false) : WebApplicationFactory<Program>
    {
        private readonly string _databaseName = Guid.NewGuid().ToString("N");

        protected override void ConfigureWebHost(IWebHostBuilder builder)
        {
            builder.UseEnvironment(environmentName);
            builder.UseSetting("Auth:JwtSigningKey", "test-only-signing-key-with-at-least-32-bytes");
            builder.UseSetting("ConnectionStrings:DefaultConnection", "Host=127.0.0.1;Database=not-used;Username=test;Password=test");
            builder.UseSetting("Security:LoginRateLimitPermitLimit", loginPermitLimit.ToString());
            builder.ConfigureAppConfiguration((_, configuration) => configuration.AddInMemoryCollection(
                new Dictionary<string, string?>
                {
                    ["Auth:JwtSigningKey"] = "test-only-signing-key-with-at-least-32-bytes",
                    ["ConnectionStrings:DefaultConnection"] = "Host=127.0.0.1;Database=not-used;Username=test;Password=test",
                    ["Security:LoginRateLimitPermitLimit"] = loginPermitLimit.ToString()
                }));
            builder.ConfigureServices(services =>
            {
                if (!usePersistentDataProtection)
                {
                    services.AddDataProtection().UseEphemeralDataProtectionProvider();
                }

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
                Name = "Security Test User",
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

        public async Task SetGlobalMasterAsync(Guid id, bool isGlobalMaster)
        {
            using var scope = Services.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<CrmDbContext>();
            var user = await db.Users.SingleAsync(item => item.Id == id);
            user.IsGlobalMaster = isGlobalMaster;
            await db.SaveChangesAsync();
        }
    }
}

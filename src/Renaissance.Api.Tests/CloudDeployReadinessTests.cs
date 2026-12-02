using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Npgsql;
using Renaissance.Api.Auth;
using Renaissance.Api.Data;

namespace Renaissance.Api.Tests;

public sealed class CloudDeployReadinessTests
{
    [Fact]
    public void Normalizes_neon_postgresql_uri_with_encoded_credentials_and_ssl_mode()
    {
        const string neonUri =
            "postgresql://neondb_owner:p%40ss%3Aword%231@ep-cool-sky-123456-pooler.us-east-2.aws.neon.tech/neondb?sslmode=require&channel_binding=require";

        var normalized = DatabaseConnectionString.Normalize(neonUri);
        var parsed = new NpgsqlConnectionStringBuilder(normalized);

        Assert.Equal("ep-cool-sky-123456-pooler.us-east-2.aws.neon.tech", parsed.Host);
        Assert.Equal(5432, parsed.Port);
        Assert.Equal("neondb", parsed.Database);
        Assert.Equal("neondb_owner", parsed.Username);
        Assert.Equal("p@ss:word#1", parsed.Password);
        Assert.Equal(SslMode.Require, parsed.SslMode);
    }

    [Fact]
    public void Resolves_database_url_when_default_connection_is_absent()
    {
        var config = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["DATABASE_URL"] = "postgres://crm_user:secret@db.example.internal:5433/renaissance?sslmode=verify-full"
            })
            .Build();

        var parsed = new NpgsqlConnectionStringBuilder(DatabaseConnectionString.Resolve(config));

        Assert.Equal("db.example.internal", parsed.Host);
        Assert.Equal(5433, parsed.Port);
        Assert.Equal("renaissance", parsed.Database);
        Assert.Equal("crm_user", parsed.Username);
        Assert.Equal("secret", parsed.Password);
        Assert.Equal(SslMode.VerifyFull, parsed.SslMode);
    }

    [Fact]
    public void Keeps_standard_npgsql_connection_string_unchanged()
    {
        const string standard = "Host=127.0.0.1;Port=5433;Database=renaissance_crm;Username=crm_dev;Password=local";

        Assert.Equal(standard, DatabaseConnectionString.Normalize(standard));
    }

    [Fact]
    public async Task Environment_bootstrap_creates_first_admin_once_and_allows_login()
    {
        var dbName = Guid.NewGuid().ToString("N");
        await using var firstBoot = new BootstrapFactory(dbName);
        using var client = firstBoot.CreateClient(new WebApplicationFactoryClientOptions { HandleCookies = false });

        using var csrfRes = await client.GetAsync("/api/auth/login-csrf");
        Assert.Equal(HttpStatusCode.OK, csrfRes.StatusCode);
        var csrfToken = (await csrfRes.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("csrfToken").GetString()!;
        var csrfCookie = csrfRes.Headers.GetValues("Set-Cookie").Single().Split(';', 2)[0];

        using var loginReq = new HttpRequestMessage(HttpMethod.Post, "/api/auth/login")
        {
            Content = JsonContent.Create(new LoginRequest("master@renaissance.test", "Cloud-Master-Password-2026"))
        };
        loginReq.Headers.TryAddWithoutValidation("Cookie", csrfCookie);
        loginReq.Headers.TryAddWithoutValidation("X-CSRF-TOKEN", csrfToken);

        using var loginRes = await client.SendAsync(loginReq);
        Assert.Equal(HttpStatusCode.OK, loginRes.StatusCode);

        // Second startup against the same database with BootstrapAdmin env vars still present must not fail or duplicate users
        await using var secondBoot = new BootstrapFactory(dbName);
        using var secondClient = secondBoot.CreateClient();
        using var health = await secondClient.GetAsync("/api/health");
        Assert.Equal(HttpStatusCode.OK, health.StatusCode);

        using var scope = secondBoot.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<CrmDbContext>();
        Assert.Equal(1, await db.Users.CountAsync());
    }

    private sealed class BootstrapFactory(string databaseName) : WebApplicationFactory<Program>
    {
        protected override void ConfigureWebHost(IWebHostBuilder builder)
        {
            builder.UseEnvironment("Development");
            builder.UseSetting("Auth:JwtSigningKey", "test-only-signing-key-with-at-least-32-bytes");
            builder.UseSetting("DATABASE_URL", "postgresql://test:test@127.0.0.1:5432/not_used?sslmode=disable");
            builder.UseSetting("BootstrapAdmin:Name", "Master Cloud");
            builder.UseSetting("BootstrapAdmin:Email", "master@renaissance.test");
            builder.UseSetting("BootstrapAdmin:Password", "Cloud-Master-Password-2026");
            builder.ConfigureAppConfiguration((_, configuration) => configuration.AddInMemoryCollection(
                new Dictionary<string, string?>
                {
                    ["Auth:JwtSigningKey"] = "test-only-signing-key-with-at-least-32-bytes",
                    ["DATABASE_URL"] = "postgresql://test:test@127.0.0.1:5432/not_used?sslmode=disable",
                    ["BootstrapAdmin:Name"] = "Master Cloud",
                    ["BootstrapAdmin:Email"] = "master@renaissance.test",
                    ["BootstrapAdmin:Password"] = "Cloud-Master-Password-2026"
                }));
            builder.ConfigureServices(services =>
            {
                services.AddDataProtection().UseEphemeralDataProtectionProvider();
                services.RemoveAll<IDbContextOptionsConfiguration<CrmDbContext>>();
                services.RemoveAll<DbContextOptions<CrmDbContext>>();
                services.RemoveAll<CrmDbContext>();
                services.AddDbContext<CrmDbContext>(options => options.UseInMemoryDatabase(databaseName));
            });
        }
    }
}

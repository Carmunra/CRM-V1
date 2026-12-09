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

public sealed class SalesScriptApiTests
{
    [Fact]
    public async Task Sales_team_can_manage_scripts_bump_usage_and_enforce_ownership_rbac()
    {
        await using var factory = new ScriptsApiFactory();
        var sellerA = await factory.AddUserAsync("scripts.a@example.test", UserDepartments.Sales, UserProfiles.Commercial);
        var sellerB = await factory.AddUserAsync("scripts.b@example.test", UserDepartments.Sales, UserProfiles.Commercial);
        var manager = await factory.AddUserAsync("scripts.mgr@example.test", UserDepartments.Sales, UserProfiles.CommercialManager);
        var admin = await factory.AddUserAsync("scripts.adm@example.test", UserDepartments.Admin, UserProfiles.Administrator);

        using var clientA = factory.CreateClient();
        using var clientB = factory.CreateClient();
        using var clientMgr = factory.CreateClient();
        using var clientAdm = factory.CreateClient();
        await LoginAsync(clientA, sellerA.Email);
        await LoginAsync(clientB, sellerB.Email);
        await LoginAsync(clientMgr, manager.Email);
        await LoginAsync(clientAdm, admin.Email);

        // Usuario fora de Sales recebe 403
        Assert.Equal(HttpStatusCode.Forbidden, (await clientAdm.GetAsync("/api/scripts")).StatusCode);

        // Validacao de campos vazios -> 400
        using var invalid = await clientA.PostAsJsonAsync("/api/scripts", new { title = "", body = "Oi" });
        Assert.Equal(HttpStatusCode.BadRequest, invalid.StatusCode);

        // Seller A cria script
        using var created = await clientA.PostAsJsonAsync("/api/scripts", new
        {
            title = "WHATSAPP FIRST CONTACT",
            body = "Hello! We supply Korean aesthetic products directly from Seoul.",
            category = "WhatsApp"
        });
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        var scriptJson = await created.Content.ReadFromJsonAsync<JsonElement>();
        var scriptId = scriptJson.GetProperty("id").GetGuid();
        Assert.Equal(0, scriptJson.GetProperty("usageCount").GetInt32());

        // Seller B pode listar e usar (copiar) o script da equipe, mas nao editar/excluir
        var listB = await clientB.GetFromJsonAsync<JsonElement>("/api/scripts?q=Korean");
        Assert.Equal(1, listB.GetArrayLength());

        using var useResp = await clientB.PostAsync($"/api/scripts/{scriptId}/use", null);
        Assert.Equal(HttpStatusCode.OK, useResp.StatusCode);
        Assert.Equal(1, (await useResp.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("usageCount").GetInt32());

        using var forbiddenEdit = await clientB.PutAsJsonAsync($"/api/scripts/{scriptId}", new
        {
            title = "Hack",
            body = "Hack",
            category = "WhatsApp"
        });
        Assert.Equal(HttpStatusCode.Forbidden, forbiddenEdit.StatusCode);

        using var forbiddenDelete = await clientB.DeleteAsync($"/api/scripts/{scriptId}");
        Assert.Equal(HttpStatusCode.Forbidden, forbiddenDelete.StatusCode);

        // Gerente Comercial pode editar e excluir qualquer script
        using var mgrEdit = await clientMgr.PutAsJsonAsync($"/api/scripts/{scriptId}", new
        {
            title = "WHATSAPP FIRST CONTACT v2",
            body = "Updated outreach message for LATAM distributors.",
            category = "WhatsApp"
        });
        Assert.Equal(HttpStatusCode.OK, mgrEdit.StatusCode);
        Assert.Equal("WHATSAPP FIRST CONTACT v2", (await mgrEdit.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("title").GetString());

        using var mgrDelete = await clientMgr.DeleteAsync($"/api/scripts/{scriptId}");
        Assert.Equal(HttpStatusCode.NoContent, mgrDelete.StatusCode);

        var listAfter = await clientA.GetFromJsonAsync<JsonElement>("/api/scripts");
        Assert.Equal(0, listAfter.GetArrayLength());
    }

    private static async Task LoginAsync(HttpClient client, string email)
    {
        client.DefaultRequestHeaders.Add("X-CSRF-TOKEN", await GetCsrfAsync(client, "/api/auth/login-csrf"));
        using var login = await client.PostAsJsonAsync("/api/auth/login", new { Email = email, Password = ScriptsApiFactory.Password });
        Assert.Equal(HttpStatusCode.OK, login.StatusCode);
        client.DefaultRequestHeaders.Remove("X-CSRF-TOKEN");
        client.DefaultRequestHeaders.Add("X-CSRF-TOKEN", await GetCsrfAsync(client, "/api/auth/csrf"));
    }

    private static async Task<string> GetCsrfAsync(HttpClient client, string path)
    {
        var payload = await client.GetFromJsonAsync<JsonElement>(path);
        return payload.GetProperty("csrfToken").GetString()!;
    }

    private sealed class ScriptsApiFactory : WebApplicationFactory<Program>
    {
        public const string Password = "Scripts-test-password-2026";
        private readonly string databaseName = Guid.NewGuid().ToString("N");

        protected override void ConfigureWebHost(IWebHostBuilder builder)
        {
            var repositoryDirectory = new DirectoryInfo(AppContext.BaseDirectory);
            while (repositoryDirectory is not null &&
                   !File.Exists(Path.Combine(repositoryDirectory.FullName, "Renaissance.Crm.sln")))
                repositoryDirectory = repositoryDirectory.Parent;
            builder.UseContentRoot(Path.Combine(repositoryDirectory!.FullName, "src", "Renaissance.Api"));
            builder.UseEnvironment("Development");
            builder.UseSetting("Auth:JwtSigningKey", "scripts-test-signing-key-at-least-32-bytes");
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

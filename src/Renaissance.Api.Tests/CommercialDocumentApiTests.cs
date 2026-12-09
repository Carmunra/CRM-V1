using System.Net;
using System.Net.Http.Headers;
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

public sealed class CommercialDocumentApiTests
{
    [Fact]
    public async Task Commercial_documents_validate_magic_bytes_support_download_and_enforce_rbac()
    {
        await using var factory = new DocumentsApiFactory();
        var sellerA = await factory.AddUserAsync("doc.a@example.test", UserDepartments.Sales, UserProfiles.Commercial);
        var sellerB = await factory.AddUserAsync("doc.b@example.test", UserDepartments.Sales, UserProfiles.Commercial);
        var manager = await factory.AddUserAsync("doc.mgr@example.test", UserDepartments.Sales, UserProfiles.CommercialManager);

        using var clientA = factory.CreateClient();
        using var clientB = factory.CreateClient();
        using var clientMgr = factory.CreateClient();
        await LoginAsync(clientA, sellerA.Email);
        await LoginAsync(clientB, sellerB.Email);
        await LoginAsync(clientMgr, manager.Email);

        // Arquivo com magic bytes falsificados -> 400
        using (var fakeForm = BuildMultipart("Catalogo Falso", "Catalog", "fake.pdf", Encoding.ASCII.GetBytes("NOT_A_PDF")))
        {
            using var fakeResp = await clientA.PostAsync("/api/documents", fakeForm);
            Assert.Equal(HttpStatusCode.BadRequest, fakeResp.StatusCode);
        }

        // PDF valido -> 201 + SHA256
        var pdfBytes = Encoding.ASCII.GetBytes("%PDF-1.4\n1 0 obj\n<<>>\nendobj\n%%EOF\n");
        Guid docId;
        using (var validForm = BuildMultipart("Catálogo Oficial 2026", "Catalog", "catalogo-2026.pdf", pdfBytes))
        {
            using var createResp = await clientA.PostAsync("/api/documents", validForm);
            Assert.Equal(HttpStatusCode.Created, createResp.StatusCode);
            var created = await createResp.Content.ReadFromJsonAsync<JsonElement>();
            docId = created.GetProperty("id").GetGuid();
            Assert.Equal(64, created.GetProperty("sha256").GetString()!.Length);
        }

        // Outro vendedor pode baixar, mas nao remover
        using var downloadResp = await clientB.GetAsync($"/api/documents/{docId}/download");
        Assert.Equal(HttpStatusCode.OK, downloadResp.StatusCode);
        Assert.Equal("application/pdf", downloadResp.Content.Headers.ContentType?.MediaType);
        Assert.Equal(pdfBytes, await downloadResp.Content.ReadAsByteArrayAsync());

        using var forbiddenDel = await clientB.DeleteAsync($"/api/documents/{docId}");
        Assert.Equal(HttpStatusCode.Forbidden, forbiddenDel.StatusCode);

        // Gerente pode remover
        using var mgrDel = await clientMgr.DeleteAsync($"/api/documents/{docId}");
        Assert.Equal(HttpStatusCode.NoContent, mgrDel.StatusCode);

        var afterList = await clientA.GetFromJsonAsync<JsonElement>("/api/documents");
        Assert.Equal(0, afterList.GetArrayLength());
    }

    private static MultipartFormDataContent BuildMultipart(string title, string category, string fileName, byte[] bytes)
    {
        var form = new MultipartFormDataContent();
        form.Add(new StringContent(title), "title");
        form.Add(new StringContent(category), "category");
        var fileContent = new ByteArrayContent(bytes);
        fileContent.Headers.ContentType = new MediaTypeHeaderValue("application/octet-stream");
        form.Add(fileContent, "file", fileName);
        return form;
    }

    private static async Task LoginAsync(HttpClient client, string email)
    {
        client.DefaultRequestHeaders.Add("X-CSRF-TOKEN", await GetCsrfAsync(client, "/api/auth/login-csrf"));
        using var login = await client.PostAsJsonAsync("/api/auth/login", new { Email = email, Password = DocumentsApiFactory.Password });
        Assert.Equal(HttpStatusCode.OK, login.StatusCode);
        client.DefaultRequestHeaders.Remove("X-CSRF-TOKEN");
        client.DefaultRequestHeaders.Add("X-CSRF-TOKEN", await GetCsrfAsync(client, "/api/auth/csrf"));
    }

    private static async Task<string> GetCsrfAsync(HttpClient client, string path)
    {
        var payload = await client.GetFromJsonAsync<JsonElement>(path);
        return payload.GetProperty("csrfToken").GetString()!;
    }

    private sealed class DocumentsApiFactory : WebApplicationFactory<Program>
    {
        public const string Password = "Docs-test-password-2026";
        private readonly string databaseName = Guid.NewGuid().ToString("N");

        protected override void ConfigureWebHost(IWebHostBuilder builder)
        {
            var repositoryDirectory = new DirectoryInfo(AppContext.BaseDirectory);
            while (repositoryDirectory is not null &&
                   !File.Exists(Path.Combine(repositoryDirectory.FullName, "Renaissance.Crm.sln")))
                repositoryDirectory = repositoryDirectory.Parent;
            builder.UseContentRoot(Path.Combine(repositoryDirectory!.FullName, "src", "Renaissance.Api"));
            builder.UseEnvironment("Development");
            builder.UseSetting("Auth:JwtSigningKey", "docs-test-signing-key-at-least-32-bytes");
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

using System.Net;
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

public sealed class CommercialReportApiTests
{
    [Fact]
    public async Task Seller_can_generate_draft_save_revisions_rebuild_and_export_pdf_and_docx()
    {
        await using var factory = new ReportsApiFactory();
        var seller = await factory.AddUserAsync("rep.seller@example.test", UserDepartments.Sales, UserProfiles.Commercial);
        var other = await factory.AddUserAsync("rep.other@example.test", UserDepartments.Sales, UserProfiles.Commercial);

        using var sellerClient = factory.CreateClient();
        using var otherClient = factory.CreateClient();
        await LoginAsync(sellerClient, seller.Email);
        await LoginAsync(otherClient, other.Email);

        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        using var createClient = await sellerClient.PostAsJsonAsync("/api/clients", new
        {
            companyName = "Forma Pro Colombia",
            contactPhone = "+57 300 555 0101",
            responsibleUserId = seller.Id,
            nextAction = "Enviar proposta de Botulax 100U",
            nextContactDate = today.AddDays(1)
        });
        Assert.Equal(HttpStatusCode.Created, createClient.StatusCode);
        var clientId = (await createClient.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid();

        using var addInteraction = await sellerClient.PostAsJsonAsync($"/api/clients/{clientId}/interactions", new
        {
            channel = "WhatsApp",
            contactDate = today,
            notes = "Cliente confirmou interesse em 100 vials de Botulax 100U."
        });
        Assert.Equal(HttpStatusCode.Created, addInteraction.StatusCode);

        // Gerar rascunho deterministico
        using var draftResp = await sellerClient.PostAsJsonAsync("/api/reports/draft", new
        {
            kind = "Daily",
            reportDate = today
        });
        Assert.Equal(HttpStatusCode.OK, draftResp.StatusCode);
        var draft = await draftResp.Content.ReadFromJsonAsync<JsonElement>();
        var draftContent = draft.GetProperty("content").GetString()!;
        Assert.Contains("Forma Pro Colombia", draftContent);
        Assert.Contains("Cliente confirmou interesse em 100 vials de Botulax 100U.", draftContent);

        // Criar relatorio (cria revisao 1)
        using var createReport = await sellerClient.PostAsJsonAsync("/api/reports", new
        {
            kind = "Daily",
            title = draft.GetProperty("title").GetString(),
            reportDate = today,
            content = draftContent
        });
        Assert.Equal(HttpStatusCode.Created, createReport.StatusCode);
        var created = await createReport.Content.ReadFromJsonAsync<JsonElement>();
        var reportId = created.GetProperty("id").GetGuid();
        Assert.Equal(1, created.GetProperty("revisions").GetArrayLength());

        // Outro vendedor recebe 403
        Assert.Equal(HttpStatusCode.Forbidden, (await otherClient.GetAsync($"/api/reports/{reportId}")).StatusCode);

        // Editar relatorio (cria revisao 2)
        using var updateReport = await sellerClient.PutAsJsonAsync($"/api/reports/{reportId}", new
        {
            kind = "Daily",
            title = "Daily Report Atualizado",
            reportDate = today,
            content = draftContent + "\n\nNota extra da equipe."
        });
        Assert.Equal(HttpStatusCode.OK, updateReport.StatusCode);
        Assert.Equal(2, (await updateReport.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("revisions").GetArrayLength());

        // Rebuild deterministico (cria revisao 3)
        using var rebuildResp = await sellerClient.PostAsync($"/api/reports/{reportId}/rebuild", null);
        Assert.Equal(HttpStatusCode.OK, rebuildResp.StatusCode);
        Assert.Equal(3, (await rebuildResp.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("revisions").GetArrayLength());

        // Exportar PDF
        using var pdfResp = await sellerClient.GetAsync($"/api/reports/{reportId}/pdf");
        Assert.Equal(HttpStatusCode.OK, pdfResp.StatusCode);
        Assert.Equal("application/pdf", pdfResp.Content.Headers.ContentType?.MediaType);
        var pdfBytes = await pdfResp.Content.ReadAsByteArrayAsync();
        Assert.StartsWith("%PDF-1.4", Encoding.ASCII.GetString(pdfBytes, 0, 8));

        // Exportar DOCX (assinatura ZIP PK)
        using var docxResp = await sellerClient.GetAsync($"/api/reports/{reportId}/docx");
        Assert.Equal(HttpStatusCode.OK, docxResp.StatusCode);
        var docxBytes = await docxResp.Content.ReadAsByteArrayAsync();
        Assert.Equal((byte)'P', docxBytes[0]);
        Assert.Equal((byte)'K', docxBytes[1]);

        // Gerar Weekly Report estruturado + Tasks Report + Visit Report
        using var weeklyDraft = await sellerClient.PostAsJsonAsync("/api/reports/draft", new { kind = "Weekly", reportDate = today });
        Assert.Equal(HttpStatusCode.OK, weeklyDraft.StatusCode);
        var wDraftJson = await weeklyDraft.Content.ReadFromJsonAsync<JsonElement>();
        using var createWeekly = await sellerClient.PostAsJsonAsync("/api/reports", new
        {
            kind = "Weekly",
            title = wDraftJson.GetProperty("title").GetString(),
            reportDate = wDraftJson.GetProperty("reportDate").GetString(),
            periodEnd = wDraftJson.GetProperty("periodEnd").GetString(),
            content = wDraftJson.GetProperty("content").GetString()
        });
        Assert.Equal(HttpStatusCode.Created, createWeekly.StatusCode);
        var weeklyId = (await createWeekly.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid();

        using var weeklyDocx = await sellerClient.GetAsync($"/api/reports/{weeklyId}/docx");
        Assert.Equal(HttpStatusCode.OK, weeklyDocx.StatusCode);

        using var tasksDraft = await sellerClient.PostAsJsonAsync("/api/reports/draft", new { kind = "Tasks", reportDate = today.AddDays(1) });
        Assert.Equal(HttpStatusCode.OK, tasksDraft.StatusCode);
        var tDraftJson = await tasksDraft.Content.ReadFromJsonAsync<JsonElement>();
        using var createTasks = await sellerClient.PostAsJsonAsync("/api/reports", new
        {
            kind = "Tasks",
            title = tDraftJson.GetProperty("title").GetString(),
            reportDate = tDraftJson.GetProperty("reportDate").GetString(),
            content = tDraftJson.GetProperty("content").GetString()
        });
        Assert.Equal(HttpStatusCode.Created, createTasks.StatusCode);
    }

    private static async Task LoginAsync(HttpClient client, string email)
    {
        client.DefaultRequestHeaders.Add("X-CSRF-TOKEN", await GetCsrfAsync(client, "/api/auth/login-csrf"));
        using var login = await client.PostAsJsonAsync("/api/auth/login", new { Email = email, Password = ReportsApiFactory.Password });
        Assert.Equal(HttpStatusCode.OK, login.StatusCode);
        client.DefaultRequestHeaders.Remove("X-CSRF-TOKEN");
        client.DefaultRequestHeaders.Add("X-CSRF-TOKEN", await GetCsrfAsync(client, "/api/auth/csrf"));
    }

    private static async Task<string> GetCsrfAsync(HttpClient client, string path)
    {
        var payload = await client.GetFromJsonAsync<JsonElement>(path);
        return payload.GetProperty("csrfToken").GetString()!;
    }

    private sealed class ReportsApiFactory : WebApplicationFactory<Program>
    {
        public const string Password = "Reports-test-password-2026";
        private readonly string databaseName = Guid.NewGuid().ToString("N");

        protected override void ConfigureWebHost(IWebHostBuilder builder)
        {
            var repositoryDirectory = new DirectoryInfo(AppContext.BaseDirectory);
            while (repositoryDirectory is not null &&
                   !File.Exists(Path.Combine(repositoryDirectory.FullName, "Renaissance.Crm.sln")))
                repositoryDirectory = repositoryDirectory.Parent;
            builder.UseContentRoot(Path.Combine(repositoryDirectory!.FullName, "src", "Renaissance.Api"));
            builder.UseEnvironment("Development");
            builder.UseSetting("Auth:JwtSigningKey", "reports-test-signing-key-at-least-32-bytes");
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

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

public sealed class SellerTasksApiTests
{
    [Fact]
    public async Task Seller_can_configure_targets_view_bucketed_tasks_and_complete_followup()
    {
        await using var factory = new TasksApiFactory();
        var seller = await factory.AddUserAsync("tasks.seller@example.test", UserDepartments.Sales, UserProfiles.Commercial);
        var otherSeller = await factory.AddUserAsync("tasks.other@example.test", UserDepartments.Sales, UserProfiles.Commercial);

        using var sellerClient = factory.CreateClient();
        using var otherClient = factory.CreateClient();
        await LoginAsync(sellerClient, seller.Email);
        await LoginAsync(otherClient, otherSeller.Email);

        // Atualizar metas do vendedor
        using var saveSettings = await sellerClient.PutAsJsonAsync("/api/profile/settings", new
        {
            displayName = "Vendedor LATAM",
            department = "Exportação",
            dailyNewContactsTarget = 15,
            followUpHorizonDays = 10
        });
        Assert.Equal(HttpStatusCode.OK, saveSettings.StatusCode);
        var settingsJson = await saveSettings.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(15, settingsJson.GetProperty("dailyNewContactsTarget").GetInt32());
        Assert.Equal(10, settingsJson.GetProperty("followUpHorizonDays").GetInt32());

        // Criar 2 clientes: um atrasado e um para hoje
        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        using var createOverdue = await sellerClient.PostAsJsonAsync("/api/clients", new
        {
            companyName = "Clinica Atrasada",
            contactPhone = "+57 300 111 2222",
            responsibleUserId = seller.Id,
            nextAction = "Enviar tabela de toxinas",
            nextContactDate = today.AddDays(-2)
        });
        Assert.Equal(HttpStatusCode.Created, createOverdue.StatusCode);
        var overdueId = (await createOverdue.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid();

        using var createToday = await sellerClient.PostAsJsonAsync("/api/clients", new
        {
            companyName = "Distribuidora Hoje",
            contactPhone = "+595 981 333 444",
            responsibleUserId = seller.Id,
            nextAction = "Confirmar pedido inicial",
            nextContactDate = today
        });
        Assert.Equal(HttpStatusCode.Created, createToday.StatusCode);

        // Consultar tarefas priorizadas
        var summary = await sellerClient.GetFromJsonAsync<JsonElement>("/api/tasks");
        Assert.Equal(15, summary.GetProperty("dailyNewContactsTarget").GetInt32());
        Assert.Equal(1, summary.GetProperty("overdueCount").GetInt32());
        Assert.Equal(1, summary.GetProperty("todayCount").GetInt32());
        var tasks = summary.GetProperty("tasks").EnumerateArray().ToArray();
        Assert.Equal(2, tasks.Length);
        Assert.Equal("Overdue", tasks[0].GetProperty("bucket").GetString());
        Assert.Equal("Today", tasks[1].GetProperty("bucket").GetString());

        // Outro vendedor nao pode concluir follow-up alheio
        using var forbiddenComplete = await otherClient.PostAsJsonAsync($"/api/tasks/{overdueId}/complete", new
        {
            channel = "WhatsApp",
            summary = "Tentativa indevida"
        });
        Assert.Equal(HttpStatusCode.Forbidden, forbiddenComplete.StatusCode);

        // Vendedor titular conclui follow-up e agenda proximo contato para daqui 5 dias
        using var completeResp = await sellerClient.PostAsJsonAsync($"/api/tasks/{overdueId}/complete", new
        {
            channel = "WhatsApp",
            summary = "Tabela enviada e cliente pediu retorno na sexta.",
            nextAction = "Cobrar retorno sobre volume",
            nextContactDate = today.AddDays(5)
        });
        Assert.Equal(HttpStatusCode.NoContent, completeResp.StatusCode);

        var summaryAfter = await sellerClient.GetFromJsonAsync<JsonElement>("/api/tasks");
        Assert.Equal(0, summaryAfter.GetProperty("overdueCount").GetInt32());
        Assert.Equal(1, summaryAfter.GetProperty("todayCount").GetInt32());
        Assert.Equal(1, summaryAfter.GetProperty("upcomingCount").GetInt32());
        Assert.Equal(1, summaryAfter.GetProperty("newContactsToday").GetInt32());
    }

    private static async Task LoginAsync(HttpClient client, string email)
    {
        client.DefaultRequestHeaders.Add("X-CSRF-TOKEN", await GetCsrfAsync(client, "/api/auth/login-csrf"));
        using var login = await client.PostAsJsonAsync("/api/auth/login", new { Email = email, Password = TasksApiFactory.Password });
        Assert.Equal(HttpStatusCode.OK, login.StatusCode);
        client.DefaultRequestHeaders.Remove("X-CSRF-TOKEN");
        client.DefaultRequestHeaders.Add("X-CSRF-TOKEN", await GetCsrfAsync(client, "/api/auth/csrf"));
    }

    private static async Task<string> GetCsrfAsync(HttpClient client, string path)
    {
        var payload = await client.GetFromJsonAsync<JsonElement>(path);
        return payload.GetProperty("csrfToken").GetString()!;
    }

    private sealed class TasksApiFactory : WebApplicationFactory<Program>
    {
        public const string Password = "Tasks-test-password-2026";
        private readonly string databaseName = Guid.NewGuid().ToString("N");

        protected override void ConfigureWebHost(IWebHostBuilder builder)
        {
            var repositoryDirectory = new DirectoryInfo(AppContext.BaseDirectory);
            while (repositoryDirectory is not null &&
                   !File.Exists(Path.Combine(repositoryDirectory.FullName, "Renaissance.Crm.sln")))
                repositoryDirectory = repositoryDirectory.Parent;
            builder.UseContentRoot(Path.Combine(repositoryDirectory!.FullName, "src", "Renaissance.Api"));
            builder.UseEnvironment("Development");
            builder.UseSetting("Auth:JwtSigningKey", "tasks-test-signing-key-at-least-32-bytes");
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

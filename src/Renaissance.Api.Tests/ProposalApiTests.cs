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

public sealed class ProposalApiTests
{
    [Fact]
    public async Task Draft_item_prices_are_calculated_and_invalid_edits_preserve_the_draft()
    {
        await using var factory = new ProposalApiFactory();
        var (owner, opportunity) = await factory.SeedAsync();
        using var client = factory.CreateClient();

        await LoginAsync(client, owner.Email);

        var collection = $"/api/opportunities/{opportunity.Id}/proposals";
        using var created = await client.PostAsJsonAsync(collection, new
        {
            items = new[] { new { description = "Item livre", quantity = 2, unitPrice = 10m } }
        });
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        var draft = await created.Content.ReadFromJsonAsync<JsonElement>();
        var proposalId = draft.GetProperty("id").GetGuid();
        Assert.Equal(opportunity.Id, draft.GetProperty("opportunityId").GetGuid());
        Assert.Equal(opportunity.ClientId, draft.GetProperty("clientId").GetGuid());
        Assert.Equal("USD", draft.GetProperty("currency").GetString());
        Assert.Equal(20m, draft.GetProperty("total").GetDecimal());
        var itemId = Assert.Single(draft.GetProperty("items").EnumerateArray()).GetProperty("id").GetGuid();

        var listing = await client.GetFromJsonAsync<JsonElement>(collection);
        Assert.Equal(proposalId, Assert.Single(listing.EnumerateArray()).GetProperty("id").GetGuid());

        var route = $"/api/proposals/{proposalId}";
        using var changed = await client.PutAsJsonAsync(route, new
        {
            revision = draft.GetProperty("revision").GetInt32(),
            items = new[] { new { id = itemId, description = "Item livre", quantity = 3, unitPrice = 10m } }
        });
        Assert.Equal(HttpStatusCode.OK, changed.StatusCode);
        var current = await changed.Content.ReadFromJsonAsync<JsonElement>();
        var currentRevision = current.GetProperty("revision").GetInt32();

        foreach (var (quantity, unitPrice) in new (decimal, decimal)[]
                 { (0, 10), (-1, 10), (1.5m, 10), (3, 0), (3, -1), (3, 10.001m) })
        {
            using var invalid = await client.PutAsJsonAsync(route, new
            {
                revision = currentRevision,
                items = new[] { new { id = itemId, description = "Alteração inválida", quantity, unitPrice } }
            });
            Assert.Equal(HttpStatusCode.BadRequest, invalid.StatusCode);
        }

        var reloaded = await client.GetFromJsonAsync<JsonElement>(route);
        Assert.Equal(30m, reloaded.GetProperty("subtotal").GetDecimal());
        Assert.Equal(30m, reloaded.GetProperty("total").GetDecimal());
        var item = Assert.Single(reloaded.GetProperty("items").EnumerateArray());
        Assert.Equal(itemId, item.GetProperty("id").GetGuid());
        Assert.Equal("Item livre", item.GetProperty("description").GetString());
        Assert.Equal(3, item.GetProperty("quantity").GetInt32());
        Assert.Equal(10m, item.GetProperty("unitPrice").GetDecimal());
    }

    [Fact]
    public async Task Proposal_edits_respect_ownership_and_reject_stale_versions()
    {
        await using var factory = new ProposalApiFactory();
        var (owner, opportunity) = await factory.SeedAsync();
        var otherSales = await factory.AddSalesUserAsync("proposal.other@example.test", UserProfiles.Commercial);
        var manager = await factory.AddSalesUserAsync("proposal.manager@example.test", UserProfiles.CommercialManager);
        using var ownerClient = factory.CreateClient();
        using var otherClient = factory.CreateClient();
        using var managerClient = factory.CreateClient();
        await LoginAsync(ownerClient, owner.Email);
        await LoginAsync(otherClient, otherSales.Email);
        await LoginAsync(managerClient, manager.Email);

        var collection = $"/api/opportunities/{opportunity.Id}/proposals";
        var proposals = new JsonElement[2];
        for (var index = 0; index < proposals.Length; index++)
        {
            using var created = await ownerClient.PostAsJsonAsync(collection, new
            {
                items = new[] { new { description = $"Item {index}", quantity = index + 1, unitPrice = 10m } }
            });
            Assert.Equal(HttpStatusCode.Created, created.StatusCode);
            proposals[index] = await created.Content.ReadFromJsonAsync<JsonElement>();
        }

        var first = proposals[0];
        var route = $"/api/proposals/{first.GetProperty("id").GetGuid()}";
        var readable = await otherClient.GetFromJsonAsync<JsonElement>(route);
        Assert.Equal(10m, readable.GetProperty("total").GetDecimal());
        var initialRevision = first.TryGetProperty("revision", out var revision) ? revision.GetInt32() : 1;
        var itemId = Assert.Single(first.GetProperty("items").EnumerateArray()).GetProperty("id").GetGuid();
        var changes = new
        {
            revision = initialRevision,
            items = new[]
            {
                new { id = (Guid?)itemId, description = "Item ajustado", quantity = 2, unitPrice = 10m },
                new { id = (Guid?)null, description = "Item novo", quantity = 4, unitPrice = 6.25m }
            }
        };
        using var denied = await otherClient.PutAsJsonAsync(route, changes);
        Assert.Equal(HttpStatusCode.Forbidden, denied.StatusCode);
        using var allowed = await managerClient.PutAsJsonAsync(route, changes);
        Assert.Equal(HttpStatusCode.OK, allowed.StatusCode);
        var updated = await allowed.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(initialRevision + 1, updated.GetProperty("revision").GetInt32());
        Assert.Equal(45m, updated.GetProperty("total").GetDecimal());
        Assert.Equal(owner.Id, updated.GetProperty("responsibleUserId").GetGuid());

        using var stale = await ownerClient.PutAsJsonAsync(route, new
        {
            revision = initialRevision,
            items = new[] { new { id = itemId, description = "Revisão vencida", quantity = 1, unitPrice = 1m } }
        });
        Assert.Equal(HttpStatusCode.Conflict, stale.StatusCode);

        var reloaded = await ownerClient.GetFromJsonAsync<JsonElement>(collection);
        var totals = reloaded.EnumerateArray().ToDictionary(item => item.GetProperty("id").GetGuid(),
            item => item.GetProperty("total").GetDecimal());
        Assert.Equal(2, totals.Count);
        Assert.Equal(45m, totals[first.GetProperty("id").GetGuid()]);
        Assert.Equal(20m, totals[proposals[1].GetProperty("id").GetGuid()]);
    }

    private static async Task LoginAsync(HttpClient client, string email)
    {
        client.DefaultRequestHeaders.Add("X-CSRF-TOKEN", await GetCsrfAsync(client, "/api/auth/login-csrf"));
        using var login = await client.PostAsJsonAsync("/api/auth/login", new { Email = email, Password = ProposalApiFactory.Password });
        Assert.Equal(HttpStatusCode.OK, login.StatusCode);
        client.DefaultRequestHeaders.Remove("X-CSRF-TOKEN");
        client.DefaultRequestHeaders.Add("X-CSRF-TOKEN", await GetCsrfAsync(client, "/api/auth/csrf"));
    }

    private static async Task<string> GetCsrfAsync(HttpClient client, string path)
    {
        var payload = await client.GetFromJsonAsync<JsonElement>(path);
        return payload.GetProperty("csrfToken").GetString()!;
    }

    private sealed class ProposalApiFactory : WebApplicationFactory<Program>
    {
        public const string Password = "Proposal-test-password-2026";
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
            builder.UseSetting("Auth:JwtSigningKey", "proposal-test-signing-key-at-least-32-bytes");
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

        public async Task<(User Owner, Opportunity Opportunity)> SeedAsync()
        {
            var owner = await AddSalesUserAsync("proposal.owner@example.test", UserProfiles.Commercial);
            using var scope = Services.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<CrmDbContext>();

            var customer = new Client
            {
                CompanyName = "Cliente de proposta",
                ContactName = "Contato",
                ContactEmail = "contact@example.test",
                ContactPhone = "+595991123456",
                Instagram = "https://instagram.com/proposaltest",
                Website = "https://proposal.example.test",
                SupplierType = SupplierType.Clinic,
                ResponsibleUserId = owner.Id
            };
            var opportunity = new Opportunity
            {
                Title = "Cotação com item livre",
                ClientId = customer.Id,
                ResponsibleUserId = owner.Id
            };
            db.AddRange(customer, opportunity);
            await db.SaveChangesAsync();
            return (owner, opportunity);
        }

        public async Task<User> AddSalesUserAsync(string email, string profile)
        {
            using var scope = Services.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<CrmDbContext>();
            var user = new User
            {
                Name = "Usuário Comercial",
                Email = email,
                PasswordHash = string.Empty,
                Department = UserDepartments.Sales,
                Profile = profile,
                IsActive = true
            };
            user.PasswordHash = scope.ServiceProvider.GetRequiredService<IPasswordHasher<User>>().HashPassword(user, Password);
            db.Users.Add(user);
            await db.SaveChangesAsync();
            return user;
        }
    }
}

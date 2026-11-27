using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata;
using Renaissance.Api.Data;

namespace Renaissance.Api.Tests;

public sealed class AuditLogAppendOnlyTests
{
    [Fact]
    public async Task Audit_log_can_be_added_and_read()
    {
        var options = new DbContextOptionsBuilder<CrmDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options;

        await using var db = new CrmDbContext(options);
        var user = new User
        {
            Name = "Vendedor de teste",
            Email = $"audit-{Guid.NewGuid():N}@example.test",
            PasswordHash = "not-a-real-password-hash",
            Department = "VENDAS",
            Profile = "COMERCIAL"
        };
        db.Users.Add(user);
        var entityId = Guid.NewGuid();
        var auditLog = new AuditLog
        {
            User = user,
            Entity = "cliente",
            EntityId = entityId,
            Action = "atualizado",
            PreviousData = JsonDocument.Parse("{\"nome\":\"Cliente antigo\"}"),
            NewData = JsonDocument.Parse("{\"nome\":\"Cliente novo\"}")
        };

        var repository = new AuditLogRepository(db);
        await repository.AddAsync(auditLog);

        var storedLog = Assert.Single(await repository.GetForEntityAsync("cliente", entityId));
        Assert.Equal(auditLog.Id, storedLog.Id);
        Assert.Equal(user.Id, storedLog.UserId);
        Assert.Equal("cliente", storedLog.Entity);
        Assert.Equal("atualizado", storedLog.Action);
        Assert.Equal("Cliente antigo", storedLog.PreviousData!.RootElement.GetProperty("nome").GetString());
        Assert.Equal("Cliente novo", storedLog.NewData!.RootElement.GetProperty("nome").GetString());
        Assert.True(storedLog.CreatedAt <= DateTimeOffset.UtcNow);
    }

    [Fact]
    public void Audit_repository_exposes_only_insert_and_read_operations()
    {
        var methodNames = typeof(IAuditLogRepository).GetMethods().Select(method => method.Name);

        Assert.Equal(new[] { "AddAsync", "GetForEntityAsync" }, methodNames.OrderBy(name => name));
    }

    [Theory]
    [InlineData(EntityState.Modified)]
    [InlineData(EntityState.Deleted)]
    public async Task Audit_log_cannot_be_changed_or_deleted(EntityState forbiddenState)
    {
        var options = new DbContextOptionsBuilder<CrmDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options;

        await using var db = new CrmDbContext(options);
        var auditLog = new AuditLog
        {
            Entity = "cliente",
            EntityId = Guid.NewGuid(),
            Action = "criado"
        };
        db.Attach(auditLog);
        db.Entry(auditLog).State = forbiddenState;

        var exception = await Assert.ThrowsAsync<InvalidOperationException>(() => db.SaveChangesAsync());

        Assert.Contains("append-only", exception.Message, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void Audit_log_user_foreign_key_restricts_deletion()
    {
        var options = new DbContextOptionsBuilder<CrmDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options;
        using var db = new CrmDbContext(options);
        var foreignKey = db.Model.FindEntityType(typeof(AuditLog))!
            .GetForeignKeys()
            .Single(key => key.PrincipalEntityType.ClrType == typeof(User));

        Assert.Equal(DeleteBehavior.Restrict, foreignKey.DeleteBehavior);
    }
}

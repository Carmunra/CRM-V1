using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Metadata;
using Renaissance.Api.Data;

namespace Renaissance.Api.Tests;

public sealed class ClientPersistenceTests
{
    [Fact]
    public void Client_maps_to_the_commercial_schema_and_table()
    {
        var options = new DbContextOptionsBuilder<CrmDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options;
        using var db = new CrmDbContext(options);

        var entity = db.Model.FindEntityType(typeof(Client));

        Assert.NotNull(entity);
        Assert.Equal("clientes", entity!.GetTableName());
        Assert.Equal("comercial", entity.GetSchema());
        Assert.Equal("nome_empresa", entity.FindProperty(nameof(Client.CompanyName))!.GetColumnName());
        Assert.Equal("seguidores_instagram", entity.FindProperty(nameof(Client.InstagramFollowers))!.GetColumnName());
    }

    [Fact]
    public void Client_requires_a_valid_commercial_responsible_and_nonnegative_followers()
    {
        var options = new DbContextOptionsBuilder<CrmDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options;
        using var db = new CrmDbContext(options);

        var model = db.GetService<IDesignTimeModel>().Model;
        var entity = model.FindEntityType(typeof(Client))!;
        var responsibleForeignKey = Assert.Single(entity.GetForeignKeys());
        var followerConstraint = entity.GetCheckConstraints()
            .Single(constraint => constraint.Name == "ck_clientes_seguidores_instagram_nonnegative");
        var supplierTypeConstraint = entity.GetCheckConstraints()
            .Single(constraint => constraint.Name == "ck_clientes_tipo_fornecedor");
        var statusConstraint = entity.GetCheckConstraints()
            .Single(constraint => constraint.Name == "ck_clientes_status");

        Assert.Equal(typeof(User), responsibleForeignKey.PrincipalEntityType.ClrType);
        Assert.Equal(DeleteBehavior.Restrict, responsibleForeignKey.DeleteBehavior);
        Assert.Contains("seguidores_instagram >= 0", followerConstraint.Sql, StringComparison.Ordinal);
        Assert.Contains("'Clinic'", supplierTypeConstraint.Sql, StringComparison.Ordinal);
        Assert.Contains("'Customer'", statusConstraint.Sql, StringComparison.Ordinal);
        Assert.NotNull(entity.FindProperty(nameof(Client.CompanyName)));
        Assert.NotNull(entity.FindProperty(nameof(Client.ContactEmail)));
        Assert.NotNull(entity.FindProperty(nameof(Client.Instagram)));
        Assert.NotNull(entity.FindProperty(nameof(Client.Website)));
        Assert.NotNull(entity.FindProperty(nameof(Client.SupplierType)));
        Assert.NotNull(entity.FindProperty(nameof(Client.Status)));
    }
}

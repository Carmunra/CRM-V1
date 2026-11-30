using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Metadata;
using Renaissance.Api.Data;

namespace Renaissance.Api.Tests;

public sealed class OpportunityPersistenceTests
{
    [Fact]
    public void Opportunity_maps_to_commercial_table_with_client_and_owner_relationships()
    {
        var options = new DbContextOptionsBuilder<CrmDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options;
        using var db = new CrmDbContext(options);

        var entity = db.GetService<IDesignTimeModel>().Model
            .FindEntityType("Renaissance.Api.Data.Opportunity");

        Assert.NotNull(entity);
        Assert.Equal("oportunidades", entity!.GetTableName());
        Assert.Equal("comercial", entity.GetSchema());
        Assert.Equal("cliente_id", entity.FindProperty("ClientId")!.GetColumnName());
        Assert.Equal("vendedor_id", entity.FindProperty("ResponsibleUserId")!.GetColumnName());
        Assert.Equal("etapa", entity.FindProperty("Stage")!.GetColumnName());
        Assert.Equal("follow_up_date", entity.FindProperty(nameof(Opportunity.FollowUpDate))!.GetColumnName());
        Assert.Equal("motivo_encerramento", entity.FindProperty(nameof(Opportunity.ClosedReason))!.GetColumnName());
        Assert.True(entity.FindProperty(nameof(Opportunity.Stage))!.IsConcurrencyToken);
        Assert.Contains(entity.GetCheckConstraints(), constraint => constraint.Name == "ck_oportunidades_encerrada_motivo");
        Assert.Equal(OpportunityStage.Prospecting, entity.FindProperty("Stage")!.GetDefaultValue());

        var foreignKeys = entity.GetForeignKeys();
        Assert.Contains(foreignKeys, foreignKey => foreignKey.PrincipalEntityType.ClrType == typeof(Client) &&
            foreignKey.DeleteBehavior == DeleteBehavior.Restrict);
        Assert.Contains(foreignKeys, foreignKey => foreignKey.PrincipalEntityType.ClrType == typeof(User) &&
            foreignKey.DeleteBehavior == DeleteBehavior.Restrict);
        var stageConstraint = Assert.Single(entity.GetCheckConstraints(),
            constraint => constraint.Name == "ck_oportunidades_etapa");
        Assert.Contains("'Prospecting'", stageConstraint.Sql, StringComparison.Ordinal);
        Assert.Contains("'Closed'", stageConstraint.Sql, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Opportunity_and_client_link_remain_available_in_a_new_context()
    {
        var options = new DbContextOptionsBuilder<CrmDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options;
        var user = new User
        {
            Name = "Vendedor de teste",
            Email = "sales@example.test",
            PasswordHash = "not-used",
            Department = "VENDAS"
        };
        var client = new Client
        {
            CompanyName = "Cliente de teste",
            ContactName = "Contato",
            ContactEmail = "contact@example.test",
            ContactPhone = "+595 991 123456",
            Instagram = "@cliente",
            Website = "https://example.test",
            SupplierType = SupplierType.Distributor,
            ResponsibleUserId = user.Id
        };
        var opportunity = new Opportunity
        {
            ClientId = client.Id,
            ResponsibleUserId = user.Id,
            Title = "Avaliar catálogo",
            Stage = OpportunityStage.Prospecting
        };

        await using (var initial = new CrmDbContext(options))
        {
            initial.Users.Add(user);
            initial.Clients.Add(client);
            initial.Opportunities.Add(opportunity);
            await initial.SaveChangesAsync();
        }

        await using var reloaded = new CrmDbContext(options);
        var persisted = await reloaded.Opportunities.AsNoTracking()
            .Include(item => item.Client)
            .SingleAsync(item => item.Id == opportunity.Id);

        Assert.Equal(OpportunityStage.Prospecting, persisted.Stage);
        Assert.Equal(client.Id, persisted.ClientId);
        Assert.Equal("Cliente de teste", persisted.Client!.CompanyName);
        Assert.Equal("Avaliar catálogo", persisted.Title);
    }
    [Fact]
    public void Opportunity_stage_events_map_to_append_only_commercial_history()
    {
        var options = new DbContextOptionsBuilder<CrmDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options;
        using var db = new CrmDbContext(options);

        var entity = db.GetService<IDesignTimeModel>().Model
            .FindEntityType(typeof(OpportunityStageEvent));

        Assert.NotNull(entity);
        Assert.Equal("oportunidade_etapas", entity!.GetTableName());
        Assert.Equal("comercial", entity.GetSchema());
        Assert.Equal("etapa_anterior", entity.FindProperty(nameof(OpportunityStageEvent.FromStage))!.GetColumnName());
        Assert.Equal("etapa_nova", entity.FindProperty(nameof(OpportunityStageEvent.ToStage))!.GetColumnName());
        Assert.Equal("usuario_id", entity.FindProperty(nameof(OpportunityStageEvent.UserId))!.GetColumnName());
        Assert.Equal("ocorrido_em", entity.FindProperty(nameof(OpportunityStageEvent.OccurredAt))!.GetColumnName());
        Assert.Equal("acao", entity.FindProperty(nameof(OpportunityStageEvent.Action))!.GetColumnName());
        Assert.Equal("feedback", entity.FindProperty(nameof(OpportunityStageEvent.Feedback))!.GetColumnName());
        Assert.Equal("follow_up_date", entity.FindProperty(nameof(OpportunityStageEvent.FollowUpDate))!.GetColumnName());
        Assert.Equal("motivo_encerramento", entity.FindProperty(nameof(OpportunityStageEvent.ClosureReason))!.GetColumnName());
        Assert.Contains(entity.GetCheckConstraints(), constraint => constraint.Name == "ck_oportunidade_etapas_paused_data");
        Assert.Contains(entity.GetForeignKeys(), foreignKey =>
            foreignKey.PrincipalEntityType.ClrType == typeof(Opportunity) &&
            foreignKey.DeleteBehavior == DeleteBehavior.Restrict);
        Assert.Contains(entity.GetForeignKeys(), foreignKey =>
            foreignKey.PrincipalEntityType.ClrType == typeof(User) &&
            foreignKey.DeleteBehavior == DeleteBehavior.Restrict);
    }

    [Fact]
    public async Task Opportunity_stage_event_persists_and_cannot_be_changed_or_deleted()
    {
        var options = new DbContextOptionsBuilder<CrmDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options;
        var user = new User
        {
            Name = "Vendedor de teste",
            Email = "sales-history@example.test",
            PasswordHash = "not-used",
            Department = "VENDAS"
        };
        var client = new Client
        {
            CompanyName = "Cliente de teste",
            ContactName = "Contato",
            ContactEmail = "contact-history@example.test",
            ContactPhone = "+595 991 123456",
            Instagram = "@cliente",
            Website = "https://example.test",
            SupplierType = SupplierType.Distributor,
            ResponsibleUserId = user.Id
        };
        var opportunity = new Opportunity
        {
            ClientId = client.Id,
            ResponsibleUserId = user.Id,
            Title = "Avaliar catálogo",
            Stage = OpportunityStage.Outreach
        };
        var eventId = Guid.NewGuid();
        var occurredAt = DateTimeOffset.UtcNow;

        await using (var initial = new CrmDbContext(options))
        {
            initial.Users.Add(user);
            initial.Clients.Add(client);
            initial.Opportunities.Add(opportunity);
            initial.OpportunityStageEvents.Add(new OpportunityStageEvent
            {
                Id = eventId,
                OpportunityId = opportunity.Id,
                FromStage = OpportunityStage.Prospecting,
                ToStage = OpportunityStage.Outreach,
                UserId = user.Id,
                OccurredAt = occurredAt
            });
            await initial.SaveChangesAsync();
        }

        await using (var reloaded = new CrmDbContext(options))
        {
            var persisted = await reloaded.Opportunities.AsNoTracking().SingleAsync();
            var history = await reloaded.OpportunityStageEvents.AsNoTracking().SingleAsync();
            Assert.Equal(OpportunityStage.Outreach, persisted.Stage);
            Assert.Equal(eventId, history.Id);
            Assert.Equal(OpportunityStage.Prospecting, history.FromStage);
            Assert.Equal(OpportunityStage.Outreach, history.ToStage);
            Assert.Equal(user.Id, history.UserId);
            Assert.Equal(occurredAt, history.OccurredAt);
        }

        await using (var changed = new CrmDbContext(options))
        {
            var history = await changed.OpportunityStageEvents.SingleAsync();
            history.ToStage = OpportunityStage.Conversation;
            await Assert.ThrowsAsync<InvalidOperationException>(() => changed.SaveChangesAsync());
        }

        await using (var deleted = new CrmDbContext(options))
        {
            var history = await deleted.OpportunityStageEvents.SingleAsync();
            deleted.OpportunityStageEvents.Remove(history);
            await Assert.ThrowsAsync<InvalidOperationException>(() => deleted.SaveChangesAsync());
        }
    }
[Fact]
    public void Opportunity_stage_is_configured_as_optimistic_concurrency_token()
    {
        var options = new DbContextOptionsBuilder<CrmDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options;
        using var db = new CrmDbContext(options);

        var opportunity = db.GetService<IDesignTimeModel>().Model
            .FindEntityType(typeof(Opportunity));

        Assert.NotNull(opportunity);
        Assert.True(opportunity!.FindProperty(nameof(Opportunity.Stage))!.IsConcurrencyToken);
    }

    [Fact]
    public void Opportunity_interaction_maps_channel_author_timestamp_and_restrictive_relationships()
    {
        var options = new DbContextOptionsBuilder<CrmDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options;
        using var db = new CrmDbContext(options);

        var entity = db.GetService<IDesignTimeModel>().Model
            .FindEntityType(typeof(OpportunityInteraction));

        Assert.NotNull(entity);
        Assert.Equal("oportunidade_interacoes", entity!.GetTableName());
        Assert.Equal("comercial", entity.GetSchema());
        Assert.Equal("oportunidade_id", entity.FindProperty(nameof(OpportunityInteraction.OpportunityId))!.GetColumnName());
        Assert.Equal("vendedor_id", entity.FindProperty(nameof(OpportunityInteraction.UserId))!.GetColumnName());
        Assert.Equal("canal_contato", entity.FindProperty(nameof(OpportunityInteraction.Channel))!.GetColumnName());
        Assert.Equal("etapa_no_momento", entity.FindProperty(nameof(OpportunityInteraction.StageAtMoment))!.GetColumnName());
        Assert.Equal("feedback_texto", entity.FindProperty(nameof(OpportunityInteraction.FeedbackText))!.GetColumnName());
        Assert.Equal("criado_em", entity.FindProperty(nameof(OpportunityInteraction.CreatedAt))!.GetColumnName());
        Assert.Contains(entity.GetForeignKeys(), foreignKey =>
            foreignKey.PrincipalEntityType.ClrType == typeof(Opportunity) &&
            foreignKey.DeleteBehavior == DeleteBehavior.Restrict);
        Assert.Contains(entity.GetForeignKeys(), foreignKey =>
            foreignKey.PrincipalEntityType.ClrType == typeof(User) &&
            foreignKey.DeleteBehavior == DeleteBehavior.Restrict);
    }

    [Fact]
    public async Task Opportunity_interaction_persists_after_reload_and_is_append_only()
    {
        var options = new DbContextOptionsBuilder<CrmDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options;
        var user = new User
        {
            Name = "Vendedor de teste",
            Email = "sales-interaction@example.test",
            PasswordHash = "not-used",
            Department = "VENDAS"
        };
        var client = new Client
        {
            CompanyName = "Cliente de teste",
            ContactName = "Contato",
            ContactEmail = "interaction@example.test",
            ContactPhone = "+595 991 123456",
            Instagram = "@cliente",
            Website = "https://example.test",
            SupplierType = SupplierType.Distributor,
            ResponsibleUserId = user.Id
        };
        var opportunity = new Opportunity
        {
            ClientId = client.Id,
            ResponsibleUserId = user.Id,
            Title = "Contato comercial",
            Stage = OpportunityStage.Outreach
        };
        var interaction = new OpportunityInteraction
        {
            OpportunityId = opportunity.Id,
            UserId = user.Id,
            Channel = OpportunityContactChannel.WhatsApp,
            StageAtMoment = OpportunityStage.Outreach,
            FeedbackText = "Mensagem enviada; aguardando retorno.",
            CreatedAt = DateTimeOffset.UtcNow
        };

        await using (var initial = new CrmDbContext(options))
        {
            initial.Users.Add(user);
            initial.Clients.Add(client);
            initial.Opportunities.Add(opportunity);
            initial.OpportunityInteractions.Add(interaction);
            await initial.SaveChangesAsync();
        }

        await using (var reloaded = new CrmDbContext(options))
        {
            var persisted = await reloaded.OpportunityInteractions.AsNoTracking()
                .Include(item => item.User)
                .SingleAsync();
            Assert.Equal(OpportunityContactChannel.WhatsApp, persisted.Channel);
            Assert.Equal(OpportunityStage.Outreach, persisted.StageAtMoment);
            Assert.Equal("Mensagem enviada; aguardando retorno.", persisted.FeedbackText);
            Assert.Equal(user.Name, persisted.User!.Name);
        }

        await using (var changed = new CrmDbContext(options))
        {
            var persisted = await changed.OpportunityInteractions.SingleAsync();
            persisted.FeedbackText = "texto alterado";
            await Assert.ThrowsAsync<InvalidOperationException>(() => changed.SaveChangesAsync());
        }

        await using (var deleted = new CrmDbContext(options))
        {
            var persisted = await deleted.OpportunityInteractions.SingleAsync();
            deleted.OpportunityInteractions.Remove(persisted);
            await Assert.ThrowsAsync<InvalidOperationException>(() => deleted.SaveChangesAsync());
        }
    }
}

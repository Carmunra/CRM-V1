using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Renaissance.Api.Catalog;
using Renaissance.Api.Documents;
using Renaissance.Api.Logistics;
using Renaissance.Api.Proposals;
using Renaissance.Api.Reports;
using Renaissance.Api.Scripts;
using Renaissance.Api.Tasks;

namespace Renaissance.Api.Data;

public sealed class CrmDbContext(DbContextOptions<CrmDbContext> options) : DbContext(options)
{
    public DbSet<User> Users => Set<User>();
    public DbSet<CompanySettings> CompanySettings => Set<CompanySettings>();
    public DbSet<AuditLog> AuditLogs => Set<AuditLog>();
    public DbSet<Client> Clients => Set<Client>();
    public DbSet<ClientInteraction> ClientInteractions => Set<ClientInteraction>();
    public DbSet<Opportunity> Opportunities => Set<Opportunity>();
    public DbSet<OpportunityStageEvent> OpportunityStageEvents => Set<OpportunityStageEvent>();
    public DbSet<OpportunityInteraction> OpportunityInteractions => Set<OpportunityInteraction>();
    public DbSet<CatalogProduct> CatalogProducts => Set<CatalogProduct>();
    public DbSet<Proposal> Proposals => Set<Proposal>();
    public DbSet<ProposalVersion> ProposalVersions => Set<ProposalVersion>();
    public DbSet<ProposalTrackingEvent> ProposalTrackingEvents => Set<ProposalTrackingEvent>();
    public DbSet<DataProtectionKeyRecord> DataProtectionKeys => Set<DataProtectionKeyRecord>();
    public DbSet<SalesReward> SalesRewards => Set<SalesReward>();
    public DbSet<WhatsAppSettings> WhatsAppSettings => Set<WhatsAppSettings>();
    public DbSet<SalesOrder> SalesOrders => Set<SalesOrder>();
    public DbSet<WarehouseStockLot> WarehouseStockLots => Set<WarehouseStockLot>();
    public DbSet<StockMovement> StockMovements => Set<StockMovement>();
    public DbSet<StandardLeadTime> StandardLeadTimes => Set<StandardLeadTime>();
    public DbSet<LogisticsQuoteRequest> LogisticsQuoteRequests => Set<LogisticsQuoteRequest>();
    public DbSet<LogisticsOrder> LogisticsOrders => Set<LogisticsOrder>();
    public DbSet<LogisticsOrderReservation> LogisticsOrderReservations => Set<LogisticsOrderReservation>();
    public DbSet<LogisticsIncident> LogisticsIncidents => Set<LogisticsIncident>();
    public DbSet<SalesScript> SalesScripts => Set<SalesScript>();
    public DbSet<SellerSettings> SellerSettings => Set<SellerSettings>();
    public DbSet<CommercialReport> CommercialReports => Set<CommercialReport>();
    public DbSet<CommercialReportRevision> CommercialReportRevisions => Set<CommercialReportRevision>();
    public DbSet<CommercialDocument> CommercialDocuments => Set<CommercialDocument>();

    public override int SaveChanges(bool acceptAllChangesOnSuccess)
    {
        EnsureAppendOnlyCollections();
        return base.SaveChanges(acceptAllChangesOnSuccess);
    }

    public override Task<int> SaveChangesAsync(
        bool acceptAllChangesOnSuccess,
        CancellationToken cancellationToken = default)
    {
        EnsureAppendOnlyCollections();
        return base.SaveChangesAsync(acceptAllChangesOnSuccess, cancellationToken);
    }

    private void EnsureAppendOnlyCollections()
    {
        if (ChangeTracker.Entries<AuditLog>().Any(entry =>
                entry.State is EntityState.Modified or EntityState.Deleted))
            throw new InvalidOperationException("Audit logs are append-only and cannot be changed or deleted.");

        if (ChangeTracker.Entries<OpportunityStageEvent>().Any(entry =>
                entry.State is EntityState.Modified or EntityState.Deleted))
            throw new InvalidOperationException("Opportunity stage events are append-only and cannot be changed or deleted.");

        if (ChangeTracker.Entries<OpportunityInteraction>().Any(entry =>
                entry.State is EntityState.Modified or EntityState.Deleted))
            throw new InvalidOperationException("Opportunity interactions are append-only and cannot be changed or deleted.");

        if (ChangeTracker.Entries<ProposalVersion>().Any(entry =>
                entry.State is EntityState.Modified or EntityState.Deleted))
            throw new InvalidOperationException("Proposal versions are append-only and cannot be changed or deleted.");

        if (ChangeTracker.Entries<ProposalTrackingEvent>().Any(entry =>
                entry.State is EntityState.Modified or EntityState.Deleted))
            throw new InvalidOperationException("Proposal tracking events are append-only and cannot be changed or deleted.");

        if (ChangeTracker.Entries<ClientInteraction>().Any(entry =>
                entry.State is EntityState.Modified or EntityState.Deleted))
            throw new InvalidOperationException("Client interactions are append-only and cannot be changed or deleted.");

        if (ChangeTracker.Entries<StockMovement>().Any(entry =>
                entry.State is EntityState.Modified or EntityState.Deleted))
            throw new InvalidOperationException("Stock movements are append-only and cannot be changed or deleted.");

        if (ChangeTracker.Entries<CommercialReportRevision>().Any(entry =>
                entry.State is EntityState.Modified or EntityState.Deleted))
            throw new InvalidOperationException("Report revisions are append-only and cannot be changed or deleted.");
    }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.HasDefaultSchema("core");

        modelBuilder.Entity<User>(entity =>
        {
            entity.ToTable("usuarios");
            entity.HasKey(user => user.Id);
            entity.HasIndex(user => user.Email).IsUnique();
            entity.Property(user => user.Id).HasColumnName("id");
            entity.Property(user => user.Name).HasColumnName("nome").HasMaxLength(160).IsRequired();
            entity.Property(user => user.Email).HasColumnName("email").HasMaxLength(254).IsRequired();
            entity.Property(user => user.PasswordHash).HasColumnName("senha_hash").IsRequired();
            entity.Property(user => user.Department).HasColumnName("departamento").HasMaxLength(30).IsRequired();
            entity.Property(user => user.Profile).HasColumnName("perfil").HasMaxLength(30).IsRequired()
                .HasDefaultValue("COMERCIAL");
            entity.Property(user => user.IsActive).HasColumnName("ativo");
            entity.Property(user => user.IsGlobalMaster).HasColumnName("master_global").HasDefaultValue(false);
            entity.Property(user => user.SecurityStamp).HasColumnName("carimbo_seguranca").HasMaxLength(64).IsRequired();
            entity.Property(user => user.FailedLoginCount).HasColumnName("tentativas_login_falhas").HasDefaultValue(0);
            entity.Property(user => user.LockoutEnd).HasColumnName("bloqueado_ate");
            entity.Property(user => user.CreatedAt).HasColumnName("criado_em");
            entity.HasIndex(user => user.IsGlobalMaster)
                .IsUnique()
                .HasFilter("master_global = TRUE")
                .HasDatabaseName("ux_usuarios_master_global");
        });

        modelBuilder.Entity<DataProtectionKeyRecord>(entity =>
        {
            entity.ToTable("chaves_protecao_dados");
            entity.HasKey(key => key.Id);
            entity.Property(key => key.Id).HasColumnName("id");
            entity.Property(key => key.FriendlyName).HasColumnName("nome").HasMaxLength(200).IsRequired();
            entity.Property(key => key.Xml).HasColumnName("xml").IsRequired();
            entity.Property(key => key.CreatedAt).HasColumnName("criado_em");
        });

        modelBuilder.Entity<CompanySettings>(entity =>
        {
            entity.ToTable("configuracoes_empresa");
            entity.HasKey(settings => settings.Id);
            entity.Property(settings => settings.Id).HasColumnName("id");
            entity.Property(settings => settings.LegalName).HasColumnName("razao_social").HasMaxLength(200).IsRequired();
            entity.Property(settings => settings.TradeName).HasColumnName("nome_fantasia").HasMaxLength(200);
            entity.Property(settings => settings.TaxId).HasColumnName("cnpj").HasMaxLength(40);
            entity.Property(settings => settings.StateRegistration).HasColumnName("inscricao_estadual").HasMaxLength(40);
            entity.Property(settings => settings.Address).HasColumnName("endereco_completo").HasMaxLength(500);
            entity.Property(settings => settings.Phone).HasColumnName("telefone").HasMaxLength(40);
            entity.Property(settings => settings.ContactEmail).HasColumnName("email_contato").HasMaxLength(254);
            entity.Property(settings => settings.InternationalBankDetails).HasColumnName("dados_bancarios_internacionais").HasMaxLength(1000);
            entity.Property(settings => settings.LogoUrl).HasColumnName("logo_url").HasMaxLength(1000);
        });

        modelBuilder.Entity<AuditLog>(entity =>
        {
            entity.ToTable("logs_auditoria");
            entity.HasKey(log => log.Id);
            entity.Property(log => log.Id).HasColumnName("id");
            entity.Property(log => log.UserId).HasColumnName("usuario_id");
            entity.Property(log => log.Entity).HasColumnName("entidade").HasMaxLength(120).IsRequired();
            entity.Property(log => log.EntityId).HasColumnName("entidade_id");
            entity.Property(log => log.Action).HasColumnName("acao").HasMaxLength(80).IsRequired();
            entity.Property(log => log.PreviousData)
                .HasColumnName("dados_anteriores")
                .HasColumnType("jsonb")
                .HasConversion(value => value!.RootElement.GetRawText(), value => JsonDocument.Parse(value));
            entity.Property(log => log.NewData)
                .HasColumnName("dados_novos")
                .HasColumnType("jsonb")
                .HasConversion(value => value!.RootElement.GetRawText(), value => JsonDocument.Parse(value));
            entity.Property(log => log.CreatedAt).HasColumnName("criado_em");
            entity.HasOne(log => log.User)
                .WithMany()
                .HasForeignKey(log => log.UserId)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasIndex(log => new { log.Entity, log.EntityId, log.CreatedAt });
        });

        modelBuilder.Entity<Client>(entity =>
        {
            entity.ToTable("clientes", "comercial", table =>
            {
                table.HasCheckConstraint("ck_clientes_seguidores_instagram_nonnegative", "seguidores_instagram >= 0");
                table.HasCheckConstraint("ck_clientes_tipo_fornecedor", "tipo_fornecedor IS NULL OR tipo_fornecedor IN ('Clinic', 'Pharmacy', 'Wholesaler', 'Distributor', 'Reseller')");
                table.HasCheckConstraint("ck_clientes_status", "status IN ('Lead', 'Customer', 'Paused', 'Inactive')");
                table.HasCheckConstraint("ck_clientes_prioridade", "prioridade IN ('A', 'B', 'C', 'D', 'E')");
                table.HasCheckConstraint("ck_clientes_nivel_conta", "nivel_conta IS NULL OR nivel_conta IN ('Key', 'Medium', 'Unknown')");
            });
            entity.HasKey(client => client.Id);
            entity.Property(client => client.Id).HasColumnName("id");
            entity.Property(client => client.CompanyName).HasColumnName("nome_empresa").HasMaxLength(200).IsRequired();
            entity.Property(client => client.Country).HasColumnName("pais").HasMaxLength(100);
            entity.Property(client => client.TaxId).HasColumnName("tax_id").HasMaxLength(80);
            entity.Property(client => client.BillingAddress).HasColumnName("endereco_faturamento").HasMaxLength(500);
            entity.Property(client => client.ShippingAddress).HasColumnName("endereco_entrega_padrao").HasMaxLength(500);
            entity.Property(client => client.ContactName).HasColumnName("contato_nome").HasMaxLength(160);
            entity.Property(client => client.ContactEmail).HasColumnName("contato_email").HasMaxLength(254);
            entity.Property(client => client.ContactPhone).HasColumnName("contato_telefone").HasMaxLength(40).IsRequired();
            entity.Property(client => client.Instagram).HasColumnName("instagram").HasMaxLength(500);
            entity.Property(client => client.Website).HasColumnName("site").HasMaxLength(1000);
            entity.Property(client => client.InstagramFollowers).HasColumnName("seguidores_instagram");
            entity.Property(client => client.InstagramFollowersUpdatedAt).HasColumnName("seguidores_atualizado_em");
            entity.Property(client => client.SupplierType).HasColumnName("tipo_fornecedor").HasConversion<string>().HasMaxLength(30);
            entity.Property(client => client.Status).HasColumnName("status").HasConversion<string>().HasMaxLength(20).IsRequired()
                .HasDefaultValue(ClientStatus.Lead);
            entity.Property(client => client.Priority).HasColumnName("prioridade").HasMaxLength(1).IsRequired()
                .HasDefaultValue("C");
            entity.Property(client => client.AccountTier).HasColumnName("nivel_conta").HasConversion<string>().HasMaxLength(20);
            entity.Property(client => client.ProductsWorked).HasColumnName("produtos_trabalhados").HasMaxLength(1000);
            entity.Property(client => client.OfferedProducts).HasColumnName("produtos_ofertados").HasMaxLength(1000);
            entity.Property(client => client.Notes).HasColumnName("observacoes").HasMaxLength(4000);
            entity.Property(client => client.NextAction).HasColumnName("proxima_acao").HasMaxLength(500);
            entity.Property(client => client.NextContactDate).HasColumnName("data_proximo_contato");
            entity.Property(client => client.ArchivedAt).HasColumnName("arquivado_em");
            entity.Property(client => client.ResponsibleUserId).HasColumnName("vendedor_responsavel_id");
            entity.Property(client => client.CreatedAt).HasColumnName("criado_em");
            entity.Property(client => client.UpdatedAt).HasColumnName("atualizado_em");
            entity.HasOne(client => client.ResponsibleUser)
                .WithMany()
                .HasForeignKey(client => client.ResponsibleUserId)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasIndex(client => client.ResponsibleUserId);
            entity.HasIndex(client => client.Status);
            entity.HasIndex(client => client.CompanyName);
            entity.HasIndex(client => client.ArchivedAt);
        });

        modelBuilder.Entity<ClientInteraction>(entity =>
        {
            entity.ToTable("cliente_interacoes", "comercial", table =>
            {
                table.HasCheckConstraint("ck_cliente_interacoes_canal",
                    "canal IN ('Email', 'Phone', 'WhatsApp', 'LinkedIn', 'Meeting', 'Other')");
                table.HasCheckConstraint("ck_cliente_interacoes_texto", "length(trim(texto)) > 0");
            });
            entity.HasKey(interaction => interaction.Id);
            entity.Property(interaction => interaction.Id).HasColumnName("id");
            entity.Property(interaction => interaction.ClientId).HasColumnName("cliente_id");
            entity.Property(interaction => interaction.UserId).HasColumnName("usuario_id");
            entity.Property(interaction => interaction.Channel).HasColumnName("canal")
                .HasConversion<string>().HasMaxLength(30).IsRequired();
            entity.Property(interaction => interaction.ContactDate).HasColumnName("data_contato");
            entity.Property(interaction => interaction.Notes).HasColumnName("texto").HasMaxLength(4000).IsRequired();
            entity.Property(interaction => interaction.CreatedAt).HasColumnName("criado_em");
            entity.HasOne(interaction => interaction.Client)
                .WithMany()
                .HasForeignKey(interaction => interaction.ClientId)
                .OnDelete(DeleteBehavior.Cascade);
            entity.HasOne(interaction => interaction.User)
                .WithMany()
                .HasForeignKey(interaction => interaction.UserId)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasIndex(interaction => new { interaction.ClientId, interaction.ContactDate, interaction.CreatedAt });
        });


        modelBuilder.Entity<OpportunityStageEvent>(entity =>
        {
            entity.ToTable("oportunidade_etapas", "comercial", table =>
            {
                table.HasCheckConstraint("ck_oportunidade_etapas_action",
                    "acao IN ('StageChanged', 'Paused', 'Resumed', 'Closed')");
                table.HasCheckConstraint("ck_oportunidade_etapas_paused_data",
                    "acao <> 'Paused' OR (follow_up_date IS NOT NULL AND feedback IS NOT NULL AND length(trim(feedback)) > 0)");
                table.HasCheckConstraint("ck_oportunidade_etapas_closed_data",
                    "acao <> 'Closed' OR (motivo_encerramento IS NOT NULL AND length(trim(motivo_encerramento)) > 0 AND feedback IS NOT NULL AND length(trim(feedback)) > 0)");
            });
            entity.HasKey(stageEvent => stageEvent.Id);
            entity.Property(stageEvent => stageEvent.Id).HasColumnName("id");
            entity.Property(stageEvent => stageEvent.OpportunityId).HasColumnName("oportunidade_id");
            entity.Property(stageEvent => stageEvent.FromStage).HasColumnName("etapa_anterior")
                .HasConversion<string>().HasMaxLength(30);
            entity.Property(stageEvent => stageEvent.ToStage).HasColumnName("etapa_nova")
                .HasConversion<string>().HasMaxLength(30).IsRequired();
            entity.Property(stageEvent => stageEvent.Action).HasColumnName("acao").HasMaxLength(20)
                .IsRequired().HasDefaultValue("StageChanged");
            entity.Property(stageEvent => stageEvent.Feedback).HasColumnName("feedback").HasMaxLength(4000);
            entity.Property(stageEvent => stageEvent.FollowUpDate).HasColumnName("follow_up_date");
            entity.Property(stageEvent => stageEvent.ClosureReason).HasColumnName("motivo_encerramento").HasMaxLength(4000);
            entity.Property(stageEvent => stageEvent.UserId).HasColumnName("usuario_id");
            entity.Property(stageEvent => stageEvent.OccurredAt).HasColumnName("ocorrido_em");
            entity.HasOne(stageEvent => stageEvent.Opportunity)
                .WithMany()
                .HasForeignKey(stageEvent => stageEvent.OpportunityId)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne(stageEvent => stageEvent.User)
                .WithMany()
                .HasForeignKey(stageEvent => stageEvent.UserId)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasIndex(stageEvent => new { stageEvent.OpportunityId, stageEvent.OccurredAt });
        });

        modelBuilder.Entity<OpportunityInteraction>(entity =>
        {
            entity.ToTable("oportunidade_interacoes", "comercial", table =>
            {
                table.HasCheckConstraint("ck_oportunidade_interacoes_canal",
                    "canal_contato IN ('Email', 'Phone', 'WhatsApp', 'LinkedIn', 'Meeting', 'Other')");
                table.HasCheckConstraint("ck_oportunidade_interacoes_feedback",
                    "length(trim(feedback_texto)) > 0");
            });
            entity.HasKey(interaction => interaction.Id);
            entity.Property(interaction => interaction.Id).HasColumnName("id");
            entity.Property(interaction => interaction.OpportunityId).HasColumnName("oportunidade_id");
            entity.Property(interaction => interaction.UserId).HasColumnName("vendedor_id");
            entity.Property(interaction => interaction.Channel).HasColumnName("canal_contato")
                .HasConversion<string>().HasMaxLength(20).IsRequired();
            entity.Property(interaction => interaction.StageAtMoment).HasColumnName("etapa_no_momento")
                .HasConversion<string>().HasMaxLength(30).IsRequired();
            entity.Property(interaction => interaction.FeedbackText).HasColumnName("feedback_texto")
                .HasMaxLength(4000).IsRequired();
            entity.Property(interaction => interaction.CreatedAt).HasColumnName("criado_em");
            entity.HasOne(interaction => interaction.Opportunity)
                .WithMany()
                .HasForeignKey(interaction => interaction.OpportunityId)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne(interaction => interaction.User)
                .WithMany()
                .HasForeignKey(interaction => interaction.UserId)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasIndex(interaction => new
            {
                interaction.OpportunityId,
                interaction.CreatedAt,
                interaction.Id
            });
        });

        modelBuilder.Entity<Opportunity>(entity =>
        {
            entity.ToTable("oportunidades", "comercial", table =>
            {
                table.HasCheckConstraint("ck_oportunidades_etapa",
                    "etapa IN ('Prospecting', 'Outreach', 'Conversation', 'ProposalSent', 'Negotiation', 'Won', 'Paused', 'Closed')");
                table.HasCheckConstraint("ck_oportunidades_encerrada_motivo",
                    "etapa <> 'Closed' OR (motivo_encerramento IS NOT NULL AND length(trim(motivo_encerramento)) > 0)");
            });            entity.HasKey(opportunity => opportunity.Id);
            entity.Property(opportunity => opportunity.Id).HasColumnName("id");
            entity.Property(opportunity => opportunity.ClientId).HasColumnName("cliente_id");
            entity.Property(opportunity => opportunity.ResponsibleUserId).HasColumnName("vendedor_id");
            entity.Property(opportunity => opportunity.Title).HasColumnName("titulo").HasMaxLength(200).IsRequired();
            entity.Property(opportunity => opportunity.DestinationCountry).HasColumnName("pais_destino").HasMaxLength(100);
            entity.Property(opportunity => opportunity.FollowUpDate).HasColumnName("follow_up_date");
            entity.Property(opportunity => opportunity.ClosedReason).HasColumnName("motivo_encerramento").HasMaxLength(4000);
            entity.Property(opportunity => opportunity.Stage).HasColumnName("etapa")
                .HasConversion<string>().HasMaxLength(30).IsRequired().HasDefaultValue(OpportunityStage.Prospecting)
                .IsConcurrencyToken();
            entity.Property(opportunity => opportunity.CreatedAt).HasColumnName("criado_em");
            entity.Property(opportunity => opportunity.UpdatedAt).HasColumnName("atualizado_em");
            entity.HasOne(opportunity => opportunity.Client)
                .WithMany()
                .HasForeignKey(opportunity => opportunity.ClientId)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne(opportunity => opportunity.ResponsibleUser)
                .WithMany()
                .HasForeignKey(opportunity => opportunity.ResponsibleUserId)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasIndex(opportunity => opportunity.ClientId);
            entity.HasIndex(opportunity => opportunity.ResponsibleUserId);
            entity.HasIndex(opportunity => new { opportunity.Stage, opportunity.CreatedAt });
        });

        modelBuilder.Entity<CatalogProduct>(entity =>
        {
            entity.ToTable("catalogo_produtos", "comercial", table =>
            {
                table.HasCheckConstraint("ck_catalogo_produtos_preco_referencia", "preco_referencia > 0");
                table.HasCheckConstraint("ck_catalogo_produtos_preco_minimo", "preco_minimo > 0");
                table.HasCheckConstraint("ck_catalogo_produtos_piso_menor_ou_igual_referencia", "preco_minimo <= preco_referencia");
                table.HasCheckConstraint("ck_catalogo_produtos_primeira_oferta", "primeira_oferta IS NULL OR primeira_oferta > 0");
                table.HasCheckConstraint("ck_catalogo_produtos_segunda_oferta", "segunda_oferta IS NULL OR segunda_oferta > 0");
                table.HasCheckConstraint("ck_catalogo_produtos_oferta_especial", "oferta_especial IS NULL OR oferta_especial > 0");
                table.HasCheckConstraint("ck_catalogo_produtos_peso_liquido", "peso_liquido_unit_g IS NULL OR peso_liquido_unit_g > 0");
                table.HasCheckConstraint("ck_catalogo_produtos_unidades_caixa", "unidades_por_caixa IS NULL OR unidades_por_caixa > 0");
                table.HasCheckConstraint("ck_catalogo_produtos_caixa_comp", "caixa_comprimento_cm IS NULL OR caixa_comprimento_cm > 0");
                table.HasCheckConstraint("ck_catalogo_produtos_caixa_larg", "caixa_largura_cm IS NULL OR caixa_largura_cm > 0");
                table.HasCheckConstraint("ck_catalogo_produtos_caixa_alt", "caixa_altura_cm IS NULL OR caixa_altura_cm > 0");
                table.HasCheckConstraint("ck_catalogo_produtos_caixa_peso", "caixa_peso_bruto_kg IS NULL OR caixa_peso_bruto_kg > 0");
            });
            entity.HasKey(product => product.Id);
            entity.Property(product => product.Id).HasColumnName("id");
            entity.Property(product => product.Name).HasColumnName("nome").HasMaxLength(240).IsRequired();
            entity.Property(product => product.Presentation).HasColumnName("apresentacao").HasMaxLength(100);
            entity.Property(product => product.ReferencePrice).HasColumnName("preco_referencia").HasPrecision(18, 2);
            entity.Property(product => product.MinimumPrice).HasColumnName("preco_minimo").HasPrecision(18, 2);
            entity.Property(product => product.FirstOffer).HasColumnName("primeira_oferta").HasPrecision(18, 2);
            entity.Property(product => product.SecondOffer).HasColumnName("segunda_oferta").HasPrecision(18, 2);
            entity.Property(product => product.SpecialOffer).HasColumnName("oferta_especial").HasPrecision(18, 2);
            entity.Property(product => product.Sku).HasColumnName("sku").HasMaxLength(60);
            entity.Property(product => product.InternationalDescription).HasColumnName("descricao_internacional").HasMaxLength(400);
            entity.Property(product => product.Description).HasColumnName("descricao").HasMaxLength(1000);
            entity.Property(product => product.Note).HasColumnName("observacao").HasMaxLength(500);
            entity.Property(product => product.Category).HasColumnName("categoria").HasMaxLength(100);
            entity.Property(product => product.Ncm).HasColumnName("ncm").HasMaxLength(20);
            entity.Property(product => product.NetWeightGrams).HasColumnName("peso_liquido_unit_g").HasPrecision(12, 3);
            entity.Property(product => product.UnitsPerBox).HasColumnName("unidades_por_caixa");
            entity.Property(product => product.UnitLabel).HasColumnName("unidade_rotulo").HasMaxLength(40);
            entity.Property(product => product.ImageUrl).HasColumnName("imagem_url").HasMaxLength(1000);
            entity.Property(product => product.BoxLengthCm).HasColumnName("caixa_comprimento_cm").HasPrecision(10, 2);
            entity.Property(product => product.BoxWidthCm).HasColumnName("caixa_largura_cm").HasPrecision(10, 2);
            entity.Property(product => product.BoxHeightCm).HasColumnName("caixa_altura_cm").HasPrecision(10, 2);
            entity.Property(product => product.BoxGrossWeightKg).HasColumnName("caixa_peso_bruto_kg").HasPrecision(12, 3);
            entity.Property(product => product.SortOrder).HasColumnName("ordem_exibicao").HasDefaultValue(0);
            entity.Property(product => product.IsActive).HasColumnName("ativo").HasDefaultValue(true);
            entity.Property(product => product.CreatedAt).HasColumnName("criado_em");
            entity.Property(product => product.UpdatedAt).HasColumnName("atualizado_em");
            entity.HasIndex(product => product.Name);
            entity.HasIndex(product => product.Sku)
                .IsUnique()
                .HasFilter("sku IS NOT NULL")
                .HasDatabaseName("ux_catalogo_produtos_sku");
        });

        modelBuilder.Entity<Proposal>(entity =>
        {
            entity.ToTable("propostas", "comercial", table =>
            {
                table.HasCheckConstraint("ck_propostas_moeda_usd", "moeda = 'USD'");
                table.HasCheckConstraint("ck_propostas_desconto_nonnegative", "desconto_usd >= 0");
                table.HasCheckConstraint("ck_propostas_frete_nonnegative", "frete_usd >= 0");
                table.HasCheckConstraint("ck_propostas_idioma", "idioma IN ('PT', 'EN', 'ES')");
                table.HasCheckConstraint("ck_propostas_status_aprovacao", "status_aprovacao IN ('NotRequired', 'Pending', 'Approved', 'Rejected')");
            });
            entity.HasKey(proposal => proposal.Id);
            entity.Property(proposal => proposal.Id).HasColumnName("id");
            entity.Property(proposal => proposal.OpportunityId).HasColumnName("oportunidade_id");
            entity.Property(proposal => proposal.ResponsibleUserId).HasColumnName("vendedor_id");
            entity.Property(proposal => proposal.Currency).HasColumnName("moeda").HasMaxLength(3);
            entity.Property(proposal => proposal.Revision).HasColumnName("revisao").HasDefaultValue(1).IsConcurrencyToken();
            entity.Property(proposal => proposal.PendingApproval).HasColumnName("aprovacao_pendente").HasDefaultValue(false);
            entity.Property(proposal => proposal.ApprovalStatus).HasColumnName("status_aprovacao")
                .HasConversion<string>().HasMaxLength(20).IsRequired().HasDefaultValue(ProposalApprovalStatus.NotRequired);
            entity.Property(proposal => proposal.ApprovalDecidedByUserId).HasColumnName("aprovacao_decidida_por_id");
            entity.Property(proposal => proposal.ApprovalDecidedAt).HasColumnName("aprovacao_decidida_em");
            entity.Property(proposal => proposal.ApprovalNotes).HasColumnName("aprovacao_observacao").HasMaxLength(2000);
            entity.Property(proposal => proposal.DiscountAmount).HasColumnName("desconto_usd").HasPrecision(18, 2).HasDefaultValue(0m);
            entity.Property(proposal => proposal.FreightAmount).HasColumnName("frete_usd").HasPrecision(18, 2).HasDefaultValue(0m);
            entity.Property(proposal => proposal.ValidUntil).HasColumnName("validade_ate");
            entity.Property(proposal => proposal.CommercialTerms).HasColumnName("condicoes_comerciais").HasMaxLength(2000);
            entity.Property(proposal => proposal.Language).HasColumnName("idioma").HasMaxLength(2).IsRequired().HasDefaultValue("PT");
            entity.Property(proposal => proposal.CreatedAt).HasColumnName("criado_em");
            entity.Property(proposal => proposal.UpdatedAt).HasColumnName("atualizado_em");
            entity.HasOne<Opportunity>().WithMany().HasForeignKey(proposal => proposal.OpportunityId)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<User>().WithMany().HasForeignKey(proposal => proposal.ResponsibleUserId)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<User>().WithMany().HasForeignKey(proposal => proposal.ApprovalDecidedByUserId)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasMany(proposal => proposal.Items).WithOne().HasForeignKey(item => item.ProposalId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<ProposalItem>(entity =>
        {
            entity.ToTable("proposta_itens", "comercial", table =>
            {
                table.HasCheckConstraint("ck_proposta_itens_quantidade", "quantidade > 0");
                table.HasCheckConstraint("ck_proposta_itens_preco", "preco_unitario > 0");
                table.HasCheckConstraint("ck_proposta_itens_preco_minimo", "preco_minimo_avaliado IS NULL OR preco_minimo_avaliado > 0");
                table.HasCheckConstraint("ck_proposta_itens_catalogo_piso",
                    "(catalogo_produto_id IS NULL AND preco_minimo_avaliado IS NULL) OR (catalogo_produto_id IS NOT NULL AND preco_minimo_avaliado IS NOT NULL)");
            });
            entity.HasKey(item => item.Id);
            entity.Property(item => item.Id).HasColumnName("id");
            entity.Property(item => item.ProposalId).HasColumnName("proposta_id");
            entity.Property(item => item.CatalogProductId).HasColumnName("catalogo_produto_id");
            entity.Property(item => item.Description).HasColumnName("descricao").HasMaxLength(240);
            entity.Property(item => item.Quantity).HasColumnName("quantidade");
            entity.Property(item => item.UnitPrice).HasColumnName("preco_unitario").HasPrecision(18, 2);
            entity.Property(item => item.EvaluatedMinimumPrice).HasColumnName("preco_minimo_avaliado").HasPrecision(18, 2);
            entity.Property(item => item.Position).HasColumnName("posicao");
            entity.HasOne<CatalogProduct>().WithMany().HasForeignKey(item => item.CatalogProductId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<ProposalVersion>(entity =>
        {
            entity.ToTable("proposta_versoes", "comercial", table =>
            {
                table.HasCheckConstraint("ck_proposta_versoes_numero", "numero_versao > 0");
                table.HasCheckConstraint("ck_proposta_versoes_moeda", "moeda = 'USD'");
                table.HasCheckConstraint("ck_proposta_versoes_idioma", "idioma IN ('PT', 'EN', 'ES')");
                table.HasCheckConstraint("ck_proposta_versoes_subtotal", "subtotal > 0");
                table.HasCheckConstraint("ck_proposta_versoes_desconto", "desconto_usd >= 0");
                table.HasCheckConstraint("ck_proposta_versoes_frete", "frete_usd >= 0");
                table.HasCheckConstraint("ck_proposta_versoes_total", "total >= 0");
            });
            entity.HasKey(version => version.Id);
            entity.Property(version => version.Id).HasColumnName("id");
            entity.Property(version => version.ProposalId).HasColumnName("proposta_id");
            entity.Property(version => version.VersionNumber).HasColumnName("numero_versao");
            entity.Property(version => version.PublicCode).HasColumnName("codigo_publico").HasMaxLength(60).IsRequired();
            entity.Property(version => version.DraftRevision).HasColumnName("revisao_rascunho");
            entity.Property(version => version.IdempotencyKey).HasColumnName("chave_idempotencia").HasMaxLength(100);
            entity.Property(version => version.Currency).HasColumnName("moeda").HasMaxLength(3).IsRequired();
            entity.Property(version => version.Language).HasColumnName("idioma").HasMaxLength(2).IsRequired();
            entity.Property(version => version.Subtotal).HasColumnName("subtotal").HasPrecision(18, 2);
            entity.Property(version => version.DiscountAmount).HasColumnName("desconto_usd").HasPrecision(18, 2);
            entity.Property(version => version.FreightAmount).HasColumnName("frete_usd").HasPrecision(18, 2);
            entity.Property(version => version.Total).HasColumnName("total").HasPrecision(18, 2);
            entity.Property(version => version.SnapshotJson).HasColumnName("snapshot_json").HasColumnType("jsonb").IsRequired();
            entity.Property(version => version.IssuedByUserId).HasColumnName("emitida_por_id");
            entity.Property(version => version.IssuedAt).HasColumnName("emitida_em");
            entity.HasOne<Proposal>().WithMany().HasForeignKey(version => version.ProposalId)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<User>().WithMany().HasForeignKey(version => version.IssuedByUserId)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasIndex(version => new { version.ProposalId, version.VersionNumber })
                .IsUnique()
                .HasDatabaseName("ux_proposta_versoes_proposta_numero");
            entity.HasIndex(version => version.PublicCode)
                .IsUnique()
                .HasDatabaseName("ux_proposta_versoes_codigo_publico");
            entity.HasIndex(version => new { version.ProposalId, version.IdempotencyKey })
                .IsUnique()
                .HasFilter("chave_idempotencia IS NOT NULL")
                .HasDatabaseName("ux_proposta_versoes_idempotencia");
        });

        modelBuilder.Entity<ProposalTrackingEvent>(entity =>
        {
            entity.ToTable("proposta_eventos", "comercial", table =>
            {
                table.HasCheckConstraint("ck_proposta_eventos_tipo", "tipo_evento IN ('Sent', 'OutcomeRecorded')");
                table.HasCheckConstraint("ck_proposta_eventos_canal",
                    "canal_contato IS NULL OR canal_contato IN ('Email', 'Phone', 'WhatsApp', 'LinkedIn', 'Meeting', 'Other')");
                table.HasCheckConstraint("ck_proposta_eventos_resultado",
                    "resultado_comercial IS NULL OR resultado_comercial IN ('Pending', 'Accepted', 'Rejected')");
                table.HasCheckConstraint("ck_proposta_eventos_sent_data",
                    "tipo_evento <> 'Sent' OR (canal_contato IS NOT NULL AND enviado_em IS NOT NULL)");
                table.HasCheckConstraint("ck_proposta_eventos_outcome_data",
                    "tipo_evento <> 'OutcomeRecorded' OR resultado_comercial IS NOT NULL");
            });
            entity.HasKey(ev => ev.Id);
            entity.Property(ev => ev.Id).HasColumnName("id");
            entity.Property(ev => ev.ProposalVersionId).HasColumnName("proposta_versao_id");
            entity.Property(ev => ev.OpportunityId).HasColumnName("oportunidade_id");
            entity.Property(ev => ev.EventType).HasColumnName("tipo_evento").HasMaxLength(30).IsRequired();
            entity.Property(ev => ev.Channel).HasColumnName("canal_contato").HasConversion<string>().HasMaxLength(20);
            entity.Property(ev => ev.SentAt).HasColumnName("enviado_em");
            entity.Property(ev => ev.Outcome).HasColumnName("resultado_comercial").HasConversion<string>().HasMaxLength(20);
            entity.Property(ev => ev.Notes).HasColumnName("observacao").HasMaxLength(4000);
            entity.Property(ev => ev.UserId).HasColumnName("usuario_id");
            entity.Property(ev => ev.OccurredAt).HasColumnName("ocorrido_em");
            entity.HasOne<ProposalVersion>().WithMany().HasForeignKey(ev => ev.ProposalVersionId)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<Opportunity>().WithMany().HasForeignKey(ev => ev.OpportunityId)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<User>().WithMany().HasForeignKey(ev => ev.UserId)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasIndex(ev => new { ev.ProposalVersionId, ev.OccurredAt });
            entity.HasIndex(ev => new { ev.OpportunityId, ev.OccurredAt });
        });

        modelBuilder.Entity<SalesReward>(entity =>
        {
            entity.ToTable("recompensas_comerciais", "comercial", table =>
            {
                table.HasCheckConstraint("ck_recompensas_xp_positivo", "xp_necessario > 0");
            });
            entity.HasKey(reward => reward.Id);
            entity.Property(reward => reward.Id).HasColumnName("id");
            entity.Property(reward => reward.Title).HasColumnName("titulo").HasMaxLength(160).IsRequired();
            entity.Property(reward => reward.Description).HasColumnName("descricao").HasMaxLength(500);
            entity.Property(reward => reward.RequiredXp).HasColumnName("xp_necessario");
            entity.Property(reward => reward.IsActive).HasColumnName("ativo").HasDefaultValue(true);
            entity.Property(reward => reward.CreatedAt).HasColumnName("criado_em");
        });

        modelBuilder.Entity<WhatsAppSettings>(entity =>
        {
            entity.ToTable("configuracao_whatsapp", "core", table =>
            {
                table.HasCheckConstraint("ck_whatsapp_hora", "hora_resumo >= 0 AND hora_resumo <= 23");
                table.HasCheckConstraint("ck_whatsapp_minuto", "minuto_resumo >= 0 AND minuto_resumo <= 59");
            });
            entity.HasKey(cfg => cfg.Id);
            entity.Property(cfg => cfg.Id).HasColumnName("id");
            entity.Property(cfg => cfg.Enabled).HasColumnName("ativo").HasDefaultValue(true);
            entity.Property(cfg => cfg.TargetPhone).HasColumnName("telefone_destino").HasMaxLength(30);
            entity.Property(cfg => cfg.SendOnOrderCreated).HasColumnName("enviar_ao_gerar_pedido").HasDefaultValue(true);
            entity.Property(cfg => cfg.SendDailyDigest).HasColumnName("enviar_resumo_diario").HasDefaultValue(true);
            entity.Property(cfg => cfg.DailyDigestHour).HasColumnName("hora_resumo").HasDefaultValue(8);
            entity.Property(cfg => cfg.DailyDigestMinute).HasColumnName("minuto_resumo").HasDefaultValue(30);
            entity.Property(cfg => cfg.TimeZoneId).HasColumnName("fuso_horario").HasMaxLength(80).HasDefaultValue("America/Sao_Paulo").IsRequired();
            entity.Property(cfg => cfg.LastDigestSentDate).HasColumnName("ultimo_resumo_enviado_em");
            entity.Property(cfg => cfg.UpdatedAt).HasColumnName("atualizado_em");
        });

        modelBuilder.Entity<SalesOrder>(entity =>
        {
            entity.ToTable("pedidos", "comercial", table =>
            {
                table.HasCheckConstraint("ck_pedidos_total_nonnegative", "total >= 0");
                table.HasCheckConstraint("ck_pedidos_status_pagamento", "status_pagamento IN ('Pending', 'Confirmed')");
                table.HasCheckConstraint("ck_pedidos_valor_pago", "valor_pago_recebido IS NULL OR valor_pago_recebido > 0");
            });
            entity.HasKey(order => order.Id);
            entity.Property(order => order.Id).HasColumnName("id");
            entity.Property(order => order.OrderNumber).HasColumnName("numero_pedido").HasMaxLength(40).IsRequired();
            entity.Property(order => order.OpportunityId).HasColumnName("oportunidade_id");
            entity.Property(order => order.ProposalVersionId).HasColumnName("proposta_versao_id");
            entity.Property(order => order.ClientId).HasColumnName("cliente_id");
            entity.Property(order => order.ResponsibleUserId).HasColumnName("vendedor_id");
            entity.Property(order => order.Total).HasColumnName("total").HasPrecision(18, 2);
            entity.Property(order => order.Currency).HasColumnName("moeda").HasMaxLength(3).IsRequired();
            entity.Property(order => order.Notes).HasColumnName("observacoes").HasMaxLength(1000);
            entity.Property(order => order.WhatsAppSentAt).HasColumnName("whatsapp_enviado_em");
            entity.Property(order => order.WhatsAppStatus).HasColumnName("whatsapp_status").HasMaxLength(200);
            entity.Property(order => order.PaymentStatus).HasColumnName("status_pagamento")
                .HasConversion<string>().HasMaxLength(20).IsRequired().HasDefaultValue(SalesOrderPaymentStatus.Pending);
            entity.Property(order => order.PaymentConfirmedAt).HasColumnName("pagamento_confirmado_em");
            entity.Property(order => order.PaymentConfirmedByUserId).HasColumnName("pagamento_confirmado_por_id");
            entity.Property(order => order.PaymentReference).HasColumnName("referencia_pagamento").HasMaxLength(200);
            entity.Property(order => order.PaymentAmountReceived).HasColumnName("valor_pago_recebido").HasPrecision(18, 2);
            entity.Property(order => order.CreatedByUserId).HasColumnName("criado_por_id");
            entity.Property(order => order.CreatedAt).HasColumnName("criado_em");
            entity.HasIndex(order => order.OrderNumber).IsUnique().HasDatabaseName("ux_pedidos_numero");
            entity.HasOne<Opportunity>().WithMany().HasForeignKey(order => order.OpportunityId).OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<ProposalVersion>().WithMany().HasForeignKey(order => order.ProposalVersionId).OnDelete(DeleteBehavior.Restrict);
            entity.HasOne(order => order.Client).WithMany().HasForeignKey(order => order.ClientId).OnDelete(DeleteBehavior.Restrict);
            entity.HasOne(order => order.ResponsibleUser).WithMany().HasForeignKey(order => order.ResponsibleUserId).OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<User>().WithMany().HasForeignKey(order => order.CreatedByUserId).OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<User>().WithMany().HasForeignKey(order => order.PaymentConfirmedByUserId).OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<WarehouseStockLot>(entity =>
        {
            entity.ToTable("estoque_lotes", "logistica", table =>
            {
                table.HasCheckConstraint("ck_estoque_lotes_fisica", "quantidade_fisica >= 0");
                table.HasCheckConstraint("ck_estoque_lotes_reservada", "quantidade_reservada >= 0 AND quantidade_reservada <= quantidade_fisica");
                table.HasCheckConstraint("ck_estoque_lotes_lote", "length(trim(lote)) > 0");
            });
            entity.HasKey(lot => lot.Id);
            entity.Property(lot => lot.Id).HasColumnName("id");
            entity.Property(lot => lot.ProductId).HasColumnName("produto_id");
            entity.Property(lot => lot.LotNumber).HasColumnName("lote").HasMaxLength(80).IsRequired();
            entity.Property(lot => lot.ExpirationDate).HasColumnName("data_validade");
            entity.Property(lot => lot.PhysicalQuantity).HasColumnName("quantidade_fisica");
            entity.Property(lot => lot.ReservedQuantity).HasColumnName("quantidade_reservada").HasDefaultValue(0);
            entity.Property(lot => lot.Revision).HasColumnName("revisao").HasDefaultValue(1).IsConcurrencyToken();
            entity.Property(lot => lot.CreatedAt).HasColumnName("criado_em");
            entity.Property(lot => lot.UpdatedAt).HasColumnName("atualizado_em");
            entity.HasOne(lot => lot.Product).WithMany().HasForeignKey(lot => lot.ProductId).OnDelete(DeleteBehavior.Restrict);
            entity.HasIndex(lot => new { lot.ProductId, lot.LotNumber })
                .IsUnique()
                .HasDatabaseName("ux_estoque_lotes_produto_lote");
            entity.HasIndex(lot => new { lot.ProductId, lot.ExpirationDate });
        });

        modelBuilder.Entity<StockMovement>(entity =>
        {
            entity.ToTable("estoque_movimentacoes", "logistica", table =>
            {
                table.HasCheckConstraint("ck_estoque_movimentacoes_tipo",
                    "tipo IN ('Inbound', 'Outbound', 'Adjustment', 'Reservation', 'ReservationRelease', 'SeparationOutbound')");
                table.HasCheckConstraint("ck_estoque_movimentacoes_motivo", "length(trim(motivo)) > 0");
                table.HasCheckConstraint("ck_estoque_movimentacoes_qtd_anterior", "quantidade_anterior >= 0");
                table.HasCheckConstraint("ck_estoque_movimentacoes_qtd_nova", "quantidade_nova >= 0");
            });
            entity.HasKey(mv => mv.Id);
            entity.Property(mv => mv.Id).HasColumnName("id");
            entity.Property(mv => mv.LotId).HasColumnName("lote_id");
            entity.Property(mv => mv.ProductId).HasColumnName("produto_id");
            entity.Property(mv => mv.MovementType).HasColumnName("tipo").HasConversion<string>().HasMaxLength(30).IsRequired();
            entity.Property(mv => mv.QuantityDelta).HasColumnName("quantidade_delta");
            entity.Property(mv => mv.PreviousQuantity).HasColumnName("quantidade_anterior");
            entity.Property(mv => mv.NewQuantity).HasColumnName("quantidade_nova");
            entity.Property(mv => mv.Reason).HasColumnName("motivo").HasMaxLength(500).IsRequired();
            entity.Property(mv => mv.ExternalReference).HasColumnName("referencia_externa").HasMaxLength(120);
            entity.Property(mv => mv.UserId).HasColumnName("usuario_id");
            entity.Property(mv => mv.OccurredAt).HasColumnName("ocorrido_em");
            entity.HasOne(mv => mv.Lot).WithMany().HasForeignKey(mv => mv.LotId).OnDelete(DeleteBehavior.Restrict);
            entity.HasOne(mv => mv.Product).WithMany().HasForeignKey(mv => mv.ProductId).OnDelete(DeleteBehavior.Restrict);
            entity.HasOne(mv => mv.User).WithMany().HasForeignKey(mv => mv.UserId).OnDelete(DeleteBehavior.Restrict);
            entity.HasIndex(mv => new { mv.ProductId, mv.OccurredAt });
            entity.HasIndex(mv => new { mv.LotId, mv.OccurredAt });
        });

        modelBuilder.Entity<StandardLeadTime>(entity =>
        {
            entity.ToTable("prazos_padronizados", "logistica", table =>
            {
                table.HasCheckConstraint("ck_prazos_padronizados_pais", "length(pais_destino) = 2");
                table.HasCheckConstraint("ck_prazos_padronizados_modal", "modal IN ('Air', 'Sea', 'Road', 'Courier')");
                table.HasCheckConstraint("ck_prazos_padronizados_dias", "dias_uteis_estimados > 0");
            });
            entity.HasKey(lt => lt.Id);
            entity.Property(lt => lt.Id).HasColumnName("id");
            entity.Property(lt => lt.DestinationCountry).HasColumnName("pais_destino").HasMaxLength(2).IsRequired();
            entity.Property(lt => lt.Modal).HasColumnName("modal").HasConversion<string>().HasMaxLength(20).IsRequired();
            entity.Property(lt => lt.EstimatedBusinessDays).HasColumnName("dias_uteis_estimados");
            entity.Property(lt => lt.Notes).HasColumnName("observacoes").HasMaxLength(500);
            entity.Property(lt => lt.CreatedAt).HasColumnName("criado_em");
            entity.Property(lt => lt.UpdatedAt).HasColumnName("atualizado_em");
            entity.HasIndex(lt => new { lt.DestinationCountry, lt.Modal })
                .IsUnique()
                .HasDatabaseName("ux_prazos_padronizados_pais_modal");
        });

        modelBuilder.Entity<LogisticsQuoteRequest>(entity =>
        {
            entity.ToTable("cotacoes_prazo", "logistica", table =>
            {
                table.HasCheckConstraint("ck_cotacoes_prazo_pais", "length(pais_destino) = 2");
                table.HasCheckConstraint("ck_cotacoes_prazo_modal", "modal IN ('Air', 'Sea', 'Road', 'Courier')");
                table.HasCheckConstraint("ck_cotacoes_prazo_motivo", "motivo_gatilho IN ('OutOfStock', 'SpecialFreight', 'Both')");
                table.HasCheckConstraint("ck_cotacoes_prazo_status", "status IN ('Pending', 'Answered', 'Cancelled')");
                table.HasCheckConstraint("ck_cotacoes_prazo_dias", "prazo_estimado_dias IS NULL OR prazo_estimado_dias > 0");
                table.HasCheckConstraint("ck_cotacoes_prazo_frete", "frete_estimado_usd IS NULL OR frete_estimado_usd >= 0");
            });
            entity.HasKey(q => q.Id);
            entity.Property(q => q.Id).HasColumnName("id");
            entity.Property(q => q.ProposalId).HasColumnName("proposta_id");
            entity.Property(q => q.ProposalRevision).HasColumnName("proposta_revisao");
            entity.Property(q => q.OpportunityId).HasColumnName("oportunidade_id");
            entity.Property(q => q.ClientId).HasColumnName("cliente_id");
            entity.Property(q => q.RequestedByUserId).HasColumnName("solicitado_por_id");
            entity.Property(q => q.DestinationCountry).HasColumnName("pais_destino").HasMaxLength(2).IsRequired();
            entity.Property(q => q.Modal).HasColumnName("modal").HasConversion<string>().HasMaxLength(20).IsRequired();
            entity.Property(q => q.TriggerReason).HasColumnName("motivo_gatilho").HasConversion<string>().HasMaxLength(30).IsRequired();
            entity.Property(q => q.SellerNotes).HasColumnName("observacoes_vendedor").HasMaxLength(1000);
            entity.Property(q => q.ItemsSnapshotJson).HasColumnName("itens_snapshot_json").HasColumnType("jsonb").IsRequired();
            entity.Property(q => q.Status).HasColumnName("status").HasConversion<string>().HasMaxLength(20).IsRequired();
            entity.Property(q => q.EstimatedLeadTimeDays).HasColumnName("prazo_estimado_dias");
            entity.Property(q => q.EstimatedFreightUsd).HasColumnName("frete_estimado_usd").HasPrecision(18, 2);
            entity.Property(q => q.LogisticsNotes).HasColumnName("observacoes_logistica").HasMaxLength(1000);
            entity.Property(q => q.AnsweredByUserId).HasColumnName("respondido_por_id");
            entity.Property(q => q.AnsweredAt).HasColumnName("respondido_em");
            entity.Property(q => q.CreatedAt).HasColumnName("criado_em");
            entity.Property(q => q.UpdatedAt).HasColumnName("atualizado_em");
            entity.HasOne<Proposal>().WithMany().HasForeignKey(q => q.ProposalId).OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<Opportunity>().WithMany().HasForeignKey(q => q.OpportunityId).OnDelete(DeleteBehavior.Restrict);
            entity.HasOne(q => q.Client).WithMany().HasForeignKey(q => q.ClientId).OnDelete(DeleteBehavior.Restrict);
            entity.HasOne(q => q.RequestedByUser).WithMany().HasForeignKey(q => q.RequestedByUserId).OnDelete(DeleteBehavior.Restrict);
            entity.HasOne(q => q.AnsweredByUser).WithMany().HasForeignKey(q => q.AnsweredByUserId).OnDelete(DeleteBehavior.Restrict);
            entity.HasIndex(q => new { q.ProposalId, q.CreatedAt });
            entity.HasIndex(q => new { q.Status, q.CreatedAt });
            entity.HasIndex(q => q.ProposalId)
                .IsUnique()
                .HasFilter("status = 'Pending'")
                .HasDatabaseName("ux_cotacoes_prazo_proposta_pendente");
        });

        modelBuilder.Entity<LogisticsOrder>(entity =>
        {
            entity.ToTable("ordens_logisticas", "logistica", table =>
            {
                table.HasCheckConstraint("ck_ordens_logisticas_status",
                    "status IN ('AwaitingSeparation', 'InSeparation', 'Shipped', 'DeliveryIssue', 'Delivered')");
                table.HasCheckConstraint("ck_ordens_logisticas_modal",
                    "modal IS NULL OR modal IN ('Air', 'Sea', 'Road', 'Courier')");
            });
            entity.HasKey(o => o.Id);
            entity.Property(o => o.Id).HasColumnName("id");
            entity.Property(o => o.SalesOrderId).HasColumnName("pedido_id");
            entity.Property(o => o.OrderNumber).HasColumnName("numero_pedido").HasMaxLength(40).IsRequired();
            entity.Property(o => o.ClientId).HasColumnName("cliente_id");
            entity.Property(o => o.Status).HasColumnName("status").HasConversion<string>().HasMaxLength(30).IsRequired();
            entity.Property(o => o.DestinationCountry).HasColumnName("pais_destino").HasMaxLength(100);
            entity.Property(o => o.ShippingAddress).HasColumnName("endereco_entrega").HasMaxLength(500);
            entity.Property(o => o.ItemsSnapshotJson).HasColumnName("itens_snapshot_json").HasColumnType("jsonb").IsRequired();
            entity.Property(o => o.CarrierName).HasColumnName("transportadora_nome").HasMaxLength(160);
            entity.Property(o => o.TrackingCode).HasColumnName("codigo_rastreio_awb_bl").HasMaxLength(120);
            entity.Property(o => o.Modal).HasColumnName("modal").HasConversion<string>().HasMaxLength(20);
            entity.Property(o => o.SeparationStartedAt).HasColumnName("separacao_iniciada_em");
            entity.Property(o => o.SeparationStartedByUserId).HasColumnName("separacao_iniciada_por_id");
            entity.Property(o => o.ShippedAt).HasColumnName("data_expedicao");
            entity.Property(o => o.EstimatedDeliveryDate).HasColumnName("previsao_entrega");
            entity.Property(o => o.ShippedByUserId).HasColumnName("expedido_por_id");
            entity.Property(o => o.DeliveredDate).HasColumnName("data_entrega_real");
            entity.Property(o => o.PodReference).HasColumnName("comprovante_pod_referencia").HasMaxLength(500);
            entity.Property(o => o.DeliveredByUserId).HasColumnName("entregue_por_id");
            entity.Property(o => o.Revision).HasColumnName("revisao").HasDefaultValue(1).IsConcurrencyToken();
            entity.Property(o => o.CreatedAt).HasColumnName("criado_em");
            entity.Property(o => o.UpdatedAt).HasColumnName("atualizado_em");
            entity.HasIndex(o => o.SalesOrderId).IsUnique().HasDatabaseName("ux_ordens_logisticas_pedido");
            entity.HasIndex(o => new { o.Status, o.CreatedAt });
            entity.HasOne(o => o.SalesOrder).WithMany().HasForeignKey(o => o.SalesOrderId).OnDelete(DeleteBehavior.Restrict);
            entity.HasOne(o => o.Client).WithMany().HasForeignKey(o => o.ClientId).OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<User>().WithMany().HasForeignKey(o => o.SeparationStartedByUserId).OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<User>().WithMany().HasForeignKey(o => o.ShippedByUserId).OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<User>().WithMany().HasForeignKey(o => o.DeliveredByUserId).OnDelete(DeleteBehavior.Restrict);
            entity.HasMany(o => o.Reservations).WithOne().HasForeignKey(r => r.LogisticsOrderId).OnDelete(DeleteBehavior.Restrict);
            entity.HasMany(o => o.Incidents).WithOne().HasForeignKey(i => i.LogisticsOrderId).OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<LogisticsOrderReservation>(entity =>
        {
            entity.ToTable("ordem_reservas", "logistica", table =>
            {
                table.HasCheckConstraint("ck_ordem_reservas_qtd", "quantidade > 0");
            });
            entity.HasKey(r => r.Id);
            entity.Property(r => r.Id).HasColumnName("id");
            entity.Property(r => r.LogisticsOrderId).HasColumnName("ordem_logistica_id");
            entity.Property(r => r.ProductId).HasColumnName("produto_id");
            entity.Property(r => r.LotId).HasColumnName("lote_id");
            entity.Property(r => r.Quantity).HasColumnName("quantidade");
            entity.Property(r => r.IsDeducted).HasColumnName("baixada").HasDefaultValue(false);
            entity.Property(r => r.CreatedAt).HasColumnName("criado_em");
            entity.Property(r => r.DeductedAt).HasColumnName("baixada_em");
            entity.HasOne(r => r.Product).WithMany().HasForeignKey(r => r.ProductId).OnDelete(DeleteBehavior.Restrict);
            entity.HasOne(r => r.Lot).WithMany().HasForeignKey(r => r.LotId).OnDelete(DeleteBehavior.Restrict);
            entity.HasIndex(r => r.LogisticsOrderId);
            entity.HasIndex(r => r.LotId);
        });

        modelBuilder.Entity<LogisticsIncident>(entity =>
        {
            entity.ToTable("ocorrencias_logisticas", "logistica", table =>
            {
                table.HasCheckConstraint("ck_ocorrencias_logisticas_tipo",
                    "tipo IN ('CustomsHold', 'ShipmentDelay', 'Documentation', 'DamageOrLoss')");
                table.HasCheckConstraint("ck_ocorrencias_logisticas_desc", "length(trim(descricao)) > 0");
                table.HasCheckConstraint("ck_ocorrencias_logisticas_plano", "length(trim(plano_acao)) > 0");
            });
            entity.HasKey(i => i.Id);
            entity.Property(i => i.Id).HasColumnName("id");
            entity.Property(i => i.LogisticsOrderId).HasColumnName("ordem_logistica_id");
            entity.Property(i => i.Type).HasColumnName("tipo").HasConversion<string>().HasMaxLength(30).IsRequired();
            entity.Property(i => i.Description).HasColumnName("descricao").HasMaxLength(2000).IsRequired();
            entity.Property(i => i.ActionPlan).HasColumnName("plano_acao").HasMaxLength(2000).IsRequired();
            entity.Property(i => i.IsResolved).HasColumnName("resolvido").HasDefaultValue(false);
            entity.Property(i => i.ResolutionNotes).HasColumnName("resolucao_notas").HasMaxLength(2000);
            entity.Property(i => i.ResolvedByUserId).HasColumnName("resolvido_por_id");
            entity.Property(i => i.ResolvedAt).HasColumnName("resolvido_em");
            entity.Property(i => i.CreatedByUserId).HasColumnName("criado_por_id");
            entity.Property(i => i.CreatedAt).HasColumnName("criado_em");
            entity.HasOne(i => i.CreatedByUser).WithMany().HasForeignKey(i => i.CreatedByUserId).OnDelete(DeleteBehavior.Restrict);
            entity.HasOne(i => i.ResolvedByUser).WithMany().HasForeignKey(i => i.ResolvedByUserId).OnDelete(DeleteBehavior.Restrict);
            entity.HasIndex(i => new { i.LogisticsOrderId, i.IsResolved, i.CreatedAt });
        });

        modelBuilder.Entity<SalesScript>(entity =>
        {
            entity.ToTable("scripts_vendas", "comercial", table =>
            {
                table.HasCheckConstraint("ck_scripts_vendas_uso_nonnegative", "contador_uso >= 0");
            });
            entity.HasKey(s => s.Id);
            entity.Property(s => s.Id).HasColumnName("id");
            entity.Property(s => s.OwnerUserId).HasColumnName("usuario_id");
            entity.Property(s => s.Title).HasColumnName("titulo").HasMaxLength(160).IsRequired();
            entity.Property(s => s.Body).HasColumnName("conteudo").HasMaxLength(8000).IsRequired();
            entity.Property(s => s.Category).HasColumnName("categoria").HasMaxLength(60).IsRequired().HasDefaultValue("General");
            entity.Property(s => s.UsageCount).HasColumnName("contador_uso").HasDefaultValue(0);
            entity.Property(s => s.CreatedAt).HasColumnName("criado_em");
            entity.Property(s => s.UpdatedAt).HasColumnName("atualizado_em");
            entity.HasOne(s => s.OwnerUser).WithMany().HasForeignKey(s => s.OwnerUserId).OnDelete(DeleteBehavior.Restrict);
            entity.HasIndex(s => new { s.Category, s.UsageCount });
        });

        modelBuilder.Entity<SellerSettings>(entity =>
        {
            entity.ToTable("metas_vendedor", "core", table =>
            {
                table.HasCheckConstraint("ck_metas_vendedor_contatos_dia", "meta_novos_contatos_dia > 0");
                table.HasCheckConstraint("ck_metas_vendedor_horizonte", "horizonte_followup_dias >= 1 AND horizonte_followup_dias <= 90");
            });
            entity.HasKey(s => s.UserId);
            entity.Property(s => s.UserId).HasColumnName("usuario_id");
            entity.Property(s => s.DisplayName).HasColumnName("nome_exibicao").HasMaxLength(120);
            entity.Property(s => s.Department).HasColumnName("departamento_exibicao").HasMaxLength(80);
            entity.Property(s => s.DailyNewContactsTarget).HasColumnName("meta_novos_contatos_dia").HasDefaultValue(10);
            entity.Property(s => s.FollowUpHorizonDays).HasColumnName("horizonte_followup_dias").HasDefaultValue(7);
            entity.Property(s => s.CreatedAt).HasColumnName("criado_em");
            entity.Property(s => s.UpdatedAt).HasColumnName("atualizado_em");
            entity.HasOne(s => s.User).WithOne().HasForeignKey<SellerSettings>(s => s.UserId).OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<CommercialReport>(entity =>
        {
            entity.ToTable("relatorios", "comercial", table =>
            {
                table.HasCheckConstraint("ck_relatorios_tipo", "tipo IN ('Daily', 'Weekly', 'Tasks', 'Executive', 'Salesperson', 'Visit')");
            });
            entity.HasKey(r => r.Id);
            entity.Property(r => r.Id).HasColumnName("id");
            entity.Property(r => r.OwnerUserId).HasColumnName("usuario_id");
            entity.Property(r => r.Kind).HasColumnName("tipo").HasMaxLength(30).IsRequired();
            entity.Property(r => r.Title).HasColumnName("titulo").HasMaxLength(200).IsRequired();
            entity.Property(r => r.PreparedBy).HasColumnName("preparado_por").HasMaxLength(160);
            entity.Property(r => r.Department).HasColumnName("departamento").HasMaxLength(80);
            entity.Property(r => r.ReportDate).HasColumnName("data_relatorio");
            entity.Property(r => r.PeriodEnd).HasColumnName("periodo_fim");
            entity.Property(r => r.Content).HasColumnName("conteudo").IsRequired();
            entity.Property(r => r.ArchivedAt).HasColumnName("arquivado_em");
            entity.Property(r => r.CreatedAt).HasColumnName("criado_em");
            entity.Property(r => r.UpdatedAt).HasColumnName("atualizado_em");
            entity.HasOne(r => r.OwnerUser).WithMany().HasForeignKey(r => r.OwnerUserId).OnDelete(DeleteBehavior.Restrict);
            entity.HasMany(r => r.Revisions).WithOne().HasForeignKey(rev => rev.ReportId).OnDelete(DeleteBehavior.Restrict);
            entity.HasIndex(r => new { r.OwnerUserId, r.ReportDate });
        });

        modelBuilder.Entity<CommercialReportRevision>(entity =>
        {
            entity.ToTable("relatorio_revisoes", "comercial");
            entity.HasKey(rev => rev.Id);
            entity.Property(rev => rev.Id).HasColumnName("id");
            entity.Property(rev => rev.ReportId).HasColumnName("relatorio_id");
            entity.Property(rev => rev.OwnerUserId).HasColumnName("usuario_id");
            entity.Property(rev => rev.SavedAt).HasColumnName("salvo_em");
            entity.Property(rev => rev.Snapshot).HasColumnName("snapshot").IsRequired();
            entity.HasOne(rev => rev.OwnerUser).WithMany().HasForeignKey(rev => rev.OwnerUserId).OnDelete(DeleteBehavior.Restrict);
            entity.HasIndex(rev => new { rev.ReportId, rev.SavedAt });
        });

        modelBuilder.Entity<CommercialDocument>(entity =>
        {
            entity.ToTable("documentos", "comercial", table =>
            {
                table.HasCheckConstraint("ck_documentos_tamanho", "tamanho_bytes > 0 AND tamanho_bytes <= 5242880");
            });
            entity.HasKey(d => d.Id);
            entity.Property(d => d.Id).HasColumnName("id");
            entity.Property(d => d.OwnerUserId).HasColumnName("usuario_id");
            entity.Property(d => d.Title).HasColumnName("titulo").HasMaxLength(200).IsRequired();
            entity.Property(d => d.Description).HasColumnName("descricao").HasMaxLength(1000);
            entity.Property(d => d.Category).HasColumnName("categoria").HasMaxLength(60).IsRequired().HasDefaultValue("General");
            entity.Property(d => d.FileName).HasColumnName("nome_arquivo").HasMaxLength(200).IsRequired();
            entity.Property(d => d.MimeType).HasColumnName("mime_type").HasMaxLength(120).IsRequired();
            entity.Property(d => d.SizeBytes).HasColumnName("tamanho_bytes");
            entity.Property(d => d.Sha256).HasColumnName("sha256").HasMaxLength(64).IsRequired();
            entity.Property(d => d.ContentBytes).HasColumnName("conteudo_binario").IsRequired();
            entity.Property(d => d.ArchivedAt).HasColumnName("arquivado_em");
            entity.Property(d => d.CreatedAt).HasColumnName("criado_em");
            entity.Property(d => d.UpdatedAt).HasColumnName("atualizado_em");
            entity.HasOne(d => d.OwnerUser).WithMany().HasForeignKey(d => d.OwnerUserId).OnDelete(DeleteBehavior.Restrict);
            entity.HasIndex(d => new { d.Category, d.CreatedAt });
        });
    }
}

public sealed class User
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public required string Name { get; set; }
    public required string Email { get; set; }
    public required string PasswordHash { get; set; }
    public required string Department { get; set; }
    public string Profile { get; set; } = "COMERCIAL";
    public bool IsActive { get; set; } = true;
    public bool IsGlobalMaster { get; set; }
    public string SecurityStamp { get; set; } = Guid.NewGuid().ToString("N");
    public int FailedLoginCount { get; set; }
    public DateTimeOffset? LockoutEnd { get; set; }
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
}

public sealed class DataProtectionKeyRecord
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public required string FriendlyName { get; set; }
    public required string Xml { get; set; }
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
}

public sealed class CompanySettings
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public required string LegalName { get; set; }
    public string? TradeName { get; set; }
    public string? TaxId { get; set; }
    public string? StateRegistration { get; set; }
    public string? Address { get; set; }
    public string? Phone { get; set; }
    public string? ContactEmail { get; set; }
    public string? InternationalBankDetails { get; set; }
    public string? LogoUrl { get; set; }
}

public sealed class AuditLog
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid? UserId { get; set; }
    public User? User { get; set; }
    public required string Entity { get; set; }
    public Guid EntityId { get; set; }
    public required string Action { get; set; }
    public JsonDocument? PreviousData { get; set; }
    public JsonDocument? NewData { get; set; }
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
}

public enum SupplierType
{
    Clinic,
    Pharmacy,
    Wholesaler,
    Distributor,
    Reseller
}

public enum ClientStatus
{
    Lead,
    Customer,
    Paused,
    Inactive
}

public enum ClientAccountTier
{
    Unknown,
    Medium,
    Key
}

public sealed class Client
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public required string CompanyName { get; set; }
    public string? Country { get; set; }
    public string? TaxId { get; set; }
    public string? BillingAddress { get; set; }
    public string? ShippingAddress { get; set; }
    public string? ContactName { get; set; }
    public string? ContactEmail { get; set; }
    public required string ContactPhone { get; set; }
    public string? Instagram { get; set; }
    public string? Website { get; set; }
    public long InstagramFollowers { get; set; }
    public DateTimeOffset InstagramFollowersUpdatedAt { get; set; } = DateTimeOffset.UtcNow;
    public SupplierType? SupplierType { get; set; }
    public ClientStatus Status { get; set; } = ClientStatus.Lead;
    public string Priority { get; set; } = "C";
    public ClientAccountTier? AccountTier { get; set; }
    public string? ProductsWorked { get; set; }
    public string? OfferedProducts { get; set; }
    public string? Notes { get; set; }
    public string? NextAction { get; set; }
    public DateOnly? NextContactDate { get; set; }
    public DateTimeOffset? ArchivedAt { get; set; }
    public Guid ResponsibleUserId { get; set; }
    public User? ResponsibleUser { get; set; }
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
    public DateTimeOffset UpdatedAt { get; set; } = DateTimeOffset.UtcNow;
}

public sealed class ClientInteraction
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid ClientId { get; set; }
    public Client? Client { get; set; }
    public Guid UserId { get; set; }
    public User? User { get; set; }
    public OpportunityContactChannel Channel { get; set; }
    public DateOnly ContactDate { get; set; } = DateOnly.FromDateTime(DateTime.UtcNow);
    public required string Notes { get; set; }
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
}


public sealed class OpportunityStageEvent
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid OpportunityId { get; set; }
    public Opportunity? Opportunity { get; set; }
    public OpportunityStage? FromStage { get; set; }
    public required OpportunityStage ToStage { get; set; }
    public string Action { get; set; } = "StageChanged";
    public string? Feedback { get; set; }
    public DateOnly? FollowUpDate { get; set; }
    public string? ClosureReason { get; set; }
    public Guid UserId { get; set; }
    public User? User { get; set; }
    public DateTimeOffset OccurredAt { get; set; } = DateTimeOffset.UtcNow;
}

public enum OpportunityContactChannel
{
    Email,
    Phone,
    WhatsApp,
    LinkedIn,
    Meeting,
    Other
}

public sealed class OpportunityInteraction
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid OpportunityId { get; set; }
    public Opportunity? Opportunity { get; set; }
    public Guid UserId { get; set; }
    public User? User { get; set; }
    public OpportunityContactChannel Channel { get; set; }
    public OpportunityStage StageAtMoment { get; set; }
    public required string FeedbackText { get; set; }
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
}

public enum OpportunityStage
{
    Prospecting,
    Outreach,
    Conversation,
    ProposalSent,
    Negotiation,
    Won,
    Paused,
    Closed
}

public sealed class Opportunity
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid ClientId { get; set; }
    public Client? Client { get; set; }
    public Guid ResponsibleUserId { get; set; }
    public User? ResponsibleUser { get; set; }
    public required string Title { get; set; }
    public string? DestinationCountry { get; set; }
    public DateOnly? FollowUpDate { get; set; }
    public string? ClosedReason { get; set; }
    public OpportunityStage Stage { get; set; } = OpportunityStage.Prospecting;
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
    public DateTimeOffset UpdatedAt { get; set; } = DateTimeOffset.UtcNow;
}

public sealed class SalesReward
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public required string Title { get; set; }
    public string? Description { get; set; }
    public int RequiredXp { get; set; }
    public bool IsActive { get; set; } = true;
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
}

public sealed class WhatsAppSettings
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public bool Enabled { get; set; } = true;
    public string? TargetPhone { get; set; }
    public bool SendOnOrderCreated { get; set; } = true;
    public bool SendDailyDigest { get; set; } = true;
    public int DailyDigestHour { get; set; } = 8;
    public int DailyDigestMinute { get; set; } = 30;
    public string TimeZoneId { get; set; } = "America/Sao_Paulo";
    public DateOnly? LastDigestSentDate { get; set; }
    public DateTimeOffset UpdatedAt { get; set; } = DateTimeOffset.UtcNow;
}

public enum SalesOrderPaymentStatus
{
    Pending,
    Confirmed
}

public sealed class SalesOrder
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public required string OrderNumber { get; set; }
    public Guid OpportunityId { get; set; }
    public Guid ProposalVersionId { get; set; }
    public Guid ClientId { get; set; }
    public Client? Client { get; set; }
    public Guid ResponsibleUserId { get; set; }
    public User? ResponsibleUser { get; set; }
    public decimal Total { get; set; }
    public string Currency { get; set; } = "USD";
    public string? Notes { get; set; }
    public DateTimeOffset? WhatsAppSentAt { get; set; }
    public string? WhatsAppStatus { get; set; }
    public SalesOrderPaymentStatus PaymentStatus { get; set; } = SalesOrderPaymentStatus.Pending;
    public DateTimeOffset? PaymentConfirmedAt { get; set; }
    public Guid? PaymentConfirmedByUserId { get; set; }
    public string? PaymentReference { get; set; }
    public decimal? PaymentAmountReceived { get; set; }
    public Guid CreatedByUserId { get; set; }
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
}

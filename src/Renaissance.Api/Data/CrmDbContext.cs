using System.Text.Json;
using Microsoft.EntityFrameworkCore;

namespace Renaissance.Api.Data;

public sealed class CrmDbContext(DbContextOptions<CrmDbContext> options) : DbContext(options)
{
    public DbSet<User> Users => Set<User>();
    public DbSet<CompanySettings> CompanySettings => Set<CompanySettings>();
    public DbSet<AuditLog> AuditLogs => Set<AuditLog>();
    public DbSet<Client> Clients => Set<Client>();

    public override int SaveChanges(bool acceptAllChangesOnSuccess)
    {
        EnsureAuditLogsAppendOnly();
        return base.SaveChanges(acceptAllChangesOnSuccess);
    }

    public override Task<int> SaveChangesAsync(
        bool acceptAllChangesOnSuccess,
        CancellationToken cancellationToken = default)
    {
        EnsureAuditLogsAppendOnly();
        return base.SaveChangesAsync(acceptAllChangesOnSuccess, cancellationToken);
    }

    private void EnsureAuditLogsAppendOnly()
    {
        if (ChangeTracker.Entries<AuditLog>().Any(entry =>
                entry.State is EntityState.Modified or EntityState.Deleted))
        {
            throw new InvalidOperationException("Audit logs are append-only and cannot be changed or deleted.");
        }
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
            entity.Property(user => user.CreatedAt).HasColumnName("criado_em");
            entity.HasIndex(user => user.IsGlobalMaster)
                .IsUnique()
                .HasFilter("master_global = TRUE")
                .HasDatabaseName("ux_usuarios_master_global");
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
                table.HasCheckConstraint("ck_clientes_tipo_fornecedor", "tipo_fornecedor IN ('Clinic', 'Pharmacy', 'Wholesaler', 'Distributor', 'Reseller')");
                table.HasCheckConstraint("ck_clientes_status", "status IN ('Lead', 'Customer')");
            });
            entity.HasKey(client => client.Id);
            entity.Property(client => client.Id).HasColumnName("id");
            entity.Property(client => client.CompanyName).HasColumnName("nome_empresa").HasMaxLength(200).IsRequired();
            entity.Property(client => client.Country).HasColumnName("pais").HasMaxLength(100);
            entity.Property(client => client.TaxId).HasColumnName("tax_id").HasMaxLength(80);
            entity.Property(client => client.BillingAddress).HasColumnName("endereco_faturamento").HasMaxLength(500);
            entity.Property(client => client.ShippingAddress).HasColumnName("endereco_entrega_padrao").HasMaxLength(500);
            entity.Property(client => client.ContactName).HasColumnName("contato_nome").HasMaxLength(160).IsRequired();
            entity.Property(client => client.ContactEmail).HasColumnName("contato_email").HasMaxLength(254).IsRequired();
            entity.Property(client => client.ContactPhone).HasColumnName("contato_telefone").HasMaxLength(40).IsRequired();
            entity.Property(client => client.Instagram).HasColumnName("instagram").HasMaxLength(500).IsRequired();
            entity.Property(client => client.Website).HasColumnName("site").HasMaxLength(1000).IsRequired();
            entity.Property(client => client.InstagramFollowers).HasColumnName("seguidores_instagram");
            entity.Property(client => client.InstagramFollowersUpdatedAt).HasColumnName("seguidores_atualizado_em");
            entity.Property(client => client.SupplierType).HasColumnName("tipo_fornecedor").HasConversion<string>().HasMaxLength(30).IsRequired();
            entity.Property(client => client.Status).HasColumnName("status").HasConversion<string>().HasMaxLength(20).IsRequired()
                .HasDefaultValue(ClientStatus.Lead);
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
    Customer
}

public sealed class Client
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public required string CompanyName { get; set; }
    public string? Country { get; set; }
    public string? TaxId { get; set; }
    public string? BillingAddress { get; set; }
    public string? ShippingAddress { get; set; }
    public required string ContactName { get; set; }
    public required string ContactEmail { get; set; }
    public required string ContactPhone { get; set; }
    public required string Instagram { get; set; }
    public required string Website { get; set; }
    public long InstagramFollowers { get; set; }
    public DateTimeOffset InstagramFollowersUpdatedAt { get; set; } = DateTimeOffset.UtcNow;
    public SupplierType SupplierType { get; set; }
    public ClientStatus Status { get; set; } = ClientStatus.Lead;
    public Guid ResponsibleUserId { get; set; }
    public User? ResponsibleUser { get; set; }
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
    public DateTimeOffset UpdatedAt { get; set; } = DateTimeOffset.UtcNow;
}

using Microsoft.EntityFrameworkCore;
using mspdashboard.Core.Contracts;
using mspdashboard.Integrations.Entities;

namespace mspdashboard.Integrations.Data;

public class IntegrationsDbContext : DbContext {
    private readonly ITenantContext _tenantContext;

    public IntegrationsDbContext(
        DbContextOptions<IntegrationsDbContext> options,
        ITenantContext tenantContext)
        : base(options) {
        _tenantContext = tenantContext;
    }

    public DbSet<HaloPsaConnection> HaloPsaConnections => Set<HaloPsaConnection>();
    public DbSet<NinjaOneConnection> NinjaOneConnections => Set<NinjaOneConnection>();
    public DbSet<MicrosoftGraphConnection> MicrosoftGraphConnections => Set<MicrosoftGraphConnection>();
    public DbSet<HuntressConnection> HuntressConnections => Set<HuntressConnection>();
    public DbSet<ConnectWiseConnection> ConnectWiseConnections => Set<ConnectWiseConnection>();
    public DbSet<AutotaskConnection> AutotaskConnections => Set<AutotaskConnection>();
    public DbSet<ItGlueConnection> ItGlueConnections => Set<ItGlueConnection>();
    public DbSet<QuickBooksConnection> QuickBooksConnections => Set<QuickBooksConnection>();
    public DbSet<SyncedRecord> SyncedRecords => Set<SyncedRecord>();
    public DbSet<EstateClient> EstateClients => Set<EstateClient>();
    public DbSet<EstateClientSource> EstateClientSources => Set<EstateClientSource>();
    public DbSet<ClientGraphConnection> ClientGraphConnections => Set<ClientGraphConnection>();

    protected override void OnModelCreating(ModelBuilder modelBuilder) {
        base.OnModelCreating(modelBuilder);

        modelBuilder.Entity<HaloPsaConnection>(entity => {
            entity.ToTable("HaloPsaConnections");
            entity.HasKey(e => e.Id);
            entity.Property(e => e.InstanceUrl).HasMaxLength(500).IsRequired();
            entity.Property(e => e.ClientId).HasMaxLength(200).IsRequired();
            entity.Property(e => e.ClientSecretProtected).HasMaxLength(4000).IsRequired();
            entity.Property(e => e.LastCheckFailureCode).HasMaxLength(100);
            entity.Property(e => e.LastCheckMessage).HasMaxLength(1000);
            entity.Property(e => e.LastCheckLiveFact).HasMaxLength(500);
            entity.Property(e => e.LastSyncFailureCode).HasMaxLength(100);
            entity.Property(e => e.LastSyncMessage).HasMaxLength(1000);
            entity.Property(e => e.LastSyncCountsJson).HasMaxLength(2000);
            entity.HasIndex(e => e.TenantId).IsUnique();
            entity.HasQueryFilter(e =>
                !_tenantContext.TenantId.HasValue || e.TenantId == _tenantContext.TenantId);
        });

        ConfigureVendor<NinjaOneConnection>(modelBuilder, "NinjaOneConnections", entity => {
            entity.Property(e => e.InstanceUrl).HasMaxLength(500).IsRequired();
            entity.Property(e => e.ClientId).HasMaxLength(200).IsRequired();
            entity.Property(e => e.ClientSecretProtected).HasMaxLength(4000).IsRequired();
        });
        ConfigureVendor<MicrosoftGraphConnection>(modelBuilder, "MicrosoftGraphConnections", entity => {
            entity.Property(e => e.DirectoryTenantId).HasMaxLength(100).IsRequired();
            entity.Property(e => e.ClientId).HasMaxLength(200).IsRequired();
            entity.Property(e => e.ClientSecretProtected).HasMaxLength(4000).IsRequired();
        });
        ConfigureVendor<HuntressConnection>(modelBuilder, "HuntressConnections", entity => {
            entity.Property(e => e.ApiBaseUrl).HasMaxLength(500).IsRequired();
            entity.Property(e => e.ApiKey).HasMaxLength(200).IsRequired();
            entity.Property(e => e.ApiKeyProtected).HasMaxLength(4000);
            entity.Property(e => e.ApiSecretProtected).HasMaxLength(4000).IsRequired();
        });
        ConfigureVendor<ConnectWiseConnection>(modelBuilder, "ConnectWiseConnections", entity => {
            entity.Property(e => e.InstanceUrl).HasMaxLength(500).IsRequired();
            entity.Property(e => e.CompanyId).HasMaxLength(100).IsRequired();
            entity.Property(e => e.PublicKey).HasMaxLength(200).IsRequired();
            entity.Property(e => e.PrivateKeyProtected).HasMaxLength(4000).IsRequired();
            entity.Property(e => e.ClientIdProtected).HasMaxLength(4000).IsRequired();
        });
        ConfigureVendor<AutotaskConnection>(modelBuilder, "AutotaskConnections", entity => {
            entity.Property(e => e.Username).HasMaxLength(200).IsRequired();
            entity.Property(e => e.SecretProtected).HasMaxLength(4000).IsRequired();
            entity.Property(e => e.ApiIntegrationCodeProtected).HasMaxLength(4000).IsRequired();
            entity.Property(e => e.ZoneUrl).HasMaxLength(500);
        });
        ConfigureVendor<ItGlueConnection>(modelBuilder, "ItGlueConnections", entity => {
            entity.Property(e => e.ApiBaseUrl).HasMaxLength(500).IsRequired();
            entity.Property(e => e.ApiKeyProtected).HasMaxLength(4000).IsRequired();
        });
        ConfigureVendor<QuickBooksConnection>(modelBuilder, "QuickBooksConnections", entity => {
            entity.Property(e => e.ClientId).HasMaxLength(200).IsRequired();
            entity.Property(e => e.ClientSecretProtected).HasMaxLength(4000).IsRequired();
            entity.Property(e => e.Environment).HasMaxLength(20).IsRequired();
            entity.Property(e => e.RedirectUri).HasMaxLength(500);
            entity.Property(e => e.RealmId).HasMaxLength(50);
            entity.Property(e => e.RefreshTokenProtected).HasMaxLength(4000);
            entity.Property(e => e.AccessTokenProtected).HasMaxLength(4000);
            entity.Property(e => e.OauthNonce).HasMaxLength(100);
        });

        modelBuilder.Entity<SyncedRecord>(entity => {
            entity.ToTable("SyncedRecords");
            entity.HasKey(e => e.Id);
            entity.Property(e => e.Provider).HasMaxLength(40).IsRequired();
            entity.Property(e => e.ResourceType).HasMaxLength(40).IsRequired();
            entity.Property(e => e.ExternalId).HasMaxLength(200).IsRequired();
            entity.Property(e => e.DisplayName).HasMaxLength(300).IsRequired();
            entity.Property(e => e.PayloadJson).IsRequired();
            entity.HasIndex(e => new { e.TenantId, e.Provider, e.ResourceType, e.ExternalId }).IsUnique();
            entity.HasQueryFilter(e =>
                !_tenantContext.TenantId.HasValue || e.TenantId == _tenantContext.TenantId);
        });

        modelBuilder.Entity<EstateClient>(entity => {
            entity.ToTable("EstateClients");
            entity.HasKey(e => e.Id);
            entity.Property(e => e.DisplayName).HasMaxLength(300).IsRequired();
            entity.HasIndex(e => new { e.TenantId, e.DisplayName });
            entity.HasQueryFilter(e =>
                !_tenantContext.TenantId.HasValue || e.TenantId == _tenantContext.TenantId);
        });

        modelBuilder.Entity<ClientGraphConnection>(entity => {
            entity.ToTable("ClientGraphConnections");
            entity.HasKey(e => e.Id);
            entity.Property(e => e.DirectoryTenantId).HasMaxLength(100).IsRequired();
            entity.Property(e => e.ClientId).HasMaxLength(200).IsRequired();
            entity.Property(e => e.ClientSecretProtected).HasMaxLength(4000).IsRequired();
            entity.Property(e => e.LastCheckFailureCode).HasMaxLength(100);
            entity.Property(e => e.LastCheckMessage).HasMaxLength(1000);
            entity.Property(e => e.LastCheckLiveFact).HasMaxLength(500);
            entity.Property(e => e.LastSyncFailureCode).HasMaxLength(100);
            entity.Property(e => e.LastSyncMessage).HasMaxLength(1000);
            entity.Property(e => e.LastSyncCountsJson).HasMaxLength(2000);
            entity.Property(e => e.IntuneMessage).HasMaxLength(500);
            entity.HasIndex(e => new { e.TenantId, e.DirectoryTenantId }).IsUnique();
            entity.HasIndex(e => e.EstateClientId);
            entity.HasQueryFilter(e =>
                !_tenantContext.TenantId.HasValue || e.TenantId == _tenantContext.TenantId);
        });

        modelBuilder.Entity<EstateClientSource>(entity => {
            entity.ToTable("EstateClientSources");
            entity.HasKey(e => e.Id);
            entity.Property(e => e.Provider).HasMaxLength(40).IsRequired();
            entity.Property(e => e.ResourceType).HasMaxLength(40).IsRequired();
            entity.Property(e => e.ExternalId).HasMaxLength(200).IsRequired();
            entity.Property(e => e.DisplayName).HasMaxLength(300).IsRequired();
            entity.HasIndex(e => new { e.TenantId, e.Provider, e.ResourceType, e.ExternalId }).IsUnique();
            entity.HasIndex(e => e.ClientId);
            entity.HasQueryFilter(e =>
                !_tenantContext.TenantId.HasValue || e.TenantId == _tenantContext.TenantId);
        });
    }

    public override Task<int> SaveChangesAsync(CancellationToken cancellationToken = default) {
        SetAuditFields();
        return base.SaveChangesAsync(cancellationToken);
    }

    public override int SaveChanges() {
        SetAuditFields();
        return base.SaveChanges();
    }

    private void ConfigureVendor<TEntity>(
        ModelBuilder modelBuilder,
        string table,
        Action<Microsoft.EntityFrameworkCore.Metadata.Builders.EntityTypeBuilder<TEntity>> extra)
        where TEntity : VendorConnection {
        modelBuilder.Entity<TEntity>(entity => {
            entity.ToTable(table);
            entity.HasKey(e => e.Id);
            entity.Property(e => e.LastCheckFailureCode).HasMaxLength(100);
            entity.Property(e => e.LastCheckMessage).HasMaxLength(1000);
            entity.Property(e => e.LastCheckLiveFact).HasMaxLength(500);
            entity.Property(e => e.LastSyncFailureCode).HasMaxLength(100);
            entity.Property(e => e.LastSyncMessage).HasMaxLength(1000);
            entity.Property(e => e.LastSyncCountsJson).HasMaxLength(2000);
            entity.HasIndex(e => e.TenantId).IsUnique();
            entity.HasQueryFilter(e =>
                !_tenantContext.TenantId.HasValue || e.TenantId == _tenantContext.TenantId);
            extra(entity);
        });
    }

    private void SetAuditFields() {
        var entries = ChangeTracker.Entries<BaseEntity>();
        var now = DateTime.UtcNow;

        foreach (var entry in entries) {
            if (entry.State == EntityState.Added) {
                entry.Entity.CreatedAt = now;
                if (entry.Entity is BaseTenantEntity tenantEntity && _tenantContext.TenantId.HasValue) {
                    tenantEntity.TenantId = _tenantContext.TenantId.Value;
                }
            } else if (entry.State == EntityState.Modified) {
                entry.Entity.UpdatedAt = now;
            }
        }
    }
}

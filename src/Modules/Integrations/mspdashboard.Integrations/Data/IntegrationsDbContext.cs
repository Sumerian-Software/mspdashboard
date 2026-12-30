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
            entity.HasIndex(e => e.TenantId).IsUnique();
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

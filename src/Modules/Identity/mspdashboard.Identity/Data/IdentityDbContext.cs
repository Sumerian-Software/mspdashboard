using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using mspdashboard.Core.Contracts;
using mspdashboard.Identity.Entities;

namespace mspdashboard.Identity.Data;

public class IdentityDbContext : IdentityDbContext<ApplicationUser, IdentityRole<Guid>, Guid> {
    private readonly ITenantContext _tenantContext;

    public IdentityDbContext(DbContextOptions<IdentityDbContext> options, ITenantContext tenantContext)
        : base(options) {
        _tenantContext = tenantContext;
    }

    public DbSet<TenantSsoProvider> TenantSsoProviders => Set<TenantSsoProvider>();
    public DbSet<ApiKey> ApiKeys => Set<ApiKey>();

    protected override void OnModelCreating(ModelBuilder modelBuilder) {
        base.OnModelCreating(modelBuilder);

        modelBuilder.Entity<TenantSsoProvider>(entity => {
            entity.HasKey(e => e.Id);
            entity.Property(e => e.DisplayName).HasMaxLength(200).IsRequired();
            entity.Property(e => e.Authority).HasMaxLength(500).IsRequired();
            entity.Property(e => e.ClientId).HasMaxLength(200).IsRequired();
            entity.Property(e => e.ClientSecretProtected).HasMaxLength(2000).IsRequired();
            entity.Property(e => e.Scopes).HasMaxLength(500).IsRequired();
            entity.HasIndex(e => new { e.TenantId, e.DisplayName });
            entity.ToTable("TenantSsoProviders");
            entity.HasQueryFilter(e =>
                !_tenantContext.TenantId.HasValue || e.TenantId == _tenantContext.TenantId);
        });

        modelBuilder.Entity<ApiKey>(entity => {
            entity.ToTable("ApiKeys");
            entity.HasKey(e => e.Id);
            entity.Property(e => e.Name).HasMaxLength(100).IsRequired();
            entity.Property(e => e.Prefix).HasMaxLength(32).IsRequired();
            entity.Property(e => e.SecretHash).HasMaxLength(32).IsRequired();
            entity.HasIndex(e => e.Prefix).IsUnique();
            entity.HasIndex(e => new { e.TenantId, e.UserId });
            entity.HasOne<ApplicationUser>()
                .WithMany()
                .HasForeignKey(e => e.UserId)
                .OnDelete(DeleteBehavior.Cascade);
            entity.HasQueryFilter(e =>
                !_tenantContext.TenantId.HasValue || e.TenantId == _tenantContext.TenantId);
        });

        modelBuilder.Entity<ApplicationUser>(entity => {
            entity.Property(e => e.FirstName).HasMaxLength(100);
            entity.Property(e => e.LastName).HasMaxLength(100);
            entity.HasIndex(e => new { e.TenantId, e.NormalizedEmail });
            entity.HasQueryFilter(u =>
                !_tenantContext.TenantId.HasValue || u.TenantId == _tenantContext.TenantId);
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

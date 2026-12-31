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
    public DbSet<RbacRole> RbacRoles => Set<RbacRole>();
    public DbSet<RbacRolePermission> RbacRolePermissions => Set<RbacRolePermission>();
    public DbSet<RbacUserRoleAssignment> RbacUserRoleAssignments => Set<RbacUserRoleAssignment>();
    public DbSet<RbacAuditEvent> RbacAuditEvents => Set<RbacAuditEvent>();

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
                _tenantContext.TenantId.HasValue && e.TenantId == _tenantContext.TenantId);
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
                _tenantContext.TenantId.HasValue && e.TenantId == _tenantContext.TenantId);
        });

        modelBuilder.Entity<ApplicationUser>(entity => {
            entity.Property(e => e.FirstName).HasMaxLength(100);
            entity.Property(e => e.LastName).HasMaxLength(100);
            entity.HasIndex(e => new { e.TenantId, e.NormalizedEmail });
            // Cookie and JWT authentication load the user before claim-tenant resolution.
            // Keep this filter fail-open when tenant context is missing so Identity can
            // validate the session. Authenticated data APIs still fail closed without a tenant.
            entity.HasQueryFilter(u =>
                !_tenantContext.TenantId.HasValue || u.TenantId == _tenantContext.TenantId);
        });

        modelBuilder.Entity<RbacRole>(entity => {
            entity.ToTable("RbacRoles");
            entity.HasKey(e => e.Id);
            entity.Property(e => e.Name).HasMaxLength(100).IsRequired();
            entity.Property(e => e.Description).HasMaxLength(400);
            entity.Property(e => e.SystemKey).HasMaxLength(40);
            entity.HasIndex(e => new { e.TenantId, e.Name }).IsUnique();
            entity.HasIndex(e => new { e.TenantId, e.SystemKey })
                .IsUnique()
                .HasFilter("\"SystemKey\" IS NOT NULL");
            entity.HasQueryFilter(e =>
                _tenantContext.TenantId.HasValue && e.TenantId == _tenantContext.TenantId);
        });

        modelBuilder.Entity<RbacRolePermission>(entity => {
            entity.ToTable("RbacRolePermissions");
            entity.HasKey(e => new { e.RoleId, e.Permission });
            entity.Property(e => e.Permission).HasMaxLength(80).IsRequired();
            entity.HasOne(e => e.Role)
                .WithMany(r => r.Permissions)
                .HasForeignKey(e => e.RoleId)
                .OnDelete(DeleteBehavior.Cascade);
            entity.HasQueryFilter(e =>
                _tenantContext.TenantId.HasValue &&
                e.Role!.TenantId == _tenantContext.TenantId);
        });

        modelBuilder.Entity<RbacUserRoleAssignment>(entity => {
            entity.ToTable("RbacUserRoleAssignments");
            entity.HasKey(e => e.Id);
            entity.HasIndex(e => new { e.TenantId, e.UserId });
            entity.HasIndex(e => new { e.UserId, e.RoleId, e.ClientId }).IsUnique();
            entity.HasIndex(e => new { e.UserId, e.RoleId })
                .IsUnique()
                .HasFilter("\"ClientId\" IS NULL");
            entity.HasOne(e => e.Role)
                .WithMany(r => r.Assignments)
                .HasForeignKey(e => e.RoleId)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne(e => e.User)
                .WithMany()
                .HasForeignKey(e => e.UserId)
                .OnDelete(DeleteBehavior.Cascade);
            entity.HasQueryFilter(e =>
                _tenantContext.TenantId.HasValue && e.TenantId == _tenantContext.TenantId);
        });

        modelBuilder.Entity<RbacAuditEvent>(entity => {
            entity.ToTable("RbacAuditEvents");
            entity.HasKey(e => e.Id);
            entity.Property(e => e.ActorEmail).HasMaxLength(256);
            entity.Property(e => e.Action).HasMaxLength(80).IsRequired();
            entity.Property(e => e.TargetType).HasMaxLength(40).IsRequired();
            entity.Property(e => e.Detail).HasMaxLength(2000).IsRequired();
            entity.HasIndex(e => new { e.TenantId, e.CreatedAt });
            entity.HasQueryFilter(e =>
                _tenantContext.TenantId.HasValue && e.TenantId == _tenantContext.TenantId);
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

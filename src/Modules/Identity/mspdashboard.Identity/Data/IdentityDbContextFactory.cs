using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;
using mspdashboard.Core.Contracts;

namespace mspdashboard.Identity.Data;

public sealed class IdentityDbContextFactory : IDesignTimeDbContextFactory<IdentityDbContext> {
    public IdentityDbContext CreateDbContext(string[] args) {
        var options = new DbContextOptionsBuilder<IdentityDbContext>()
            .UseNpgsql(
                "Host=localhost;Database=mspdashboard;Username=postgres;Password=postgres",
                npgsql => {
                    npgsql.MigrationsAssembly(typeof(IdentityDbContext).Assembly.GetName().Name);
                    npgsql.MigrationsHistoryTable("__EFMigrationsHistoryIdentity");
                })
            .Options;

        return new IdentityDbContext(options, new DesignTimeTenantContext());
    }

    private sealed class DesignTimeTenantContext : ITenantContext {
        public Guid? TenantId => null;
        public string? Subdomain => null;
        public bool IsResolved => false;

        public void SetTenant(Guid tenantId, string subdomain) {
        }
    }
}

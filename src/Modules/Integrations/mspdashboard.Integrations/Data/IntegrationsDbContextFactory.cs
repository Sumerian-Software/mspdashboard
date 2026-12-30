using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;
using mspdashboard.Core.Contracts;

namespace mspdashboard.Integrations.Data;

public sealed class IntegrationsDbContextFactory : IDesignTimeDbContextFactory<IntegrationsDbContext> {
    public IntegrationsDbContext CreateDbContext(string[] args) {
        var options = new DbContextOptionsBuilder<IntegrationsDbContext>()
            .UseNpgsql(
                "Host=localhost;Database=mspdashboard;Username=postgres;Password=postgres",
                npgsql => {
                    npgsql.MigrationsAssembly(typeof(IntegrationsDbContext).Assembly.GetName().Name);
                    npgsql.MigrationsHistoryTable("__EFMigrationsHistoryIntegrations");
                })
            .Options;

        return new IntegrationsDbContext(options, new DesignTimeTenantContext());
    }

    private sealed class DesignTimeTenantContext : ITenantContext {
        public Guid? TenantId => null;
        public string? Subdomain => null;
        public bool IsResolved => false;

        public void SetTenant(Guid tenantId, string subdomain) {
        }
    }
}

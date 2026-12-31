using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Storage;
using mspdashboard.Core.Data;
using mspdashboard.Identity.Data;
using mspdashboard.Integrations.Data;

namespace mspdashboard.Host.Infrastructure;

public static class ModuleDatabaseInitializer {
    public static async Task EnsureSqliteTablesAsync(IServiceProvider services) {
        var core = services.GetRequiredService<ApplicationDbContext>();
        var identity = services.GetRequiredService<IdentityDbContext>();
        var integrations = services.GetRequiredService<IntegrationsDbContext>();

        await core.Database.EnsureCreatedAsync();
        if (!await IdentityTablesExistAsync(identity)) {
            var creator = identity.GetService<IRelationalDatabaseCreator>();
            await creator.CreateTablesAsync();
        }

        if (!await IntegrationsTablesExistAsync(integrations)) {
            var creator = integrations.GetService<IRelationalDatabaseCreator>();
            await creator.CreateTablesAsync();
        }
    }

    private static async Task<bool> IdentityTablesExistAsync(IdentityDbContext identity) {
        try {
            _ = await identity.TenantSsoProviders.IgnoreQueryFilters().AnyAsync();
            _ = await identity.RbacRoles.IgnoreQueryFilters().AnyAsync();
            return true;
        } catch (Exception) {
            return false;
        }
    }

    private static async Task<bool> IntegrationsTablesExistAsync(IntegrationsDbContext integrations) {
        try {
            _ = await integrations.HaloPsaConnections.IgnoreQueryFilters().AnyAsync();
            _ = await integrations.SyncedRecords.IgnoreQueryFilters().AnyAsync();
            return true;
        } catch (Exception) {
            return false;
        }
    }
}

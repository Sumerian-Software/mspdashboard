using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Storage;
using mspdashboard.Core.Data;
using mspdashboard.Identity.Data;

namespace mspdashboard.Host.Infrastructure;

public static class ModuleDatabaseInitializer {
    public static async Task EnsureSqliteTablesAsync(IServiceProvider services) {
        var core = services.GetRequiredService<ApplicationDbContext>();
        var identity = services.GetRequiredService<IdentityDbContext>();

        await core.Database.EnsureCreatedAsync();
        if (!await IdentityTablesExistAsync(identity)) {
            var creator = identity.GetService<IRelationalDatabaseCreator>();
            await creator.CreateTablesAsync();
        }
    }

    private static async Task<bool> IdentityTablesExistAsync(IdentityDbContext identity) {
        try {
            _ = await identity.TenantSsoProviders.IgnoreQueryFilters().AnyAsync();
            return true;
        } catch (Exception) {
            return false;
        }
    }
}

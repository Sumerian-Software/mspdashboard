using Microsoft.EntityFrameworkCore;
using mspdashboard.Core.Data;
using mspdashboard.Identity.Contracts;

namespace mspdashboard.Host.Infrastructure;

public static class RbacStartup {
    public static async Task EnsureAllTenantsAsync(IServiceProvider services) {
        var db = services.GetRequiredService<ApplicationDbContext>();
        var rbac = services.GetRequiredService<IRbacBootstrap>();
        var tenantIds = await db.Tenants.AsNoTracking().Select(t => t.Id).ToListAsync();
        foreach (var tenantId in tenantIds) {
            await rbac.EnsureTenantAsync(tenantId);
            await rbac.MigrateTenantUsersAsync(tenantId);
        }
    }
}

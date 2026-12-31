using Microsoft.EntityFrameworkCore;
using mspdashboard.Integrations.Contracts;
using mspdashboard.Integrations.Data;
using mspdashboard.Integrations.Entities;
using mspdashboard.Integrations.Sync;

namespace mspdashboard.Integrations.Services;

internal static class EstateScope {
    public static async Task<List<SyncedRecord>> FilterRecordsAsync(
        IntegrationsDbContext db,
        Guid tenantId,
        List<SyncedRecord> records,
        Guid? clientId,
        EstateClientScope scope,
        CancellationToken cancellationToken) {
        if (clientId is not null) {
            return await FilterToClientsAsync(db, tenantId, records, [clientId.Value], cancellationToken);
        }

        if (scope.AllClients || scope.AllowedClientIds is null) {
            return records;
        }

        if (scope.AllowedClientIds.Count == 0) {
            return [];
        }

        return await FilterToClientsAsync(db, tenantId, records, scope.AllowedClientIds, cancellationToken);
    }

    public static IQueryable<ClientGraphConnection> FilterGraphs(
        IQueryable<ClientGraphConnection> query,
        Guid? clientId,
        EstateClientScope scope) {
        if (clientId is not null) {
            return query.Where(c => c.EstateClientId == clientId);
        }

        if (scope.AllClients || scope.AllowedClientIds is null) {
            return query;
        }

        var allowed = scope.AllowedClientIds;
        return query.Where(c => allowed.Contains(c.EstateClientId));
    }

    private static async Task<List<SyncedRecord>> FilterToClientsAsync(
        IntegrationsDbContext db,
        Guid tenantId,
        List<SyncedRecord> records,
        IReadOnlyList<Guid> clientIds,
        CancellationToken cancellationToken) {
        var existing = await db.EstateClients
            .AsNoTracking()
            .Where(c => c.TenantId == tenantId && clientIds.Contains(c.Id))
            .Select(c => c.Id)
            .ToListAsync(cancellationToken);
        if (existing.Count == 0) {
            return [];
        }

        var sources = await db.EstateClientSources
            .AsNoTracking()
            .Where(s => s.TenantId == tenantId && existing.Contains(s.ClientId))
            .ToListAsync(cancellationToken);
        var keys = sources
            .Select(s => $"{s.Provider}:{s.ExternalId}")
            .ToHashSet(StringComparer.OrdinalIgnoreCase);
        var graphKeys = (await db.ClientGraphConnections
                .AsNoTracking()
                .Where(c => c.TenantId == tenantId && existing.Contains(c.EstateClientId))
                .Select(c => c.Id)
                .ToListAsync(cancellationToken))
            .Select(EstateClassification.ClientGraphProvider)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        return records.Where(record => {
            if (graphKeys.Contains(record.Provider)) {
                return true;
            }

            var clientExternalId = EstateClientLink.AssociatedClientExternalId(record);
            return clientExternalId is not null && keys.Contains($"{record.Provider}:{clientExternalId}");
        }).ToList();
    }
}

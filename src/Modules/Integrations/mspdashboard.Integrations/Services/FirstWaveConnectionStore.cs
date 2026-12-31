using Microsoft.EntityFrameworkCore;
using mspdashboard.Core.Contracts;
using mspdashboard.Integrations.Contracts;
using mspdashboard.Integrations.Data;
using mspdashboard.Integrations.Entities;
using mspdashboard.Integrations.Features.FirstWave;
using mspdashboard.Integrations.Sync;
using mspdashboard.Integrations.Vendors;
using Wolverine;

namespace mspdashboard.Integrations.Services;

public sealed class FirstWaveConnectionStore {
    private readonly IntegrationsDbContext _db;
    private readonly ITenantContext _tenantContext;
    private readonly IntegrationsTenantResolver _tenantResolver;
    private readonly IMessageBus _bus;

    public FirstWaveConnectionStore(
        IntegrationsDbContext db,
        ITenantContext tenantContext,
        IntegrationsTenantResolver tenantResolver,
        IMessageBus bus) {
        _db = db;
        _tenantContext = tenantContext;
        _tenantResolver = tenantResolver;
        _bus = bus;
    }

    public bool HasTenantContext => _tenantResolver.EnsureResolved() && _tenantContext.TenantId.HasValue;

    public Guid TenantId => _tenantContext.TenantId!.Value;

    public IntegrationsDbContext Db => _db;

    public async Task<TEntity?> FindAsync<TEntity>(bool asNoTracking, CancellationToken cancellationToken)
        where TEntity : VendorConnection {
        var tenantId = TenantId;
        var query = _db.Set<TEntity>().Where(c => c.TenantId == tenantId);
        if (asNoTracking) {
            query = query.AsNoTracking();
        }

        return await query.FirstOrDefaultAsync(cancellationToken);
    }

    public void ClearCheckAndSync(VendorConnection entity) {
        entity.LastCheckSucceeded = null;
        entity.LastCheckFailureCode = null;
        entity.LastCheckMessage = null;
        entity.LastCheckLiveFact = null;
        entity.LastCheckedAt = null;
        entity.LastSyncSucceeded = null;
        entity.LastSyncFailureCode = null;
        entity.LastSyncMessage = null;
        entity.LastSyncCountsJson = null;
        entity.LastSyncedAt = null;
        entity.UpdatedAt = DateTime.UtcNow;
    }

    public async Task<VendorCheckResponse> PersistCheckAsync(
        VendorConnection entity,
        string provider,
        VendorCallResult check,
        CancellationToken cancellationToken) {
        var checkedAt = DateTime.UtcNow;
        entity.LastCheckSucceeded = check.Connected;
        entity.LastCheckFailureCode = check.FailureCode;
        entity.LastCheckMessage = check.Message;
        entity.LastCheckLiveFact = check.LiveFact;
        entity.LastCheckedAt = checkedAt;
        entity.UpdatedAt = checkedAt;
        await _db.SaveChangesAsync(cancellationToken);

        await _bus.PublishAsync(new IntegrationConnectionCheckedEvent(
            entity.TenantId,
            provider,
            check.Connected,
            check.FailureCode,
            check.LiveFact));

        return new VendorCheckResponse(
            check.Connected,
            check.FailureCode,
            check.Message,
            check.LiveFact,
            checkedAt);
    }

    public async Task<VendorSyncResponse> PersistSyncAsync(
        VendorConnection entity,
        string provider,
        VendorSyncResult sync,
        CancellationToken cancellationToken) {
        var syncedAt = DateTime.UtcNow;
        if (sync.Succeeded) {
            var existing = await _db.SyncedRecords
                .Where(r => r.TenantId == entity.TenantId && r.Provider == provider)
                .ToListAsync(cancellationToken);
            _db.SyncedRecords.RemoveRange(existing);

            foreach (var record in sync.Records) {
                _db.SyncedRecords.Add(new SyncedRecord {
                    Id = Guid.NewGuid(),
                    TenantId = entity.TenantId,
                    Provider = provider,
                    ResourceType = record.ResourceType,
                    ExternalId = Truncate(record.ExternalId, 200),
                    DisplayName = Truncate(record.DisplayName, 300),
                    PayloadJson = record.PayloadJson,
                    SyncedAt = syncedAt,
                    CreatedAt = syncedAt
                });
            }
        }

        entity.LastSyncSucceeded = sync.Succeeded;
        entity.LastSyncFailureCode = sync.FailureCode;
        entity.LastSyncMessage = sync.Message;
        entity.LastSyncCountsJson = sync.Succeeded ? SyncSupport.CountsJson(sync.Counts) : entity.LastSyncCountsJson;
        entity.LastSyncedAt = syncedAt;
        entity.UpdatedAt = syncedAt;
        await _db.SaveChangesAsync(cancellationToken);

        await _bus.PublishAsync(new IntegrationSyncCompletedEvent(
            entity.TenantId,
            provider,
            sync.Succeeded,
            sync.FailureCode,
            sync.Counts.Select(c => new IntegrationSyncCount(c.Key, c.Value)).ToList()));

        return new VendorSyncResponse(sync.Succeeded, sync.FailureCode, sync.Message, sync.Counts, syncedAt);
    }

    public async Task<IReadOnlyList<SyncedRecordDto>> ListRecordsAsync(
        string provider,
        CancellationToken cancellationToken) {
        return await _db.SyncedRecords
            .AsNoTracking()
            .Where(r => r.TenantId == TenantId && r.Provider == provider)
            .OrderBy(r => r.ResourceType)
            .ThenBy(r => r.DisplayName)
            .Select(r => new SyncedRecordDto(r.ResourceType, r.ExternalId, r.DisplayName, r.SyncedAt))
            .ToListAsync(cancellationToken);
    }

    public static ConnectionCheckFields Fields(VendorConnection entity) {
        return new ConnectionCheckFields(
            entity.LastCheckSucceeded,
            entity.LastCheckFailureCode,
            entity.LastCheckMessage,
            entity.LastCheckLiveFact,
            entity.LastCheckedAt,
            entity.LastSyncSucceeded,
            entity.LastSyncFailureCode,
            entity.LastSyncMessage,
            SyncSupport.ParseCounts(entity.LastSyncCountsJson),
            entity.LastSyncedAt);
    }

    public static VendorStatusDto Status(
        string provider,
        string displayName,
        VendorConnection? entity,
        string missingMessage) {
        if (entity is null) {
            return new VendorStatusDto(
                provider, displayName, false, null, null, missingMessage, null, null, null, null, null, null);
        }

        return new VendorStatusDto(
            provider,
            displayName,
            true,
            entity.LastCheckSucceeded,
            entity.LastCheckFailureCode,
            entity.LastCheckSucceeded is null
                ? $"{displayName} credentials are saved. The connection has not been checked yet."
                : entity.LastCheckMessage,
            entity.LastCheckLiveFact,
            entity.LastCheckedAt,
            entity.LastSyncSucceeded,
            entity.LastSyncMessage,
            SyncSupport.ParseCounts(entity.LastSyncCountsJson),
            entity.LastSyncedAt);
    }

    private static string Truncate(string value, int max) {
        if (string.IsNullOrWhiteSpace(value)) {
            return "unknown";
        }

        var trimmed = value.Trim();
        return trimmed.Length <= max ? trimmed : trimmed[..max];
    }
}

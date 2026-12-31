using Microsoft.EntityFrameworkCore;
using mspdashboard.Core.Contracts;
using mspdashboard.Integrations.Contracts;
using mspdashboard.Integrations.Data;
using mspdashboard.Integrations.Entities;
using mspdashboard.Integrations.Features.FirstWave;
using mspdashboard.Integrations.Features.HaloPsa;
using mspdashboard.Integrations.HaloPsa;
using mspdashboard.Integrations.Security;
using mspdashboard.Integrations.Sync;
using Wolverine;

namespace mspdashboard.Integrations.Services;

public sealed class HaloPsaAdminService : IHaloPsaAdminService {
    private readonly IntegrationsDbContext _db;
    private readonly ITenantContext _tenantContext;
    private readonly IntegrationsTenantResolver _tenantResolver;
    private readonly HaloPsaSecretProtector _secretProtector;
    private readonly HaloPsaClient _haloClient;
    private readonly IMessageBus _bus;

    public HaloPsaAdminService(
        IntegrationsDbContext db,
        ITenantContext tenantContext,
        IntegrationsTenantResolver tenantResolver,
        HaloPsaSecretProtector secretProtector,
        HaloPsaClient haloClient,
        IMessageBus bus) {
        _db = db;
        _tenantContext = tenantContext;
        _tenantResolver = tenantResolver;
        _secretProtector = secretProtector;
        _haloClient = haloClient;
        _bus = bus;
    }

    public bool HasTenantContext => _tenantResolver.EnsureResolved() && _tenantContext.TenantId.HasValue;

    public async Task<HaloPsaConnectionDto?> GetAsync(CancellationToken cancellationToken) {
        var entity = await FindCurrentAsync(asNoTracking: true, cancellationToken);
        return entity is null ? null : ToDto(entity);
    }

    public async Task<HaloPsaConnectionStatusDto> GetStatusAsync(CancellationToken cancellationToken) {
        var entity = await FindCurrentAsync(asNoTracking: true, cancellationToken);
        if (entity is null) {
            return new HaloPsaConnectionStatusDto(
                false,
                null,
                null,
                "No integrations are connected yet.",
                null,
                null,
                null,
                null,
                null,
                null);
        }

        if (entity.LastCheckSucceeded is null) {
            return new HaloPsaConnectionStatusDto(
                true,
                null,
                null,
                "HaloPSA credentials are saved. The connection has not been checked yet.",
                null,
                null,
                entity.LastSyncSucceeded,
                entity.LastSyncMessage,
                SyncSupport.ParseCounts(entity.LastSyncCountsJson),
                entity.LastSyncedAt);
        }

        return new HaloPsaConnectionStatusDto(
            true,
            entity.LastCheckSucceeded,
            entity.LastCheckFailureCode,
            entity.LastCheckMessage,
            entity.LastCheckLiveFact,
            entity.LastCheckedAt,
            entity.LastSyncSucceeded,
            entity.LastSyncMessage,
            SyncSupport.ParseCounts(entity.LastSyncCountsJson),
            entity.LastSyncedAt);
    }

    public async Task<(HaloPsaConnectionDto? Connection, string? Error)> SaveAsync(
        SaveHaloPsaConnectionRequest request,
        CancellationToken cancellationToken) {
        if (!HaloPsaClient.TryNormalizeInstanceUrl(request.InstanceUrl, out var instance, out var urlError)) {
            return (null, urlError);
        }

        var tenantId = _tenantContext.TenantId!.Value;
        var entity = await _db.HaloPsaConnections
            .FirstOrDefaultAsync(c => c.TenantId == tenantId, cancellationToken);

        if (entity is null) {
            if (string.IsNullOrWhiteSpace(request.ClientSecret)) {
                return (null, "Client secret is required when saving a HaloPSA connection for the first time.");
            }

            entity = new HaloPsaConnection {
                Id = Guid.NewGuid(),
                TenantId = tenantId,
                InstanceUrl = FormatInstanceUrl(instance),
                ClientId = request.ClientId.Trim(),
                ClientSecretProtected = _secretProtector.Protect(request.ClientSecret),
                CreatedAt = DateTime.UtcNow
            };
            _db.HaloPsaConnections.Add(entity);
        } else {
            entity.InstanceUrl = FormatInstanceUrl(instance);
            entity.ClientId = request.ClientId.Trim();
            if (!string.IsNullOrWhiteSpace(request.ClientSecret)) {
                entity.ClientSecretProtected = _secretProtector.Protect(request.ClientSecret);
            }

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

        await _db.SaveChangesAsync(cancellationToken);
        return (ToDto(entity), null);
    }

    public async Task<(HaloPsaCheckResponse? Result, string? Error)> CheckAsync(
        CancellationToken cancellationToken) {
        var entity = await FindCurrentAsync(asNoTracking: false, cancellationToken);
        if (entity is null) {
            return (null, "Save HaloPSA credentials before checking the connection.");
        }

        string clientSecret;
        try {
            clientSecret = _secretProtector.Unprotect(entity.ClientSecretProtected);
        } catch (Exception) {
            return (null, "The stored HaloPSA client secret could not be unprotected.");
        }

        var check = await _haloClient.CheckConnectionAsync(
            entity.InstanceUrl,
            entity.ClientId,
            clientSecret,
            cancellationToken);

        var checkedAt = DateTime.UtcNow;
        entity.LastCheckSucceeded = check.Connected;
        entity.LastCheckFailureCode = check.FailureCode;
        entity.LastCheckMessage = check.Message;
        entity.LastCheckLiveFact = check.LiveFact;
        entity.LastCheckedAt = checkedAt;
        entity.UpdatedAt = checkedAt;
        await _db.SaveChangesAsync(cancellationToken);

        await _bus.PublishAsync(new HaloPsaConnectionCheckedEvent(
            entity.TenantId,
            check.Connected,
            check.FailureCode,
            check.LiveFact));

        return (new HaloPsaCheckResponse(
            check.Connected,
            check.FailureCode,
            check.Message,
            check.LiveFact,
            checkedAt), null);
    }

    public async Task<(HaloPsaSyncResponse? Result, string? Error)> SyncAsync(
        CancellationToken cancellationToken) {
        var entity = await FindCurrentAsync(asNoTracking: false, cancellationToken);
        if (entity is null) {
            return (null, "Save HaloPSA credentials before syncing.");
        }

        string clientSecret;
        try {
            clientSecret = _secretProtector.Unprotect(entity.ClientSecretProtected);
        } catch (Exception) {
            return (null, "The stored HaloPSA client secret could not be unprotected.");
        }

        var sync = await _haloClient.SyncAsync(
            entity.InstanceUrl,
            entity.ClientId,
            clientSecret,
            cancellationToken);

        var syncedAt = DateTime.UtcNow;
        if (sync.Succeeded) {
            var existing = await _db.SyncedRecords
                .Where(r => r.TenantId == entity.TenantId && r.Provider == "halopsa")
                .ToListAsync(cancellationToken);
            _db.SyncedRecords.RemoveRange(existing);

            foreach (var record in sync.Records) {
                _db.SyncedRecords.Add(new SyncedRecord {
                    Id = Guid.NewGuid(),
                    TenantId = entity.TenantId,
                    Provider = "halopsa",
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
            "halopsa",
            sync.Succeeded,
            sync.FailureCode,
            sync.Counts.Select(c => new IntegrationSyncCount(c.Key, c.Value)).ToList()));

        return (new HaloPsaSyncResponse(sync.Succeeded, sync.FailureCode, sync.Message, sync.Counts, syncedAt), null);
    }

    public async Task<IReadOnlyList<SyncedRecordDto>> ListRecordsAsync(CancellationToken cancellationToken) {
        var tenantId = _tenantContext.TenantId!.Value;
        return await _db.SyncedRecords
            .AsNoTracking()
            .Where(r => r.TenantId == tenantId && r.Provider == "halopsa")
            .OrderBy(r => r.ResourceType)
            .ThenBy(r => r.DisplayName)
            .Select(r => new SyncedRecordDto(r.ResourceType, r.ExternalId, r.DisplayName, r.SyncedAt))
            .ToListAsync(cancellationToken);
    }

    private Task<HaloPsaConnection?> FindCurrentAsync(bool asNoTracking, CancellationToken cancellationToken) {
        var tenantId = _tenantContext.TenantId!.Value;
        var query = _db.HaloPsaConnections.Where(c => c.TenantId == tenantId);
        if (asNoTracking) {
            query = query.AsNoTracking();
        }

        return query.FirstOrDefaultAsync(cancellationToken);
    }

    private static string FormatInstanceUrl(Uri instance) {
        var path = instance.AbsolutePath.TrimEnd('/');
        return string.IsNullOrEmpty(path) || path == "/"
            ? $"{instance.Scheme}://{instance.Authority}"
            : $"{instance.Scheme}://{instance.Authority}{path}";
    }

    private static HaloPsaConnectionDto ToDto(HaloPsaConnection entity) {
        return new HaloPsaConnectionDto(
            entity.Id,
            entity.InstanceUrl,
            entity.ClientId,
            true,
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

    private static string Truncate(string value, int max) {
        if (string.IsNullOrWhiteSpace(value)) {
            return "unknown";
        }

        var trimmed = value.Trim();
        return trimmed.Length <= max ? trimmed : trimmed[..max];
    }
}

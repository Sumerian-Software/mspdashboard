using Microsoft.EntityFrameworkCore;
using mspdashboard.Core.Contracts;
using mspdashboard.Integrations.Contracts;
using mspdashboard.Integrations.Data;
using mspdashboard.Integrations.Entities;
using mspdashboard.Integrations.Security;
using mspdashboard.Integrations.Sync;
using mspdashboard.Integrations.Vendors.MicrosoftGraph;

namespace mspdashboard.Integrations.Services;

public sealed class ClientGraphConnectionService : IClientGraphConnections {
    private readonly IntegrationsDbContext _db;
    private readonly ITenantContext _tenantContext;
    private readonly IntegrationsTenantResolver _tenantResolver;
    private readonly IntegrationSecretProtector _secrets;
    private readonly MicrosoftGraphClient _client;

    public ClientGraphConnectionService(
        IntegrationsDbContext db,
        ITenantContext tenantContext,
        IntegrationsTenantResolver tenantResolver,
        IntegrationSecretProtector secrets,
        MicrosoftGraphClient client) {
        _db = db;
        _tenantContext = tenantContext;
        _tenantResolver = tenantResolver;
        _secrets = secrets;
        _client = client;
    }

    public bool HasTenantContext => _tenantResolver.EnsureResolved() && _tenantContext.TenantId.HasValue;

    public async Task<ClientGraphConnectionListDto> ListAsync(CancellationToken cancellationToken) {
        var tenantId = TenantId;
        var connections = await _db.ClientGraphConnections
            .AsNoTracking()
            .Where(c => c.TenantId == tenantId)
            .OrderBy(c => c.DirectoryTenantId)
            .ToListAsync(cancellationToken);
        var clients = await _db.EstateClients
            .AsNoTracking()
            .Where(c => c.TenantId == tenantId)
            .ToDictionaryAsync(c => c.Id, cancellationToken);

        return new ClientGraphConnectionListDto(connections.Select(c => ToDto(c, clients)).ToList());
    }

    public async Task<(ClientGraphConnectionDto? Connection, string? Error)> SaveAsync(
        SaveClientGraphConnectionRequest request,
        CancellationToken cancellationToken) {
        var tenantId = TenantId;
        var directoryTenantId = request.DirectoryTenantId?.Trim() ?? string.Empty;
        var clientId = request.ClientId?.Trim() ?? string.Empty;
        if (string.IsNullOrWhiteSpace(directoryTenantId) || string.IsNullOrWhiteSpace(clientId)) {
            return (null, "Entra tenant id and client id are required.");
        }

        var mapped = await _db.EstateClients
            .FirstOrDefaultAsync(c => c.TenantId == tenantId && c.Id == request.EstateClientId, cancellationToken);
        if (mapped is null) {
            return (null, "Map an MSP client before connecting that client's Microsoft tenant.");
        }

        ClientGraphConnection? entity = null;
        if (request.Id is not null) {
            entity = await _db.ClientGraphConnections
                .FirstOrDefaultAsync(c => c.TenantId == tenantId && c.Id == request.Id, cancellationToken);
            if (entity is null) {
                return (null, "That client Microsoft tenant connection was not found.");
            }
        }

        var duplicate = await _db.ClientGraphConnections.AnyAsync(
            c => c.TenantId == tenantId &&
                 c.DirectoryTenantId == directoryTenantId &&
                 (entity == null || c.Id != entity.Id),
            cancellationToken);
        if (duplicate) {
            return (null, "That client Entra tenant is already connected.");
        }

        if (entity is null) {
            if (string.IsNullOrWhiteSpace(request.ClientSecret)) {
                return (null, "Client secret is required when saving a client Microsoft tenant for the first time.");
            }

            entity = new ClientGraphConnection {
                Id = Guid.NewGuid(),
                TenantId = tenantId,
                EstateClientId = mapped.Id,
                DirectoryTenantId = directoryTenantId,
                ClientId = clientId,
                ClientSecretProtected = _secrets.Protect(
                    IntegrationSecretPurposes.ClientGraphClientSecret, request.ClientSecret),
                CreatedAt = DateTime.UtcNow
            };
            _db.ClientGraphConnections.Add(entity);
        } else {
            entity.EstateClientId = mapped.Id;
            entity.DirectoryTenantId = directoryTenantId;
            entity.ClientId = clientId;
            if (!string.IsNullOrWhiteSpace(request.ClientSecret)) {
                entity.ClientSecretProtected = _secrets.Protect(
                    IntegrationSecretPurposes.ClientGraphClientSecret, request.ClientSecret);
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
            entity.IntuneAvailable = null;
            entity.IntuneMessage = null;
            entity.UpdatedAt = DateTime.UtcNow;
        }

        await _db.SaveChangesAsync(cancellationToken);
        return (ToDto(entity, new Dictionary<Guid, EstateClient> { [mapped.Id] = mapped }), null);
    }

    public async Task<(ClientGraphCheckResponse? Result, string? Error)> CheckAsync(
        Guid connectionId,
        CancellationToken cancellationToken) {
        var opened = await OpenAsync(connectionId, cancellationToken);
        if (opened.Error is not null) {
            return (null, opened.Error);
        }

        var check = await _client.CheckAsync(
            opened.Entity!.DirectoryTenantId, opened.Entity.ClientId, opened.Secret!, cancellationToken);
        var checkedAt = DateTime.UtcNow;
        opened.Entity.LastCheckSucceeded = check.Connected;
        opened.Entity.LastCheckFailureCode = check.FailureCode;
        opened.Entity.LastCheckMessage = check.Message;
        opened.Entity.LastCheckLiveFact = check.LiveFact;
        opened.Entity.LastCheckedAt = checkedAt;
        opened.Entity.UpdatedAt = checkedAt;
        await _db.SaveChangesAsync(cancellationToken);

        return (new ClientGraphCheckResponse(
            check.Connected, check.FailureCode, check.Message, check.LiveFact, checkedAt), null);
    }

    public async Task<(ClientGraphSyncResponse? Result, string? Error)> SyncAsync(
        Guid connectionId,
        CancellationToken cancellationToken) {
        var opened = await OpenAsync(connectionId, cancellationToken);
        if (opened.Error is not null) {
            return (null, opened.Error);
        }

        var (sync, intuneAvailable, intuneMessage) = await _client.SyncClientTenantAsync(
            opened.Entity!.DirectoryTenantId, opened.Entity.ClientId, opened.Secret!, cancellationToken);
        var syncedAt = DateTime.UtcNow;
        var provider = EstateClassification.ClientGraphProvider(opened.Entity.Id);

        if (sync.Succeeded) {
            var existing = await _db.SyncedRecords
                .Where(r => r.TenantId == opened.Entity.TenantId && r.Provider == provider)
                .ToListAsync(cancellationToken);
            _db.SyncedRecords.RemoveRange(existing);
            foreach (var record in sync.Records) {
                _db.SyncedRecords.Add(new SyncedRecord {
                    Id = Guid.NewGuid(),
                    TenantId = opened.Entity.TenantId,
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

        opened.Entity.LastSyncSucceeded = sync.Succeeded;
        opened.Entity.LastSyncFailureCode = sync.FailureCode;
        opened.Entity.LastSyncMessage = sync.Message;
        opened.Entity.LastSyncCountsJson = sync.Succeeded
            ? SyncSupport.CountsJson(sync.Counts)
            : opened.Entity.LastSyncCountsJson;
        opened.Entity.LastSyncedAt = syncedAt;
        opened.Entity.IntuneAvailable = intuneAvailable;
        opened.Entity.IntuneMessage = intuneMessage;
        opened.Entity.UpdatedAt = syncedAt;
        await _db.SaveChangesAsync(cancellationToken);

        return (new ClientGraphSyncResponse(
            sync.Succeeded,
            sync.FailureCode,
            sync.Message,
            sync.Counts,
            syncedAt,
            intuneAvailable,
            intuneMessage), null);
    }

    private Guid TenantId => _tenantContext.TenantId!.Value;

    private async Task<(ClientGraphConnection? Entity, string? Secret, string? Error)> OpenAsync(
        Guid connectionId,
        CancellationToken cancellationToken) {
        var entity = await _db.ClientGraphConnections
            .FirstOrDefaultAsync(c => c.TenantId == TenantId && c.Id == connectionId, cancellationToken);
        if (entity is null) {
            return (null, null, "Save the client Microsoft tenant connection before checking it.");
        }

        try {
            return (entity, _secrets.Unprotect(
                IntegrationSecretPurposes.ClientGraphClientSecret, entity.ClientSecretProtected), null);
        } catch (Exception) {
            return (null, null, "The stored client Microsoft tenant secret could not be unprotected.");
        }
    }

    private static ClientGraphConnectionDto ToDto(
        ClientGraphConnection entity,
        IReadOnlyDictionary<Guid, EstateClient> clients) {
        clients.TryGetValue(entity.EstateClientId, out var client);
        return new ClientGraphConnectionDto(
            entity.Id,
            entity.EstateClientId,
            client?.DisplayName ?? "Mapped client",
            entity.DirectoryTenantId,
            entity.ClientId,
            true,
            entity.LastCheckSucceeded,
            entity.LastCheckMessage,
            entity.LastCheckLiveFact,
            entity.LastCheckedAt,
            entity.LastSyncSucceeded,
            entity.LastSyncMessage,
            SyncSupport.ParseCounts(entity.LastSyncCountsJson),
            entity.LastSyncedAt,
            entity.IntuneAvailable,
            entity.IntuneMessage);
    }

    private static string Truncate(string value, int max) {
        if (string.IsNullOrWhiteSpace(value)) {
            return "unknown";
        }

        var trimmed = value.Trim();
        return trimmed.Length <= max ? trimmed : trimmed[..max];
    }
}

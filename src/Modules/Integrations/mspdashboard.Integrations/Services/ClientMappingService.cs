using Microsoft.EntityFrameworkCore;
using mspdashboard.Core.Contracts;
using mspdashboard.Integrations.Contracts;
using mspdashboard.Integrations.Data;
using mspdashboard.Integrations.Entities;

namespace mspdashboard.Integrations.Services;

public sealed class ClientMappingService : IClientMapping {
    private readonly IntegrationsDbContext _db;
    private readonly ITenantContext _tenantContext;
    private readonly IntegrationsTenantResolver _tenantResolver;

    public ClientMappingService(
        IntegrationsDbContext db,
        ITenantContext tenantContext,
        IntegrationsTenantResolver tenantResolver) {
        _db = db;
        _tenantContext = tenantContext;
        _tenantResolver = tenantResolver;
    }

    public bool HasTenantContext => _tenantResolver.EnsureResolved() && _tenantContext.TenantId.HasValue;

    public async Task<EstateClientListDto> ListMappedClientsAsync(
        CancellationToken cancellationToken,
        EstateClientScope? scope = null) {
        var tenantId = TenantId;
        var query = _db.EstateClients
            .AsNoTracking()
            .Where(c => c.TenantId == tenantId);
        if (scope is { AllClients: false, AllowedClientIds: not null }) {
            var allowed = scope.AllowedClientIds;
            query = query.Where(c => allowed.Contains(c.Id));
        }

        var clients = await query
            .OrderBy(c => c.DisplayName)
            .ToListAsync(cancellationToken);
        var sourceCounts = await _db.EstateClientSources
            .AsNoTracking()
            .Where(s => s.TenantId == tenantId)
            .GroupBy(s => s.ClientId)
            .Select(g => new { g.Key, Count = g.Count() })
            .ToListAsync(cancellationToken);
        var counts = sourceCounts.ToDictionary(x => x.Key, x => x.Count);
        var synced = await CountSyncedClientRecordsAsync(tenantId, cancellationToken);

        return new EstateClientListDto(
            clients.Select(c => new EstateClientDto(c.Id, c.DisplayName, counts.GetValueOrDefault(c.Id))).ToList(),
            synced);
    }

    public async Task<EstateClientMappingBoardDto> GetBoardAsync(CancellationToken cancellationToken) {
        var tenantId = TenantId;
        var mapped = await ListMappedClientsAsync(cancellationToken);
        var sources = await LoadVendorClientRecordsAsync(tenantId, cancellationToken);
        var mappings = await _db.EstateClientSources
            .AsNoTracking()
            .Where(s => s.TenantId == tenantId)
            .ToListAsync(cancellationToken);
        var clients = await _db.EstateClients
            .AsNoTracking()
            .Where(c => c.TenantId == tenantId)
            .ToDictionaryAsync(c => c.Id, cancellationToken);

        var rows = new List<EstateClientSourceDto>();
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        foreach (var record in sources) {
            var mapping = mappings.FirstOrDefault(m =>
                string.Equals(m.Provider, record.Provider, StringComparison.OrdinalIgnoreCase) &&
                string.Equals(m.ResourceType, record.ResourceType, StringComparison.OrdinalIgnoreCase) &&
                string.Equals(m.ExternalId, record.ExternalId, StringComparison.OrdinalIgnoreCase));
            seen.Add(Key(record.Provider, record.ResourceType, record.ExternalId));
            rows.Add(ToSourceDto(record, mapping, clients, snapshotPresent: true));
        }

        foreach (var mapping in mappings) {
            if (seen.Contains(Key(mapping.Provider, mapping.ResourceType, mapping.ExternalId))) {
                continue;
            }

            clients.TryGetValue(mapping.ClientId, out var client);
            rows.Add(new EstateClientSourceDto(
                mapping.Id,
                mapping.ClientId,
                client?.DisplayName,
                mapping.Provider,
                EstateClassification.DisplayName(mapping.Provider),
                mapping.ResourceType,
                mapping.ExternalId,
                mapping.DisplayName,
                false));
        }

        return new EstateClientMappingBoardDto(
            mapped.Clients,
            rows.OrderBy(r => r.ProviderDisplayName).ThenBy(r => r.DisplayName).ToList());
    }

    public async Task<(EstateClientDto? Client, string? Error)> CreateAsync(
        CreateEstateClientRequest request,
        CancellationToken cancellationToken) {
        var tenantId = TenantId;
        var sources = Normalize(request.Sources);
        if (sources.Count == 0) {
            return (null, "Select at least one stored client record to map.");
        }

        var resolved = await ResolveSourcesAsync(tenantId, sources, cancellationToken);
        if (resolved.Error is not null) {
            return (null, resolved.Error);
        }

        var displayName = request.DisplayName?.Trim() ?? string.Empty;
        if (!resolved.Records.Any(r => string.Equals(r.DisplayName, displayName, StringComparison.Ordinal))) {
            return (null, "The MSP client name must be one of the names a connected tool already stored.");
        }

        var client = new EstateClient {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            DisplayName = displayName,
            CreatedAt = DateTime.UtcNow
        };
        _db.EstateClients.Add(client);
        foreach (var record in resolved.Records) {
            _db.EstateClientSources.Add(ToEntity(tenantId, client.Id, record));
        }

        await _db.SaveChangesAsync(cancellationToken);
        return (new EstateClientDto(client.Id, client.DisplayName, resolved.Records.Count), null);
    }

    public async Task<(EstateClientDto? Client, string? Error)> AddSourcesAsync(
        Guid clientId,
        AddEstateClientSourcesRequest request,
        CancellationToken cancellationToken) {
        var tenantId = TenantId;
        var client = await _db.EstateClients
            .FirstOrDefaultAsync(c => c.TenantId == tenantId && c.Id == clientId, cancellationToken);
        if (client is null) {
            return (null, "That MSP client was not found.");
        }

        var sources = Normalize(request.Sources);
        if (sources.Count == 0) {
            return (null, "Select at least one stored client record to map.");
        }

        var resolved = await ResolveSourcesAsync(tenantId, sources, cancellationToken);
        if (resolved.Error is not null) {
            return (null, resolved.Error);
        }

        foreach (var record in resolved.Records) {
            _db.EstateClientSources.Add(ToEntity(tenantId, client.Id, record));
        }

        client.UpdatedAt = DateTime.UtcNow;
        await _db.SaveChangesAsync(cancellationToken);
        var count = await _db.EstateClientSources.CountAsync(
            s => s.TenantId == tenantId && s.ClientId == client.Id, cancellationToken);
        return (new EstateClientDto(client.Id, client.DisplayName, count), null);
    }

    public async Task<string?> RemoveSourceAsync(
        Guid clientId,
        Guid mappingId,
        CancellationToken cancellationToken) {
        var tenantId = TenantId;
        var mapping = await _db.EstateClientSources.FirstOrDefaultAsync(
            s => s.TenantId == tenantId && s.ClientId == clientId && s.Id == mappingId,
            cancellationToken);
        if (mapping is null) {
            return "That client mapping was not found.";
        }

        _db.EstateClientSources.Remove(mapping);
        await _db.SaveChangesAsync(cancellationToken);

        var remaining = await _db.EstateClientSources
            .Where(s => s.TenantId == tenantId && s.ClientId == clientId)
            .ToListAsync(cancellationToken);
        if (remaining.Count == 0) {
            var client = await _db.EstateClients.FirstOrDefaultAsync(
                c => c.TenantId == tenantId && c.Id == clientId, cancellationToken);
            if (client is not null) {
                _db.EstateClients.Remove(client);
                await _db.SaveChangesAsync(cancellationToken);
            }
        }

        return null;
    }

    private Guid TenantId => _tenantContext.TenantId!.Value;

    private async Task<int> CountSyncedClientRecordsAsync(Guid tenantId, CancellationToken cancellationToken) {
        var records = await _db.SyncedRecords
            .AsNoTracking()
            .Where(r => r.TenantId == tenantId)
            .Select(r => new { r.Provider, r.ResourceType })
            .ToListAsync(cancellationToken);
        return records.Count(r => EstateClassification.IsClientRecord(r.Provider, r.ResourceType));
    }

    private async Task<List<SyncedRecord>> LoadVendorClientRecordsAsync(
        Guid tenantId,
        CancellationToken cancellationToken) {
        var records = await _db.SyncedRecords
            .AsNoTracking()
            .Where(r => r.TenantId == tenantId)
            .ToListAsync(cancellationToken);
        return records.Where(r => EstateClassification.IsClientRecord(r.Provider, r.ResourceType)).ToList();
    }

    private async Task<(List<SyncedRecord> Records, string? Error)> ResolveSourcesAsync(
        Guid tenantId,
        IReadOnlyList<EstateClientSourceKey> sources,
        CancellationToken cancellationToken) {
        var stored = await LoadVendorClientRecordsAsync(tenantId, cancellationToken);
        var mapped = await _db.EstateClientSources
            .AsNoTracking()
            .Where(s => s.TenantId == tenantId)
            .ToListAsync(cancellationToken);
        var records = new List<SyncedRecord>();

        foreach (var source in sources) {
            if (!EstateClassification.IsClientRecord(source.Provider, source.ResourceType)) {
                return ([], "Only stored client records from a connected tool can be mapped.");
            }

            var record = stored.FirstOrDefault(r =>
                string.Equals(r.Provider, source.Provider, StringComparison.OrdinalIgnoreCase) &&
                string.Equals(r.ResourceType, source.ResourceType, StringComparison.OrdinalIgnoreCase) &&
                string.Equals(r.ExternalId, source.ExternalId, StringComparison.OrdinalIgnoreCase));
            if (record is null) {
                return ([], "That client record is not in the stored sync snapshots.");
            }

            if (mapped.Any(m =>
                    string.Equals(m.Provider, record.Provider, StringComparison.OrdinalIgnoreCase) &&
                    string.Equals(m.ResourceType, record.ResourceType, StringComparison.OrdinalIgnoreCase) &&
                    string.Equals(m.ExternalId, record.ExternalId, StringComparison.OrdinalIgnoreCase))) {
                return ([], $"{EstateClassification.DisplayName(record.Provider)} already maps {record.DisplayName}.");
            }

            records.Add(record);
        }

        return (records, null);
    }

    private static List<EstateClientSourceKey> Normalize(IReadOnlyList<EstateClientSourceKey>? sources) {
        return (sources ?? [])
            .Where(s => !string.IsNullOrWhiteSpace(s.Provider) &&
                        !string.IsNullOrWhiteSpace(s.ResourceType) &&
                        !string.IsNullOrWhiteSpace(s.ExternalId))
            .GroupBy(s => Key(s.Provider, s.ResourceType, s.ExternalId), StringComparer.OrdinalIgnoreCase)
            .Select(g => g.First())
            .ToList();
    }

    private static EstateClientSource ToEntity(Guid tenantId, Guid clientId, SyncedRecord record) =>
        new() {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            ClientId = clientId,
            Provider = record.Provider,
            ResourceType = record.ResourceType,
            ExternalId = record.ExternalId,
            DisplayName = record.DisplayName,
            CreatedAt = DateTime.UtcNow
        };

    private static EstateClientSourceDto ToSourceDto(
        SyncedRecord record,
        EstateClientSource? mapping,
        IReadOnlyDictionary<Guid, EstateClient> clients,
        bool snapshotPresent) {
        string? clientName = null;
        if (mapping is not null && clients.TryGetValue(mapping.ClientId, out var client)) {
            clientName = client.DisplayName;
        }

        return new EstateClientSourceDto(
            mapping?.Id,
            mapping?.ClientId,
            clientName,
            record.Provider,
            EstateClassification.DisplayName(record.Provider),
            record.ResourceType,
            record.ExternalId,
            record.DisplayName,
            snapshotPresent);
    }

    private static string Key(string provider, string resourceType, string externalId) =>
        $"{provider}:{resourceType}:{externalId}";
}

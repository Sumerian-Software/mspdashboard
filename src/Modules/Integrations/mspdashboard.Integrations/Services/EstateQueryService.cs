using Microsoft.EntityFrameworkCore;
using mspdashboard.Core.Contracts;
using mspdashboard.Integrations.Contracts;
using mspdashboard.Integrations.Data;
using mspdashboard.Integrations.Entities;
using mspdashboard.Integrations.Sync;

namespace mspdashboard.Integrations.Services;

public sealed class EstateQueryService : IEstateQuery {
    private readonly IntegrationsDbContext _db;
    private readonly ITenantContext _tenantContext;
    private readonly IntegrationsTenantResolver _tenantResolver;
    private readonly IntegrationsCatalogService _catalog;

    public EstateQueryService(
        IntegrationsDbContext db,
        ITenantContext tenantContext,
        IntegrationsTenantResolver tenantResolver,
        IntegrationsCatalogService catalog) {
        _db = db;
        _tenantContext = tenantContext;
        _tenantResolver = tenantResolver;
        _catalog = catalog;
    }

    public bool HasTenantContext => _tenantResolver.EnsureResolved() && _tenantContext.TenantId.HasValue;

    public async Task<EstateOverviewDto> GetOverviewAsync(Guid? clientId, CancellationToken cancellationToken) {
        var tools = await GetToolsAsync(clientId, cancellationToken);
        var records = await LoadScopedRecordsAsync(clientId, cancellationToken);

        var inventory = records.Count(r => EstateClassification.InventoryTypes.Contains(r.ResourceType));
        var people = records.Count(r => EstateClassification.PeopleTypes.Contains(r.ResourceType));
        var other = records.Count - inventory - people;
        var gaps = EstateDeviceMatcher.Build(records);

        return new EstateOverviewDto(
            tools.Tools.Count(t => t.Connected is true),
            tools.Tools.Count(t => t.Configured),
            tools.Tools.Count(t => t.ConnectorAvailable),
            inventory,
            people,
            other,
            records.Count > 0,
            tools.Tools,
            gaps.MatchedDeviceCount,
            gaps.MissingGapCount,
            gaps.UnhealthyGapCount,
            gaps.HasSyncedDevices);
    }

    public async Task<EstateToolListDto> GetToolsAsync(Guid? clientId, CancellationToken cancellationToken) {
        var catalog = await _catalog.GetAsync(cancellationToken);
        var tools = catalog.Integrations.Select(item => new EstateToolDto(
            item.Provider,
            item.DisplayName,
            EstateClassification.Category(item.Provider),
            item.Configured,
            item.Connected,
            item.Message,
            item.LiveFact,
            item.LastSyncSucceeded,
            item.LastSyncMessage,
            item.LastSyncCounts,
            item.LastSyncedAt,
            EstateClassification.StoresSnapshots(item.Provider),
            item.ConnectorAvailable)).ToList();

        var graphTools = await LoadClientGraphToolsAsync(clientId, cancellationToken);
        tools.AddRange(graphTools);

        if (clientId is null) {
            return new EstateToolListDto(tools);
        }

        var records = await LoadScopedRecordsAsync(clientId, cancellationToken);
        var providers = records.Select(r => r.Provider).ToHashSet(StringComparer.OrdinalIgnoreCase);
        foreach (var graph in graphTools) {
            providers.Add(graph.Provider);
        }

        return new EstateToolListDto(tools.Where(t => providers.Contains(t.Provider)).ToList());
    }

    public Task<EstateRecordListDto> GetInventoryAsync(Guid? clientId, CancellationToken cancellationToken) =>
        ListByTypesAsync(EstateClassification.InventoryTypes, clientId, cancellationToken);

    public Task<EstateRecordListDto> GetPeopleAsync(Guid? clientId, CancellationToken cancellationToken) =>
        ListByTypesAsync(EstateClassification.PeopleTypes, clientId, cancellationToken);

    private async Task<EstateRecordListDto> ListByTypesAsync(
        HashSet<string> types,
        Guid? clientId,
        CancellationToken cancellationToken) {
        var records = await LoadScopedRecordsAsync(clientId, cancellationToken);
        var filtered = records
            .Where(r => types.Contains(r.ResourceType))
            .Select(ToDto)
            .ToList();
        return new EstateRecordListDto(filtered);
    }

    private async Task<List<SyncedRecord>> LoadScopedRecordsAsync(
        Guid? clientId,
        CancellationToken cancellationToken) {
        var records = await LoadRecordsAsync(cancellationToken);
        if (clientId is null) {
            return records;
        }

        var tenantId = _tenantContext.TenantId!.Value;
        var clientExists = await _db.EstateClients
            .AsNoTracking()
            .AnyAsync(c => c.TenantId == tenantId && c.Id == clientId, cancellationToken);
        if (!clientExists) {
            return [];
        }

        var sources = await _db.EstateClientSources
            .AsNoTracking()
            .Where(s => s.TenantId == tenantId && s.ClientId == clientId)
            .ToListAsync(cancellationToken);
        var keys = sources
            .Select(s => SourceKey(s.Provider, s.ExternalId))
            .ToHashSet(StringComparer.OrdinalIgnoreCase);
        var graphProviders = await _db.ClientGraphConnections
            .AsNoTracking()
            .Where(c => c.TenantId == tenantId && c.EstateClientId == clientId)
            .Select(c => c.Id)
            .ToListAsync(cancellationToken);
        var graphKeys = graphProviders
            .Select(EstateClassification.ClientGraphProvider)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        return records.Where(r => BelongsToClient(r, keys, graphKeys)).ToList();
    }

    private async Task<List<EstateToolDto>> LoadClientGraphToolsAsync(
        Guid? clientId,
        CancellationToken cancellationToken) {
        var tenantId = _tenantContext.TenantId!.Value;
        var query = _db.ClientGraphConnections.AsNoTracking().Where(c => c.TenantId == tenantId);
        if (clientId is not null) {
            query = query.Where(c => c.EstateClientId == clientId);
        }

        var connections = await query.OrderBy(c => c.DirectoryTenantId).ToListAsync(cancellationToken);
        return connections.Select(c => new EstateToolDto(
            EstateClassification.ClientGraphProvider(c.Id),
            $"Client Microsoft tenant ({c.DirectoryTenantId})",
            "Identity",
            true,
            c.LastCheckSucceeded,
            c.LastCheckMessage,
            c.LastCheckLiveFact,
            c.LastSyncSucceeded,
            c.LastSyncMessage,
            SyncSupport.ParseCounts(c.LastSyncCountsJson),
            c.LastSyncedAt,
            true,
            true)).ToList();
    }

    public async Task<EstateGapListDto> GetGapsAsync(Guid? clientId, CancellationToken cancellationToken) {
        var records = await LoadScopedRecordsAsync(clientId, cancellationToken);
        return EstateDeviceMatcher.Build(records);
    }

    private async Task<List<SyncedRecord>> LoadRecordsAsync(CancellationToken cancellationToken) {
        var tenantId = _tenantContext.TenantId!.Value;
        return await _db.SyncedRecords
            .AsNoTracking()
            .Where(r => r.TenantId == tenantId)
            .OrderBy(r => r.Provider)
            .ThenBy(r => r.ResourceType)
            .ThenBy(r => r.DisplayName)
            .ToListAsync(cancellationToken);
    }

    private static bool BelongsToClient(SyncedRecord record, HashSet<string> keys, HashSet<string> graphProviders) {
        if (graphProviders.Contains(record.Provider)) {
            return true;
        }

        var clientExternalId = EstateClientLink.AssociatedClientExternalId(record);
        return clientExternalId is not null && keys.Contains(SourceKey(record.Provider, clientExternalId));
    }

    private static string SourceKey(string provider, string externalId) =>
        $"{provider}:{externalId}";

    private static EstateRecordDto ToDto(SyncedRecord record) =>
        new(
            record.Provider,
            EstateClassification.DisplayName(record.Provider),
            record.ResourceType,
            record.ExternalId,
            record.DisplayName,
            record.SyncedAt);
}

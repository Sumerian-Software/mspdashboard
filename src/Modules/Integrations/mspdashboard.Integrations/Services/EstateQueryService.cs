using Microsoft.EntityFrameworkCore;
using mspdashboard.Core.Contracts;
using mspdashboard.Integrations.Contracts;
using mspdashboard.Integrations.Data;
using mspdashboard.Integrations.Entities;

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

    public async Task<EstateOverviewDto> GetOverviewAsync(CancellationToken cancellationToken) {
        var tools = await GetToolsAsync(cancellationToken);
        var records = await LoadRecordsAsync(cancellationToken);

        var inventory = records.Count(r => EstateClassification.InventoryTypes.Contains(r.ResourceType));
        var people = records.Count(r => EstateClassification.PeopleTypes.Contains(r.ResourceType));
        var other = records.Count - inventory - people;

        return new EstateOverviewDto(
            tools.Tools.Count(t => t.Connected is true),
            tools.Tools.Count(t => t.Configured),
            tools.Tools.Count,
            inventory,
            people,
            other,
            records.Count > 0,
            tools.Tools);
    }

    public async Task<EstateToolListDto> GetToolsAsync(CancellationToken cancellationToken) {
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
            EstateClassification.StoresSnapshots(item.Provider))).ToList();

        return new EstateToolListDto(tools);
    }

    public Task<EstateRecordListDto> GetInventoryAsync(CancellationToken cancellationToken) =>
        ListByTypesAsync(EstateClassification.InventoryTypes, cancellationToken);

    public Task<EstateRecordListDto> GetPeopleAsync(CancellationToken cancellationToken) =>
        ListByTypesAsync(EstateClassification.PeopleTypes, cancellationToken);

    private async Task<EstateRecordListDto> ListByTypesAsync(
        HashSet<string> types,
        CancellationToken cancellationToken) {
        var records = await LoadRecordsAsync(cancellationToken);
        var filtered = records
            .Where(r => types.Contains(r.ResourceType))
            .Select(ToDto)
            .ToList();
        return new EstateRecordListDto(filtered);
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

    private static EstateRecordDto ToDto(SyncedRecord record) =>
        new(
            record.Provider,
            EstateClassification.DisplayName(record.Provider),
            record.ResourceType,
            record.ExternalId,
            record.DisplayName,
            record.SyncedAt);
}

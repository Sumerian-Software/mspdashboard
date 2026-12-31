namespace mspdashboard.Integrations.Contracts;

/// <summary>
/// Read contract for the signed-in estate: tools, inventory snapshots, and people snapshots.
/// Implementations read the Integrations store. Callers must not query Integrations tables.
/// </summary>
public interface IEstateQuery {
    bool HasTenantContext { get; }

    Task<EstateOverviewDto> GetOverviewAsync(CancellationToken cancellationToken);

    Task<EstateToolListDto> GetToolsAsync(CancellationToken cancellationToken);

    Task<EstateRecordListDto> GetInventoryAsync(CancellationToken cancellationToken);

    Task<EstateRecordListDto> GetPeopleAsync(CancellationToken cancellationToken);
}

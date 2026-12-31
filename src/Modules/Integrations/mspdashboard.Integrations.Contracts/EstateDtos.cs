namespace mspdashboard.Integrations.Contracts;

/// <summary>
/// One connected or catalog tool in the MSP estate.
/// Counts and messages come from saved connection and sync status, not from a live vendor call.
/// </summary>
public sealed record EstateToolDto(
    string Provider,
    string DisplayName,
    string Category,
    bool Configured,
    bool? Connected,
    string? Message,
    string? LiveFact,
    bool? LastSyncSucceeded,
    string? LastSyncMessage,
    IReadOnlyDictionary<string, int>? LastSyncCounts,
    DateTime? LastSyncedAt,
    bool StoresSnapshots,
    bool ConnectorAvailable);

public sealed record EstateToolListDto(
    IReadOnlyList<EstateToolDto> Tools);

/// <summary>
/// One snapshot record already stored for this tenant.
/// Payload bodies stay in the Integrations store.
/// </summary>
public sealed record EstateRecordDto(
    string Provider,
    string ProviderDisplayName,
    string ResourceType,
    string ExternalId,
    string DisplayName,
    DateTime SyncedAt);

public sealed record EstateRecordListDto(
    IReadOnlyList<EstateRecordDto> Records);

/// <summary>
/// Estate counts and tool status for the signed-in overview.
/// Inventory and people counts include only snapshot types that belong on those pages.
/// </summary>
public sealed record EstateOverviewDto(
    int ConnectedToolCount,
    int ConfiguredToolCount,
    int CatalogToolCount,
    int InventoryCount,
    int PeopleCount,
    int OtherRecordCount,
    bool HasSyncedRecords,
    IReadOnlyList<EstateToolDto> Tools,
    int MatchedDeviceCount,
    int MissingGapCount,
    int UnhealthyGapCount,
    bool HasSyncedDevices);

/// <summary>
/// One tool that currently has stored device snapshots in the selected estate.
/// </summary>
public sealed record EstateGapToolDto(
    string Provider,
    string DisplayName);

/// <summary>
/// A device present in one tool and missing in another, or reported unhealthy by a tool.
/// Names and details come from stored snapshots only.
/// </summary>
public sealed record EstateDeviceGapDto(
    string DisplayName,
    string MatchLabel,
    string Kind,
    string Provider,
    string ToolDisplayName,
    string PresentIn,
    string Detail);

public sealed record EstateGapListDto(
    bool HasSyncedDevices,
    int MatchedDeviceCount,
    int MissingGapCount,
    int UnhealthyGapCount,
    IReadOnlyList<EstateGapToolDto> DeviceTools,
    IReadOnlyList<EstateDeviceGapDto> Gaps);

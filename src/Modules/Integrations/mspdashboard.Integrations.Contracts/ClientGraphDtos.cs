namespace mspdashboard.Integrations.Contracts;

public sealed record ClientGraphConnectionDto(
    Guid Id,
    Guid EstateClientId,
    string EstateClientDisplayName,
    string DirectoryTenantId,
    string ClientId,
    bool HasClientSecret,
    bool? LastCheckSucceeded,
    string? LastCheckMessage,
    string? LastCheckLiveFact,
    DateTime? LastCheckedAt,
    bool? LastSyncSucceeded,
    string? LastSyncMessage,
    IReadOnlyDictionary<string, int>? LastSyncCounts,
    DateTime? LastSyncedAt,
    bool? IntuneAvailable,
    string? IntuneMessage);

public sealed record ClientGraphConnectionListDto(
    IReadOnlyList<ClientGraphConnectionDto> Connections);

public sealed record SaveClientGraphConnectionRequest(
    Guid? Id,
    Guid EstateClientId,
    string DirectoryTenantId,
    string ClientId,
    string? ClientSecret);

public sealed record ClientGraphCheckResponse(
    bool Connected,
    string? FailureCode,
    string Message,
    string? LiveFact,
    DateTime CheckedAt);

public sealed record ClientGraphSyncResponse(
    bool Succeeded,
    string? FailureCode,
    string Message,
    IReadOnlyDictionary<string, int> Counts,
    DateTime SyncedAt,
    bool? IntuneAvailable,
    string? IntuneMessage);

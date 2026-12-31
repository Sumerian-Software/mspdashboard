namespace mspdashboard.Integrations.Features.HaloPsa;

public sealed record HaloPsaConnectionDto(
    Guid Id,
    string InstanceUrl,
    string ClientId,
    bool HasClientSecret,
    bool? LastCheckSucceeded,
    string? LastCheckFailureCode,
    string? LastCheckMessage,
    string? LastCheckLiveFact,
    DateTime? LastCheckedAt,
    bool? LastSyncSucceeded,
    string? LastSyncFailureCode,
    string? LastSyncMessage,
    IReadOnlyDictionary<string, int>? LastSyncCounts,
    DateTime? LastSyncedAt);

public sealed record SaveHaloPsaConnectionRequest(
    string InstanceUrl,
    string ClientId,
    string? ClientSecret);

public sealed record HaloPsaConnectionStatusDto(
    bool Configured,
    bool? Connected,
    string? FailureCode,
    string? Message,
    string? LiveFact,
    DateTime? LastCheckedAt,
    bool? LastSyncSucceeded,
    string? LastSyncMessage,
    IReadOnlyDictionary<string, int>? LastSyncCounts,
    DateTime? LastSyncedAt);

public sealed record HaloPsaCheckResponse(
    bool Connected,
    string? FailureCode,
    string Message,
    string? LiveFact,
    DateTime CheckedAt);

public sealed record HaloPsaSyncResponse(
    bool Succeeded,
    string? FailureCode,
    string Message,
    IReadOnlyDictionary<string, int> Counts,
    DateTime SyncedAt);

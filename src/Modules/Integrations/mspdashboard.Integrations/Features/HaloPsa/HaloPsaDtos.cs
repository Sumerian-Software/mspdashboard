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
    DateTime? LastCheckedAt);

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
    DateTime? LastCheckedAt);

public sealed record HaloPsaCheckResponse(
    bool Connected,
    string? FailureCode,
    string Message,
    string? LiveFact,
    DateTime CheckedAt);

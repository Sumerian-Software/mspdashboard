namespace mspdashboard.Identity.Contracts;

/// <summary>
/// Host API-key authentication validates keys through this contract.
/// </summary>
public interface IApiKeyAuthenticator {
    Task<ApiKeyAuthenticationResult> AuthenticateAsync(
        string prefix,
        string secret,
        CancellationToken cancellationToken = default);

    Task TouchLastUsedAsync(Guid apiKeyId, DateTime? lastUsedAt, CancellationToken cancellationToken = default);
}

public sealed record ApiKeyAuthenticationResult(
    bool Succeeded,
    string? Failure,
    AuthenticatedApiKey? ApiKey,
    Guid? UserId,
    bool UserActive);

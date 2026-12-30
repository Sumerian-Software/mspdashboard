namespace mspdashboard.Identity.Contracts;

/// <summary>
/// Host authentication reads enabled SSO providers through this contract.
/// </summary>
public interface ISsoProviderRuntime {
    Task<SsoProviderRuntimeInfo?> FindEnabledAsync(Guid providerId, CancellationToken cancellationToken = default);

    Task<bool> IsEnabledAsync(Guid providerId, CancellationToken cancellationToken = default);
}

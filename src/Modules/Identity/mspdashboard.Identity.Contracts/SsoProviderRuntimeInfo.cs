using mspdashboard.Shared;

namespace mspdashboard.Identity.Contracts;

public sealed record SsoProviderRuntimeInfo(
    Guid Id,
    Guid TenantId,
    SsoProviderType ProviderType,
    string DisplayName,
    string Authority,
    string ClientId,
    string ClientSecretProtected,
    string Scopes,
    bool IsEnabled);

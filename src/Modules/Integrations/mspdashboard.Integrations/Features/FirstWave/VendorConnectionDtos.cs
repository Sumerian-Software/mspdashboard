namespace mspdashboard.Integrations.Features.FirstWave;

public sealed record NinjaOneConnectionDto(
    Guid Id,
    string InstanceUrl,
    string ClientId,
    bool HasClientSecret,
    ConnectionCheckFields Status);

public sealed record SaveNinjaOneConnectionRequest(string InstanceUrl, string ClientId, string? ClientSecret);

public sealed record MicrosoftGraphConnectionDto(
    Guid Id,
    string DirectoryTenantId,
    string ClientId,
    bool HasClientSecret,
    ConnectionCheckFields Status);

public sealed record SaveMicrosoftGraphConnectionRequest(
    string DirectoryTenantId,
    string ClientId,
    string? ClientSecret);

public sealed record HuntressConnectionDto(
    Guid Id,
    string ApiBaseUrl,
    bool HasApiKey,
    bool HasApiSecret,
    ConnectionCheckFields Status);

public sealed record SaveHuntressConnectionRequest(string? ApiBaseUrl, string? ApiKey, string? ApiSecret);

public sealed record ConnectWiseConnectionDto(
    Guid Id,
    string InstanceUrl,
    string CompanyId,
    string PublicKey,
    bool HasPrivateKey,
    bool HasClientId,
    ConnectionCheckFields Status);

public sealed record SaveConnectWiseConnectionRequest(
    string InstanceUrl,
    string CompanyId,
    string PublicKey,
    string? PrivateKey,
    string? ClientId);

public sealed record AutotaskConnectionDto(
    Guid Id,
    string Username,
    bool HasSecret,
    bool HasApiIntegrationCode,
    string? ZoneUrl,
    ConnectionCheckFields Status);

public sealed record SaveAutotaskConnectionRequest(
    string Username,
    string? Secret,
    string? ApiIntegrationCode);

public sealed record ItGlueConnectionDto(
    Guid Id,
    string ApiBaseUrl,
    bool HasApiKey,
    ConnectionCheckFields Status);

public sealed record SaveItGlueConnectionRequest(string? ApiBaseUrl, string? ApiKey);

public sealed record QuickBooksConnectionDto(
    Guid Id,
    string ClientId,
    string Environment,
    string? RedirectUri,
    string? RealmId,
    bool HasClientSecret,
    bool HasRefreshToken,
    ConnectionCheckFields Status);

public sealed record SaveQuickBooksConnectionRequest(
    string ClientId,
    string? ClientSecret,
    string Environment,
    string? RedirectUri);

using Microsoft.AspNetCore.DataProtection;

namespace mspdashboard.Integrations.Security;

/// <summary>
/// Protects first-wave integration secrets with ASP.NET Data Protection.
/// Each vendor uses its own purpose so a payload cannot be unprotected as another secret.
/// </summary>
public sealed class IntegrationSecretProtector {
    private readonly IDataProtectionProvider _provider;

    public IntegrationSecretProtector(IDataProtectionProvider provider) {
        _provider = provider;
    }

    public string Protect(string purpose, string plaintext) {
        ArgumentException.ThrowIfNullOrWhiteSpace(purpose);
        ArgumentException.ThrowIfNullOrWhiteSpace(plaintext);
        return _provider.CreateProtector(purpose).Protect(plaintext);
    }

    public string Unprotect(string purpose, string protectedValue) {
        ArgumentException.ThrowIfNullOrWhiteSpace(purpose);
        ArgumentException.ThrowIfNullOrWhiteSpace(protectedValue);
        return _provider.CreateProtector(purpose).Unprotect(protectedValue);
    }
}

public static class IntegrationSecretPurposes {
    public const string NinjaOneClientSecret = "mspdashboard.ninjaone.client-secret.v1";
    public const string MicrosoftGraphClientSecret = "mspdashboard.microsoft-graph.client-secret.v1";
    public const string ClientGraphClientSecret = "mspdashboard.client-graph.client-secret.v1";
    public const string HuntressApiKey = "mspdashboard.huntress.api-key.v1";
    public const string HuntressApiSecret = "mspdashboard.huntress.api-secret.v1";
    public const string ConnectWisePrivateKey = "mspdashboard.connectwise.private-key.v1";
    public const string ConnectWiseClientId = "mspdashboard.connectwise.client-id.v1";
    public const string AutotaskSecret = "mspdashboard.autotask.secret.v1";
    public const string AutotaskIntegrationCode = "mspdashboard.autotask.integration-code.v1";
    public const string ItGlueApiKey = "mspdashboard.itglue.api-key.v1";
    public const string QuickBooksClientSecret = "mspdashboard.quickbooks.client-secret.v1";
    public const string QuickBooksRefreshToken = "mspdashboard.quickbooks.refresh-token.v1";
    public const string QuickBooksAccessToken = "mspdashboard.quickbooks.access-token.v1";
    public const string QuickBooksOauthState = "mspdashboard.quickbooks.oauth-state.v1";
}

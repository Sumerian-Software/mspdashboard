using Microsoft.AspNetCore.DataProtection;

namespace mspdashboard.Integrations.Security;

/// <summary>
/// Protects HaloPSA client secrets with ASP.NET Data Protection, matching tenant SSO secret storage.
/// </summary>
public sealed class HaloPsaSecretProtector {
    private const string Purpose = "mspdashboard.halopsa.client-secret.v1";
    private readonly IDataProtector _protector;

    public HaloPsaSecretProtector(IDataProtectionProvider provider) {
        _protector = provider.CreateProtector(Purpose);
    }

    public string Protect(string plaintext) {
        ArgumentException.ThrowIfNullOrWhiteSpace(plaintext);
        return _protector.Protect(plaintext);
    }

    public string Unprotect(string protectedValue) {
        ArgumentException.ThrowIfNullOrWhiteSpace(protectedValue);
        return _protector.Unprotect(protectedValue);
    }
}

using System.Security.Cryptography;
using System.Text;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using mspdashboard.Core.Contracts;
using mspdashboard.Identity.Contracts;
using mspdashboard.Identity.Entities;
using mspdashboard.Identity.Features.Auth;

namespace mspdashboard.Identity.Services;

public sealed class PasswordResetService : IPasswordResetService {
    internal const string TokenProvider = "mspdashboard";
    internal const string TokenName = "PasswordReset";
    private static readonly TimeSpan CodeLifetime = TimeSpan.FromHours(1);
    private const string CodeAlphabet = "ABCDEFGHJKLMNPQRSTUVWXYZ23456789";

    private readonly UserManager<ApplicationUser> _userManager;
    private readonly ITenantLookup _tenants;
    private readonly ITenantContext _tenantContext;
    private readonly IPublicAppUrl _publicAppUrl;
    private readonly IEmailSender _email;
    private readonly IAuthEmailService _authEmail;
    private readonly ILogger<PasswordResetService> _logger;

    public PasswordResetService(
        UserManager<ApplicationUser> userManager,
        ITenantLookup tenants,
        ITenantContext tenantContext,
        IPublicAppUrl publicAppUrl,
        IEmailSender email,
        IAuthEmailService authEmail,
        ILogger<PasswordResetService> logger) {
        _userManager = userManager;
        _tenants = tenants;
        _tenantContext = tenantContext;
        _publicAppUrl = publicAppUrl;
        _email = email;
        _authEmail = authEmail;
        _logger = logger;
    }

    public bool IsMailConfigured => _email.CanSend;

    public async Task RequestAsync(ForgotPasswordRequest request, CancellationToken cancellationToken) {
        if (!IsMailConfigured) {
            return;
        }

        var email = request.Email.Trim();
        var tenant = await ResolveTenantAsync(email, request.TenantSubdomain, cancellationToken);
        if (tenant is null) {
            return;
        }

        var user = await _userManager.Users.FirstOrDefaultAsync(
            u => u.NormalizedEmail == _userManager.NormalizeEmail(email) && u.TenantId == tenant.Id,
            cancellationToken);
        if (user is null || !user.IsActive) {
            return;
        }

        var code = CreateCode();
        var expiresAt = DateTimeOffset.UtcNow.Add(CodeLifetime);
        await _userManager.SetAuthenticationTokenAsync(
            user,
            TokenProvider,
            TokenName,
            $"{HashCode(code)}|{expiresAt:O}");

        var resetPageUrl = $"{_publicAppUrl.GetBaseUrl()}/reset-password";
        await _authEmail.SendPasswordResetAsync(user, code, resetPageUrl, cancellationToken);
        _logger.LogInformation("Password reset requested for a user in tenant {TenantId}.", tenant.Id);
    }

    public async Task<(bool Succeeded, string? Error)> ResetAsync(
        ResetPasswordRequest request,
        CancellationToken cancellationToken) {
        var email = request.Email.Trim();
        var tenant = await ResolveTenantAsync(email, request.TenantSubdomain, cancellationToken);
        if (tenant is null) {
            return (false, "This reset code is invalid or has expired.");
        }

        var user = await _userManager.Users.FirstOrDefaultAsync(
            u => u.NormalizedEmail == _userManager.NormalizeEmail(email) && u.TenantId == tenant.Id,
            cancellationToken);
        if (user is null || !user.IsActive) {
            return (false, "This reset code is invalid or has expired.");
        }

        var stored = await _userManager.GetAuthenticationTokenAsync(user, TokenProvider, TokenName);
        if (!TryReadStoredCode(stored, out var storedHash, out var expiresAt) ||
            expiresAt <= DateTimeOffset.UtcNow ||
            !HashesMatch(storedHash, HashCode(request.Code))) {
            return (false, "This reset code is invalid or has expired.");
        }

        var identityToken = await _userManager.GeneratePasswordResetTokenAsync(user);
        var result = await _userManager.ResetPasswordAsync(user, identityToken, request.Password);
        if (!result.Succeeded) {
            var passwordErrors = result.Errors
                .Where(e => e.Code.Contains("Password", StringComparison.OrdinalIgnoreCase))
                .Select(e => e.Description)
                .ToArray();
            if (passwordErrors.Length > 0) {
                return (false, string.Join(" ", passwordErrors));
            }

            return (false, "This reset code is invalid or has expired.");
        }

        await _userManager.RemoveAuthenticationTokenAsync(user, TokenProvider, TokenName);
        await _userManager.ResetAccessFailedCountAsync(user);
        await _userManager.SetLockoutEndDateAsync(user, null);
        _logger.LogInformation("Password reset completed for a user in tenant {TenantId}.", tenant.Id);
        return (true, null);
    }

    private async Task<TenantInfo?> ResolveTenantAsync(
        string email,
        string? tenantSubdomain,
        CancellationToken cancellationToken) {
        if (_tenantContext.TenantId.HasValue) {
            return await _tenants.FindActiveByIdAsync(_tenantContext.TenantId.Value, cancellationToken);
        }

        if (!string.IsNullOrWhiteSpace(tenantSubdomain)) {
            var bySubdomain = await _tenants.FindActiveBySubdomainAsync(
                tenantSubdomain.Trim(), cancellationToken);
            if (bySubdomain is not null) {
                _tenantContext.SetTenant(bySubdomain.Id, bySubdomain.Subdomain);
            }

            return bySubdomain;
        }

        var at = email.LastIndexOf('@');
        if (at <= 0 || at == email.Length - 1) {
            return null;
        }

        var domain = email[(at + 1)..].ToLowerInvariant();
        var byDomain = await _tenants.FindActiveByEmailDomainAsync(domain, cancellationToken);
        if (byDomain is not null) {
            _tenantContext.SetTenant(byDomain.Id, byDomain.Subdomain);
        }

        return byDomain;
    }

    private static string CreateCode() {
        Span<char> chars = stackalloc char[16];
        Span<byte> bytes = stackalloc byte[16];
        RandomNumberGenerator.Fill(bytes);
        for (var i = 0; i < chars.Length; i++) {
            chars[i] = CodeAlphabet[bytes[i] % CodeAlphabet.Length];
        }

        return string.Create(19, chars.ToArray(), static (dest, src) => {
            src.AsSpan(0, 4).CopyTo(dest);
            dest[4] = '-';
            src.AsSpan(4, 4).CopyTo(dest[5..]);
            dest[9] = '-';
            src.AsSpan(8, 4).CopyTo(dest[10..]);
            dest[14] = '-';
            src.AsSpan(12, 4).CopyTo(dest[15..]);
        });
    }

    internal static string NormalizeCode(string? code) {
        if (string.IsNullOrWhiteSpace(code)) {
            return string.Empty;
        }

        var builder = new StringBuilder(code.Length);
        foreach (var ch in code.Trim().ToUpperInvariant()) {
            if (ch is '-' or ' ') {
                continue;
            }

            builder.Append(ch);
        }

        return builder.ToString();
    }

    internal static string HashCode(string? code) {
        var normalized = NormalizeCode(code);
        var hash = SHA256.HashData(Encoding.UTF8.GetBytes(normalized));
        return Convert.ToHexString(hash);
    }

    private static bool TryReadStoredCode(string? stored, out string hash, out DateTimeOffset expiresAt) {
        hash = string.Empty;
        expiresAt = default;
        if (string.IsNullOrWhiteSpace(stored)) {
            return false;
        }

        var split = stored.Split('|', 2);
        if (split.Length != 2 || split[0].Length != 64) {
            return false;
        }

        if (!DateTimeOffset.TryParse(split[1], out expiresAt)) {
            return false;
        }

        hash = split[0];
        return true;
    }

    private static bool HashesMatch(string storedHash, string presentedHash) {
        var stored = Encoding.UTF8.GetBytes(storedHash);
        var presented = Encoding.UTF8.GetBytes(presentedHash);
        return stored.Length == presented.Length &&
               CryptographicOperations.FixedTimeEquals(stored, presented);
    }
}

using System.Text;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using mspdashboard.Core.Contracts;
using mspdashboard.Identity.Contracts;
using mspdashboard.Identity.Entities;
using mspdashboard.Identity.Features.Auth;

namespace mspdashboard.Identity.Services;

public sealed class PasswordResetService : IPasswordResetService {
    private readonly UserManager<ApplicationUser> _userManager;
    private readonly ITenantLookup _tenants;
    private readonly ITenantContext _tenantContext;
    private readonly IPublicAppUrl _publicAppUrl;
    private readonly IAuthEmailService _authEmail;
    private readonly ILogger<PasswordResetService> _logger;

    public PasswordResetService(
        UserManager<ApplicationUser> userManager,
        ITenantLookup tenants,
        ITenantContext tenantContext,
        IPublicAppUrl publicAppUrl,
        IAuthEmailService authEmail,
        ILogger<PasswordResetService> logger) {
        _userManager = userManager;
        _tenants = tenants;
        _tenantContext = tenantContext;
        _publicAppUrl = publicAppUrl;
        _authEmail = authEmail;
        _logger = logger;
    }

    public async Task RequestAsync(ForgotPasswordRequest request, CancellationToken cancellationToken) {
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

        var token = await _userManager.GeneratePasswordResetTokenAsync(user);
        var encodedToken = WebEncoders.Base64UrlEncode(Encoding.UTF8.GetBytes(token));
        var resetUrl =
            $"{_publicAppUrl.GetBaseUrl()}/reset-password" +
            $"?email={Uri.EscapeDataString(email)}" +
            $"&token={Uri.EscapeDataString(encodedToken)}" +
            $"&tenant={Uri.EscapeDataString(tenant.Subdomain)}";

        await _authEmail.SendPasswordResetAsync(user, resetUrl, cancellationToken);
        _logger.LogInformation("Password reset requested for a user in tenant {TenantId}.", tenant.Id);
    }

    public async Task<(bool Succeeded, string? Error)> ResetAsync(
        ResetPasswordRequest request,
        CancellationToken cancellationToken) {
        var email = request.Email.Trim();
        var tenant = await ResolveTenantAsync(email, request.TenantSubdomain, cancellationToken);
        if (tenant is null) {
            return (false, "This reset link is invalid or has expired.");
        }

        var user = await _userManager.Users.FirstOrDefaultAsync(
            u => u.NormalizedEmail == _userManager.NormalizeEmail(email) && u.TenantId == tenant.Id,
            cancellationToken);
        if (user is null || !user.IsActive) {
            return (false, "This reset link is invalid or has expired.");
        }

        string token;
        try {
            token = Encoding.UTF8.GetString(WebEncoders.Base64UrlDecode(request.Token.Trim()));
        } catch (Exception ex) when (ex is FormatException or ArgumentException) {
            return (false, "This reset link is invalid or has expired.");
        }

        var result = await _userManager.ResetPasswordAsync(user, token, request.Password);
        if (!result.Succeeded) {
            var passwordErrors = result.Errors
                .Where(e => e.Code.Contains("Password", StringComparison.OrdinalIgnoreCase))
                .Select(e => e.Description)
                .ToArray();
            if (passwordErrors.Length > 0) {
                return (false, string.Join(" ", passwordErrors));
            }

            return (false, "This reset link is invalid or has expired.");
        }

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
}

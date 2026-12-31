using System.Security.Claims;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using mspdashboard.Core.Contracts;
using mspdashboard.Host.Infrastructure;
using mspdashboard.Identity.Contracts;
using mspdashboard.Identity.Entities;
using mspdashboard.Shared;

namespace mspdashboard.Host.Services;

public sealed class ExternalLoginService : IExternalLoginService {
    private readonly UserManager<ApplicationUser> _userManager;
    private readonly SignInManager<ApplicationUser> _signInManager;
    private readonly ISsoProviderRuntime _ssoProviders;
    private readonly ITenantLookup _tenants;
    private readonly ITenantContext _tenantContext;
    private readonly IRbacBootstrap _rbac;

    public ExternalLoginService(
        UserManager<ApplicationUser> userManager,
        SignInManager<ApplicationUser> signInManager,
        ISsoProviderRuntime ssoProviders,
        ITenantLookup tenants,
        ITenantContext tenantContext,
        IRbacBootstrap rbac) {
        _userManager = userManager;
        _signInManager = signInManager;
        _ssoProviders = ssoProviders;
        _tenants = tenants;
        _tenantContext = tenantContext;
        _rbac = rbac;
    }

    public async Task<string> CompleteExternalLoginAsync(HttpContext httpContext, string? returnUrl) {
        var result = await httpContext.AuthenticateAsync(IdentityConstants.ExternalScheme);
        if (!result.Succeeded || result.Principal is null) {
            return "/login?error=sso";
        }

        if (result.Properties?.Items.TryGetValue("providerId", out var providerValue) == true &&
            Guid.TryParseExact(providerValue, "N", out var providerId)) {
            var providerEnabled = await _ssoProviders.IsEnabledAsync(providerId);
            if (!providerEnabled) {
                await httpContext.SignOutAsync(IdentityConstants.ExternalScheme);
                return "/login?error=sso";
            }
        }

        var external = result.Principal;
        var email = external.FindFirstValue(ClaimTypes.Email)
            ?? external.FindFirstValue("email")
            ?? external.FindFirstValue("preferred_username");
        if (string.IsNullOrWhiteSpace(email)) {
            await httpContext.SignOutAsync(IdentityConstants.ExternalScheme);
            return "/login?error=sso_email";
        }

        var loginInfo = await _signInManager.GetExternalLoginInfoAsync();
        if (loginInfo is null) {
            await httpContext.SignOutAsync(IdentityConstants.ExternalScheme);
            return "/login?error=sso";
        }

        Guid? tenantId = null;
        if (result.Properties?.Items.TryGetValue("tenantId", out var tenantValue) == true &&
            Guid.TryParseExact(tenantValue, "N", out var parsedTenant)) {
            tenantId = parsedTenant;
        }

        if (tenantId.HasValue) {
            var resolved = await _tenants.FindActiveByIdAsync(tenantId.Value);
            if (resolved is not null) {
                _tenantContext.SetTenant(resolved.Id, resolved.Subdomain);
            }
        }

        var existingLogin = await _userManager.FindByLoginAsync(loginInfo.LoginProvider, loginInfo.ProviderKey);
        ApplicationUser? user = existingLogin;
        if (user is not null && tenantId.HasValue && user.TenantId != tenantId.Value) {
            await httpContext.SignOutAsync(IdentityConstants.ExternalScheme);
            return "/login?error=sso_tenant";
        }

        if (user is null) {
            if (!tenantId.HasValue) {
                await httpContext.SignOutAsync(IdentityConstants.ExternalScheme);
                return "/login?error=sso_tenant";
            }

            user = await _userManager.Users.IgnoreQueryFilters()
                .FirstOrDefaultAsync(u =>
                    u.NormalizedEmail == _userManager.NormalizeEmail(email) && u.TenantId == tenantId.Value);

            if (user is null) {
                user = new ApplicationUser {
                    Id = Guid.NewGuid(),
                    UserName = email,
                    Email = email,
                    EmailConfirmed = true,
                    TenantId = tenantId.Value,
                    IsActive = true
                };
                var create = await _userManager.CreateAsync(user);
                if (!create.Succeeded) {
                    await httpContext.SignOutAsync(IdentityConstants.ExternalScheme);
                    return "/login?error=sso_create";
                }

                await _rbac.AssignSystemRoleAsync(user.TenantId, user.Id, DefaultRoles.ReadOnly);
            }

            var link = await _userManager.AddLoginAsync(user, loginInfo);
            if (!link.Succeeded && !link.Errors.All(e => e.Code == "LoginAlreadyAssociated")) {
                await httpContext.SignOutAsync(IdentityConstants.ExternalScheme);
                return "/login?error=sso_link";
            }
        }

        await _rbac.EnsureTenantAsync(user.TenantId);
        await _rbac.MigrateTenantUsersAsync(user.TenantId);

        if (!user.IsActive) {
            await httpContext.SignOutAsync(IdentityConstants.ExternalScheme);
            return "/login?error=sso_inactive";
        }

        if (!await _rbac.HasAnyAssignmentAsync(user.TenantId, user.Id)) {
            await httpContext.SignOutAsync(IdentityConstants.ExternalScheme);
            return "/login?error=sso_norole";
        }

        var tenant = await _tenants.FindByIdAsync(user.TenantId);
        var claims = new List<Claim> {
            new("tenant_id", user.TenantId.ToString()),
            new("tenant_subdomain", tenant?.Subdomain ?? string.Empty)
        };

        await _signInManager.SignInWithClaimsAsync(user, isPersistent: true, claims);
        await httpContext.SignOutAsync(IdentityConstants.ExternalScheme);

        return LocalReturnUrl.Sanitize(returnUrl);
    }
}

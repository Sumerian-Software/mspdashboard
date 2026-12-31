using System.Security.Claims;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using mspdashboard.Core.Contracts;
using mspdashboard.Identity.Contracts;
using mspdashboard.Identity.Entities;
using mspdashboard.Identity.Features.Auth;

namespace mspdashboard.Identity.Services;

public sealed class PortalAuthService : IPortalAuthService {
    private readonly UserManager<ApplicationUser> _userManager;
    private readonly SignInManager<ApplicationUser> _signInManager;
    private readonly ITenantLookup _tenants;
    private readonly ITenantContext _tenantContext;
    private readonly IPermissionChecker _permissions;
    private readonly IRbacBootstrap _rbac;
    private readonly Identity.Data.IdentityDbContext _db;

    public PortalAuthService(
        UserManager<ApplicationUser> userManager,
        SignInManager<ApplicationUser> signInManager,
        ITenantLookup tenants,
        ITenantContext tenantContext,
        IPermissionChecker permissions,
        IRbacBootstrap rbac,
        Identity.Data.IdentityDbContext db) {
        _userManager = userManager;
        _signInManager = signInManager;
        _tenants = tenants;
        _tenantContext = tenantContext;
        _permissions = permissions;
        _rbac = rbac;
        _db = db;
    }

    public async Task<AuthAttemptResult> LoginAsync(LoginRequest request, CancellationToken cancellationToken) {
        var authenticated = await TryAuthenticateAsync(request, cancellationToken);
        if (!authenticated.Result.Succeeded || authenticated.User is null) {
            return authenticated.Result;
        }

        var claims = BuildTenantClaims(authenticated.User, authenticated.TenantSubdomain);
        await _signInManager.SignInWithClaimsAsync(authenticated.User, isPersistent: true, claims);
        return authenticated.Result;
    }

    public async Task<AuthAttemptResult> AuthenticateCredentialsAsync(
        LoginRequest request,
        CancellationToken cancellationToken) {
        var authenticated = await TryAuthenticateAsync(request, cancellationToken);
        return authenticated.Result;
    }

    public Task LogoutAsync() {
        return _signInManager.SignOutAsync();
    }

    public async Task<AuthUserResponse?> GetCurrentUserAsync(ClaimsPrincipal principal) {
        var user = await _userManager.GetUserAsync(principal);
        if (user is null || !user.IsActive) {
            return null;
        }

        if (!_tenantContext.TenantId.HasValue) {
            var tenant = await _tenants.FindActiveByIdAsync(user.TenantId);
            if (tenant is not null) {
                _tenantContext.SetTenant(tenant.Id, tenant.Subdomain);
            }
        }

        var subdomain = principal.FindFirstValue("tenant_subdomain") ?? _tenantContext.Subdomain;
        return await BuildUserResponseAsync(user, subdomain, principal);
    }

    private async Task<AuthUserResponse> BuildUserResponseAsync(
        ApplicationUser user,
        string? tenantSubdomain,
        ClaimsPrincipal? principal = null) {
        var identityRoles = await _userManager.GetRolesAsync(user);
        var rbacRoles = await _db.RbacUserRoleAssignments
            .IgnoreQueryFilters()
            .AsNoTracking()
            .Where(a => a.UserId == user.Id && a.TenantId == user.TenantId)
            .Select(a => a.Role!.Name)
            .Distinct()
            .ToListAsync();
        var roles = identityRoles.Concat(rbacRoles).Distinct(StringComparer.OrdinalIgnoreCase).ToList();

        var claimsPrincipal = principal ?? new ClaimsPrincipal(new ClaimsIdentity([
            new Claim(ClaimTypes.NameIdentifier, user.Id.ToString())
        ], "rbac"));
        var access = await _permissions.GetEffectiveAccessAsync(claimsPrincipal);
        return new AuthUserResponse(
            user.Id,
            user.Email ?? string.Empty,
            user.TenantId,
            tenantSubdomain,
            user.FirstName,
            user.LastName,
            roles,
            access.Permissions,
            access.AllClients,
            access.ClientIds);
    }

    private async Task<(AuthAttemptResult Result, ApplicationUser? User, string? TenantSubdomain)>
        TryAuthenticateAsync(LoginRequest request, CancellationToken cancellationToken) {
        // Required fields are checked by LoginRequestValidator / IssueTokenRequestValidator before this runs.
        var email = request.Email.Trim();
        Guid? tenantId = _tenantContext.TenantId;
        string? tenantSubdomain = _tenantContext.Subdomain;

        if (!tenantId.HasValue && !string.IsNullOrWhiteSpace(request.TenantSubdomain)) {
            var tenant = await _tenants.FindActiveBySubdomainAsync(request.TenantSubdomain, cancellationToken);
            if (tenant is null) {
                return Fail();
            }

            tenantId = tenant.Id;
            tenantSubdomain = tenant.Subdomain;
            _tenantContext.SetTenant(tenant.Id, tenant.Subdomain);
        }

        if (!tenantId.HasValue) {
            var at = email.LastIndexOf('@');
            if (at > 0) {
                var domain = email[(at + 1)..].ToLowerInvariant();
                var tenant = await _tenants.FindActiveByEmailDomainAsync(domain, cancellationToken);
                if (tenant is not null) {
                    tenantId = tenant.Id;
                    tenantSubdomain = tenant.Subdomain;
                    _tenantContext.SetTenant(tenant.Id, tenant.Subdomain);
                }
            }
        }

        if (!tenantId.HasValue) {
            return Fail();
        }

        var user = await _userManager.Users
            .FirstOrDefaultAsync(u => u.NormalizedEmail == _userManager.NormalizeEmail(email)
                && u.TenantId == tenantId.Value, cancellationToken);

        if (user is null || !user.IsActive) {
            return Fail();
        }

        var result = await _signInManager.CheckPasswordSignInAsync(user, request.Password, lockoutOnFailure: true);
        if (result.IsLockedOut) {
            return (new AuthAttemptResult(false, true, false, "Account locked. Try again later.", null), null, null);
        }

        if (!result.Succeeded) {
            return Fail();
        }

        await _rbac.EnsureTenantAsync(user.TenantId, cancellationToken);
        await _rbac.MigrateTenantUsersAsync(user.TenantId, cancellationToken);
        if (!await _rbac.HasAnyAssignmentAsync(user.TenantId, user.Id, cancellationToken)) {
            return Fail();
        }

        var response = await BuildUserResponseAsync(user, tenantSubdomain);
        return (new AuthAttemptResult(true, false, false, null, response), user, tenantSubdomain);
    }

    private static List<Claim> BuildTenantClaims(ApplicationUser user, string? tenantSubdomain) {
        return [
            new("tenant_id", user.TenantId.ToString()),
            new("tenant_subdomain", tenantSubdomain ?? string.Empty)
        ];
    }

    private static (AuthAttemptResult Result, ApplicationUser? User, string? TenantSubdomain) Fail() {
        return (new AuthAttemptResult(false, false, false, null, null), null, null);
    }
}

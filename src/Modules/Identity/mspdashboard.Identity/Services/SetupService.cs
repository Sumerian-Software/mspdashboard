using System.Security.Claims;
using System.Text;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Options;
using mspdashboard.Core.Contracts;
using mspdashboard.Identity.Contracts;
using mspdashboard.Identity.Entities;
using mspdashboard.Identity.Features.Auth;
using mspdashboard.Identity.Features.Setup;
using mspdashboard.Identity.Infrastructure;
using mspdashboard.Shared;
using Wolverine;

namespace mspdashboard.Identity.Services;

public sealed class SetupService : ISetupService {
    private static readonly SemaphoreSlim Gate = new(1, 1);

    private static readonly HashSet<string> ReservedSubdomains = new(StringComparer.OrdinalIgnoreCase) {
        "www", "api", "portal", "app", "admin", "static", "assets", "localhost"
    };

    private readonly UserManager<ApplicationUser> _userManager;
    private readonly RoleManager<IdentityRole<Guid>> _roleManager;
    private readonly SignInManager<ApplicationUser> _signInManager;
    private readonly ITenantLookup _tenants;
    private readonly ITenantContext _tenantContext;
    private readonly IMessageBus _bus;
    private readonly IRbacBootstrap _rbac;
    private readonly IPermissionChecker _permissions;
    private readonly SetupOptions _options;

    public SetupService(
        UserManager<ApplicationUser> userManager,
        RoleManager<IdentityRole<Guid>> roleManager,
        SignInManager<ApplicationUser> signInManager,
        ITenantLookup tenants,
        ITenantContext tenantContext,
        IMessageBus bus,
        IRbacBootstrap rbac,
        IPermissionChecker permissions,
        IOptions<SetupOptions> options) {
        _userManager = userManager;
        _roleManager = roleManager;
        _signInManager = signInManager;
        _tenants = tenants;
        _tenantContext = tenantContext;
        _bus = bus;
        _rbac = rbac;
        _permissions = permissions;
        _options = options.Value;
    }

    public async Task<bool> IsSetupRequiredAsync(CancellationToken cancellationToken) {
        if (!_options.AllowFirstRun) {
            return false;
        }

        return !await _tenants.AnyAsync(cancellationToken);
    }

    public async Task<SetupCompletion> CompleteAsync(
        CompleteSetupRequest request, CancellationToken cancellationToken) {
        await Gate.WaitAsync(cancellationToken);
        try {
            if (!_options.AllowFirstRun) {
                return Disabled();
            }

            if (await _tenants.AnyAsync(cancellationToken)) {
                return AlreadySetUp();
            }

            var companyName = request.CompanyName?.Trim() ?? string.Empty;
            var email = request.Email?.Trim() ?? string.Empty;
            var password = request.Password ?? string.Empty;
            // Shape and password policy are checked by CompleteSetupRequestValidator and
            // CompleteSetupHandler.ValidateAsync before this runs.
            var domain = email[(email.LastIndexOf('@') + 1)..].Trim().ToLowerInvariant();

            return await CreateOrganizationAsync(
                companyName, email, password, domain, cancellationToken);
        } finally {
            Gate.Release();
        }
    }

    private async Task<SetupCompletion> CreateOrganizationAsync(
        string companyName,
        string email,
        string password,
        string domain,
        CancellationToken cancellationToken) {
        var subdomain = ToSubdomain(companyName);

        if (await _tenants.AnyAsync(cancellationToken)) {
            return AlreadySetUp();
        }

        var createdTenant = await _bus.InvokeAsync<CreateTenantResult>(
            new CreateTenantMessage(
                subdomain,
                companyName,
                email,
                null,
                domain,
                RequireNoExistingTenants: true),
            cancellationToken);

        if (!createdTenant.Succeeded || createdTenant.Tenant is null) {
            return AlreadySetUp();
        }

        var tenant = createdTenant.Tenant;
        _tenantContext.SetTenant(tenant.TenantId, tenant.Subdomain);
        await EnsureRolesAsync();
        await _rbac.EnsureTenantAsync(tenant.TenantId, cancellationToken);

        var user = new ApplicationUser {
            Id = Guid.NewGuid(),
            UserName = email,
            Email = email,
            EmailConfirmed = true,
            TenantId = tenant.TenantId,
            IsActive = true
        };
        var created = await _userManager.CreateAsync(user, password);
        if (!created.Succeeded) {
            throw new InvalidOperationException(JoinErrors(created.Errors));
        }

        await _rbac.AssignSystemRoleAsync(tenant.TenantId, user.Id, DefaultRoles.Owner, cancellationToken);

        var principal = new System.Security.Claims.ClaimsPrincipal(new System.Security.Claims.ClaimsIdentity([
            new System.Security.Claims.Claim(System.Security.Claims.ClaimTypes.NameIdentifier, user.Id.ToString())
        ], "setup"));
        var access = await _permissions.GetEffectiveAccessAsync(principal, cancellationToken);
        var response = new AuthUserResponse(
            user.Id,
            user.Email ?? email,
            user.TenantId,
            tenant.Subdomain,
            user.FirstName,
            user.LastName,
            new List<string> { "Owner" },
            access.Permissions,
            access.AllClients,
            access.ClientIds);

        await _signInManager.SignInWithClaimsAsync(user, isPersistent: true, new List<Claim> {
            new("tenant_id", user.TenantId.ToString()),
            new("tenant_subdomain", tenant.Subdomain)
        });

        return new SetupCompletion(true, false, false, false, null, response);
    }

    public async Task<string?> ValidatePasswordAsync(string email, string password) {
        var probe = new ApplicationUser { UserName = email, Email = email };
        foreach (var validator in _userManager.PasswordValidators) {
            var valid = await validator.ValidateAsync(_userManager, probe, password);
            if (!valid.Succeeded) {
                return JoinErrors(valid.Errors);
            }
        }

        return null;
    }

    private async Task EnsureRolesAsync() {
        foreach (var role in new[] { AppRoles.TenantAdmin, AppRoles.PlatformAdmin }) {
            if (!await _roleManager.RoleExistsAsync(role)) {
                await _roleManager.CreateAsync(new IdentityRole<Guid> {
                    Id = Guid.NewGuid(),
                    Name = role,
                    NormalizedName = role.ToUpperInvariant()
                });
            }
        }
    }

    internal static string ToSubdomain(string companyName) {
        var builder = new StringBuilder();
        var pendingHyphen = false;
        foreach (var c in companyName.Trim().ToLowerInvariant()) {
            var isSlugChar = c is >= 'a' and <= 'z' or >= '0' and <= '9';
            if (isSlugChar) {
                if (pendingHyphen && builder.Length > 0) {
                    builder.Append('-');
                }

                pendingHyphen = false;
                builder.Append(c);
            } else {
                pendingHyphen = true;
            }

            if (builder.Length >= 40) {
                break;
            }
        }

        var slug = builder.ToString().Trim('-');
        if (slug.Length < 2) {
            slug = "org";
        }

        if (ReservedSubdomains.Contains(slug)) {
            slug += "-msp";
        }

        return slug;
    }

    private static string JoinErrors(IEnumerable<IdentityError> errors) {
        return string.Join(" ", errors.Select(error => error.Description));
    }

    private static SetupCompletion AlreadySetUp() {
        return new SetupCompletion(false, true, false, false, null, null);
    }

    private static SetupCompletion Disabled() {
        return new SetupCompletion(false, false, true, false, null, null);
    }
}

using System.Security.Claims;
using System.Text.Encodings.Web;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using mspdashboard.Core.Contracts;
using mspdashboard.Identity;
using mspdashboard.Identity.Contracts;
using mspdashboard.Identity.Entities;
using mspdashboard.Identity.Security;

namespace mspdashboard.Host.Authentication;

public sealed class ApiKeyAuthenticationHandler : AuthenticationHandler<AuthenticationSchemeOptions> {
    private readonly IApiKeyAuthenticator _apiKeys;
    private readonly ITenantLookup _tenants;
    private readonly UserManager<ApplicationUser> _userManager;
    private readonly IUserClaimsPrincipalFactory<ApplicationUser> _claimsFactory;

    public ApiKeyAuthenticationHandler(
        IOptionsMonitor<AuthenticationSchemeOptions> options,
        ILoggerFactory logger,
        UrlEncoder encoder,
        IApiKeyAuthenticator apiKeys,
        ITenantLookup tenants,
        UserManager<ApplicationUser> userManager,
        IUserClaimsPrincipalFactory<ApplicationUser> claimsFactory)
        : base(options, logger, encoder) {
        _apiKeys = apiKeys;
        _tenants = tenants;
        _userManager = userManager;
        _claimsFactory = claimsFactory;
    }

    protected override async Task<AuthenticateResult> HandleAuthenticateAsync() {
        var rawKey = ExtractKey(Request);
        if (rawKey is null) {
            return AuthenticateResult.NoResult();
        }

        if (!ApiKeyFormat.TryParse(rawKey, out var prefix, out var secret)) {
            return AuthenticateResult.Fail("Malformed API key.");
        }

        var authenticated = await _apiKeys.AuthenticateAsync(prefix, secret, Context.RequestAborted);
        if (!authenticated.Succeeded || authenticated.ApiKey is null || authenticated.UserId is null) {
            return AuthenticateResult.Fail(authenticated.Failure ?? "Invalid API key.");
        }

        var user = await _userManager.Users
            .IgnoreQueryFilters()
            .FirstOrDefaultAsync(u => u.Id == authenticated.UserId.Value, Context.RequestAborted);

        if (user is null || !user.IsActive) {
            return AuthenticateResult.Fail("API key user is inactive or missing.");
        }

        var tenant = await _tenants.FindActiveByIdAsync(user.TenantId, Context.RequestAborted);
        if (tenant is null) {
            return AuthenticateResult.Fail("API key tenant is inactive or missing.");
        }

        var principal = await _claimsFactory.CreateAsync(user);
        var sourceIdentity = (ClaimsIdentity)principal.Identity!;
        var identity = new ClaimsIdentity(
            sourceIdentity.Claims,
            ApiKeyDefaults.AuthenticationScheme,
            sourceIdentity.NameClaimType,
            sourceIdentity.RoleClaimType);

        identity.AddClaim(new Claim(TenantClaimMatching.TenantIdClaimType, user.TenantId.ToString()));
        identity.AddClaim(new Claim(TenantClaimMatching.TenantSubdomainClaimType, tenant.Subdomain));
        identity.AddClaim(new Claim(ApiKeyDefaults.ApiKeyIdClaimType, authenticated.ApiKey.ApiKeyId.ToString()));

        await TryTouchLastUsedAsync(authenticated.ApiKey.ApiKeyId, authenticated.ApiKey.LastUsedAt);

        var ticket = new AuthenticationTicket(
            new ClaimsPrincipal(identity),
            ApiKeyDefaults.AuthenticationScheme);
        return AuthenticateResult.Success(ticket);
    }

    protected override Task HandleChallengeAsync(AuthenticationProperties properties) {
        Response.StatusCode = StatusCodes.Status401Unauthorized;
        Response.Headers.WWWAuthenticate = ApiKeyDefaults.AuthenticationScheme;
        return Task.CompletedTask;
    }

    private static string? ExtractKey(HttpRequest request) {
        if (request.Headers.TryGetValue(ApiKeyDefaults.HeaderName, out var headerValues)) {
            var header = headerValues.ToString();
            if (!string.IsNullOrWhiteSpace(header)) {
                return header.Trim();
            }
        }

        var authorization = request.Headers.Authorization.ToString();
        if (!string.IsNullOrEmpty(authorization) &&
            authorization.StartsWith(
                ApiKeyDefaults.AuthorizationScheme + " ",
                StringComparison.OrdinalIgnoreCase)) {
            return authorization[(ApiKeyDefaults.AuthorizationScheme.Length + 1)..].Trim();
        }

        return null;
    }

    private async Task TryTouchLastUsedAsync(Guid apiKeyId, DateTime? lastUsedAt) {
        try {
            await _apiKeys.TouchLastUsedAsync(apiKeyId, lastUsedAt, Context.RequestAborted);
        } catch (Exception ex) {
            Logger.LogDebug(ex, "Failed to update LastUsedAt for API key {ApiKeyId}", apiKeyId);
        }
    }
}

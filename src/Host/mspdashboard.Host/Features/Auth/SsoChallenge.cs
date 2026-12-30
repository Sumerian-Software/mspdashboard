using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Wolverine.Attributes;
using Wolverine.Http;
using mspdashboard.Host.Authentication;
using mspdashboard.Identity.Contracts;
using mspdashboard.Identity.Data;

namespace mspdashboard.Host.Features.Auth;

[Transactional(typeof(IdentityDbContext))]

public static class SsoChallengeHandler {
    [AllowAnonymous]
    [WolverineGet("/api/auth/sso/{providerId:guid}/challenge")]
    public static async Task<IResult> Handle(
        Guid providerId,
        [FromQuery] string? returnUrl,
        HttpContext httpContext,
        ISsoProviderRuntime ssoProviders,
        DynamicOidcSchemeManager schemeManager,
        CancellationToken cancellationToken) {
        var provider = await ssoProviders.FindEnabledAsync(providerId, cancellationToken);
        if (provider is null) {
            return Results.NotFound(new { error = "SSO provider not found." });
        }

        if (!await schemeManager.EnsureSchemeAsync(providerId, cancellationToken)) {
            return Results.NotFound(new { error = "SSO provider not found." });
        }

        var safeReturn = string.IsNullOrWhiteSpace(returnUrl) || !returnUrl.StartsWith('/')
            ? "/"
            : returnUrl;

        var properties = new AuthenticationProperties {
            RedirectUri = $"/api/auth/sso/complete?returnUrl={Uri.EscapeDataString(safeReturn)}"
        };
        properties.Items["providerId"] = providerId.ToString("N");
        properties.Items["tenantId"] = provider.TenantId.ToString("N");

        var scheme = SsoSchemeNames.ForProvider(providerId);
        return Results.Challenge(properties, [scheme]);
    }
}

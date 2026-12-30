using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Wolverine.Attributes;
using Wolverine.Http;
using mspdashboard.Host.Services;
using mspdashboard.Identity.Data;

namespace mspdashboard.Host.Features.Auth;

[Transactional(typeof(IdentityDbContext))]

public static class SsoCompleteHandler {
    [AllowAnonymous]
    [WolverineGet("/api/auth/sso/complete")]
    public static async Task<IResult> Handle(
        [FromQuery] string? returnUrl,
        HttpContext httpContext,
        IExternalLoginService externalLogin) {
        var redirect = await externalLogin.CompleteExternalLoginAsync(httpContext, returnUrl);
        return Results.Redirect(redirect);
    }
}

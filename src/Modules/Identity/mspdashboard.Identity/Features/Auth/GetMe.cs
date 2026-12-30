using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Wolverine.Attributes;
using Wolverine.Http;
using mspdashboard.Identity.Data;
using mspdashboard.Identity.Services;

namespace mspdashboard.Identity.Features.Auth;

[Transactional(typeof(IdentityDbContext))]

public static class GetMeHandler {
    [Authorize]
    [WolverineGet("/api/auth/me")]
    public static async Task<IResult> Handle(ClaimsPrincipal principal, IPortalAuthService auth) {
        var user = await auth.GetCurrentUserAsync(principal);
        if (user is null) {
            return Results.Unauthorized();
        }

        return Results.Ok(user);
    }
}

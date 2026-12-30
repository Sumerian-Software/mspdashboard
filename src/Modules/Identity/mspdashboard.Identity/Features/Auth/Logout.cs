using Microsoft.AspNetCore.Authorization;
using Wolverine.Attributes;
using Wolverine.Http;
using mspdashboard.Identity.Data;
using mspdashboard.Identity.Services;

namespace mspdashboard.Identity.Features.Auth;

[Transactional(typeof(IdentityDbContext))]

public static class LogoutHandler {
    [Authorize]
    [WolverinePost("/api/auth/logout")]
    public static async Task<IResult> Handle(IPortalAuthService auth) {
        await auth.LogoutAsync();
        return Results.Ok(new { success = true });
    }
}

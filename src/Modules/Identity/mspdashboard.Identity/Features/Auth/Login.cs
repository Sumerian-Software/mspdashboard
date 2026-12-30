using Microsoft.AspNetCore.Authorization;
using Wolverine.Attributes;
using Wolverine.Http;
using mspdashboard.Identity.Data;
using mspdashboard.Identity.Services;

namespace mspdashboard.Identity.Features.Auth;

[Transactional(typeof(IdentityDbContext))]

public static class LoginHandler {
    [AllowAnonymous]
    [WolverinePost("/api/auth/login")]
    public static async Task<IResult> Handle(
        LoginRequest request,
        IPortalAuthService auth,
        CancellationToken cancellationToken) {
        var result = await auth.LoginAsync(request, cancellationToken);
        if (result.LockedOut) {
            return Results.Problem(
                title: "Account locked",
                detail: result.Error,
                statusCode: StatusCodes.Status423Locked);
        }

        if (!result.Succeeded || result.User is null) {
            return Results.Unauthorized();
        }

        return Results.Ok(new LoginResponse(result.User));
    }
}

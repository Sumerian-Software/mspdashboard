using Microsoft.AspNetCore.Authorization;
using Wolverine.Attributes;
using Wolverine.Http;
using mspdashboard.Identity.Data;
using mspdashboard.Identity.Infrastructure;
using mspdashboard.Identity.Services;

namespace mspdashboard.Identity.Features.Auth;

[Transactional(typeof(IdentityDbContext))]
public static class ResetPasswordHandler {
    [AllowAnonymous]
    [WolverinePost("/api/auth/reset-password")]
    public static async Task<IResult> Handle(
        ResetPasswordRequest request,
        IPasswordResetService resets,
        CancellationToken cancellationToken) {
        var (succeeded, error) = await resets.ResetAsync(request, cancellationToken);
        if (!succeeded) {
            return Results.Json(
                Problems.BadRequest(error ?? "This reset code is invalid or has expired."),
                statusCode: StatusCodes.Status400BadRequest);
        }

        return Results.Ok(new { message = "Password updated. Sign in with the new password." });
    }
}

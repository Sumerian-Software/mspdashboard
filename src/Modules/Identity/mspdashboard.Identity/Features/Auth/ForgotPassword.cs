using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Wolverine.Attributes;
using Wolverine.Http;
using mspdashboard.Identity.Data;
using mspdashboard.Identity.Services;

namespace mspdashboard.Identity.Features.Auth;

[Transactional(typeof(IdentityDbContext))]
public static class ForgotPasswordHandler {
    public const string GenericMessage = "If that account exists, a reset code was sent.";
    public const string MailNotConfiguredMessage = "Password reset mail is not configured.";

    [AllowAnonymous]
    [WolverinePost("/api/auth/forgot-password")]
    public static async Task<IResult> Handle(
        ForgotPasswordRequest request,
        IPasswordResetService resets,
        CancellationToken cancellationToken) {
        if (!resets.IsMailConfigured) {
            return Results.Json(
                new ProblemDetails {
                    Status = StatusCodes.Status503ServiceUnavailable,
                    Title = "Service unavailable",
                    Detail = MailNotConfiguredMessage
                },
                statusCode: StatusCodes.Status503ServiceUnavailable);
        }

        await resets.RequestAsync(request, cancellationToken);
        return Results.Ok(new { message = GenericMessage });
    }
}

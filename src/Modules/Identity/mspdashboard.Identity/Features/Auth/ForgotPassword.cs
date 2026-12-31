using Microsoft.AspNetCore.Authorization;
using Wolverine.Attributes;
using Wolverine.Http;
using mspdashboard.Identity.Data;
using mspdashboard.Identity.Services;

namespace mspdashboard.Identity.Features.Auth;

[Transactional(typeof(IdentityDbContext))]
public static class ForgotPasswordHandler {
    public const string GenericMessage = "If that account exists, a reset email was sent.";

    [AllowAnonymous]
    [WolverinePost("/api/auth/forgot-password")]
    public static async Task<IResult> Handle(
        ForgotPasswordRequest request,
        IPasswordResetService resets,
        CancellationToken cancellationToken) {
        await resets.RequestAsync(request, cancellationToken);
        return Results.Ok(new { message = GenericMessage });
    }
}

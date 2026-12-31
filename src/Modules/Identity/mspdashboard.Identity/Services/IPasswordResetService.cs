using mspdashboard.Identity.Features.Auth;

namespace mspdashboard.Identity.Services;

public interface IPasswordResetService {
    Task RequestAsync(ForgotPasswordRequest request, CancellationToken cancellationToken);

    Task<(bool Succeeded, string? Error)> ResetAsync(
        ResetPasswordRequest request,
        CancellationToken cancellationToken);
}

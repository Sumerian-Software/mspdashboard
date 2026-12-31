using mspdashboard.Identity.Features.Auth;

namespace mspdashboard.Identity.Services;

public interface IPasswordResetService {
    bool IsMailConfigured { get; }

    Task RequestAsync(ForgotPasswordRequest request, CancellationToken cancellationToken);

    Task<(bool Succeeded, string? Error)> ResetAsync(
        ResetPasswordRequest request,
        CancellationToken cancellationToken);
}

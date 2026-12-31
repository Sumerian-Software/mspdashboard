using mspdashboard.Identity.Entities;

namespace mspdashboard.Identity.Services;

public interface IAuthEmailService {
    Task SendInviteAsync(ApplicationUser user, CancellationToken cancellationToken);

    Task SendPasswordResetAsync(
        ApplicationUser user,
        string resetCode,
        string resetPageUrl,
        CancellationToken cancellationToken);
}

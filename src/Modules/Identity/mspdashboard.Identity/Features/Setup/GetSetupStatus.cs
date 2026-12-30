using Microsoft.AspNetCore.Authorization;
using Wolverine.Attributes;
using Wolverine.Http;
using mspdashboard.Identity.Data;
using mspdashboard.Identity.Services;

namespace mspdashboard.Identity.Features.Setup;

[Transactional(typeof(IdentityDbContext))]

public static class GetSetupStatusHandler {
    [AllowAnonymous]
    [WolverineGet("/api/setup/status")]
    public static async Task<SetupStatusResponse> Handle(
        ISetupService setup,
        CancellationToken cancellationToken) {
        var required = await setup.IsSetupRequiredAsync(cancellationToken);
        return new SetupStatusResponse(required);
    }
}

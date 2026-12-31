using System.Security.Claims;
using Microsoft.AspNetCore.Http;
using mspdashboard.Identity.Contracts;
using mspdashboard.Integrations.Contracts;

namespace mspdashboard.Integrations.Features.Estate;

internal static class EstateAccess {
    public static async Task<(PermissionGrant Grant, IResult? Error)> RequireAsync(
        IPermissionChecker permissions,
        ClaimsPrincipal user,
        string permission,
        Guid? clientId,
        CancellationToken cancellationToken) {
        var grant = await permissions.GetGrantAsync(user, permission, cancellationToken);
        if (!grant.Allowed) {
            return (grant, Results.Forbid());
        }

        if (clientId is not null && !grant.AllowsClient(clientId.Value)) {
            return (grant, Results.Forbid());
        }

        return (grant, null);
    }

    public static EstateClientScope Scope(PermissionGrant grant) =>
        EstateClientScope.FromGrant(grant.AllClients, grant.ClientIds);
}

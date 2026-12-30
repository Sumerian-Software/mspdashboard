using Microsoft.AspNetCore.Authorization;
using Wolverine.Attributes;
using Wolverine.Http;
using mspdashboard.Identity.Data;
using mspdashboard.Identity.Services;

namespace mspdashboard.Identity.Features.ApiKeys;

[Transactional(typeof(IdentityDbContext))]

public static class RevokeApiKeyHandler {
    [Authorize]
    [WolverineDelete("/api/auth/api-keys/{id:guid}")]
    public static async Task<IResult> Handle(
        Guid id,
        HttpContext httpContext,
        IApiKeyService apiKeys,
        CancellationToken cancellationToken) {
        var revoked = await apiKeys.RevokeAsync(httpContext.User, id, cancellationToken);
        return revoked
            ? Results.NoContent()
            : Results.Problem(
                title: "Not found",
                detail: "API key was not found.",
                statusCode: StatusCodes.Status404NotFound);
    }
}

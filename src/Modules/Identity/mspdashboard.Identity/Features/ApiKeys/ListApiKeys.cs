using Microsoft.AspNetCore.Authorization;
using Wolverine.Attributes;
using Wolverine.Http;
using mspdashboard.Identity.Data;
using mspdashboard.Identity.Services;

namespace mspdashboard.Identity.Features.ApiKeys;

[Transactional(typeof(IdentityDbContext))]

public static class ListApiKeysHandler {
    [Authorize]
    [WolverineGet("/api/auth/api-keys")]
    public static async Task<IResult> Handle(
        HttpContext httpContext,
        IApiKeyService apiKeys,
        CancellationToken cancellationToken) {
        var keys = await apiKeys.ListAsync(httpContext.User, cancellationToken);
        return Results.Ok(keys);
    }
}

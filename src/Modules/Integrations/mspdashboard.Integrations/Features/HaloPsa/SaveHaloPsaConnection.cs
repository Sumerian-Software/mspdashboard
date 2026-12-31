using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Wolverine.Attributes;
using Wolverine.Http;
using mspdashboard.Integrations.Data;
using mspdashboard.Integrations.Infrastructure;
using mspdashboard.Integrations.Services;

namespace mspdashboard.Integrations.Features.HaloPsa;

[Transactional(typeof(IntegrationsDbContext))]

public static class SaveHaloPsaConnectionHandler {
    public static ProblemDetails Validate(IHaloPsaAdminService halo) {
        return halo.HasTenantContext
            ? WolverineContinue.NoProblems
            : Problems.BadRequest("Tenant context is required.");
    }

    [Authorize(Policy = "perm:integrations.manage")]
    [WolverinePut("/api/admin/integrations/halopsa")]
    public static async Task<IResult> Handle(
        SaveHaloPsaConnectionRequest request,
        IHaloPsaAdminService halo,
        CancellationToken cancellationToken) {
        var (connection, error) = await halo.SaveAsync(request, cancellationToken);
        if (error is not null) {
            return Results.Json(Problems.BadRequest(error), statusCode: StatusCodes.Status400BadRequest);
        }

        return Results.Ok(connection);
    }
}

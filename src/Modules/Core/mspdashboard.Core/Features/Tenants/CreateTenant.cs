using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Wolverine;
using Wolverine.Attributes;
using Wolverine.Http;
using mspdashboard.Core.Contracts;
using mspdashboard.Core.Data;
using mspdashboard.Core.Infrastructure;

namespace mspdashboard.Core.Features.Tenants;

[Transactional(typeof(ApplicationDbContext))]

public static class CreateTenantHandler {
    public static async Task<ProblemDetails> ValidateAsync(
        CreateTenantCommand command,
        ApplicationDbContext dbContext,
        CancellationToken cancellationToken) {
        var exists = await dbContext.Tenants
            .AsNoTracking()
            .AnyAsync(t => t.Subdomain == command.Subdomain, cancellationToken);

        return exists
            ? Problems.Conflict($"A tenant with subdomain '{command.Subdomain}' already exists.")
            : WolverineContinue.NoProblems;
    }

    [Authorize(Policy = "PlatformAdmin")]
    [WolverinePost("/api/tenants")]
    public static async Task<TenantCreatedResponse> Handle(
        CreateTenantCommand command,
        IMessageBus bus,
        CancellationToken cancellationToken) {
        var result = await bus.InvokeAsync<CreateTenantResult>(
            new CreateTenantMessage(
                command.Subdomain,
                command.CompanyName,
                command.ContactEmail,
                command.ContactPhone),
            cancellationToken);

        if (!result.Succeeded || result.Tenant is null) {
            throw new InvalidOperationException(result.Error ?? "The tenant could not be created.");
        }

        return result.Tenant;
    }
}

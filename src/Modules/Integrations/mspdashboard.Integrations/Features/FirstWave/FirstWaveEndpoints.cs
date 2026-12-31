using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Wolverine.Attributes;
using Wolverine.Http;
using mspdashboard.Integrations.Data;
using mspdashboard.Integrations.Infrastructure;
using mspdashboard.Integrations.Services;
using static mspdashboard.Integrations.Features.FirstWave.FirstWaveEndpointHelpers;

namespace mspdashboard.Integrations.Features.FirstWave;

[Transactional(typeof(IntegrationsDbContext))]
public static class FirstWaveCatalogHandler {
    [Authorize(Policy = "perm-any:tools.read|integrations.manage")]
    [WolverineGet("/api/integrations/status")]
    public static async Task<IResult> Handle(IntegrationsCatalogService catalog, CancellationToken cancellationToken) {
        if (!catalog.HasTenantContext) {
            return Results.BadRequest(new { error = "Tenant context is required." });
        }

        return Results.Ok(await catalog.GetAsync(cancellationToken));
    }
}

[Transactional(typeof(IntegrationsDbContext))]
public static class NinjaOneEndpoints {
    [Authorize(Policy = "perm:integrations.manage")]
    [WolverineGet("/api/admin/integrations/ninjaone")]
    public static Task<IResult> Get(NinjaOneAdminService service, CancellationToken cancellationToken) =>
        GetAsync(service, service.GetAsync, cancellationToken);

    [Authorize(Policy = "perm:tools.read")]
    [WolverineGet("/api/integrations/ninjaone/status")]
    public static Task<IResult> Status(NinjaOneAdminService service, CancellationToken cancellationToken) =>
        StatusAsync(service, service.GetStatusAsync, cancellationToken);

    [Authorize(Policy = "perm:integrations.manage")]
    [WolverinePut("/api/admin/integrations/ninjaone")]
    public static Task<IResult> Save(
        SaveNinjaOneConnectionRequest request,
        NinjaOneAdminService service,
        CancellationToken cancellationToken) =>
        SaveAsync(service, () => service.SaveAsync(request, cancellationToken));

    [Authorize(Policy = "perm:integrations.manage")]
    [WolverinePost("/api/admin/integrations/ninjaone/check")]
    public static Task<IResult> Check(NinjaOneAdminService service, CancellationToken cancellationToken) =>
        ResultAsync(service, () => service.CheckAsync(cancellationToken));

    [Authorize(Policy = "perm:integrations.manage")]
    [WolverinePost("/api/admin/integrations/ninjaone/sync")]
    public static Task<IResult> Sync(NinjaOneAdminService service, CancellationToken cancellationToken) =>
        ResultAsync(service, () => service.SyncAsync(cancellationToken));

    [Authorize(Policy = "perm:integrations.manage")]
    [WolverineGet("/api/admin/integrations/ninjaone/records")]
    public static Task<IResult> Records(NinjaOneAdminService service, CancellationToken cancellationToken) =>
        RecordsAsync(service, NinjaOneAdminService.Provider, service.ListRecordsAsync, cancellationToken);
}

[Transactional(typeof(IntegrationsDbContext))]
public static class MicrosoftGraphEndpoints {
    [Authorize(Policy = "perm:integrations.manage")]
    [WolverineGet("/api/admin/integrations/microsoft-graph")]
    public static Task<IResult> Get(MicrosoftGraphAdminService service, CancellationToken cancellationToken) =>
        GetAsync(service, service.GetAsync, cancellationToken);

    [Authorize(Policy = "perm:tools.read")]
    [WolverineGet("/api/integrations/microsoft-graph/status")]
    public static Task<IResult> Status(MicrosoftGraphAdminService service, CancellationToken cancellationToken) =>
        StatusAsync(service, service.GetStatusAsync, cancellationToken);

    [Authorize(Policy = "perm:integrations.manage")]
    [WolverinePut("/api/admin/integrations/microsoft-graph")]
    public static Task<IResult> Save(
        SaveMicrosoftGraphConnectionRequest request,
        MicrosoftGraphAdminService service,
        CancellationToken cancellationToken) =>
        SaveAsync(service, () => service.SaveAsync(request, cancellationToken));

    [Authorize(Policy = "perm:integrations.manage")]
    [WolverinePost("/api/admin/integrations/microsoft-graph/check")]
    public static Task<IResult> Check(MicrosoftGraphAdminService service, CancellationToken cancellationToken) =>
        ResultAsync(service, () => service.CheckAsync(cancellationToken));

    [Authorize(Policy = "perm:integrations.manage")]
    [WolverinePost("/api/admin/integrations/microsoft-graph/sync")]
    public static Task<IResult> Sync(MicrosoftGraphAdminService service, CancellationToken cancellationToken) =>
        ResultAsync(service, () => service.SyncAsync(cancellationToken));

    [Authorize(Policy = "perm:integrations.manage")]
    [WolverineGet("/api/admin/integrations/microsoft-graph/records")]
    public static Task<IResult> Records(MicrosoftGraphAdminService service, CancellationToken cancellationToken) =>
        RecordsAsync(service, MicrosoftGraphAdminService.Provider, service.ListRecordsAsync, cancellationToken);
}

[Transactional(typeof(IntegrationsDbContext))]
public static class HuntressEndpoints {
    [Authorize(Policy = "perm:integrations.manage")]
    [WolverineGet("/api/admin/integrations/huntress")]
    public static Task<IResult> Get(HuntressAdminService service, CancellationToken cancellationToken) =>
        GetAsync(service, service.GetAsync, cancellationToken);

    [Authorize(Policy = "perm:tools.read")]
    [WolverineGet("/api/integrations/huntress/status")]
    public static Task<IResult> Status(HuntressAdminService service, CancellationToken cancellationToken) =>
        StatusAsync(service, service.GetStatusAsync, cancellationToken);

    [Authorize(Policy = "perm:integrations.manage")]
    [WolverinePut("/api/admin/integrations/huntress")]
    public static Task<IResult> Save(
        SaveHuntressConnectionRequest request,
        HuntressAdminService service,
        CancellationToken cancellationToken) =>
        SaveAsync(service, () => service.SaveAsync(request, cancellationToken));

    [Authorize(Policy = "perm:integrations.manage")]
    [WolverinePost("/api/admin/integrations/huntress/check")]
    public static Task<IResult> Check(HuntressAdminService service, CancellationToken cancellationToken) =>
        ResultAsync(service, () => service.CheckAsync(cancellationToken));

    [Authorize(Policy = "perm:integrations.manage")]
    [WolverinePost("/api/admin/integrations/huntress/sync")]
    public static Task<IResult> Sync(HuntressAdminService service, CancellationToken cancellationToken) =>
        ResultAsync(service, () => service.SyncAsync(cancellationToken));

    [Authorize(Policy = "perm:integrations.manage")]
    [WolverineGet("/api/admin/integrations/huntress/records")]
    public static Task<IResult> Records(HuntressAdminService service, CancellationToken cancellationToken) =>
        RecordsAsync(service, HuntressAdminService.Provider, service.ListRecordsAsync, cancellationToken);
}

[Transactional(typeof(IntegrationsDbContext))]
public static class ConnectWiseEndpoints {
    [Authorize(Policy = "perm:integrations.manage")]
    [WolverineGet("/api/admin/integrations/connectwise")]
    public static Task<IResult> Get(ConnectWiseAdminService service, CancellationToken cancellationToken) =>
        GetAsync(service, service.GetAsync, cancellationToken);

    [Authorize(Policy = "perm:tools.read")]
    [WolverineGet("/api/integrations/connectwise/status")]
    public static Task<IResult> Status(ConnectWiseAdminService service, CancellationToken cancellationToken) =>
        StatusAsync(service, service.GetStatusAsync, cancellationToken);

    [Authorize(Policy = "perm:integrations.manage")]
    [WolverinePut("/api/admin/integrations/connectwise")]
    public static Task<IResult> Save(
        SaveConnectWiseConnectionRequest request,
        ConnectWiseAdminService service,
        CancellationToken cancellationToken) =>
        SaveAsync(service, () => service.SaveAsync(request, cancellationToken));

    [Authorize(Policy = "perm:integrations.manage")]
    [WolverinePost("/api/admin/integrations/connectwise/check")]
    public static Task<IResult> Check(ConnectWiseAdminService service, CancellationToken cancellationToken) =>
        ResultAsync(service, () => service.CheckAsync(cancellationToken));

    [Authorize(Policy = "perm:integrations.manage")]
    [WolverinePost("/api/admin/integrations/connectwise/sync")]
    public static Task<IResult> Sync(ConnectWiseAdminService service, CancellationToken cancellationToken) =>
        ResultAsync(service, () => service.SyncAsync(cancellationToken));

    [Authorize(Policy = "perm:integrations.manage")]
    [WolverineGet("/api/admin/integrations/connectwise/records")]
    public static Task<IResult> Records(ConnectWiseAdminService service, CancellationToken cancellationToken) =>
        RecordsAsync(service, ConnectWiseAdminService.Provider, service.ListRecordsAsync, cancellationToken);
}

[Transactional(typeof(IntegrationsDbContext))]
public static class AutotaskEndpoints {
    [Authorize(Policy = "perm:integrations.manage")]
    [WolverineGet("/api/admin/integrations/autotask")]
    public static Task<IResult> Get(AutotaskAdminService service, CancellationToken cancellationToken) =>
        GetAsync(service, service.GetAsync, cancellationToken);

    [Authorize(Policy = "perm:tools.read")]
    [WolverineGet("/api/integrations/autotask/status")]
    public static Task<IResult> Status(AutotaskAdminService service, CancellationToken cancellationToken) =>
        StatusAsync(service, service.GetStatusAsync, cancellationToken);

    [Authorize(Policy = "perm:integrations.manage")]
    [WolverinePut("/api/admin/integrations/autotask")]
    public static Task<IResult> Save(
        SaveAutotaskConnectionRequest request,
        AutotaskAdminService service,
        CancellationToken cancellationToken) =>
        SaveAsync(service, () => service.SaveAsync(request, cancellationToken));

    [Authorize(Policy = "perm:integrations.manage")]
    [WolverinePost("/api/admin/integrations/autotask/check")]
    public static Task<IResult> Check(AutotaskAdminService service, CancellationToken cancellationToken) =>
        ResultAsync(service, () => service.CheckAsync(cancellationToken));

    [Authorize(Policy = "perm:integrations.manage")]
    [WolverinePost("/api/admin/integrations/autotask/sync")]
    public static Task<IResult> Sync(AutotaskAdminService service, CancellationToken cancellationToken) =>
        ResultAsync(service, () => service.SyncAsync(cancellationToken));

    [Authorize(Policy = "perm:integrations.manage")]
    [WolverineGet("/api/admin/integrations/autotask/records")]
    public static Task<IResult> Records(AutotaskAdminService service, CancellationToken cancellationToken) =>
        RecordsAsync(service, AutotaskAdminService.Provider, service.ListRecordsAsync, cancellationToken);
}

[Transactional(typeof(IntegrationsDbContext))]
public static class ItGlueEndpoints {
    [Authorize(Policy = "perm:integrations.manage")]
    [WolverineGet("/api/admin/integrations/itglue")]
    public static Task<IResult> Get(ItGlueAdminService service, CancellationToken cancellationToken) =>
        GetAsync(service, service.GetAsync, cancellationToken);

    [Authorize(Policy = "perm:tools.read")]
    [WolverineGet("/api/integrations/itglue/status")]
    public static Task<IResult> Status(ItGlueAdminService service, CancellationToken cancellationToken) =>
        StatusAsync(service, service.GetStatusAsync, cancellationToken);

    [Authorize(Policy = "perm:integrations.manage")]
    [WolverinePut("/api/admin/integrations/itglue")]
    public static Task<IResult> Save(
        SaveItGlueConnectionRequest request,
        ItGlueAdminService service,
        CancellationToken cancellationToken) =>
        SaveAsync(service, () => service.SaveAsync(request, cancellationToken));

    [Authorize(Policy = "perm:integrations.manage")]
    [WolverinePost("/api/admin/integrations/itglue/check")]
    public static Task<IResult> Check(ItGlueAdminService service, CancellationToken cancellationToken) =>
        ResultAsync(service, () => service.CheckAsync(cancellationToken));

    [Authorize(Policy = "perm:integrations.manage")]
    [WolverinePost("/api/admin/integrations/itglue/sync")]
    public static Task<IResult> Sync(ItGlueAdminService service, CancellationToken cancellationToken) =>
        ResultAsync(service, () => service.SyncAsync(cancellationToken));

    [Authorize(Policy = "perm:integrations.manage")]
    [WolverineGet("/api/admin/integrations/itglue/records")]
    public static Task<IResult> Records(ItGlueAdminService service, CancellationToken cancellationToken) =>
        RecordsAsync(service, ItGlueAdminService.Provider, service.ListRecordsAsync, cancellationToken);
}

[Transactional(typeof(IntegrationsDbContext))]
public static class QuickBooksEndpoints {
    [Authorize(Policy = "perm-any:billing.manage|integrations.manage")]
    [WolverineGet("/api/admin/integrations/quickbooks")]
    public static Task<IResult> Get(QuickBooksAdminService service, CancellationToken cancellationToken) =>
        GetAsync(service, service.GetAsync, cancellationToken);

    [Authorize(Policy = "perm-any:billing.read|tools.read|integrations.manage")]
    [WolverineGet("/api/integrations/quickbooks/status")]
    public static Task<IResult> Status(QuickBooksAdminService service, CancellationToken cancellationToken) =>
        StatusAsync(service, service.GetStatusAsync, cancellationToken);

    [Authorize(Policy = "perm-any:billing.manage|integrations.manage")]
    [WolverinePut("/api/admin/integrations/quickbooks")]
    public static Task<IResult> Save(
        SaveQuickBooksConnectionRequest request,
        QuickBooksAdminService service,
        CancellationToken cancellationToken) =>
        SaveAsync(service, () => service.SaveAsync(request, cancellationToken));

    [Authorize(Policy = "perm-any:billing.manage|integrations.manage")]
    [WolverineGet("/api/admin/integrations/quickbooks/authorize")]
    public static async Task<IResult> Authorize(QuickBooksAdminService service, CancellationToken cancellationToken) {
        if (!service.HasTenantContext) {
            return Results.BadRequest(new { error = "Tenant context is required." });
        }

        var (url, error) = await service.BeginConsentAsync(cancellationToken);
        if (error is not null) {
            return Results.Json(Problems.BadRequest(error), statusCode: StatusCodes.Status400BadRequest);
        }

        return Results.Redirect(url!);
    }

    [Authorize(Policy = "perm-any:billing.manage|integrations.manage")]
    [WolverineGet("/api/integrations/quickbooks/callback")]
    public static async Task<IResult> Callback(
        [FromQuery] string? code,
        [FromQuery] string? realmId,
        [FromQuery] string? state,
        [FromQuery] string? error,
        QuickBooksAdminService service,
        CancellationToken cancellationToken) {
        var (succeeded, message) = await service.CompleteConsentAsync(code, realmId, state, error, cancellationToken);
        var target = succeeded
            ? "/admin/integrations/quickbooks?connected=1"
            : $"/admin/integrations/quickbooks?error={Uri.EscapeDataString(message)}";
        return Results.Redirect(target);
    }

    [Authorize(Policy = "perm-any:billing.manage|integrations.manage")]
    [WolverinePost("/api/admin/integrations/quickbooks/check")]
    public static Task<IResult> Check(QuickBooksAdminService service, CancellationToken cancellationToken) =>
        ResultAsync(service, () => service.CheckAsync(cancellationToken));

    [Authorize(Policy = "perm-any:billing.manage|integrations.manage")]
    [WolverinePost("/api/admin/integrations/quickbooks/sync")]
    public static Task<IResult> Sync(QuickBooksAdminService service, CancellationToken cancellationToken) =>
        ResultAsync(service, () => service.SyncAsync(cancellationToken));

    [Authorize(Policy = "perm-any:billing.manage|integrations.manage")]
    [WolverineGet("/api/admin/integrations/quickbooks/records")]
    public static Task<IResult> Records(QuickBooksAdminService service, CancellationToken cancellationToken) =>
        RecordsAsync(service, QuickBooksAdminService.Provider, service.ListRecordsAsync, cancellationToken);
}

internal static class FirstWaveEndpointHelpers {
    public static async Task<IResult> GetAsync<TService, TDto>(
        TService service,
        Func<CancellationToken, Task<TDto?>> get,
        CancellationToken cancellationToken)
        where TService : IFirstWaveAdminService
        where TDto : class {
        if (!service.HasTenantContext) {
            return Results.BadRequest(new { error = "Tenant context is required." });
        }

        var item = await get(cancellationToken);
        return item is null ? Results.NotFound() : Results.Ok(item);
    }

    public static async Task<IResult> StatusAsync<TService>(
        TService service,
        Func<CancellationToken, Task<VendorStatusDto>> get,
        CancellationToken cancellationToken)
        where TService : IFirstWaveAdminService {
        if (!service.HasTenantContext) {
            return Results.BadRequest(new { error = "Tenant context is required." });
        }

        return Results.Ok(await get(cancellationToken));
    }

    public static async Task<IResult> SaveAsync<TService, TDto>(
        TService service,
        Func<Task<(TDto? Connection, string? Error)>> save)
        where TService : IFirstWaveAdminService {
        if (!service.HasTenantContext) {
            return Results.Json(Problems.BadRequest("Tenant context is required."), statusCode: StatusCodes.Status400BadRequest);
        }

        var (connection, error) = await save();
        if (error is not null) {
            return Results.Json(Problems.BadRequest(error), statusCode: StatusCodes.Status400BadRequest);
        }

        return Results.Ok(connection);
    }

    public static async Task<IResult> ResultAsync<TService, TResult>(
        TService service,
        Func<Task<(TResult? Result, string? Error)>> action)
        where TService : IFirstWaveAdminService
        where TResult : class {
        if (!service.HasTenantContext) {
            return Results.BadRequest(new { error = "Tenant context is required." });
        }

        var (result, error) = await action();
        if (error is not null) {
            return Results.Json(Problems.BadRequest(error), statusCode: StatusCodes.Status400BadRequest);
        }

        return Results.Ok(result);
    }

    public static async Task<IResult> RecordsAsync<TService>(
        TService service,
        string provider,
        Func<CancellationToken, Task<IReadOnlyList<SyncedRecordDto>>> list,
        CancellationToken cancellationToken)
        where TService : IFirstWaveAdminService {
        if (!service.HasTenantContext) {
            return Results.BadRequest(new { error = "Tenant context is required." });
        }

        return Results.Ok(new SyncedRecordListDto(provider, await list(cancellationToken)));
    }
}

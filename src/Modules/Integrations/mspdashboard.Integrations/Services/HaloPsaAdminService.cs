using Microsoft.EntityFrameworkCore;
using mspdashboard.Core.Contracts;
using mspdashboard.Integrations.Contracts;
using mspdashboard.Integrations.Data;
using mspdashboard.Integrations.Entities;
using mspdashboard.Integrations.Features.HaloPsa;
using mspdashboard.Integrations.HaloPsa;
using mspdashboard.Integrations.Security;
using Wolverine;

namespace mspdashboard.Integrations.Services;

public sealed class HaloPsaAdminService : IHaloPsaAdminService {
    private readonly IntegrationsDbContext _db;
    private readonly ITenantContext _tenantContext;
    private readonly IntegrationsTenantResolver _tenantResolver;
    private readonly HaloPsaSecretProtector _secretProtector;
    private readonly HaloPsaClient _haloClient;
    private readonly IMessageBus _bus;

    public HaloPsaAdminService(
        IntegrationsDbContext db,
        ITenantContext tenantContext,
        IntegrationsTenantResolver tenantResolver,
        HaloPsaSecretProtector secretProtector,
        HaloPsaClient haloClient,
        IMessageBus bus) {
        _db = db;
        _tenantContext = tenantContext;
        _tenantResolver = tenantResolver;
        _secretProtector = secretProtector;
        _haloClient = haloClient;
        _bus = bus;
    }

    public bool HasTenantContext => _tenantResolver.EnsureResolved() && _tenantContext.TenantId.HasValue;

    public async Task<HaloPsaConnectionDto?> GetAsync(CancellationToken cancellationToken) {
        var entity = await FindCurrentAsync(asNoTracking: true, cancellationToken);
        return entity is null ? null : ToDto(entity);
    }

    public async Task<HaloPsaConnectionStatusDto> GetStatusAsync(CancellationToken cancellationToken) {
        var entity = await FindCurrentAsync(asNoTracking: true, cancellationToken);
        if (entity is null) {
            return new HaloPsaConnectionStatusDto(
                false,
                null,
                null,
                "No integrations are connected yet.",
                null,
                null);
        }

        if (entity.LastCheckSucceeded is null) {
            return new HaloPsaConnectionStatusDto(
                true,
                null,
                null,
                "HaloPSA credentials are saved. The connection has not been checked yet.",
                null,
                null);
        }

        return new HaloPsaConnectionStatusDto(
            true,
            entity.LastCheckSucceeded,
            entity.LastCheckFailureCode,
            entity.LastCheckMessage,
            entity.LastCheckLiveFact,
            entity.LastCheckedAt);
    }

    public async Task<(HaloPsaConnectionDto? Connection, string? Error)> SaveAsync(
        SaveHaloPsaConnectionRequest request,
        CancellationToken cancellationToken) {
        if (!HaloPsaClient.TryNormalizeInstanceUrl(request.InstanceUrl, out var instance, out var urlError)) {
            return (null, urlError);
        }

        var tenantId = _tenantContext.TenantId!.Value;
        var entity = await _db.HaloPsaConnections
            .FirstOrDefaultAsync(c => c.TenantId == tenantId, cancellationToken);

        if (entity is null) {
            if (string.IsNullOrWhiteSpace(request.ClientSecret)) {
                return (null, "Client secret is required when saving a HaloPSA connection for the first time.");
            }

            entity = new HaloPsaConnection {
                Id = Guid.NewGuid(),
                TenantId = tenantId,
                InstanceUrl = FormatInstanceUrl(instance),
                ClientId = request.ClientId.Trim(),
                ClientSecretProtected = _secretProtector.Protect(request.ClientSecret),
                CreatedAt = DateTime.UtcNow
            };
            _db.HaloPsaConnections.Add(entity);
        } else {
            entity.InstanceUrl = FormatInstanceUrl(instance);
            entity.ClientId = request.ClientId.Trim();
            if (!string.IsNullOrWhiteSpace(request.ClientSecret)) {
                entity.ClientSecretProtected = _secretProtector.Protect(request.ClientSecret);
            }

            entity.LastCheckSucceeded = null;
            entity.LastCheckFailureCode = null;
            entity.LastCheckMessage = null;
            entity.LastCheckLiveFact = null;
            entity.LastCheckedAt = null;
            entity.UpdatedAt = DateTime.UtcNow;
        }

        await _db.SaveChangesAsync(cancellationToken);
        return (ToDto(entity), null);
    }

    public async Task<(HaloPsaCheckResponse? Result, string? Error)> CheckAsync(
        CancellationToken cancellationToken) {
        var entity = await FindCurrentAsync(asNoTracking: false, cancellationToken);
        if (entity is null) {
            return (null, "Save HaloPSA credentials before checking the connection.");
        }

        string clientSecret;
        try {
            clientSecret = _secretProtector.Unprotect(entity.ClientSecretProtected);
        } catch (Exception) {
            return (null, "The stored HaloPSA client secret could not be unprotected.");
        }

        var check = await _haloClient.CheckConnectionAsync(
            entity.InstanceUrl,
            entity.ClientId,
            clientSecret,
            cancellationToken);

        var checkedAt = DateTime.UtcNow;
        entity.LastCheckSucceeded = check.Connected;
        entity.LastCheckFailureCode = check.FailureCode;
        entity.LastCheckMessage = check.Message;
        entity.LastCheckLiveFact = check.LiveFact;
        entity.LastCheckedAt = checkedAt;
        entity.UpdatedAt = checkedAt;
        await _db.SaveChangesAsync(cancellationToken);

        await _bus.PublishAsync(new HaloPsaConnectionCheckedEvent(
            entity.TenantId,
            check.Connected,
            check.FailureCode,
            check.LiveFact));

        return (new HaloPsaCheckResponse(
            check.Connected,
            check.FailureCode,
            check.Message,
            check.LiveFact,
            checkedAt), null);
    }

    private Task<HaloPsaConnection?> FindCurrentAsync(bool asNoTracking, CancellationToken cancellationToken) {
        var tenantId = _tenantContext.TenantId!.Value;
        var query = _db.HaloPsaConnections.Where(c => c.TenantId == tenantId);
        if (asNoTracking) {
            query = query.AsNoTracking();
        }

        return query.FirstOrDefaultAsync(cancellationToken);
    }

    private static string FormatInstanceUrl(Uri instance) {
        var path = instance.AbsolutePath.TrimEnd('/');
        return string.IsNullOrEmpty(path) || path == "/"
            ? $"{instance.Scheme}://{instance.Authority}"
            : $"{instance.Scheme}://{instance.Authority}{path}";
    }

    private static HaloPsaConnectionDto ToDto(HaloPsaConnection entity) {
        return new HaloPsaConnectionDto(
            entity.Id,
            entity.InstanceUrl,
            entity.ClientId,
            true,
            entity.LastCheckSucceeded,
            entity.LastCheckFailureCode,
            entity.LastCheckMessage,
            entity.LastCheckLiveFact,
            entity.LastCheckedAt);
    }
}

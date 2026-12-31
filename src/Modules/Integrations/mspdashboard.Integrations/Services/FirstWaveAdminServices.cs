using mspdashboard.Integrations.Entities;
using mspdashboard.Integrations.Features.FirstWave;
using mspdashboard.Integrations.Security;
using mspdashboard.Integrations.Vendors;
using mspdashboard.Integrations.Vendors.Autotask;
using mspdashboard.Integrations.Vendors.ConnectWise;
using mspdashboard.Integrations.Vendors.Huntress;
using mspdashboard.Integrations.Vendors.ItGlue;
using mspdashboard.Integrations.Vendors.MicrosoftGraph;
using mspdashboard.Integrations.Vendors.NinjaOne;
using mspdashboard.Integrations.Vendors.QuickBooks;

namespace mspdashboard.Integrations.Services;

public interface IFirstWaveAdminService {
    bool HasTenantContext { get; }
}

public sealed class NinjaOneAdminService : IFirstWaveAdminService {
    public const string Provider = "ninjaone";
    private readonly FirstWaveConnectionStore _store;
    private readonly IntegrationSecretProtector _secrets;
    private readonly NinjaOneClient _client;

    public NinjaOneAdminService(FirstWaveConnectionStore store, IntegrationSecretProtector secrets, NinjaOneClient client) {
        _store = store;
        _secrets = secrets;
        _client = client;
    }

    public bool HasTenantContext => _store.HasTenantContext;

    public async Task<NinjaOneConnectionDto?> GetAsync(CancellationToken cancellationToken) {
        var entity = await _store.FindAsync<NinjaOneConnection>(true, cancellationToken);
        return entity is null ? null : ToDto(entity);
    }

    public async Task<VendorStatusDto> GetStatusAsync(CancellationToken cancellationToken) {
        var entity = await _store.FindAsync<NinjaOneConnection>(true, cancellationToken);
        return FirstWaveConnectionStore.Status(Provider, "NinjaOne", entity, "NinjaOne is not configured for this tenant.");
    }

    public async Task<(NinjaOneConnectionDto? Connection, string? Error)> SaveAsync(
        SaveNinjaOneConnectionRequest request,
        CancellationToken cancellationToken) {
        if (!NinjaOneClient.TryNormalizeInstanceUrl(request.InstanceUrl, out var instance, out var urlError)) {
            return (null, urlError);
        }

        var entity = await _store.FindAsync<NinjaOneConnection>(false, cancellationToken);
        if (entity is null) {
            if (string.IsNullOrWhiteSpace(request.ClientSecret)) {
                return (null, "Client secret is required when saving a NinjaOne connection for the first time.");
            }

            entity = new NinjaOneConnection {
                Id = Guid.NewGuid(),
                TenantId = _store.TenantId,
                InstanceUrl = UrlRules.FormatBaseUrl(instance),
                ClientId = request.ClientId.Trim(),
                ClientSecretProtected = _secrets.Protect(IntegrationSecretPurposes.NinjaOneClientSecret, request.ClientSecret)
            };
            _store.Db.NinjaOneConnections.Add(entity);
        } else {
            entity.InstanceUrl = UrlRules.FormatBaseUrl(instance);
            entity.ClientId = request.ClientId.Trim();
            if (!string.IsNullOrWhiteSpace(request.ClientSecret)) {
                entity.ClientSecretProtected = _secrets.Protect(IntegrationSecretPurposes.NinjaOneClientSecret, request.ClientSecret);
            }

            _store.ClearCheckAndSync(entity);
        }

        await _store.Db.SaveChangesAsync(cancellationToken);
        return (ToDto(entity), null);
    }

    public async Task<(VendorCheckResponse? Result, string? Error)> CheckAsync(CancellationToken cancellationToken) {
        var opened = await OpenSecretAsync(cancellationToken);
        if (opened.Error is not null) {
            return (null, opened.Error);
        }

        var check = await _client.CheckAsync(opened.Entity!.InstanceUrl, opened.Entity.ClientId, opened.Secret!, cancellationToken);
        return (await _store.PersistCheckAsync(opened.Entity, Provider, check, cancellationToken), null);
    }

    public async Task<(VendorSyncResponse? Result, string? Error)> SyncAsync(CancellationToken cancellationToken) {
        var opened = await OpenSecretAsync(cancellationToken);
        if (opened.Error is not null) {
            return (null, opened.Error);
        }

        var sync = await _client.SyncAsync(opened.Entity!.InstanceUrl, opened.Entity.ClientId, opened.Secret!, cancellationToken);
        return (await _store.PersistSyncAsync(opened.Entity, Provider, sync, cancellationToken), null);
    }

    public Task<IReadOnlyList<SyncedRecordDto>> ListRecordsAsync(CancellationToken cancellationToken) =>
        _store.ListRecordsAsync(Provider, cancellationToken);

    private async Task<(NinjaOneConnection? Entity, string? Secret, string? Error)> OpenSecretAsync(CancellationToken cancellationToken) {
        var entity = await _store.FindAsync<NinjaOneConnection>(false, cancellationToken);
        if (entity is null) {
            return (null, null, "Save NinjaOne credentials before checking the connection.");
        }

        try {
            return (entity, _secrets.Unprotect(IntegrationSecretPurposes.NinjaOneClientSecret, entity.ClientSecretProtected), null);
        } catch (Exception) {
            return (null, null, "The stored NinjaOne client secret could not be unprotected.");
        }
    }

    private static NinjaOneConnectionDto ToDto(NinjaOneConnection entity) =>
        new(entity.Id, entity.InstanceUrl, entity.ClientId, true, FirstWaveConnectionStore.Fields(entity));
}

public sealed class MicrosoftGraphAdminService : IFirstWaveAdminService {
    public const string Provider = "microsoft-graph";
    private readonly FirstWaveConnectionStore _store;
    private readonly IntegrationSecretProtector _secrets;
    private readonly MicrosoftGraphClient _client;

    public MicrosoftGraphAdminService(
        FirstWaveConnectionStore store,
        IntegrationSecretProtector secrets,
        MicrosoftGraphClient client) {
        _store = store;
        _secrets = secrets;
        _client = client;
    }

    public bool HasTenantContext => _store.HasTenantContext;

    public async Task<MicrosoftGraphConnectionDto?> GetAsync(CancellationToken cancellationToken) {
        var entity = await _store.FindAsync<MicrosoftGraphConnection>(true, cancellationToken);
        return entity is null ? null : ToDto(entity);
    }

    public async Task<VendorStatusDto> GetStatusAsync(CancellationToken cancellationToken) {
        var entity = await _store.FindAsync<MicrosoftGraphConnection>(true, cancellationToken);
        return FirstWaveConnectionStore.Status(
            Provider, "Microsoft Graph", entity, "Microsoft Graph is not configured for this tenant.");
    }

    public async Task<(MicrosoftGraphConnectionDto? Connection, string? Error)> SaveAsync(
        SaveMicrosoftGraphConnectionRequest request,
        CancellationToken cancellationToken) {
        var entity = await _store.FindAsync<MicrosoftGraphConnection>(false, cancellationToken);
        if (entity is null) {
            if (string.IsNullOrWhiteSpace(request.ClientSecret)) {
                return (null, "Client secret is required when saving a Microsoft Graph connection for the first time.");
            }

            entity = new MicrosoftGraphConnection {
                Id = Guid.NewGuid(),
                TenantId = _store.TenantId,
                DirectoryTenantId = request.DirectoryTenantId.Trim(),
                ClientId = request.ClientId.Trim(),
                ClientSecretProtected = _secrets.Protect(
                    IntegrationSecretPurposes.MicrosoftGraphClientSecret, request.ClientSecret)
            };
            _store.Db.MicrosoftGraphConnections.Add(entity);
        } else {
            entity.DirectoryTenantId = request.DirectoryTenantId.Trim();
            entity.ClientId = request.ClientId.Trim();
            if (!string.IsNullOrWhiteSpace(request.ClientSecret)) {
                entity.ClientSecretProtected = _secrets.Protect(
                    IntegrationSecretPurposes.MicrosoftGraphClientSecret, request.ClientSecret);
            }

            _store.ClearCheckAndSync(entity);
        }

        await _store.Db.SaveChangesAsync(cancellationToken);
        return (ToDto(entity), null);
    }

    public async Task<(VendorCheckResponse? Result, string? Error)> CheckAsync(CancellationToken cancellationToken) {
        var opened = await OpenSecretAsync(cancellationToken);
        if (opened.Error is not null) {
            return (null, opened.Error);
        }

        var check = await _client.CheckAsync(
            opened.Entity!.DirectoryTenantId, opened.Entity.ClientId, opened.Secret!, cancellationToken);
        return (await _store.PersistCheckAsync(opened.Entity, Provider, check, cancellationToken), null);
    }

    public async Task<(VendorSyncResponse? Result, string? Error)> SyncAsync(CancellationToken cancellationToken) {
        var opened = await OpenSecretAsync(cancellationToken);
        if (opened.Error is not null) {
            return (null, opened.Error);
        }

        var sync = await _client.SyncAsync(
            opened.Entity!.DirectoryTenantId, opened.Entity.ClientId, opened.Secret!, cancellationToken);
        return (await _store.PersistSyncAsync(opened.Entity, Provider, sync, cancellationToken), null);
    }

    public Task<IReadOnlyList<SyncedRecordDto>> ListRecordsAsync(CancellationToken cancellationToken) =>
        _store.ListRecordsAsync(Provider, cancellationToken);

    private async Task<(MicrosoftGraphConnection? Entity, string? Secret, string? Error)> OpenSecretAsync(
        CancellationToken cancellationToken) {
        var entity = await _store.FindAsync<MicrosoftGraphConnection>(false, cancellationToken);
        if (entity is null) {
            return (null, null, "Save Microsoft Graph credentials before checking the connection.");
        }

        try {
            return (entity, _secrets.Unprotect(
                IntegrationSecretPurposes.MicrosoftGraphClientSecret, entity.ClientSecretProtected), null);
        } catch (Exception) {
            return (null, null, "The stored Microsoft Graph client secret could not be unprotected.");
        }
    }

    private static MicrosoftGraphConnectionDto ToDto(MicrosoftGraphConnection entity) =>
        new(entity.Id, entity.DirectoryTenantId, entity.ClientId, true, FirstWaveConnectionStore.Fields(entity));
}

public sealed class HuntressAdminService : IFirstWaveAdminService {
    public const string Provider = "huntress";
    private readonly FirstWaveConnectionStore _store;
    private readonly IntegrationSecretProtector _secrets;
    private readonly HuntressApiKeyRewriter _keys;
    private readonly HuntressClient _client;

    public HuntressAdminService(
        FirstWaveConnectionStore store,
        IntegrationSecretProtector secrets,
        HuntressApiKeyRewriter keys,
        HuntressClient client) {
        _store = store;
        _secrets = secrets;
        _keys = keys;
        _client = client;
    }

    public bool HasTenantContext => _store.HasTenantContext;

    public async Task<HuntressConnectionDto?> GetAsync(CancellationToken cancellationToken) {
        var entity = await _store.FindAsync<HuntressConnection>(false, cancellationToken);
        if (entity is null) {
            return null;
        }

        if (_keys.Rewrite(entity)) {
            await _store.Db.SaveChangesAsync(cancellationToken);
        }

        return ToDto(entity);
    }

    public async Task<VendorStatusDto> GetStatusAsync(CancellationToken cancellationToken) {
        var entity = await _store.FindAsync<HuntressConnection>(true, cancellationToken);
        return FirstWaveConnectionStore.Status(Provider, "Huntress", entity, "Huntress is not configured for this tenant.");
    }

    public async Task<(HuntressConnectionDto? Connection, string? Error)> SaveAsync(
        SaveHuntressConnectionRequest request,
        CancellationToken cancellationToken) {
        if (!HuntressClient.TryNormalizeApiBaseUrl(request.ApiBaseUrl, out var uri, out var urlError)) {
            return (null, urlError);
        }

        var entity = await _store.FindAsync<HuntressConnection>(false, cancellationToken);
        if (entity is null) {
            if (string.IsNullOrWhiteSpace(request.ApiKey)) {
                return (null, "API key is required when saving a Huntress connection for the first time.");
            }

            if (string.IsNullOrWhiteSpace(request.ApiSecret)) {
                return (null, "API secret is required when saving a Huntress connection for the first time.");
            }

            entity = new HuntressConnection {
                Id = Guid.NewGuid(),
                TenantId = _store.TenantId,
                ApiBaseUrl = UrlRules.FormatBaseUrl(uri),
                ApiKey = string.Empty,
                ApiKeyProtected = _secrets.Protect(IntegrationSecretPurposes.HuntressApiKey, request.ApiKey.Trim()),
                ApiSecretProtected = _secrets.Protect(IntegrationSecretPurposes.HuntressApiSecret, request.ApiSecret)
            };
            _store.Db.HuntressConnections.Add(entity);
        } else {
            entity.ApiBaseUrl = UrlRules.FormatBaseUrl(uri);
            if (!string.IsNullOrWhiteSpace(request.ApiKey)) {
                entity.ApiKeyProtected = _secrets.Protect(IntegrationSecretPurposes.HuntressApiKey, request.ApiKey.Trim());
                entity.ApiKey = string.Empty;
            } else {
                _keys.Rewrite(entity);
            }

            if (!string.IsNullOrWhiteSpace(request.ApiSecret)) {
                entity.ApiSecretProtected = _secrets.Protect(IntegrationSecretPurposes.HuntressApiSecret, request.ApiSecret);
            }

            _store.ClearCheckAndSync(entity);
        }

        await _store.Db.SaveChangesAsync(cancellationToken);
        return (ToDto(entity), null);
    }

    public async Task<(VendorCheckResponse? Result, string? Error)> CheckAsync(CancellationToken cancellationToken) {
        var opened = await OpenSecretAsync(cancellationToken);
        if (opened.Error is not null) {
            return (null, opened.Error);
        }

        var check = await _client.CheckAsync(
            opened.Entity!.ApiBaseUrl, opened.ApiKey!, opened.Secret!, cancellationToken);
        return (await _store.PersistCheckAsync(opened.Entity, Provider, check, cancellationToken), null);
    }

    public async Task<(VendorSyncResponse? Result, string? Error)> SyncAsync(CancellationToken cancellationToken) {
        var opened = await OpenSecretAsync(cancellationToken);
        if (opened.Error is not null) {
            return (null, opened.Error);
        }

        var sync = await _client.SyncAsync(
            opened.Entity!.ApiBaseUrl, opened.ApiKey!, opened.Secret!, cancellationToken);
        return (await _store.PersistSyncAsync(opened.Entity, Provider, sync, cancellationToken), null);
    }

    public Task<IReadOnlyList<SyncedRecordDto>> ListRecordsAsync(CancellationToken cancellationToken) =>
        _store.ListRecordsAsync(Provider, cancellationToken);

    private async Task<(HuntressConnection? Entity, string? ApiKey, string? Secret, string? Error)> OpenSecretAsync(
        CancellationToken cancellationToken) {
        var entity = await _store.FindAsync<HuntressConnection>(false, cancellationToken);
        if (entity is null) {
            return (null, null, null, "Save Huntress credentials before checking the connection.");
        }

        try {
            if (_keys.Rewrite(entity)) {
                await _store.Db.SaveChangesAsync(cancellationToken);
            }

            var apiKey = ReadApiKey(entity);
            if (string.IsNullOrWhiteSpace(apiKey)) {
                return (null, null, null, "The stored Huntress API key is missing.");
            }

            return (
                entity,
                apiKey,
                _secrets.Unprotect(IntegrationSecretPurposes.HuntressApiSecret, entity.ApiSecretProtected),
                null);
        } catch (Exception) {
            return (null, null, null, "The stored Huntress credentials could not be unprotected.");
        }
    }

    private string? ReadApiKey(HuntressConnection entity) {
        if (!string.IsNullOrWhiteSpace(entity.ApiKeyProtected)) {
            return _secrets.Unprotect(IntegrationSecretPurposes.HuntressApiKey, entity.ApiKeyProtected);
        }

        return string.IsNullOrWhiteSpace(entity.ApiKey) ? null : entity.ApiKey;
    }

    private static HuntressConnectionDto ToDto(HuntressConnection entity) =>
        new(
            entity.Id,
            entity.ApiBaseUrl,
            !string.IsNullOrWhiteSpace(entity.ApiKeyProtected) || !string.IsNullOrWhiteSpace(entity.ApiKey),
            true,
            FirstWaveConnectionStore.Fields(entity));
}

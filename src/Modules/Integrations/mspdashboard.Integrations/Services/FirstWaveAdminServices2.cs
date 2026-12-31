using mspdashboard.Integrations.Entities;
using mspdashboard.Integrations.Features.FirstWave;
using mspdashboard.Integrations.Security;
using mspdashboard.Integrations.Vendors;
using mspdashboard.Integrations.Vendors.Autotask;
using mspdashboard.Integrations.Vendors.ConnectWise;
using mspdashboard.Integrations.Vendors.ItGlue;
using mspdashboard.Integrations.Vendors.QuickBooks;

namespace mspdashboard.Integrations.Services;

public sealed class ConnectWiseAdminService : IFirstWaveAdminService {
    public const string Provider = "connectwise";
    private readonly FirstWaveConnectionStore _store;
    private readonly IntegrationSecretProtector _secrets;
    private readonly ConnectWiseClient _client;

    public ConnectWiseAdminService(
        FirstWaveConnectionStore store,
        IntegrationSecretProtector secrets,
        ConnectWiseClient client) {
        _store = store;
        _secrets = secrets;
        _client = client;
    }

    public bool HasTenantContext => _store.HasTenantContext;

    public async Task<ConnectWiseConnectionDto?> GetAsync(CancellationToken cancellationToken) {
        var entity = await _store.FindAsync<ConnectWiseConnection>(true, cancellationToken);
        return entity is null ? null : ToDto(entity);
    }

    public async Task<VendorStatusDto> GetStatusAsync(CancellationToken cancellationToken) {
        var entity = await _store.FindAsync<ConnectWiseConnection>(true, cancellationToken);
        return FirstWaveConnectionStore.Status(
            Provider, "ConnectWise PSA", entity, "ConnectWise PSA is not configured for this tenant.");
    }

    public async Task<(ConnectWiseConnectionDto? Connection, string? Error)> SaveAsync(
        SaveConnectWiseConnectionRequest request,
        CancellationToken cancellationToken) {
        if (!ConnectWiseClient.TryNormalizeInstanceUrl(request.InstanceUrl, out var instance, out var urlError)) {
            return (null, urlError);
        }

        var entity = await _store.FindAsync<ConnectWiseConnection>(false, cancellationToken);
        if (entity is null) {
            if (string.IsNullOrWhiteSpace(request.PrivateKey) || string.IsNullOrWhiteSpace(request.ClientId)) {
                return (null, "Private key and clientId are required when saving a ConnectWise connection for the first time.");
            }

            entity = new ConnectWiseConnection {
                Id = Guid.NewGuid(),
                TenantId = _store.TenantId,
                InstanceUrl = UrlRules.FormatBaseUrl(instance),
                CompanyId = request.CompanyId.Trim(),
                PublicKey = request.PublicKey.Trim(),
                PrivateKeyProtected = _secrets.Protect(IntegrationSecretPurposes.ConnectWisePrivateKey, request.PrivateKey),
                ClientIdProtected = _secrets.Protect(IntegrationSecretPurposes.ConnectWiseClientId, request.ClientId)
            };
            _store.Db.ConnectWiseConnections.Add(entity);
        } else {
            entity.InstanceUrl = UrlRules.FormatBaseUrl(instance);
            entity.CompanyId = request.CompanyId.Trim();
            entity.PublicKey = request.PublicKey.Trim();
            if (!string.IsNullOrWhiteSpace(request.PrivateKey)) {
                entity.PrivateKeyProtected = _secrets.Protect(IntegrationSecretPurposes.ConnectWisePrivateKey, request.PrivateKey);
            }

            if (!string.IsNullOrWhiteSpace(request.ClientId)) {
                entity.ClientIdProtected = _secrets.Protect(IntegrationSecretPurposes.ConnectWiseClientId, request.ClientId);
            }

            _store.ClearCheckAndSync(entity);
        }

        await _store.Db.SaveChangesAsync(cancellationToken);
        return (ToDto(entity), null);
    }

    public async Task<(VendorCheckResponse? Result, string? Error)> CheckAsync(CancellationToken cancellationToken) {
        var opened = await OpenSecretsAsync(cancellationToken);
        if (opened.Error is not null) {
            return (null, opened.Error);
        }

        var check = await _client.CheckAsync(
            opened.Entity!.InstanceUrl,
            opened.Entity.CompanyId,
            opened.Entity.PublicKey,
            opened.PrivateKey!,
            opened.ClientId!,
            cancellationToken);
        return (await _store.PersistCheckAsync(opened.Entity, Provider, check, cancellationToken), null);
    }

    public async Task<(VendorSyncResponse? Result, string? Error)> SyncAsync(CancellationToken cancellationToken) {
        var opened = await OpenSecretsAsync(cancellationToken);
        if (opened.Error is not null) {
            return (null, opened.Error);
        }

        var sync = await _client.SyncAsync(
            opened.Entity!.InstanceUrl,
            opened.Entity.CompanyId,
            opened.Entity.PublicKey,
            opened.PrivateKey!,
            opened.ClientId!,
            cancellationToken);
        return (await _store.PersistSyncAsync(opened.Entity, Provider, sync, cancellationToken), null);
    }

    public Task<IReadOnlyList<SyncedRecordDto>> ListRecordsAsync(CancellationToken cancellationToken) =>
        _store.ListRecordsAsync(Provider, cancellationToken);

    private async Task<(ConnectWiseConnection? Entity, string? PrivateKey, string? ClientId, string? Error)> OpenSecretsAsync(
        CancellationToken cancellationToken) {
        var entity = await _store.FindAsync<ConnectWiseConnection>(false, cancellationToken);
        if (entity is null) {
            return (null, null, null, "Save ConnectWise credentials before checking the connection.");
        }

        try {
            return (
                entity,
                _secrets.Unprotect(IntegrationSecretPurposes.ConnectWisePrivateKey, entity.PrivateKeyProtected),
                _secrets.Unprotect(IntegrationSecretPurposes.ConnectWiseClientId, entity.ClientIdProtected),
                null);
        } catch (Exception) {
            return (null, null, null, "The stored ConnectWise private key or clientId could not be unprotected.");
        }
    }

    private static ConnectWiseConnectionDto ToDto(ConnectWiseConnection entity) =>
        new(entity.Id, entity.InstanceUrl, entity.CompanyId, entity.PublicKey, true, true, FirstWaveConnectionStore.Fields(entity));
}

public sealed class AutotaskAdminService : IFirstWaveAdminService {
    public const string Provider = "autotask";
    private readonly FirstWaveConnectionStore _store;
    private readonly IntegrationSecretProtector _secrets;
    private readonly AutotaskClient _client;

    public AutotaskAdminService(FirstWaveConnectionStore store, IntegrationSecretProtector secrets, AutotaskClient client) {
        _store = store;
        _secrets = secrets;
        _client = client;
    }

    public bool HasTenantContext => _store.HasTenantContext;

    public async Task<AutotaskConnectionDto?> GetAsync(CancellationToken cancellationToken) {
        var entity = await _store.FindAsync<AutotaskConnection>(true, cancellationToken);
        return entity is null ? null : ToDto(entity);
    }

    public async Task<VendorStatusDto> GetStatusAsync(CancellationToken cancellationToken) {
        var entity = await _store.FindAsync<AutotaskConnection>(true, cancellationToken);
        return FirstWaveConnectionStore.Status(
            Provider, "Autotask PSA", entity, "Autotask PSA is not configured for this tenant.");
    }

    public async Task<(AutotaskConnectionDto? Connection, string? Error)> SaveAsync(
        SaveAutotaskConnectionRequest request,
        CancellationToken cancellationToken) {
        var entity = await _store.FindAsync<AutotaskConnection>(false, cancellationToken);
        if (entity is null) {
            if (string.IsNullOrWhiteSpace(request.Secret) || string.IsNullOrWhiteSpace(request.ApiIntegrationCode)) {
                return (null, "Secret and API integration code are required when saving an Autotask connection for the first time.");
            }

            entity = new AutotaskConnection {
                Id = Guid.NewGuid(),
                TenantId = _store.TenantId,
                Username = request.Username.Trim(),
                SecretProtected = _secrets.Protect(IntegrationSecretPurposes.AutotaskSecret, request.Secret),
                ApiIntegrationCodeProtected = _secrets.Protect(
                    IntegrationSecretPurposes.AutotaskIntegrationCode, request.ApiIntegrationCode)
            };
            _store.Db.AutotaskConnections.Add(entity);
        } else {
            entity.Username = request.Username.Trim();
            if (!string.IsNullOrWhiteSpace(request.Secret)) {
                entity.SecretProtected = _secrets.Protect(IntegrationSecretPurposes.AutotaskSecret, request.Secret);
            }

            if (!string.IsNullOrWhiteSpace(request.ApiIntegrationCode)) {
                entity.ApiIntegrationCodeProtected = _secrets.Protect(
                    IntegrationSecretPurposes.AutotaskIntegrationCode, request.ApiIntegrationCode);
            }

            entity.ZoneUrl = null;
            _store.ClearCheckAndSync(entity);
        }

        await _store.Db.SaveChangesAsync(cancellationToken);
        return (ToDto(entity), null);
    }

    public async Task<(VendorCheckResponse? Result, string? Error)> CheckAsync(CancellationToken cancellationToken) {
        var opened = await OpenSecretsAsync(cancellationToken);
        if (opened.Error is not null) {
            return (null, opened.Error);
        }

        var (check, zoneUrl) = await _client.CheckAsync(
            opened.Entity!.Username, opened.Secret!, opened.IntegrationCode!, cancellationToken);
        if (!string.IsNullOrWhiteSpace(zoneUrl)) {
            opened.Entity.ZoneUrl = zoneUrl;
        }

        return (await _store.PersistCheckAsync(opened.Entity, Provider, check, cancellationToken), null);
    }

    public async Task<(VendorSyncResponse? Result, string? Error)> SyncAsync(CancellationToken cancellationToken) {
        var opened = await OpenSecretsAsync(cancellationToken);
        if (opened.Error is not null) {
            return (null, opened.Error);
        }

        var (sync, zoneUrl) = await _client.SyncAsync(
            opened.Entity!.Username, opened.Secret!, opened.IntegrationCode!, cancellationToken);
        if (!string.IsNullOrWhiteSpace(zoneUrl)) {
            opened.Entity.ZoneUrl = zoneUrl;
        }

        return (await _store.PersistSyncAsync(opened.Entity, Provider, sync, cancellationToken), null);
    }

    public Task<IReadOnlyList<SyncedRecordDto>> ListRecordsAsync(CancellationToken cancellationToken) =>
        _store.ListRecordsAsync(Provider, cancellationToken);

    private async Task<(AutotaskConnection? Entity, string? Secret, string? IntegrationCode, string? Error)> OpenSecretsAsync(
        CancellationToken cancellationToken) {
        var entity = await _store.FindAsync<AutotaskConnection>(false, cancellationToken);
        if (entity is null) {
            return (null, null, null, "Save Autotask credentials before checking the connection.");
        }

        try {
            return (
                entity,
                _secrets.Unprotect(IntegrationSecretPurposes.AutotaskSecret, entity.SecretProtected),
                _secrets.Unprotect(IntegrationSecretPurposes.AutotaskIntegrationCode, entity.ApiIntegrationCodeProtected),
                null);
        } catch (Exception) {
            return (null, null, null, "The stored Autotask secret or integration code could not be unprotected.");
        }
    }

    private static AutotaskConnectionDto ToDto(AutotaskConnection entity) =>
        new(entity.Id, entity.Username, true, true, entity.ZoneUrl, FirstWaveConnectionStore.Fields(entity));
}

public sealed class ItGlueAdminService : IFirstWaveAdminService {
    public const string Provider = "itglue";
    private readonly FirstWaveConnectionStore _store;
    private readonly IntegrationSecretProtector _secrets;
    private readonly ItGlueClient _client;

    public ItGlueAdminService(FirstWaveConnectionStore store, IntegrationSecretProtector secrets, ItGlueClient client) {
        _store = store;
        _secrets = secrets;
        _client = client;
    }

    public bool HasTenantContext => _store.HasTenantContext;

    public async Task<ItGlueConnectionDto?> GetAsync(CancellationToken cancellationToken) {
        var entity = await _store.FindAsync<ItGlueConnection>(true, cancellationToken);
        return entity is null ? null : ToDto(entity);
    }

    public async Task<VendorStatusDto> GetStatusAsync(CancellationToken cancellationToken) {
        var entity = await _store.FindAsync<ItGlueConnection>(true, cancellationToken);
        return FirstWaveConnectionStore.Status(Provider, "IT Glue", entity, "IT Glue is not configured for this tenant.");
    }

    public async Task<(ItGlueConnectionDto? Connection, string? Error)> SaveAsync(
        SaveItGlueConnectionRequest request,
        CancellationToken cancellationToken) {
        if (!ItGlueClient.TryNormalizeApiBaseUrl(request.ApiBaseUrl, out var uri, out var urlError)) {
            return (null, urlError);
        }

        var entity = await _store.FindAsync<ItGlueConnection>(false, cancellationToken);
        if (entity is null) {
            if (string.IsNullOrWhiteSpace(request.ApiKey)) {
                return (null, "API key is required when saving an IT Glue connection for the first time.");
            }

            entity = new ItGlueConnection {
                Id = Guid.NewGuid(),
                TenantId = _store.TenantId,
                ApiBaseUrl = UrlRules.FormatBaseUrl(uri),
                ApiKeyProtected = _secrets.Protect(IntegrationSecretPurposes.ItGlueApiKey, request.ApiKey)
            };
            _store.Db.ItGlueConnections.Add(entity);
        } else {
            entity.ApiBaseUrl = UrlRules.FormatBaseUrl(uri);
            if (!string.IsNullOrWhiteSpace(request.ApiKey)) {
                entity.ApiKeyProtected = _secrets.Protect(IntegrationSecretPurposes.ItGlueApiKey, request.ApiKey);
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

        var check = await _client.CheckAsync(opened.Entity!.ApiBaseUrl, opened.Secret!, cancellationToken);
        return (await _store.PersistCheckAsync(opened.Entity, Provider, check, cancellationToken), null);
    }

    public async Task<(VendorSyncResponse? Result, string? Error)> SyncAsync(CancellationToken cancellationToken) {
        var opened = await OpenSecretAsync(cancellationToken);
        if (opened.Error is not null) {
            return (null, opened.Error);
        }

        var sync = await _client.SyncAsync(opened.Entity!.ApiBaseUrl, opened.Secret!, cancellationToken);
        return (await _store.PersistSyncAsync(opened.Entity, Provider, sync, cancellationToken), null);
    }

    public Task<IReadOnlyList<SyncedRecordDto>> ListRecordsAsync(CancellationToken cancellationToken) =>
        _store.ListRecordsAsync(Provider, cancellationToken);

    private async Task<(ItGlueConnection? Entity, string? Secret, string? Error)> OpenSecretAsync(
        CancellationToken cancellationToken) {
        var entity = await _store.FindAsync<ItGlueConnection>(false, cancellationToken);
        if (entity is null) {
            return (null, null, "Save IT Glue credentials before checking the connection.");
        }

        try {
            return (entity, _secrets.Unprotect(IntegrationSecretPurposes.ItGlueApiKey, entity.ApiKeyProtected), null);
        } catch (Exception) {
            return (null, null, "The stored IT Glue API key could not be unprotected.");
        }
    }

    private static ItGlueConnectionDto ToDto(ItGlueConnection entity) =>
        new(entity.Id, entity.ApiBaseUrl, true, FirstWaveConnectionStore.Fields(entity));
}

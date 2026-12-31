using Microsoft.AspNetCore.Http;
using mspdashboard.Core.Contracts;
using mspdashboard.Integrations.Entities;
using mspdashboard.Integrations.Features.FirstWave;
using mspdashboard.Integrations.Security;
using mspdashboard.Integrations.Vendors;
using mspdashboard.Integrations.Vendors.QuickBooks;

namespace mspdashboard.Integrations.Services;

public sealed class QuickBooksAdminService : IFirstWaveAdminService {
    public const string Provider = "quickbooks";
    private readonly FirstWaveConnectionStore _store;
    private readonly IntegrationSecretProtector _secrets;
    private readonly QuickBooksClient _client;
    private readonly IHttpContextAccessor _httpContextAccessor;
    private readonly ITenantContext _tenantContext;
    private readonly ITenantLookup _tenants;

    public QuickBooksAdminService(
        FirstWaveConnectionStore store,
        IntegrationSecretProtector secrets,
        QuickBooksClient client,
        IHttpContextAccessor httpContextAccessor,
        ITenantContext tenantContext,
        ITenantLookup tenants) {
        _store = store;
        _secrets = secrets;
        _client = client;
        _httpContextAccessor = httpContextAccessor;
        _tenantContext = tenantContext;
        _tenants = tenants;
    }

    public bool HasTenantContext => _store.HasTenantContext;

    public async Task<QuickBooksConnectionDto?> GetAsync(CancellationToken cancellationToken) {
        var entity = await _store.FindAsync<QuickBooksConnection>(true, cancellationToken);
        return entity is null ? null : ToDto(entity);
    }

    public async Task<VendorStatusDto> GetStatusAsync(CancellationToken cancellationToken) {
        var entity = await _store.FindAsync<QuickBooksConnection>(true, cancellationToken);
        return FirstWaveConnectionStore.Status(
            Provider, "QuickBooks Online", entity, "QuickBooks Online is not configured for this tenant.");
    }

    public async Task<(QuickBooksConnectionDto? Connection, string? Error)> SaveAsync(
        SaveQuickBooksConnectionRequest request,
        CancellationToken cancellationToken) {
        var environment = NormalizeEnvironment(request.Environment);
        if (environment is null) {
            return (null, "Environment must be production or sandbox.");
        }

        string? redirectUri = null;
        if (!string.IsNullOrWhiteSpace(request.RedirectUri)) {
            if (!UrlRules.TryNormalizeAbsoluteHttpUrl(request.RedirectUri, "Redirect URI", out var redirect, out var redirectError)) {
                return (null, redirectError);
            }

            redirectUri = request.RedirectUri.Trim();
            _ = redirect;
        }

        var entity = await _store.FindAsync<QuickBooksConnection>(false, cancellationToken);
        if (entity is null) {
            if (string.IsNullOrWhiteSpace(request.ClientSecret)) {
                return (null, "Client secret is required when saving a QuickBooks connection for the first time.");
            }

            entity = new QuickBooksConnection {
                Id = Guid.NewGuid(),
                TenantId = _store.TenantId,
                ClientId = request.ClientId.Trim(),
                ClientSecretProtected = _secrets.Protect(
                    IntegrationSecretPurposes.QuickBooksClientSecret, request.ClientSecret),
                Environment = environment,
                RedirectUri = redirectUri
            };
            _store.Db.QuickBooksConnections.Add(entity);
        } else {
            entity.ClientId = request.ClientId.Trim();
            entity.Environment = environment;
            entity.RedirectUri = redirectUri;
            if (!string.IsNullOrWhiteSpace(request.ClientSecret)) {
                entity.ClientSecretProtected = _secrets.Protect(
                    IntegrationSecretPurposes.QuickBooksClientSecret, request.ClientSecret);
            }

            _store.ClearCheckAndSync(entity);
        }

        await _store.Db.SaveChangesAsync(cancellationToken);
        return (ToDto(entity), null);
    }

    public async Task<(string? AuthorizeUrl, string? Error)> BeginConsentAsync(CancellationToken cancellationToken) {
        var entity = await _store.FindAsync<QuickBooksConnection>(false, cancellationToken);
        if (entity is null) {
            return (null, "Save QuickBooks client credentials before connecting a company.");
        }

        var redirectUri = ResolveRedirectUri(entity);
        if (redirectUri is null) {
            return (null, "Could not determine the QuickBooks redirect URI.");
        }

        var nonce = Guid.NewGuid().ToString("N");
        entity.OauthNonce = nonce;
        entity.RedirectUri = redirectUri;
        entity.UpdatedAt = DateTime.UtcNow;
        await _store.Db.SaveChangesAsync(cancellationToken);

        var expires = DateTimeOffset.UtcNow.AddMinutes(15).ToUnixTimeSeconds();
        var state = _secrets.Protect(
            IntegrationSecretPurposes.QuickBooksOauthState,
            $"{entity.TenantId:N}|{nonce}|{expires}");
        return (_client.BuildAuthorizeUrl(entity.ClientId, redirectUri, state), null);
    }

    public async Task<(bool Succeeded, string Message)> CompleteConsentAsync(
        string? code,
        string? realmId,
        string? state,
        string? error,
        CancellationToken cancellationToken) {
        if (!string.IsNullOrWhiteSpace(error)) {
            return (false, $"QuickBooks consent failed: {error}.");
        }

        if (string.IsNullOrWhiteSpace(code) || string.IsNullOrWhiteSpace(realmId) || string.IsNullOrWhiteSpace(state)) {
            return (false, "QuickBooks consent callback was missing the code, company, or state.");
        }

        string payload;
        try {
            payload = _secrets.Unprotect(IntegrationSecretPurposes.QuickBooksOauthState, state);
        } catch (Exception) {
            return (false, "QuickBooks consent state could not be verified.");
        }

        var parts = payload.Split('|');
        if (parts.Length != 3 ||
            !Guid.TryParseExact(parts[0], "N", out var tenantId) ||
            !long.TryParse(parts[2], out var expires) ||
            DateTimeOffset.UtcNow.ToUnixTimeSeconds() > expires) {
            return (false, "QuickBooks consent state was invalid or expired.");
        }

        var tenant = await _tenants.FindActiveByIdAsync(tenantId, cancellationToken);
        if (tenant is null) {
            return (false, "QuickBooks consent tenant was not found.");
        }

        _tenantContext.SetTenant(tenant.Id, tenant.Subdomain);

        var entity = await _store.FindAsync<QuickBooksConnection>(false, cancellationToken);
        if (entity is null || !string.Equals(entity.OauthNonce, parts[1], StringComparison.Ordinal)) {
            return (false, "QuickBooks consent state did not match the saved connection.");
        }

        string clientSecret;
        try {
            clientSecret = _secrets.Unprotect(IntegrationSecretPurposes.QuickBooksClientSecret, entity.ClientSecretProtected);
        } catch (Exception) {
            return (false, "The stored QuickBooks client secret could not be unprotected.");
        }

        var redirectUri = entity.RedirectUri ?? ResolveRedirectUri(entity);
        if (string.IsNullOrWhiteSpace(redirectUri)) {
            return (false, "QuickBooks redirect URI is missing.");
        }

        var tokens = await _client.ExchangeCodeAsync(
            entity.ClientId, clientSecret, code, redirectUri, cancellationToken);
        if (!tokens.Succeeded) {
            return (false, tokens.Message ?? "QuickBooks token exchange failed.");
        }

        entity.RealmId = realmId.Trim();
        entity.AccessTokenProtected = _secrets.Protect(
            IntegrationSecretPurposes.QuickBooksAccessToken, tokens.AccessToken!);
        if (!string.IsNullOrWhiteSpace(tokens.RefreshToken)) {
            entity.RefreshTokenProtected = _secrets.Protect(
                IntegrationSecretPurposes.QuickBooksRefreshToken, tokens.RefreshToken);
        }

        entity.AccessTokenExpiresAt = DateTime.UtcNow.AddSeconds(Math.Max(tokens.ExpiresIn - 60, 60));
        entity.OauthNonce = null;
        entity.UpdatedAt = DateTime.UtcNow;
        await _store.Db.SaveChangesAsync(cancellationToken);
        return (true, "QuickBooks company connected.");
    }

    public async Task<(VendorCheckResponse? Result, string? Error)> CheckAsync(CancellationToken cancellationToken) {
        var session = await OpenSessionAsync(cancellationToken);
        if (session.Error is not null) {
            return (null, session.Error);
        }

        if (session.Failure is not null) {
            return (await _store.PersistCheckAsync(session.Entity!, Provider, session.Failure, cancellationToken), null);
        }

        var check = await _client.CheckAsync(
            session.Entity!.Environment, session.Entity.RealmId!, session.AccessToken!, cancellationToken);
        return (await _store.PersistCheckAsync(session.Entity, Provider, check, cancellationToken), null);
    }

    public async Task<(VendorSyncResponse? Result, string? Error)> SyncAsync(CancellationToken cancellationToken) {
        var session = await OpenSessionAsync(cancellationToken);
        if (session.Error is not null) {
            return (null, session.Error);
        }

        if (session.Failure is not null) {
            return (null, session.Failure.Message);
        }

        var sync = await _client.SyncAsync(
            session.Entity!.Environment, session.Entity.RealmId!, session.AccessToken!, cancellationToken);
        return (await _store.PersistSyncAsync(session.Entity, Provider, sync, cancellationToken), null);
    }

    public Task<IReadOnlyList<SyncedRecordDto>> ListRecordsAsync(CancellationToken cancellationToken) =>
        _store.ListRecordsAsync(Provider, cancellationToken);

    public string SuggestedRedirectUri() {
        var http = _httpContextAccessor.HttpContext;
        if (http is null) {
            return "/api/integrations/quickbooks/callback";
        }

        return $"{http.Request.Scheme}://{http.Request.Host}/api/integrations/quickbooks/callback";
    }

    private async Task<(QuickBooksConnection? Entity, string? AccessToken, VendorCallResult? Failure, string? Error)> OpenSessionAsync(
        CancellationToken cancellationToken) {
        var entity = await _store.FindAsync<QuickBooksConnection>(false, cancellationToken);
        if (entity is null) {
            return (null, null, null, "Save QuickBooks credentials before checking the connection.");
        }

        if (string.IsNullOrWhiteSpace(entity.RefreshTokenProtected) || string.IsNullOrWhiteSpace(entity.RealmId)) {
            return (entity, null, VendorCallResult.Failure(
                "consent_required",
                "Connect a QuickBooks company with authorization-code consent before checking the connection."), null);
        }

        if (!string.IsNullOrWhiteSpace(entity.AccessTokenProtected) &&
            entity.AccessTokenExpiresAt is { } expires &&
            expires > DateTime.UtcNow) {
            try {
                return (entity, _secrets.Unprotect(
                    IntegrationSecretPurposes.QuickBooksAccessToken, entity.AccessTokenProtected), null, null);
            } catch (Exception) {
                // Fall through to refresh.
            }
        }

        string clientSecret;
        string refreshToken;
        try {
            clientSecret = _secrets.Unprotect(IntegrationSecretPurposes.QuickBooksClientSecret, entity.ClientSecretProtected);
            refreshToken = _secrets.Unprotect(IntegrationSecretPurposes.QuickBooksRefreshToken, entity.RefreshTokenProtected);
        } catch (Exception) {
            return (null, null, null, "The stored QuickBooks tokens could not be unprotected.");
        }

        var tokens = await _client.RefreshAsync(entity.ClientId, clientSecret, refreshToken, cancellationToken);
        if (!tokens.Succeeded) {
            return (entity, null, VendorCallResult.Failure(tokens.FailureCode!, tokens.Message!), null);
        }

        entity.AccessTokenProtected = _secrets.Protect(
            IntegrationSecretPurposes.QuickBooksAccessToken, tokens.AccessToken!);
        if (!string.IsNullOrWhiteSpace(tokens.RefreshToken)) {
            entity.RefreshTokenProtected = _secrets.Protect(
                IntegrationSecretPurposes.QuickBooksRefreshToken, tokens.RefreshToken);
        }

        entity.AccessTokenExpiresAt = DateTime.UtcNow.AddSeconds(Math.Max(tokens.ExpiresIn - 60, 60));
        entity.UpdatedAt = DateTime.UtcNow;
        await _store.Db.SaveChangesAsync(cancellationToken);
        return (entity, tokens.AccessToken, null, null);
    }

    private string? ResolveRedirectUri(QuickBooksConnection entity) {
        if (!string.IsNullOrWhiteSpace(entity.RedirectUri)) {
            return entity.RedirectUri;
        }

        return SuggestedRedirectUri();
    }

    private QuickBooksConnectionDto ToDto(QuickBooksConnection entity) {
        return new QuickBooksConnectionDto(
            entity.Id,
            entity.ClientId,
            entity.Environment,
            entity.RedirectUri ?? SuggestedRedirectUri(),
            entity.RealmId,
            true,
            !string.IsNullOrWhiteSpace(entity.RefreshTokenProtected),
            FirstWaveConnectionStore.Fields(entity));
    }

    private static string? NormalizeEnvironment(string? environment) {
        if (string.Equals(environment, "sandbox", StringComparison.OrdinalIgnoreCase)) {
            return "sandbox";
        }

        if (string.IsNullOrWhiteSpace(environment) ||
            string.Equals(environment, "production", StringComparison.OrdinalIgnoreCase)) {
            return "production";
        }

        return null;
    }
}

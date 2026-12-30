using System.Security.Cryptography;
using Microsoft.EntityFrameworkCore;
using mspdashboard.Identity.Contracts;
using mspdashboard.Identity.Data;
using mspdashboard.Identity.Security;

namespace mspdashboard.Identity.Services;

public sealed class ApiKeyAuthenticator : IApiKeyAuthenticator {
    private static readonly TimeSpan LastUsedUpdateThreshold = TimeSpan.FromMinutes(5);

    private readonly IdentityDbContext _db;

    public ApiKeyAuthenticator(IdentityDbContext db) {
        _db = db;
    }

    public async Task<ApiKeyAuthenticationResult> AuthenticateAsync(
        string prefix,
        string secret,
        CancellationToken cancellationToken = default) {
        var apiKey = await _db.ApiKeys
            .IgnoreQueryFilters()
            .AsNoTracking()
            .FirstOrDefaultAsync(k => k.Prefix == prefix, cancellationToken);

        if (apiKey is null) {
            return Fail("Invalid API key.");
        }

        var computedHash = ApiKeyFormat.HashSecret(secret);
        if (apiKey.SecretHash.Length != computedHash.Length ||
            !CryptographicOperations.FixedTimeEquals(apiKey.SecretHash, computedHash)) {
            return Fail("Invalid API key.");
        }

        if (apiKey.RevokedAt is not null) {
            return Fail("API key has been revoked.");
        }

        if (apiKey.ExpiresAt is not null && apiKey.ExpiresAt.Value <= DateTime.UtcNow) {
            return Fail("API key has expired.");
        }

        var user = await _db.Users
            .IgnoreQueryFilters()
            .AsNoTracking()
            .FirstOrDefaultAsync(u => u.Id == apiKey.UserId, cancellationToken);

        if (user is null || !user.IsActive) {
            return Fail("API key user is inactive or missing.");
        }

        return new ApiKeyAuthenticationResult(
            true,
            null,
            new AuthenticatedApiKey(apiKey.Id, apiKey.UserId, apiKey.TenantId, apiKey.LastUsedAt),
            user.Id,
            user.IsActive);
    }

    public async Task TouchLastUsedAsync(
        Guid apiKeyId,
        DateTime? lastUsedAt,
        CancellationToken cancellationToken = default) {
        var threshold = DateTime.UtcNow - LastUsedUpdateThreshold;
        if (lastUsedAt is not null && lastUsedAt.Value > threshold) {
            return;
        }

        var now = DateTime.UtcNow;
        await _db.ApiKeys
            .IgnoreQueryFilters()
            .Where(k => k.Id == apiKeyId)
            .ExecuteUpdateAsync(
                setters => setters.SetProperty(k => k.LastUsedAt, now),
                cancellationToken);
    }

    private static ApiKeyAuthenticationResult Fail(string failure) {
        return new ApiKeyAuthenticationResult(false, failure, null, null, false);
    }
}

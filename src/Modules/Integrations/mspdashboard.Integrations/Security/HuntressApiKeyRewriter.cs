using Microsoft.EntityFrameworkCore;
using mspdashboard.Integrations.Data;
using mspdashboard.Integrations.Entities;

namespace mspdashboard.Integrations.Security;

/// <summary>
/// Moves leftover plaintext Huntress API keys into Data Protection and clears the old column.
/// Data Protection cannot run inside an EF schema migration, so this runs after migrate and on Huntress reads/saves.
/// </summary>
public sealed class HuntressApiKeyRewriter {
    private readonly IntegrationsDbContext _db;
    private readonly IntegrationSecretProtector _secrets;

    public HuntressApiKeyRewriter(IntegrationsDbContext db, IntegrationSecretProtector secrets) {
        _db = db;
        _secrets = secrets;
    }

    public async Task<int> RewriteStoredKeysAsync(CancellationToken cancellationToken = default) {
        var rows = await _db.HuntressConnections
            .IgnoreQueryFilters()
            .Where(entity => entity.ApiKey != string.Empty)
            .ToListAsync(cancellationToken);

        var rewritten = 0;
        foreach (var entity in rows) {
            if (Rewrite(entity)) {
                rewritten++;
            }
        }

        if (rewritten > 0) {
            await _db.SaveChangesAsync(cancellationToken);
        }

        return rewritten;
    }

    public bool Rewrite(HuntressConnection entity) {
        if (string.IsNullOrEmpty(entity.ApiKey)) {
            return false;
        }

        if (string.IsNullOrWhiteSpace(entity.ApiKey)) {
            entity.ApiKey = string.Empty;
            return true;
        }

        if (!CanUnprotect(entity.ApiKeyProtected)) {
            entity.ApiKeyProtected = _secrets.Protect(
                IntegrationSecretPurposes.HuntressApiKey,
                entity.ApiKey.Trim());
        }

        entity.ApiKey = string.Empty;
        return true;
    }

    private bool CanUnprotect(string? protectedValue) {
        if (string.IsNullOrWhiteSpace(protectedValue)) {
            return false;
        }

        try {
            _ = _secrets.Unprotect(IntegrationSecretPurposes.HuntressApiKey, protectedValue);
            return true;
        } catch (Exception) {
            return false;
        }
    }
}

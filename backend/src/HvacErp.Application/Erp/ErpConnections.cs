using Microsoft.EntityFrameworkCore;
using HvacErp.Application.Common;
using HvacErp.Domain.Entities;

namespace HvacErp.Application.Erp;

/// <summary>Each company's ERP connection, as the senders use it.</summary>
public interface IErpConnections
{
    /// <summary>
    /// The connection of <paramref name="tenantId"/> with its API key decrypted, or null when the
    /// company has none, has switched it off, or is suspended. Read through the context's tenant
    /// filter: a request only ever gets its own company's; the worker (system context) any.
    /// </summary>
    Task<ErpConnectionSettings?> ForTenantAsync(int tenantId, CancellationToken cancellationToken = default);

    /// <summary>Whether any company has a connection switched on; the worker idles otherwise.</summary>
    Task<bool> AnyEnabledAsync(CancellationToken cancellationToken = default);
}

/// <summary>
/// Default <see cref="IErpConnections"/>. Reads the row on every call (one indexed lookup next to an
/// HTTP call), so pausing or changing a connection takes effect from the next export.
/// </summary>
public sealed class ErpConnections(IAppDbContext context, ISecretProtector secrets) : IErpConnections
{
    /// <summary>What a company's ERP API key is encrypted for: it decrypts for that company only.</summary>
    public static string ApiKeyPurpose(int tenantId) => $"erp-api-key/tenant/{tenantId}";

    /// <inheritdoc />
    public async Task<ErpConnectionSettings?> ForTenantAsync(int tenantId, CancellationToken cancellationToken = default)
    {
        var row = await context.TenantErpConnections.AsNoTracking()
            .Where(c => c.TenantId == tenantId && c.Enabled && context.Tenants.Any(t => t.Id == tenantId && t.IsActive))
            .Select(c => new { c.Provider, c.BaseUrl, c.ApiKeyHeader, c.ApiKeyProtected })
            .FirstOrDefaultAsync(cancellationToken);

        if (row is null)
        {
            return null;
        }

        var apiKey = row.ApiKeyProtected is null ? null : secrets.Unprotect(row.ApiKeyProtected, ApiKeyPurpose(tenantId));
        return new ErpConnectionSettings(
            tenantId, row.Provider, row.BaseUrl, row.ApiKeyHeader, apiKey,
            ApiKeyUnreadable: row.ApiKeyProtected is not null && apiKey is null);
    }

    /// <inheritdoc />
    public Task<bool> AnyEnabledAsync(CancellationToken cancellationToken = default) =>
        context.TenantErpConnections.AnyAsync(c => c.Enabled, cancellationToken);
}

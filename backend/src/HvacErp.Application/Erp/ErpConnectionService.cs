using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using HvacErp.Application.Common;
using HvacErp.Domain.Entities;
using HvacErp.Domain.Enums;

namespace HvacErp.Application.Erp;

/// <summary>The company's ERP connection as its Admin sees it. The API key itself is never returned.</summary>
/// <param name="Configured">False while the company has no connection; the other fields are then defaults.</param>
/// <param name="Enabled">False while it is paused: nothing is queued or sent.</param>
/// <param name="Provider">The connector (<c>Http</c>).</param>
/// <param name="BaseUrl">Base URL of the ERP's order API.</param>
/// <param name="ApiKeyHeader">Header carrying the API key.</param>
/// <param name="HasApiKey">Whether an API key is stored.</param>
/// <param name="ApiKeyUnreadable">A key is stored but the server can no longer decrypt it: enter it again.</param>
/// <param name="CanStoreApiKey">False when the server has no encryption key, so no API key can be saved.</param>
/// <param name="UpdatedAt">When it was last saved.</param>
/// <param name="UpdatedBy">Who saved it last.</param>
public sealed record ErpConnectionDto(
    bool Configured,
    bool Enabled,
    string Provider,
    string? BaseUrl,
    string ApiKeyHeader,
    bool HasApiKey,
    bool ApiKeyUnreadable,
    bool CanStoreApiKey,
    DateTime? UpdatedAt,
    string? UpdatedBy);

/// <summary>Sets the company's ERP connection.</summary>
/// <param name="Enabled">False pauses it.</param>
/// <param name="BaseUrl">Base URL of the ERP's order API: <c>https</c>, on the public internet.</param>
/// <param name="ApiKeyHeader">Header carrying the API key; <c>X-Api-Key</c> when empty.</param>
/// <param name="ApiKey">A new API key; null or empty keeps the stored one.</param>
/// <param name="RemoveApiKey">True drops the stored key (the ERP needs none).</param>
public sealed record UpdateErpConnectionRequest(
    bool Enabled,
    string? BaseUrl,
    string? ApiKeyHeader,
    string? ApiKey,
    bool RemoveApiKey = false);

/// <summary>What testing the saved connection found.</summary>
/// <param name="Success">The ERP answered and accepted the key.</param>
/// <param name="Outcome">One of <see cref="ErpConnectionOutcomes"/>.</param>
/// <param name="Message">What happened, in English, for the log or a detail line.</param>
/// <param name="StatusCode">The ERP's HTTP status, when it answered.</param>
/// <param name="ElapsedMs">How long the check took.</param>
public sealed record ErpConnectionTestDto(bool Success, string Outcome, string Message, int? StatusCode, long ElapsedMs);

/// <summary>Whether the server may call an ERP at a given address.</summary>
public interface IErpAddressPolicy
{
    /// <summary>Why the server will not call <paramref name="baseUrl"/>, or null when it may.</summary>
    string? Check(Uri baseUrl);
}

/// <summary>A company Admin's view and edit of the company's ERP connection.</summary>
public interface IErpConnectionService
{
    /// <summary>The company's connection, without its key. Admin only.</summary>
    Task<ErpConnectionDto> GetAsync(CancellationToken cancellationToken = default);

    /// <summary>
    /// Creates or changes the company's connection; the API key is encrypted before it is stored.
    /// 400 for an address the server will not call or a key it cannot store. Admin only.
    /// </summary>
    Task<ErpConnectionDto> UpdateAsync(UpdateErpConnectionRequest request, CancellationToken cancellationToken = default);

    /// <summary>
    /// Removes the company's connection and its key. Queued exports wait until a connection is set
    /// again. Admin only.
    /// </summary>
    Task DeleteAsync(CancellationToken cancellationToken = default);

    /// <summary>
    /// Checks the saved connection — switched on or not — with a call that changes nothing in the
    /// ERP: does it answer at that address, and does it accept the key. Admin only.
    /// </summary>
    Task<ErpConnectionTestDto> TestAsync(CancellationToken cancellationToken = default);
}

/// <summary>Default <see cref="IErpConnectionService"/>.</summary>
public sealed partial class ErpConnectionService(
    IAppDbContext context,
    ISecretProtector secrets,
    IErpAddressPolicy addresses,
    ICurrentUser currentUser,
    TimeProvider clock,
    IErpConnectorResolver connectors) : IErpConnectionService
{
    /// <summary>The header the API key goes in unless the Admin says otherwise.</summary>
    public const string DefaultApiKeyHeader = "X-Api-Key";

    private const string Operation = "manage the company's ERP connection";

    // Headers the HTTP stack sets itself, or that would change how the request is routed or framed.
    private static readonly HashSet<string> ReservedHeaders = new(StringComparer.OrdinalIgnoreCase)
    {
        "Host", "Content-Length", "Content-Type", "Content-Encoding", "Transfer-Encoding", "Connection", "Keep-Alive",
        "Expect", "Upgrade", "TE", "Trailer", "Cookie", "Proxy-Authorization", "Proxy-Connection",
    };

    /// <inheritdoc />
    public async Task<ErpConnectionDto> GetAsync(CancellationToken cancellationToken = default)
    {
        currentUser.EnsureInRole(Operation, UserRole.Admin);
        var row = await FindAsync(tracked: false, cancellationToken);
        return ToDto(row);
    }

    /// <inheritdoc />
    public async Task<ErpConnectionDto> UpdateAsync(UpdateErpConnectionRequest request, CancellationToken cancellationToken = default)
    {
        currentUser.EnsureInRole(Operation, UserRole.Admin);
        var tenantId = context.Tenant.RequireTenantId();

        var baseUrl = ValidateBaseUrl(request.BaseUrl);
        var header = ValidateHeader(request.ApiKeyHeader);
        var apiKey = string.IsNullOrWhiteSpace(request.ApiKey) ? null : request.ApiKey.Trim();
        if (apiKey is not null)
        {
            if (request.RemoveApiKey)
            {
                throw new BusinessRuleException("Enter a new API key or remove the stored one, not both.");
            }
            if (apiKey.Length > TenantErpConnection.ApiKeyMaxLength || apiKey.Any(char.IsControl))
            {
                throw new BusinessRuleException(
                    $"The API key must be at most {TenantErpConnection.ApiKeyMaxLength} characters, on one line.");
            }
            if (!secrets.IsConfigured)
            {
                throw new BusinessRuleException(
                    "The server is not set up to store secrets, so the API key cannot be saved. Ask the platform administrator to configure it.");
            }
        }

        var row = await FindAsync(tracked: true, cancellationToken);
        if (row is null)
        {
            row = new TenantErpConnection();
            context.TenantErpConnections.Add(row);
        }

        row.Provider = "Http";
        row.Enabled = request.Enabled;
        row.BaseUrl = baseUrl;
        row.ApiKeyHeader = header;
        if (request.RemoveApiKey)
        {
            row.ApiKeyProtected = null;
        }
        else if (apiKey is not null)
        {
            row.ApiKeyProtected = secrets.Protect(apiKey, ErpConnections.ApiKeyPurpose(tenantId));
        }
        row.UpdatedAt = clock.GetUtcNow().UtcDateTime;
        row.UpdatedBy = currentUser.Name;

        await context.SaveChangesAsync(cancellationToken);
        return ToDto(row);
    }

    /// <inheritdoc />
    public async Task DeleteAsync(CancellationToken cancellationToken = default)
    {
        currentUser.EnsureInRole(Operation, UserRole.Admin);
        var row = await FindAsync(tracked: true, cancellationToken);
        if (row is not null)
        {
            context.TenantErpConnections.Remove(row);
            await context.SaveChangesAsync(cancellationToken);
        }
    }

    /// <inheritdoc />
    public async Task<ErpConnectionTestDto> TestAsync(CancellationToken cancellationToken = default)
    {
        currentUser.EnsureInRole(Operation, UserRole.Admin);
        var started = clock.GetTimestamp();
        var result = await CheckAsync(cancellationToken);
        var elapsed = (long)clock.GetElapsedTime(started).TotalMilliseconds;
        return new ErpConnectionTestDto(result.Success, result.Outcome, result.Message, result.StatusCode, elapsed);
    }

    private async Task<ErpCheckResult> CheckAsync(CancellationToken cancellationToken)
    {
        var row = await FindAsync(tracked: false, cancellationToken);
        if (row is null)
        {
            return new ErpCheckResult(ErpConnectionOutcomes.NotConfigured, "The company has no ERP connection.", null);
        }

        var apiKey = row.ApiKeyProtected is null ? null : secrets.Unprotect(row.ApiKeyProtected, ErpConnections.ApiKeyPurpose(row.TenantId));
        if (row.ApiKeyProtected is not null && apiKey is null)
        {
            return new ErpCheckResult(
                ErpConnectionOutcomes.KeyUnreadable, "The stored API key can no longer be read: enter it again.", null);
        }

        if (connectors.ByName(row.Provider) is not { } connector)
        {
            return new ErpCheckResult(ErpConnectionOutcomes.NotSupported, $"No connector is installed for '{row.Provider}'.", null);
        }

        var settings = new ErpConnectionSettings(row.TenantId, row.Provider, row.BaseUrl, row.ApiKeyHeader, apiKey);
        return await connector.CheckConnectionAsync(settings, cancellationToken);
    }

    /// <summary>The caller's company's row, picked by the request's own tenant on top of the context's filter.</summary>
    private async Task<TenantErpConnection?> FindAsync(bool tracked, CancellationToken cancellationToken)
    {
        var tenantId = context.Tenant.RequireTenantId();
        var rows = tracked ? context.TenantErpConnections : context.TenantErpConnections.AsNoTracking();
        return await rows.FirstOrDefaultAsync(c => c.TenantId == tenantId, cancellationToken);
    }

    private string ValidateBaseUrl(string? value)
    {
        var trimmed = value?.Trim().TrimEnd('/') ?? string.Empty;
        if (trimmed.Length == 0)
        {
            throw new BusinessRuleException("Enter the address of the ERP's order API.");
        }
        if (trimmed.Length > TenantErpConnection.BaseUrlMaxLength)
        {
            throw new BusinessRuleException($"The address must be at most {TenantErpConnection.BaseUrlMaxLength} characters.");
        }
        if (!Uri.TryCreate(trimmed, UriKind.Absolute, out var uri) || (uri.Scheme != Uri.UriSchemeHttps && uri.Scheme != Uri.UriSchemeHttp))
        {
            throw new BusinessRuleException("The address must be a full web address, e.g. https://erp.example.com/api.");
        }
        if (!string.IsNullOrEmpty(uri.UserInfo) || !string.IsNullOrEmpty(uri.Query) || !string.IsNullOrEmpty(uri.Fragment))
        {
            throw new BusinessRuleException("The address must not carry a user name, a query or a fragment; put the key in the API key field.");
        }

        return addresses.Check(uri) is { } refusal ? throw new BusinessRuleException(refusal) : trimmed;
    }

    private static string ValidateHeader(string? value)
    {
        var header = string.IsNullOrWhiteSpace(value) ? DefaultApiKeyHeader : value.Trim();
        if (header.Length > TenantErpConnection.ApiKeyHeaderMaxLength || !HeaderName().IsMatch(header) || ReservedHeaders.Contains(header))
        {
            throw new BusinessRuleException($"'{Truncate(header, 40)}' cannot carry the API key; use a header such as {DefaultApiKeyHeader} or Authorization.");
        }
        return header;
    }

    private ErpConnectionDto ToDto(TenantErpConnection? row)
    {
        if (row is null)
        {
            return new ErpConnectionDto(
                false, false, "Http", null, DefaultApiKeyHeader, false, false, secrets.IsConfigured, null, null);
        }

        var unreadable = row.ApiKeyProtected is not null
                         && secrets.Unprotect(row.ApiKeyProtected, ErpConnections.ApiKeyPurpose(row.TenantId)) is null;
        return new ErpConnectionDto(
            true, row.Enabled, row.Provider, row.BaseUrl, row.ApiKeyHeader, row.ApiKeyProtected is not null, unreadable,
            secrets.IsConfigured, row.UpdatedAt, row.UpdatedBy);
    }

    private static string Truncate(string value, int length) => value.Length <= length ? value : value[..length];

    // RFC 9110 token characters.
    [GeneratedRegex("^[A-Za-z0-9!#$%&'*+.^_`|~-]+$")]
    private static partial Regex HeaderName();
}

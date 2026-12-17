namespace HvacErp.Application.Erp;

/// <summary>
/// A kind of main ERP the product can talk to. Implementations translate <see cref="ErpOrder"/> to
/// their ERP's API; each company's connection (<see cref="ErpConnectionSettings"/>, from
/// <see cref="IErpConnections"/>) names the one it uses and says where its ERP is.
/// </summary>
public interface IErpConnector
{
    /// <summary>The provider name a connection selects it by (e.g. <c>Http</c>).</summary>
    string Name { get; }

    /// <summary>Sends one order. Must be safe to repeat for the same <see cref="ErpOrder.ExternalReference"/>.</summary>
    Task<ErpPushResult> PushOrderAsync(ErpConnectionSettings connection, ErpOrder order, CancellationToken cancellationToken = default);

    /// <summary>
    /// Reads where an order the ERP accepted stands, by the order number it returned: its state in
    /// <see cref="HvacErp.Domain.Entities.ErpOrderStates"/> terms and, once invoiced, the invoice number.
    /// Read-only on the ERP side.
    /// </summary>
    Task<ErpStatusResult> GetOrderStatusAsync(
        ErpConnectionSettings connection, string erpOrderNumber, CancellationToken cancellationToken = default);

    /// <summary>
    /// Checks that the ERP answers at the connection's address and accepts its key, with a call that
    /// changes nothing on the ERP side. A connector without such a call answers
    /// <see cref="ErpConnectionOutcomes.NotSupported"/>.
    /// </summary>
    Task<ErpCheckResult> CheckConnectionAsync(ErpConnectionSettings connection, CancellationToken cancellationToken = default) =>
        Task.FromResult(new ErpCheckResult(
            ErpConnectionOutcomes.NotSupported, $"The {Name} connector cannot check a connection.", null));
}

/// <summary>What a connection check found; see <see cref="ErpConnectionOutcomes"/>.</summary>
/// <param name="Outcome">One of <see cref="ErpConnectionOutcomes"/>.</param>
/// <param name="Message">What happened, for the Admin; never the key.</param>
/// <param name="StatusCode">The ERP's HTTP status, when it answered.</param>
public sealed record ErpCheckResult(string Outcome, string Message, int? StatusCode)
{
    /// <summary>True when the ERP answered and accepted the key.</summary>
    public bool Success => Outcome == ErpConnectionOutcomes.Ok;
}

/// <summary>Outcomes of a connection check, as the API returns them.</summary>
public static class ErpConnectionOutcomes
{
    /// <summary>The ERP answered and accepted the key.</summary>
    public const string Ok = "ok";

    /// <summary>The company has no ERP connection.</summary>
    public const string NotConfigured = "notConfigured";

    /// <summary>A key is stored but the server can no longer decrypt it.</summary>
    public const string KeyUnreadable = "keyUnreadable";

    /// <summary>No answer: name resolution, a refused address, TLS, a timeout or the network.</summary>
    public const string Unreachable = "unreachable";

    /// <summary>The ERP answered 401 or 403: the key or its header is wrong.</summary>
    public const string KeyRefused = "keyRefused";

    /// <summary>The ERP answered 404 to the check: a wrong address, or an ERP without the check.</summary>
    public const string NotFound = "notFound";

    /// <summary>The ERP answered with another error.</summary>
    public const string ErpError = "erpError";

    /// <summary>The connection's connector has no way to check.</summary>
    public const string NotSupported = "notSupported";
}

/// <summary>Where one company's ERP is and how to sign the calls to it.</summary>
/// <param name="TenantId">The company.</param>
/// <param name="Provider">The connector (<see cref="IErpConnector.Name"/>).</param>
/// <param name="BaseUrl">Base URL of the ERP's order API.</param>
/// <param name="ApiKeyHeader">Header carrying <paramref name="ApiKey"/>.</param>
/// <param name="ApiKey">The decrypted API key; null when the ERP needs none or it cannot be read.</param>
/// <param name="ApiKeyUnreadable">True when a key is stored but the server cannot decrypt it (its encryption key changed).</param>
public sealed record ErpConnectionSettings(
    int TenantId,
    string Provider,
    string BaseUrl,
    string ApiKeyHeader,
    string? ApiKey,
    bool ApiKeyUnreadable = false)
{
    /// <summary>Never prints the key, so a connection that reaches a log or an exception stays harmless.</summary>
    public override string ToString() =>
        $"ErpConnectionSettings {{ TenantId = {TenantId}, Provider = {Provider}, BaseUrl = {BaseUrl}, ApiKeyHeader = {ApiKeyHeader}, ApiKey = {(ApiKey is null ? "none" : "***")} }}";
}

/// <summary>Where an order stands in the ERP.</summary>
/// <param name="State">One of <see cref="HvacErp.Domain.Entities.ErpOrderStates"/>.</param>
/// <param name="Label">The ERP's own wording for the state, if it has one worth showing.</param>
/// <param name="InvoiceNumber">The ERP's invoice number, once invoiced.</param>
public sealed record ErpOrderStatus(string State, string? Label, string? InvoiceNumber);

/// <summary>Outcome of a status read: the status, or why it could not be read.</summary>
public sealed record ErpStatusResult(ErpOrderStatus? Status, string? Error)
{
    /// <summary>True when <see cref="Status"/> was read.</summary>
    public bool Success => Status is not null;

    /// <summary>The ERP answered with the order's status.</summary>
    public static ErpStatusResult Found(ErpOrderStatus status) => new(status, null);

    /// <summary>The status could not be read (ERP unreachable, order unknown, unexpected answer).</summary>
    public static ErpStatusResult Unavailable(string error) => new(null, error);
}

/// <summary>
/// Outcome of a push. <see cref="Retryable"/> tells a temporary failure (timeout, 5xx, throttling)
/// from a rejection that retrying will not fix (validation, 4xx).
/// </summary>
public sealed record ErpPushResult(bool Success, string? ErpOrderNumber, string? Error, bool Retryable)
{
    /// <summary>Accepted, with the ERP's order number.</summary>
    public static ErpPushResult Accepted(string orderNumber) => new(true, orderNumber, null, false);

    /// <summary>A temporary failure; try again later.</summary>
    public static ErpPushResult TryLater(string error) => new(false, null, error, true);

    /// <summary>A permanent rejection.</summary>
    public static ErpPushResult Rejected(string error) => new(false, null, error, false);
}

/// <summary>The registered connectors, by provider name.</summary>
public interface IErpConnectorResolver
{
    /// <summary>The connector named <paramref name="name"/>, or null when there is none.</summary>
    IErpConnector? ByName(string name);
}

namespace HvacErp.Application.Erp;

/// <summary>
/// A connection to a main ERP. Implementations translate <see cref="ErpOrder"/> to their ERP's API;
/// which one is used is configuration (<c>Erp:Provider</c>), resolved by <see cref="IErpConnectorResolver"/>.
/// </summary>
public interface IErpConnector
{
    /// <summary>The provider name it is selected by (e.g. <c>Http</c>).</summary>
    string Name { get; }

    /// <summary>Sends one order. Must be safe to repeat for the same <see cref="ErpOrder.ExternalReference"/>.</summary>
    Task<ErpPushResult> PushOrderAsync(ErpOrder order, CancellationToken cancellationToken = default);

    /// <summary>
    /// Reads where an order the ERP accepted stands, by the order number it returned: its state in
    /// <see cref="HvacErp.Domain.Entities.ErpOrderStates"/> terms and, once invoiced, the invoice number.
    /// Read-only on the ERP side.
    /// </summary>
    Task<ErpStatusResult> GetOrderStatusAsync(string erpOrderNumber, CancellationToken cancellationToken = default);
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

/// <summary>Picks the configured connector at runtime.</summary>
public interface IErpConnectorResolver
{
    /// <summary>The configured connector, or null when ERP integration is off (<c>Erp:Provider=None</c>).</summary>
    IErpConnector? Current { get; }

    /// <summary>A connector by name (an export keeps the connector it was enqueued for), or null.</summary>
    IErpConnector? ByName(string name);
}

namespace HvacErp.Domain.Entities;

/// <summary>
/// Outbox row for sending a confirmed quote to the main ERP as an order. Written in the same
/// transaction as the confirmation, so nothing is lost while the ERP is unreachable; a background
/// worker sends due rows and records the outcome. One row per quote.
/// </summary>
public class ErpOrderExport : IStoreOwned
{
    public int TenantId { get; set; }
    public int StoreId { get; set; }

    public int Id { get; set; }

    public int QuoteId { get; set; }
    public Quote Quote { get; set; } = null!;

    /// <summary>The connector the export goes through (the <c>Erp:Provider</c> at enqueue time).</summary>
    public string Connector { get; set; } = string.Empty;

    /// <summary>One of <see cref="ErpExportStatuses"/>.</summary>
    public string Status { get; set; } = ErpExportStatuses.Pending;

    public int Attempts { get; set; }

    /// <summary>When the worker may try again; null once sent or given up.</summary>
    public DateTime? NextAttemptAt { get; set; }

    /// <summary>The order number the ERP assigned, once accepted.</summary>
    public string? ErpOrderNumber { get; set; }

    public string? LastError { get; set; }

    /// <summary>The order document (JSON) as built at confirmation: what is sent, unchanged by retries.</summary>
    public string PayloadJson { get; set; } = "{}";

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime? SentAt { get; set; }

    /// <summary>
    /// Where the order stands in the ERP, one of <see cref="ErpOrderStates"/>, as last read back from
    /// it; null until the first read after the order was sent.
    /// </summary>
    public string? ErpState { get; set; }

    /// <summary>The ERP's own wording for <see cref="ErpState"/> (e.g. its status code), shown as is.</summary>
    public string? ErpStateLabel { get; set; }

    /// <summary>The ERP's invoice number, once it has invoiced the order.</summary>
    public string? InvoiceNumber { get; set; }

    /// <summary>When the state or invoice number last changed, as seen by this application.</summary>
    public DateTime? ErpStateChangedAt { get; set; }

    /// <summary>When the ERP was last asked about the order (answered or not); paces the status poll.</summary>
    public DateTime? ErpCheckedAt { get; set; }
}

/// <summary>
/// Where an order stands in the ERP, in the ERP-neutral terms connectors translate to. Every ERP has
/// its own states; a connector maps them onto these and keeps the ERP's wording as a label.
/// </summary>
public static class ErpOrderStates
{
    /// <summary>Registered, not yet worked on.</summary>
    public const string Open = "Open";

    /// <summary>Being worked on (materials ordered, installation planned…).</summary>
    public const string InProgress = "InProgress";

    /// <summary>Fulfilled (delivered / installed), not invoiced yet.</summary>
    public const string Fulfilled = "Fulfilled";

    /// <summary>Invoiced; the invoice number is known. Final.</summary>
    public const string Invoiced = "Invoiced";

    /// <summary>Cancelled in the ERP. Final.</summary>
    public const string Cancelled = "Cancelled";

    /// <summary>Every state, in their usual order.</summary>
    public static readonly IReadOnlyList<string> All = [Open, InProgress, Fulfilled, Invoiced, Cancelled];

    /// <summary>True for a state the order does not leave, so it is no longer read back.</summary>
    public static bool IsFinal(string? state) => state is Invoiced or Cancelled;
}

/// <summary>States of an <see cref="ErpOrderExport"/>.</summary>
public static class ErpExportStatuses
{
    /// <summary>Waiting to be sent (first try or a retry after a temporary failure).</summary>
    public const string Pending = "Pending";

    /// <summary>Accepted by the ERP; <see cref="ErpOrderExport.ErpOrderNumber"/> is set.</summary>
    public const string Sent = "Sent";

    /// <summary>Rejected, or retries exhausted; needs attention (a manual send tries again).</summary>
    public const string Failed = "Failed";
}

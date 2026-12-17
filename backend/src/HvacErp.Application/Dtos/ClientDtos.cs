using HvacErp.Application.Common;

namespace HvacErp.Application.Dtos;

/// <summary>
/// A page of the client registry. <see cref="PageRequest.Search"/> matches name, code, phone or mobile
/// (case-insensitive, anywhere in the text); sortable by <c>fullName</c> (default), <c>code</c>,
/// <c>city</c> and <c>source</c>.
/// </summary>
public class ClientListQuery : PageRequest
{
    /// <summary>Only clients from this source (how they found the company).</summary>
    public int? SourceId { get; set; }

    /// <summary>Only clients in this city (whole name, case-insensitive).</summary>
    public string? City { get; set; }
}

/// <summary>A client as returned by the API.</summary>
public record ClientDto(
    int Id,
    string Code,
    string FullName,
    string? Address,
    string? City,
    string? Phone,
    string? Mobile,
    string? Email,
    string? TaxCode,
    string? ShippingAddress,
    string? ShippingCity,
    int? SourceId,
    string? SourceDescription,
    int? ReferredByClientId);

/// <summary>Create / update payload for a client.</summary>
public record UpsertClientRequest(
    string Code,
    string FullName,
    string? Address,
    string? City,
    string? Phone,
    string? Mobile,
    string? Email,
    string? TaxCode,
    string? ShippingAddress,
    string? ShippingCity,
    int? SourceId,
    int? ReferredByClientId);

/// <summary>
/// Everything held about one client, for a data-access request: their registry entry and every quote,
/// order sent to the ERP, repair, installation and F-Gas record that names them. Documents are listed
/// by name (each opens from its record); no link is included.
/// </summary>
/// <param name="ExportedAt">When the export was made (UTC).</param>
/// <param name="ExportedBy">Who made it.</param>
/// <param name="Client">The registry entry.</param>
/// <param name="ReferredByClientCode">The code of the client who referred them, if any.</param>
/// <param name="Quotes">Every quote, with its lines, status history and attachments.</param>
/// <param name="ErpOrders">Every order sent to the ERP for those quotes, with the payload as sent.</param>
/// <param name="Repairs">Every repair and revision, with lines, visits and status history.</param>
/// <param name="Installations">Every scheduled installation of those quotes.</param>
/// <param name="FGasRecords">Every F-Gas record of those quotes and repairs.</param>
public record ClientDataExportDto(
    DateTime ExportedAt,
    string? ExportedBy,
    ClientDto Client,
    string? ReferredByClientCode,
    IReadOnlyList<QuoteDetailDto> Quotes,
    IReadOnlyList<ClientErpOrderDto> ErpOrders,
    IReadOnlyList<RepairDetailDto> Repairs,
    IReadOnlyList<ScheduledInstallationDto> Installations,
    IReadOnlyList<FGasRecordDto> FGasRecords);

/// <summary>An order sent to the ERP for one of the client's quotes.</summary>
/// <param name="QuoteId">The quote it was made from.</param>
/// <param name="Status">Delivery status of the outbox row.</param>
/// <param name="ErpOrderNumber">The ERP's order number, once known.</param>
/// <param name="InvoiceNumber">The ERP's invoice number, once known.</param>
/// <param name="CreatedAt">When the order was queued.</param>
/// <param name="SentAt">When the ERP accepted it.</param>
/// <param name="Payload">The order exactly as sent (frozen at confirmation).</param>
public record ClientErpOrderDto(
    int QuoteId,
    string Status,
    string? ErpOrderNumber,
    string? InvoiceNumber,
    DateTime CreatedAt,
    DateTime? SentAt,
    System.Text.Json.JsonElement Payload);

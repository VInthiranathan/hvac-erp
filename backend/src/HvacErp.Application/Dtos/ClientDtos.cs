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

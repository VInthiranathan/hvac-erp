using System.Text.Json;
using HvacErp.Application.Common;

namespace HvacErp.Application.Dtos;

/// <summary>A page of the audit log (<c>GET /api/audit-entries</c>): newest first unless sorted otherwise.</summary>
public class AuditLogQuery : PageRequest
{
    /// <summary>Only changes to this kind of record (its entity name, e.g. <c>Product</c>).</summary>
    public string? Entity { get; set; }

    /// <summary>Only changes to the record with this key (with <see cref="Entity"/>).</summary>
    public string? EntityKey { get; set; }

    /// <summary>Only this action: <c>Created</c>, <c>Updated</c> or <c>Deleted</c>.</summary>
    public string? Action { get; set; }

    /// <summary>Only changes saved at or after this moment.</summary>
    public DateTime? From { get; set; }

    /// <summary>Only changes saved before this moment.</summary>
    public DateTime? To { get; set; }
}

/// <summary>One entry of the audit log.</summary>
/// <param name="Id">The entry's id.</param>
/// <param name="At">When the change was saved (UTC).</param>
/// <param name="UserName">Who saved it: their e-mail at the time, else their user id.</param>
/// <param name="Entity">The kind of record.</param>
/// <param name="EntityKey">The record's key.</param>
/// <param name="Action"><c>Created</c>, <c>Updated</c> or <c>Deleted</c>.</param>
/// <param name="Changes">
/// Changed properties: <c>{"Price": {"old": 50, "new": 65}}</c>; a secret or a document shows
/// <c>{"changed": true}</c>.
/// </param>
public record AuditEntryDto(int Id, DateTime At, string? UserName, string Entity, string EntityKey, string Action, JsonElement Changes);

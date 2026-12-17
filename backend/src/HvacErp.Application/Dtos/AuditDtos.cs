using System.Text.Json;
using HvacErp.Application.Common;
using HvacErp.Domain.Enums;

namespace HvacErp.Application.Dtos;

/// <summary>
/// The audit trail as a list: <c>sort</c> <c>at</c> (the default, newest first), <c>entityType</c> or
/// <c>user</c>; <c>search</c> matches the user's e-mail or the row's key; the filters narrow it to one
/// kind of row, one row, one person, one action or a time range.
/// </summary>
public class AuditListQuery : PageRequest
{
    /// <summary>Only rows of this kind, by entity name (<c>Client</c>, <c>Quote</c>…).</summary>
    public string? EntityType { get; set; }

    /// <summary>Only this row (with <see cref="EntityType"/>): its key as the entries show it.</summary>
    public string? EntityId { get; set; }

    /// <summary>Only changes made by this user.</summary>
    public Guid? UserId { get; set; }

    /// <summary>Only this kind of change.</summary>
    public AuditAction? Action { get; set; }

    /// <summary>Only changes at or after this instant.</summary>
    public DateTimeOffset? From { get; set; }

    /// <summary>Only changes before this instant (exclusive, so a day is <c>from</c> one midnight <c>to</c> the next).</summary>
    public DateTimeOffset? To { get; set; }
}

/// <summary>One recorded field of a change.</summary>
/// <param name="Field">The property, camelCase as in the API (<c>price</c>, <c>role</c>).</param>
/// <param name="Recorded">False when the value is personal data, a secret or a document: only the fact of a change is kept.</param>
/// <param name="Old">The value before (absent for a creation or an unrecorded field).</param>
/// <param name="New">The value after (absent for a deletion or an unrecorded field).</param>
public record AuditChangeDto(string Field, bool Recorded, JsonElement? Old, JsonElement? New);

/// <summary>One entry of the audit trail.</summary>
/// <param name="Id">The entry.</param>
/// <param name="At">When the change was saved (UTC).</param>
/// <param name="UserId">Who made it; null for work with no caller behind it.</param>
/// <param name="UserName">Their e-mail at the time.</param>
/// <param name="EntityType">The kind of row (<c>Client</c>, <c>Quote</c>, <c>TenantMembership</c>…).</param>
/// <param name="EntityId">The row's key; a composite key joins its parts with <c>:</c>.</param>
/// <param name="Action">Created, updated, deleted or exported.</param>
/// <param name="Changes">The recorded fields.</param>
public record AuditEntryDto(
    long Id,
    DateTime At,
    Guid? UserId,
    string? UserName,
    string EntityType,
    string EntityId,
    AuditAction Action,
    IReadOnlyList<AuditChangeDto> Changes);

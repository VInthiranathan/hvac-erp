using HvacErp.Domain.Enums;

namespace HvacErp.Domain.Entities;

/// <summary>
/// One change to an audited row: who, when, which row, and what changed. Written by the database
/// context when a change is saved (and by the client export), in the same transaction as the change;
/// never updated or deleted. Readable by the company's Admin only.
/// </summary>
public class AuditEntry : ITenantOwned
{
    /// <summary>Column sizes, shared by the mapping and the writer.</summary>
    public const int EntityTypeMaxLength = 60, EntityIdMaxLength = 60, UserNameMaxLength = 200;

    public long Id { get; set; }
    public int TenantId { get; set; }

    /// <summary>When the change was saved (UTC).</summary>
    public DateTime At { get; set; }

    /// <summary>The signed-in user who made the change; null for work with no caller behind it.</summary>
    public Guid? UserId { get; set; }

    /// <summary>The user's e-mail at the time (kept: a user can be removed, the record stays).</summary>
    public string? UserName { get; set; }

    /// <summary>The kind of row, by its entity name (<c>Client</c>, <c>Quote</c>, <c>TenantMembership</c>…).</summary>
    public string EntityType { get; set; } = string.Empty;

    /// <summary>The row's key as text; a composite key joins its parts with <c>:</c>.</summary>
    public string EntityId { get; set; } = string.Empty;

    public AuditAction Action { get; set; }

    /// <summary>
    /// The recorded columns as a JSON array of <c>{ "field", "old", "new" }</c>. A field whose value is
    /// personal data, a secret or a whole document says only that it changed:
    /// <c>{ "field", "recorded": false }</c>.
    /// </summary>
    public string Changes { get; set; } = "[]";
}

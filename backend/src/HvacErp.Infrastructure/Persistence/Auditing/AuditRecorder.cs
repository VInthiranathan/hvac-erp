using System.Globalization;
using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.EntityFrameworkCore.Metadata;
using HvacErp.Domain.Entities;

namespace HvacErp.Infrastructure.Persistence.Auditing;

/// <summary>
/// Turns the audited changes of one save into <see cref="AuditEntry"/> rows, in two steps around
/// the save: <see cref="Capture"/> before it, while deleted rows and old values are still known, and
/// <see cref="Complete"/> after it, once new rows have their generated keys and a reference to
/// another new row its real id.
/// </summary>
internal static class AuditRecorder
{
    /// <summary>One audited change, between <see cref="Capture"/> and <see cref="Complete"/>.</summary>
    internal sealed class Pending(EntityEntry entry, EntityState state, AuditPolicy policy)
    {
        public EntityEntry Entry { get; } = entry;
        public EntityState State { get; } = state;
        public AuditPolicy Policy { get; } = policy;

        /// <summary>Key and tenant of an updated or deleted row, read before the save detaches it.</summary>
        public string? Key { get; set; }
        public int TenantId { get; set; }

        /// <summary>Old values of an updated row's modified properties, or every value of a deleted row.</summary>
        public List<(IProperty Property, object? Original)> Before { get; } = [];
    }

    /// <summary>
    /// The audited changes waiting in <paramref name="tracker"/>. Call after the tenant has been
    /// stamped on new rows and before the save; empty when nothing audited changed.
    /// </summary>
    public static List<Pending> Capture(ChangeTracker tracker)
    {
        var pending = new List<Pending>();
        foreach (var entry in tracker.Entries())
        {
            if (entry.State is not (EntityState.Added or EntityState.Modified or EntityState.Deleted)
                || entry.Entity is AuditEntry
                || AuditedEntities.For(entry.Metadata.ClrType) is not { } policy
                || (policy.DeletesOnly && entry.State != EntityState.Deleted))
            {
                continue;
            }

            var change = new Pending(entry, entry.State, policy);
            if (entry.State != EntityState.Added)
            {
                change.Key = KeyOf(entry, original: true);
                change.TenantId = TenantOf(entry);
                foreach (var property in entry.Properties)
                {
                    if (!Recorded(property.Metadata)
                        || (entry.State == EntityState.Modified && !property.IsModified))
                    {
                        continue;
                    }
                    change.Before.Add((property.Metadata, property.OriginalValue));
                }
                if (change.Before.Count == 0)
                {
                    continue;
                }
            }
            pending.Add(change);
        }
        return pending;
    }

    /// <summary>
    /// The entries for <paramref name="pending"/>, once the save has run: new rows read with their
    /// generated keys, updated rows with their saved values. An update that changed nothing after
    /// all writes no entry.
    /// </summary>
    public static List<AuditEntry> Complete(IEnumerable<Pending> pending, DateTime at, string? userId, string? userName)
    {
        var entries = new List<AuditEntry>();
        foreach (var change in pending)
        {
            var changes = new JsonObject();
            string action;
            switch (change.State)
            {
                case EntityState.Added:
                    action = AuditActions.Created;
                    change.Key = KeyOf(change.Entry, original: false);
                    change.TenantId = TenantOf(change.Entry);
                    foreach (var property in change.Entry.Properties)
                    {
                        if (Recorded(property.Metadata) && property.CurrentValue is { } value)
                        {
                            changes[property.Metadata.Name] = Values(change.Policy, property.Metadata, ("new", value));
                        }
                    }
                    break;

                case EntityState.Modified:
                    action = AuditActions.Updated;
                    foreach (var (property, original) in change.Before)
                    {
                        var current = change.Entry.Property(property.Name).CurrentValue;
                        if (!Equals(original, current))
                        {
                            changes[property.Name] = Values(change.Policy, property, ("old", original), ("new", current));
                        }
                    }
                    break;

                default:
                    action = AuditActions.Deleted;
                    foreach (var (property, original) in change.Before)
                    {
                        if (original is not null)
                        {
                            changes[property.Name] = Values(change.Policy, property, ("old", original));
                        }
                    }
                    break;
            }

            if (change.State == EntityState.Modified && changes.Count == 0)
            {
                continue;
            }

            entries.Add(new AuditEntry
            {
                TenantId = change.TenantId,
                At = at,
                UserId = Cut(userId, AuditEntry.UserMaxLength),
                UserName = Cut(userName, AuditEntry.UserMaxLength),
                Entity = change.Entry.Metadata.ClrType.Name,
                EntityKey = Cut(change.Key, AuditEntry.EntityKeyMaxLength) ?? string.Empty,
                Action = action,
                Changes = changes.ToJsonString(),
            });
        }
        return entries;
    }

    /// <summary>Whether a property's values belong in the log: not the key, the tenant or the save stamp, nor a shadow column.</summary>
    private static bool Recorded(IProperty property) =>
        !property.IsPrimaryKey() && !property.IsShadowProperty() && !AuditedEntities.Skipped.Contains(property.Name);

    /// <summary>The JSON of one property's change; a hidden one or a <c>jsonb</c> document says only that it changed.</summary>
    private static JsonObject Values(AuditPolicy policy, IProperty property, params (string Name, object? Value)[] values)
    {
        if (policy.Hidden.Contains(property.Name) || IsDocument(property))
        {
            return new JsonObject { ["changed"] = true };
        }
        var json = new JsonObject();
        foreach (var (name, value) in values)
        {
            json[name] = ToJson(value);
        }
        return json;
    }

    // Read from the mapping's annotation, so it holds on the in-memory provider too.
    private static bool IsDocument(IProperty property) =>
        string.Equals(property.FindAnnotation("Relational:ColumnType")?.Value as string, "jsonb", StringComparison.OrdinalIgnoreCase);

    private static JsonNode? ToJson(object? value) => value switch
    {
        null => null,
        string text => JsonValue.Create(Cut(text, AuditedEntities.MaxTextLength)),
        Enum named => JsonValue.Create(named.ToString()),
        _ => JsonSerializer.SerializeToNode(value, value.GetType()),
    };

    private static string KeyOf(EntityEntry entry, bool original) =>
        string.Join(",", entry.Metadata.FindPrimaryKey()!.Properties.Select(p =>
        {
            var property = entry.Property(p.Name);
            return Convert.ToString(original ? property.OriginalValue : property.CurrentValue, CultureInfo.InvariantCulture);
        }));

    // A company's own row is filed under that company; every other audited row says its tenant.
    private static int TenantOf(EntityEntry entry) => entry.Entity switch
    {
        Tenant tenant => tenant.Id,
        ITenantOwned owned => owned.TenantId,
        _ => throw new InvalidOperationException($"{entry.Metadata.ClrType.Name} is audited but belongs to no company."),
    };

    private static string? Cut(string? text, int max) =>
        text is null || text.Length <= max ? text : string.Concat(text.AsSpan(0, max - 1), "…");
}

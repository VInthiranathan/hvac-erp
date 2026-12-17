using System.Globalization;
using System.Runtime.CompilerServices;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.EntityFrameworkCore.Storage;
using HvacErp.Domain.Entities;
using HvacErp.Domain.Enums;

namespace HvacErp.Infrastructure.Persistence.Auditing;

/// <summary>
/// Writes an <see cref="AuditEntry"/> for every saved change to an entity of <see cref="AuditPolicy"/>,
/// in the same transaction as the change: either both are stored or neither is.
/// <para>
/// Updates and deletes are read before the save (afterwards the original values are gone); inserts
/// after it, once the database has given the row its key. The entries are then saved by a second,
/// nested save. When the caller has not opened a transaction, the interceptor opens one before the
/// first save and commits it after the second, so a failure of either rolls back both; inside a
/// caller's transaction (<see cref="Application.Common.IAppDbContext.BeginExclusiveAsync"/>) the
/// entries join it and the commit stays with the caller.
/// </para>
/// <para>
/// The caller is <see cref="AppDbContext.Actor"/>. A context with <see cref="AppDbContext.AuditEnabled"/>
/// off (the seed commands) writes nothing. Changes made with <c>ExecuteUpdate</c> / <c>ExecuteDelete</c>
/// or raw SQL bypass <c>SaveChanges</c> and are not audited: do not use them on audited tables.
/// </para>
/// </summary>
public sealed class AuditInterceptor(TimeProvider time) : SaveChangesInterceptor
{
    private static readonly JsonSerializerOptions ValueOptions = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter() },
    };

    private readonly ConditionalWeakTable<DbContext, PendingSave> _pending = [];

    /// <inheritdoc />
    public override InterceptionResult<int> SavingChanges(DbContextEventData eventData, InterceptionResult<int> result)
    {
        if (Capture(eventData.Context) is { } pending)
        {
            if (OpensTransaction(pending.Context))
            {
                pending.Transaction = pending.Context.Database.BeginTransaction();
            }
            _pending.AddOrUpdate(pending.Context, pending);
        }
        return result;
    }

    /// <inheritdoc />
    public override async ValueTask<InterceptionResult<int>> SavingChangesAsync(
        DbContextEventData eventData, InterceptionResult<int> result, CancellationToken cancellationToken = default)
    {
        if (Capture(eventData.Context) is { } pending)
        {
            if (OpensTransaction(pending.Context))
            {
                pending.Transaction = await pending.Context.Database.BeginTransactionAsync(cancellationToken);
            }
            _pending.AddOrUpdate(pending.Context, pending);
        }
        return result;
    }

    /// <inheritdoc />
    public override int SavedChanges(SaveChangesCompletedEventData eventData, int result)
    {
        if (Take(eventData.Context) is not { } pending)
        {
            return result;
        }

        try
        {
            AddEntries(pending);
            pending.Context.SaveChanges();
            pending.Transaction?.Commit();
        }
        catch
        {
            Forget(pending);
            throw;
        }
        finally
        {
            pending.Transaction?.Dispose();
        }
        return result;
    }

    /// <inheritdoc />
    public override async ValueTask<int> SavedChangesAsync(
        SaveChangesCompletedEventData eventData, int result, CancellationToken cancellationToken = default)
    {
        if (Take(eventData.Context) is not { } pending)
        {
            return result;
        }

        try
        {
            AddEntries(pending);
            await pending.Context.SaveChangesAsync(cancellationToken);
            if (pending.Transaction is not null)
            {
                await pending.Transaction.CommitAsync(cancellationToken);
            }
        }
        catch
        {
            Forget(pending);
            throw;
        }
        finally
        {
            if (pending.Transaction is not null)
            {
                await pending.Transaction.DisposeAsync();
            }
        }
        return result;
    }

    /// <inheritdoc />
    public override void SaveChangesFailed(DbContextErrorEventData eventData) => Take(eventData.Context)?.Transaction?.Dispose();

    /// <inheritdoc />
    public override async Task SaveChangesFailedAsync(DbContextErrorEventData eventData, CancellationToken cancellationToken = default)
    {
        if (Take(eventData.Context)?.Transaction is { } transaction)
        {
            await transaction.DisposeAsync();
        }
    }

    // Only a relational provider has transactions; inside the caller's, the entries simply join it.
    private static bool OpensTransaction(AppDbContext context) =>
        context.Database.IsRelational() && context.Database.CurrentTransaction is null;

    private PendingSave? Take(DbContext? context)
    {
        if (context is null || !_pending.TryGetValue(context, out var pending))
        {
            return null;
        }
        _pending.Remove(context);
        return pending;
    }

    private static PendingSave? Capture(DbContext? context)
    {
        if (context is not AppDbContext { AuditEnabled: true } db)
        {
            return null;
        }

        var changes = new List<PendingChange>();
        foreach (var entry in db.ChangeTracker.Entries())
        {
            if (entry.Entity is AuditEntry && entry.State is EntityState.Modified or EntityState.Deleted)
            {
                throw new InvalidOperationException("Audit entries are append-only: they are never changed or deleted.");
            }

            if (AuditPolicy.For(entry.Metadata.ClrType) is not { } policy)
            {
                continue;
            }

            switch (entry.State)
            {
                case EntityState.Added:
                    // Key and database defaults are known only after the insert: read it then.
                    changes.Add(new PendingChange(entry, policy, AuditAction.Created));
                    break;
                case EntityState.Modified when Updated(entry, policy) is { Count: > 0 } updated:
                    changes.Add(new PendingChange(entry, policy, AuditAction.Updated) { Key = KeyOf(entry), Changes = Write(updated) });
                    break;
                case EntityState.Deleted:
                    changes.Add(new PendingChange(entry, policy, AuditAction.Deleted)
                    {
                        Key = KeyOf(entry),
                        Changes = Write(Snapshot(entry, policy, p => p.OriginalValue, Change.Deleted)),
                    });
                    break;
            }
        }

        return changes.Count == 0 ? null : new PendingSave(db, changes);
    }

    private void AddEntries(PendingSave pending)
    {
        var at = time.GetUtcNow().UtcDateTime;
        var actor = pending.Context.Actor;
        var userId = Guid.TryParse(actor?.Id, out var id) ? id : (Guid?)null;
        var userName = actor?.Name is { } name && name.Length > AuditEntry.UserNameMaxLength ? name[..AuditEntry.UserNameMaxLength] : actor?.Name;

        foreach (var change in pending.Changes)
        {
            var entry = new AuditEntry
            {
                TenantId = ((ITenantOwned)change.Entry.Entity).TenantId,
                At = at,
                UserId = userId,
                UserName = userName,
                EntityType = change.Policy.Type.Name,
                EntityId = change.Key ?? KeyOf(change.Entry),
                Action = change.Action,
                Changes = change.Changes
                    ?? Write(Snapshot(change.Entry, change.Policy, p => p.CurrentValue, Change.Created)),
            };
            pending.Added.Add(entry);
            pending.Context.AuditEntries.Add(entry);
        }
    }

    // A failed second save must not leave its entries behind for the context's next save.
    private static void Forget(PendingSave pending)
    {
        foreach (var entry in pending.Added)
        {
            pending.Context.Entry(entry).State = EntityState.Detached;
        }
    }

    private static List<Change> Updated(EntityEntry entry, AuditedEntity policy) =>
        [.. entry.Properties
            .Where(p => p.IsModified && Recordable(p, policy) && !Equals(p.OriginalValue, p.CurrentValue))
            .Select(p => policy.NotRecorded.Contains(p.Metadata.Name)
                ? Change.Unrecorded(FieldName(p))
                : Change.Updated(FieldName(p), p.OriginalValue, p.CurrentValue))];

    // A created or deleted row: every recordable property that holds something.
    private static List<Change> Snapshot(
        EntityEntry entry, AuditedEntity policy, Func<PropertyEntry, object?> value, Func<string, object?, Change> change) =>
        [.. entry.Properties
            .Where(p => Recordable(p, policy) && value(p) is not (null or ""))
            .Select(p => policy.NotRecorded.Contains(p.Metadata.Name)
                ? Change.Unrecorded(FieldName(p))
                : change(FieldName(p), value(p)))];

    private static bool Recordable(PropertyEntry property, AuditedEntity policy)
    {
        var metadata = property.Metadata;
        return !metadata.IsPrimaryKey()
            && !metadata.IsShadowProperty()
            && !metadata.IsConcurrencyToken
            && metadata.Name != nameof(ITenantOwned.TenantId)
            && !policy.Ignored.Contains(metadata.Name);
    }

    private static string FieldName(PropertyEntry property) => JsonNamingPolicy.CamelCase.ConvertName(property.Metadata.Name);

    private static string KeyOf(EntityEntry entry) =>
        string.Join(':', entry.Metadata.FindPrimaryKey()!.Properties
            .Select(p => Convert.ToString(entry.Property(p.Name).CurrentValue, CultureInfo.InvariantCulture)));

    private static string Write(IReadOnlyList<Change> changes)
    {
        using var buffer = new MemoryStream();
        using (var writer = new Utf8JsonWriter(buffer))
        {
            writer.WriteStartArray();
            foreach (var change in changes)
            {
                writer.WriteStartObject();
                writer.WriteString("field", change.Field);
                if (!change.Recorded)
                {
                    writer.WriteBoolean("recorded", false);
                }
                else
                {
                    if (change.HasOld)
                    {
                        writer.WritePropertyName("old");
                        JsonSerializer.Serialize(writer, change.Old, ValueOptions);
                    }
                    if (change.HasNew)
                    {
                        writer.WritePropertyName("new");
                        JsonSerializer.Serialize(writer, change.New, ValueOptions);
                    }
                }
                writer.WriteEndObject();
            }
            writer.WriteEndArray();
        }
        return System.Text.Encoding.UTF8.GetString(buffer.ToArray());
    }

    /// <summary>One recorded field. A creation has no old value, a deletion no new one.</summary>
    private sealed record Change(string Field, bool Recorded, bool HasOld, object? Old, bool HasNew, object? New)
    {
        public static Change Updated(string field, object? old, object? @new) => new(field, true, true, old, true, @new);

        public static Change Created(string field, object? value) => new(field, true, false, null, true, value);

        public static Change Deleted(string field, object? value) => new(field, true, true, value, false, null);

        public static Change Unrecorded(string field) => new(field, false, false, null, false, null);
    }

    private sealed record PendingChange(EntityEntry Entry, AuditedEntity Policy, AuditAction Action)
    {
        /// <summary>Known before the save for updates and deletes; read after it for inserts.</summary>
        public string? Key { get; init; }

        public string? Changes { get; init; }
    }

    private sealed class PendingSave(AppDbContext context, List<PendingChange> changes)
    {
        public AppDbContext Context { get; } = context;
        public List<PendingChange> Changes { get; } = changes;
        public List<AuditEntry> Added { get; } = [];
        public IDbContextTransaction? Transaction { get; set; }
    }
}

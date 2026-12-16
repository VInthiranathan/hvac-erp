using System.Runtime.CompilerServices;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using HvacErp.Domain.Entities;

namespace HvacErp.Infrastructure.Auth;

/// <summary>
/// Clears <see cref="AccessCache"/> whenever a save touches what sign-in resolution reads: users,
/// memberships, store access, stores and tenants. It clears before the save (so no request starts
/// caching the old rows meanwhile) and again once the save has finished or failed. Every write goes
/// through <c>SaveChanges</c> (no bulk <c>ExecuteUpdate</c> on these tables), so none is missed.
/// </summary>
public sealed class AccessChangeInterceptor(AccessCache cache) : SaveChangesInterceptor
{
    private static readonly object Marker = new();
    private readonly ConditionalWeakTable<DbContext, object> _pending = [];

    /// <summary>Whether <paramref name="type"/> is read by <see cref="TenantAccessResolver"/>.</summary>
    public static bool DecidesAccess(Type type) =>
        type == typeof(AppUser) || type == typeof(TenantMembership) || type == typeof(StoreAccess)
        || type == typeof(Store) || type == typeof(Tenant);

    /// <inheritdoc />
    public override InterceptionResult<int> SavingChanges(DbContextEventData eventData, InterceptionResult<int> result)
    {
        Before(eventData.Context);
        return result;
    }

    /// <inheritdoc />
    public override ValueTask<InterceptionResult<int>> SavingChangesAsync(
        DbContextEventData eventData, InterceptionResult<int> result, CancellationToken cancellationToken = default)
    {
        Before(eventData.Context);
        return ValueTask.FromResult(result);
    }

    /// <inheritdoc />
    public override int SavedChanges(SaveChangesCompletedEventData eventData, int result)
    {
        After(eventData.Context);
        return result;
    }

    /// <inheritdoc />
    public override ValueTask<int> SavedChangesAsync(
        SaveChangesCompletedEventData eventData, int result, CancellationToken cancellationToken = default)
    {
        After(eventData.Context);
        return ValueTask.FromResult(result);
    }

    /// <inheritdoc />
    public override void SaveChangesFailed(DbContextErrorEventData eventData) => After(eventData.Context);

    /// <inheritdoc />
    public override Task SaveChangesFailedAsync(DbContextErrorEventData eventData, CancellationToken cancellationToken = default)
    {
        After(eventData.Context);
        return Task.CompletedTask;
    }

    private void Before(DbContext? context)
    {
        if (context is null)
        {
            return;
        }

        var touches = context.ChangeTracker.Entries().Any(e =>
            e.State is EntityState.Added or EntityState.Modified or EntityState.Deleted
            && DecidesAccess(e.Metadata.ClrType));
        if (touches)
        {
            _pending.AddOrUpdate(context, Marker);
            cache.Invalidate();
        }
    }

    private void After(DbContext? context)
    {
        if (context is not null && _pending.Remove(context))
        {
            cache.Invalidate();
        }
    }
}

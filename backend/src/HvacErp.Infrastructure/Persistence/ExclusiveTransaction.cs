using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using HvacErp.Application.Common;

namespace HvacErp.Infrastructure.Persistence;

/// <summary>
/// Default <see cref="IExclusiveTransaction"/>: a database transaction holding a Postgres
/// transaction-level advisory lock, <c>pg_advisory_xact_lock(scope, key)</c>. The lock is released by
/// the commit or the rollback, never earlier, so whoever waits for it reads what the holder
/// committed. Under read committed each statement takes a fresh snapshot, so the reads made after
/// the lock is granted see the rows the previous holder inserted.
/// </summary>
/// <remarks>
/// The lock lives in Postgres, so it holds across API instances; it locks no row and no table, so
/// readers and other writers are not slowed. Inside a transaction someone else began, the lock joins
/// it and the commit stays with its owner. The in-memory provider used in tests has neither
/// transactions nor locks: there the transaction does nothing.
/// </remarks>
internal sealed class ExclusiveTransaction : IExclusiveTransaction
{
    private static readonly IExclusiveTransaction Nothing = new ExclusiveTransaction(null);

    private IDbContextTransaction? _transaction;

    private ExclusiveTransaction(IDbContextTransaction? transaction) => _transaction = transaction;

    public static async Task<IExclusiveTransaction> BeginAsync(
        DbContext context, ExclusiveScope scope, int key, CancellationToken cancellationToken)
    {
        if (!context.Database.IsRelational())
        {
            return Nothing;
        }

        var owned = context.Database.CurrentTransaction is null
            ? await context.Database.BeginTransactionAsync(cancellationToken)
            : null;
        try
        {
            await context.Database.ExecuteSqlAsync(
                $"SELECT pg_advisory_xact_lock({(int)scope}, {key})", cancellationToken);
            return owned is null ? Nothing : new ExclusiveTransaction(owned);
        }
        catch
        {
            if (owned is not null)
            {
                await owned.DisposeAsync();
            }
            throw;
        }
    }

    public async Task CommitAsync(CancellationToken cancellationToken = default)
    {
        if (_transaction is not null)
        {
            await _transaction.CommitAsync(cancellationToken);
            await _transaction.DisposeAsync();
            _transaction = null;
        }
    }

    public async ValueTask DisposeAsync()
    {
        if (_transaction is not null)
        {
            // Not committed: roll back, which also releases the lock.
            await _transaction.DisposeAsync();
            _transaction = null;
        }
    }
}

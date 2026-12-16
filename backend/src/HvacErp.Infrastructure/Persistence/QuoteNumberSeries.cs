using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using HvacErp.Application.Common;
using HvacErp.Application.Interfaces;
using HvacErp.Domain.Entities;

namespace HvacErp.Infrastructure.Persistence;

/// <summary>
/// Default <see cref="IQuoteNumberSeries"/>: a transaction holding the store's row with
/// <c>FOR NO KEY UPDATE</c> until the new quote is committed. A second caller numbering a quote in
/// the same store waits on that row lock, then reads the quotes the first one committed — so the
/// triplet it computes is the next one, not a duplicate. <c>NO KEY UPDATE</c> rather than
/// <c>UPDATE</c>: the foreign-key checks of rows inserted into the store (repairs, installations,
/// other quotes' lines…) take <c>KEY SHARE</c> on it, which this lock does not block.
/// </summary>
/// <remarks>
/// A caller already inside a transaction keeps it: the lock joins that transaction and lasts until
/// the caller commits. The in-memory provider used in tests has neither transactions nor raw SQL:
/// there the lock is a no-op and the counter is read and written through the tracked store row
/// (or, when a test never added one, derived from the quotes alone).
/// </remarks>
public sealed class QuoteNumberSeries(AppDbContext context) : IQuoteNumberSeries
{
    /// <inheritdoc />
    public async Task<IQuoteNumberSeriesLock> LockAsync(int storeId, CancellationToken cancellationToken = default)
    {
        if (!context.Database.IsRelational())
        {
            return new Lock(context, storeId, transaction: null);
        }

        var transaction = context.Database.CurrentTransaction is null
            ? await context.Database.BeginTransactionAsync(cancellationToken)
            : null;
        try
        {
            // Not composed with LINQ, so EF sends the statement as written. The store id comes from
            // the request's validated store (or the parent record's), never from the client as is.
            var locked = await context.Database.SqlQuery<int>($"""
                SELECT id AS "Value" FROM stores WHERE id = {storeId} FOR NO KEY UPDATE
                """).ToListAsync(cancellationToken);
            if (locked.Count == 0)
            {
                throw new NotFoundException(nameof(Store), storeId);
            }

            return new Lock(context, storeId, transaction);
        }
        catch
        {
            if (transaction is not null)
            {
                await transaction.DisposeAsync();
            }

            throw;
        }
    }

    private sealed class Lock(AppDbContext context, int storeId, IDbContextTransaction? transaction) : IQuoteNumberSeriesLock
    {
        private IDbContextTransaction? _transaction = transaction;

        public int StoreId => storeId;

        public async Task<int> TakeNextNumberAsync(CancellationToken cancellationToken = default)
        {
            if (!context.Database.IsRelational())
            {
                return await TakeInMemoryAsync(cancellationToken);
            }

            // The highest number on file counts too: rows inserted without the counter (the demo
            // seeder, an import) cannot make the next number collide. The lookup is a backward scan
            // of the (store_id, number, version, revision) unique index.
            var next = await context.Database.SqlQuery<int>($"""
                UPDATE stores
                SET last_quote_number = greatest(last_quote_number,
                    coalesce((SELECT max(q.number) FROM quotes q WHERE q.store_id = {storeId}), 0)) + 1
                WHERE id = {storeId}
                RETURNING last_quote_number AS "Value"
                """).ToListAsync(cancellationToken);
            return next.Single();
        }

        private async Task<int> TakeInMemoryAsync(CancellationToken cancellationToken)
        {
            var highest = await context.Quotes
                .Where(q => q.StoreId == storeId)
                .MaxAsync(q => (int?)q.Number, cancellationToken) ?? 0;
            var store = await context.Stores.FirstOrDefaultAsync(s => s.Id == storeId, cancellationToken);
            if (store is null)
            {
                return highest + 1;
            }

            store.LastQuoteNumber = Math.Max(store.LastQuoteNumber, highest) + 1;
            return store.LastQuoteNumber;
        }

        public async Task CompleteAsync(CancellationToken cancellationToken = default)
        {
            await context.SaveChangesAsync(cancellationToken);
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
                // Not completed: roll back, releasing the store with the counter unchanged.
                await _transaction.DisposeAsync();
                _transaction = null;
            }
        }
    }
}

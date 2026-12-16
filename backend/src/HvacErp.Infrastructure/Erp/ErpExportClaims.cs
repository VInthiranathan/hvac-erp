using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using HvacErp.Application.Erp;
using HvacErp.Domain.Entities;
using HvacErp.Infrastructure.Persistence;

namespace HvacErp.Infrastructure.Erp;

/// <summary>
/// Default <see cref="IErpExportClaims"/>: one transaction per claim, holding a row lock taken with
/// <c>FOR UPDATE SKIP LOCKED</c> while the order is pushed or its status read back. Two API
/// instances therefore never push the same export, and the second one moves on to the next row
/// instead of waiting. If the process dies mid-push the transaction rolls back and the row is due
/// again — the order may then reach the ERP a second time, which the ERP deduplicates by its
/// external reference. The worker's queues only hold exports of companies whose ERP connection is
/// switched on: a paused or removed connection leaves its exports waiting, attempts untouched.
/// </summary>
/// <remarks>
/// The lock lasts one ERP call (bounded by <c>Erp:TimeoutSeconds</c>), so a claim keeps one connection
/// in a transaction for that long. The in-memory provider used in tests has neither transactions nor
/// raw SQL: there the claim is a plain read.
/// </remarks>
public sealed class ErpExportClaims(AppDbContext context) : IErpExportClaims
{
    /// <inheritdoc />
    public Task<IErpExportClaim?> NextDueAsync(DateTime now, CancellationToken cancellationToken = default) =>
        ClaimAsync(
            due => Connected(due.Where(e => e.Status == ErpExportStatuses.Pending && (e.NextAttemptAt == null || e.NextAttemptAt <= now)))
                .OrderBy(e => e.NextAttemptAt ?? e.CreatedAt),
            // Mirrors the LINQ above; the partial order keeps the oldest waiting export first.
            $"""
            SELECT id AS "Value" FROM erp_order_exports e
            WHERE status = {ErpExportStatuses.Pending} AND (next_attempt_at IS NULL OR next_attempt_at <= {now})
              AND EXISTS (SELECT 1 FROM tenant_erp_connections c JOIN tenants t ON t.id = c.tenant_id
                          WHERE c.tenant_id = e.tenant_id AND c.enabled AND t.is_active)
            ORDER BY coalesce(next_attempt_at, created_at), id
            LIMIT 1
            FOR UPDATE SKIP LOCKED
            """,
            cancellationToken);

    /// <inheritdoc />
    public Task<IErpExportClaim?> NextStatusDueAsync(DateTime checkedBefore, DateTime sentSince, CancellationToken cancellationToken = default) =>
        ClaimAsync(
            due => Connected(due).Where(e => e.Status == ErpExportStatuses.Sent && e.ErpOrderNumber != null
                    && (e.ErpState == null || (e.ErpState != ErpOrderStates.Invoiced && e.ErpState != ErpOrderStates.Cancelled))
                    && e.SentAt >= sentSince
                    && (e.ErpCheckedAt == null || e.ErpCheckedAt <= checkedBefore))
                .OrderBy(e => e.ErpCheckedAt != null).ThenBy(e => e.ErpCheckedAt).ThenBy(e => e.Id),
            // Mirrors the LINQ above: never-checked orders first, then the longest unchecked.
            $"""
            SELECT id AS "Value" FROM erp_order_exports e
            WHERE status = {ErpExportStatuses.Sent} AND erp_order_number IS NOT NULL
              AND (erp_state IS NULL OR erp_state NOT IN ({ErpOrderStates.Invoiced}, {ErpOrderStates.Cancelled}))
              AND sent_at >= {sentSince}
              AND (erp_checked_at IS NULL OR erp_checked_at <= {checkedBefore})
              AND EXISTS (SELECT 1 FROM tenant_erp_connections c JOIN tenants t ON t.id = c.tenant_id
                          WHERE c.tenant_id = e.tenant_id AND c.enabled AND t.is_active)
            ORDER BY erp_checked_at NULLS FIRST, id
            LIMIT 1
            FOR UPDATE SKIP LOCKED
            """,
            cancellationToken);

    /// <inheritdoc />
    public Task<IErpExportClaim?> ForQuoteAsync(int quoteId, CancellationToken cancellationToken = default) =>
        ClaimAsync(
            all => all.Where(e => e.QuoteId == quoteId),
            $"""
            SELECT id AS "Value" FROM erp_order_exports
            WHERE quote_id = {quoteId}
            FOR UPDATE SKIP LOCKED
            """,
            cancellationToken);

    /// <summary>
    /// Exports of companies whose connection is on (and that are not suspended). The claim statements
    /// repeat it as an <c>EXISTS</c> over <c>tenant_erp_connections</c> and <c>tenants</c>.
    /// </summary>
    private IQueryable<ErpOrderExport> Connected(IQueryable<ErpOrderExport> exports) =>
        exports.Where(e => context.TenantErpConnections.Any(c => c.TenantId == e.TenantId && c.Enabled)
                           && context.Tenants.Any(t => t.Id == e.TenantId && t.IsActive));

    private async Task<IErpExportClaim?> ClaimAsync(
        Func<IQueryable<ErpOrderExport>, IQueryable<ErpOrderExport>> inMemory,
        FormattableString lockSql,
        CancellationToken cancellationToken)
    {
        if (!context.Database.IsRelational())
        {
            var found = await inMemory(context.ErpOrderExports).FirstOrDefaultAsync(cancellationToken);
            return found is null ? null : new Claim(context, found, transaction: null);
        }

        var transaction = await context.Database.BeginTransactionAsync(cancellationToken);
        try
        {
            // Not composed with LINQ, so EF sends the statement as written. The lock bypasses the
            // tenant filter; the row is loaded below through it, so a caller only ever gets an export
            // of their own stores (the worker works in the system scope).
            var ids = await context.Database.SqlQuery<int>(lockSql).ToListAsync(cancellationToken);
            if (ids.Count == 0)
            {
                await transaction.DisposeAsync();
                return null;
            }

            var id = ids[0];
            var export = await context.ErpOrderExports.FirstOrDefaultAsync(e => e.Id == id, cancellationToken);
            if (export is null)
            {
                await transaction.DisposeAsync();
                return null;
            }

            // The context may have tracked this row before the lock was taken (e.g. it inserted it):
            // read what the lock now protects, not an earlier copy.
            await context.Entry(export).ReloadAsync(cancellationToken);
            return new Claim(context, export, transaction);
        }
        catch
        {
            await transaction.DisposeAsync();
            throw;
        }
    }

    private sealed class Claim(AppDbContext context, ErpOrderExport export, IDbContextTransaction? transaction) : IErpExportClaim
    {
        private IDbContextTransaction? _transaction = transaction;

        public ErpOrderExport Export => export;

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
                // Not completed: roll back, releasing the lock with nothing changed in the database.
                await _transaction.DisposeAsync();
                _transaction = null;
            }
        }
    }
}

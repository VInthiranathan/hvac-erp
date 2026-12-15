using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using HvacErp.Application.Common;
using HvacErp.Application.Dtos;
using HvacErp.Application.Interfaces;
using HvacErp.Domain.Entities;
using HvacErp.Domain.Enums;

namespace HvacErp.Application.Erp;

/// <summary>Status of a quote's ERP export.</summary>
public sealed record ErpExportDto(
    int QuoteId,
    string Status,
    string Connector,
    int Attempts,
    string? ErpOrderNumber,
    string? LastError,
    DateTime CreatedAt,
    DateTime? SentAt,
    DateTime? NextAttemptAt);

/// <summary>One export in the admin list.</summary>
/// <param name="QuoteId">The quote sent (or to be sent).</param>
/// <param name="QuoteNumber">Its number as shown everywhere, e.g. <c>12/1</c>.</param>
/// <param name="ClientName">The quote's customer.</param>
/// <param name="Status">One of <see cref="ErpExportStatuses"/>.</param>
/// <param name="Attempts">Pushes tried since it was queued (or last put back in the queue).</param>
/// <param name="ErpOrderNumber">The ERP's order number, once sent.</param>
/// <param name="LastError">Why the last push did not go through.</param>
/// <param name="CreatedAt">When it was queued.</param>
/// <param name="SentAt">When the ERP accepted it.</param>
/// <param name="NextAttemptAt">When the worker tries again (pending only).</param>
public sealed record ErpExportListItemDto(
    int QuoteId,
    string QuoteNumber,
    string ClientName,
    string Status,
    int Attempts,
    string? ErpOrderNumber,
    string? LastError,
    DateTime CreatedAt,
    DateTime? SentAt,
    DateTime? NextAttemptAt);

/// <summary>The exports of the caller's stores, for an Admin.</summary>
/// <param name="Enabled">Whether an ERP connection is configured; when off nothing is sent or queued.</param>
/// <param name="Failed">Exports that need attention, whatever <paramref name="Items"/> shows.</param>
/// <param name="Pending">Exports waiting for the worker.</param>
/// <param name="Sent">Exports the ERP accepted.</param>
/// <param name="Items">The requested state's exports (or all), most recently queued first.</param>
/// <param name="Truncated">True when more exports match than the list carries.</param>
public sealed record ErpExportListDto(
    bool Enabled,
    int Failed,
    int Pending,
    int Sent,
    List<ErpExportListItemDto> Items,
    bool Truncated);

/// <summary>Failed exports to put back in the queue, by quote.</summary>
/// <param name="QuoteIds">At most <see cref="ErpExportService.ListLimit"/> quotes.</param>
public sealed record RetryErpExportsRequest(List<int> QuoteIds);

/// <summary>How many failed exports went back in the queue.</summary>
/// <param name="Requeued">Exports the worker will send again from the first attempt.</param>
public sealed record RetryErpExportsResultDto(int Requeued);

/// <summary>Sends confirmed quotes to the main ERP through the outbox (<see cref="ErpOrderExport"/>).</summary>
public interface IErpExportService
{
    /// <summary>Whether a connector is configured.</summary>
    bool Enabled { get; }

    /// <summary>
    /// Adds the export row for a quote to the context (no save: the caller saves it with the
    /// confirmation, which is not in the database yet, hence <paramref name="confirmedAt"/>). No-op
    /// when integration is off or the quote already has one.
    /// </summary>
    Task EnqueueAsync(int quoteId, DateTime confirmedAt, CancellationToken cancellationToken = default);

    /// <summary>The quote's export, or null when it has none.</summary>
    Task<ErpExportDto?> GetAsync(int quoteId, CancellationToken cancellationToken = default);

    /// <summary>
    /// Sends a confirmed quote now (creating its export if needed, e.g. for a quote confirmed before
    /// the integration existed) and returns the outcome. A failed export is retried from scratch.
    /// 409 while another sender (the worker, another instance, a second click) is pushing it.
    /// </summary>
    Task<ErpExportDto> SendNowAsync(int quoteId, CancellationToken cancellationToken = default);

    /// <summary>
    /// Sends up to <paramref name="batchSize"/> due exports, each claimed so that no other sender pushes
    /// it at the same time; returns how many were attempted.
    /// </summary>
    Task<int> ProcessDueAsync(int batchSize = 20, CancellationToken cancellationToken = default);

    /// <summary>
    /// The exports of the caller's stores in <paramref name="status"/> (every state when null), most
    /// recently queued first, with the count per state. Admin only.
    /// </summary>
    Task<ErpExportListDto> GetListAsync(string? status, CancellationToken cancellationToken = default);

    /// <summary>
    /// Puts the failed exports of these quotes back in the queue, from the first attempt; the worker
    /// sends them on its next run. Exports in another state, out of the caller's stores or being sent
    /// right now are left as they are. Admin only.
    /// </summary>
    Task<RetryErpExportsResultDto> RetryAsync(IReadOnlyCollection<int> quoteIds, CancellationToken cancellationToken = default);
}

/// <summary>Default <see cref="IErpExportService"/>.</summary>
public class ErpExportService(
    IAppDbContext context,
    IErpExportClaims claims,
    IErpConnectorResolver connectors,
    ICurrentUser currentUser,
    TimeProvider clock,
    ILogger<ErpExportService> logger) : IErpExportService
{
    /// <summary>Attempts before an export with temporary failures is marked failed.</summary>
    public const int MaxAttempts = 8;

    /// <summary>The most exports the admin list carries, and the most a retry takes at once.</summary>
    public const int ListLimit = 200;

    private const string ReviewOperation = "review the exports to the ERP";

    public bool Enabled => connectors.Current is not null;

    public async Task EnqueueAsync(int quoteId, DateTime confirmedAt, CancellationToken cancellationToken = default)
    {
        var connector = connectors.Current;
        if (connector is null || await context.ErpOrderExports.AnyAsync(e => e.QuoteId == quoteId, cancellationToken))
        {
            return;
        }

        context.ErpOrderExports.Add(await BuildExportAsync(quoteId, connector.Name, confirmedAt, cancellationToken));
    }

    public async Task<ErpExportDto?> GetAsync(int quoteId, CancellationToken cancellationToken = default)
    {
        var export = await context.ErpOrderExports.AsNoTracking()
            .FirstOrDefaultAsync(e => e.QuoteId == quoteId, cancellationToken);
        return export is null ? null : ToDto(export);
    }

    public async Task<ErpExportDto> SendNowAsync(int quoteId, CancellationToken cancellationToken = default)
    {
        currentUser.EnsureInRole("send a quote to the ERP", UserRole.Sales, UserRole.Admin);
        var connector = connectors.Current
            ?? throw new BusinessRuleException("No ERP connection is configured.");

        var quote = await context.Quotes.AsNoTracking()
            .Where(q => q.Id == quoteId)
            .Select(q => new { q.CurrentStatus })
            .FirstOrDefaultAsync(cancellationToken)
            ?? throw new NotFoundException(nameof(Quote), quoteId);
        if (quote.CurrentStatus != QuoteStatusCodes.Confirmed)
        {
            throw new BusinessRuleException("Only a confirmed quote can be sent to the ERP.");
        }

        if (!await context.ErpOrderExports.AnyAsync(e => e.QuoteId == quoteId, cancellationToken))
        {
            await CreateExportAsync(quoteId, connector.Name, cancellationToken);
        }

        // Claimed, not just read: the worker (of this or another instance) may be pushing it now.
        await using var claim = await claims.ForQuoteAsync(quoteId, cancellationToken)
            ?? throw new ConflictException("This quote is being sent to the ERP right now. Check again in a moment.");
        var export = claim.Export;
        if (export.Status == ErpExportStatuses.Sent)
        {
            return ToDto(export);
        }

        if (export.Status == ErpExportStatuses.Failed)
        {
            export.Status = ErpExportStatuses.Pending;
            export.Attempts = 0;
        }

        await PushAsync(export, cancellationToken);
        await claim.CompleteAsync(cancellationToken);
        return ToDto(export);
    }

    public async Task<int> ProcessDueAsync(int batchSize = 20, CancellationToken cancellationToken = default)
    {
        // One export at a time: each is locked only for its own push, and a row another sender holds
        // is skipped rather than waited for.
        var attempted = 0;
        while (attempted < batchSize)
        {
            await using var claim = await claims.NextDueAsync(clock.GetUtcNow().UtcDateTime, cancellationToken);
            if (claim is null)
            {
                break;
            }

            await PushAsync(claim.Export, cancellationToken);
            await claim.CompleteAsync(cancellationToken);
            attempted++;
        }

        return attempted;
    }

    public async Task<ErpExportListDto> GetListAsync(string? status, CancellationToken cancellationToken = default)
    {
        currentUser.EnsureInRole(ReviewOperation, UserRole.Admin);
        if (status is not null && status is not (ErpExportStatuses.Pending or ErpExportStatuses.Sent or ErpExportStatuses.Failed))
        {
            throw new BusinessRuleException($"Unknown export status '{status}'.");
        }

        var counts = await context.ErpOrderExports.AsNoTracking()
            .GroupBy(e => e.Status)
            .Select(g => new { Status = g.Key, Count = g.Count() })
            .ToDictionaryAsync(x => x.Status, x => x.Count, cancellationToken);

        var query = context.ErpOrderExports.AsNoTracking();
        if (status is not null)
        {
            query = query.Where(e => e.Status == status);
        }

        var rows = await query
            .OrderByDescending(e => e.CreatedAt).ThenByDescending(e => e.Id)
            .Take(ListLimit + 1)
            .Select(e => new
            {
                e.QuoteId,
                e.Quote.Number,
                e.Quote.Version,
                e.Quote.Revision,
                ClientName = e.Quote.Client.FullName,
                e.Status,
                e.Attempts,
                e.ErpOrderNumber,
                e.LastError,
                e.CreatedAt,
                e.SentAt,
                e.NextAttemptAt,
            })
            .ToListAsync(cancellationToken);

        var items = rows.Take(ListLimit)
            .Select(r => new ErpExportListItemDto(
                r.QuoteId,
                QuoteMappingExtensions.DisplayNumber(r.Number, r.Version, r.Revision),
                r.ClientName,
                r.Status,
                r.Attempts,
                r.ErpOrderNumber,
                r.LastError,
                r.CreatedAt,
                r.SentAt,
                r.NextAttemptAt))
            .ToList();

        return new ErpExportListDto(
            connectors.Current is not null,
            counts.GetValueOrDefault(ErpExportStatuses.Failed),
            counts.GetValueOrDefault(ErpExportStatuses.Pending),
            counts.GetValueOrDefault(ErpExportStatuses.Sent),
            items,
            rows.Count > ListLimit);
    }

    public async Task<RetryErpExportsResultDto> RetryAsync(IReadOnlyCollection<int> quoteIds, CancellationToken cancellationToken = default)
    {
        currentUser.EnsureInRole(ReviewOperation, UserRole.Admin);
        if (quoteIds.Count > ListLimit)
        {
            throw new BusinessRuleException($"Retry at most {ListLimit} exports at once.");
        }

        // Through the store filter: only failed exports the caller can see are candidates.
        var failed = await context.ErpOrderExports.AsNoTracking()
            .Where(e => quoteIds.Contains(e.QuoteId) && e.Status == ErpExportStatuses.Failed)
            .Select(e => e.QuoteId)
            .ToListAsync(cancellationToken);

        var requeued = 0;
        foreach (var quoteId in failed)
        {
            // Claimed, so a manual send of the same quote cannot be overwritten halfway.
            await using var claim = await claims.ForQuoteAsync(quoteId, cancellationToken);
            if (claim is null || claim.Export.Status != ErpExportStatuses.Failed)
            {
                continue;
            }

            // The last error stays visible until the next attempt replaces it.
            claim.Export.Status = ErpExportStatuses.Pending;
            claim.Export.Attempts = 0;
            claim.Export.NextAttemptAt = null;
            await claim.CompleteAsync(cancellationToken);
            requeued++;
        }

        return new RetryErpExportsResultDto(requeued);
    }

    /// <summary>Back-off before attempt <paramref name="attempt"/> + 1: 1, 2, 4 … minutes, capped at an hour.</summary>
    public static TimeSpan BackOff(int attempt) => TimeSpan.FromMinutes(Math.Min(60, Math.Pow(2, Math.Max(0, attempt - 1))));

    private async Task PushAsync(ErpOrderExport export, CancellationToken cancellationToken)
    {
        var now = clock.GetUtcNow().UtcDateTime;
        export.Attempts++;

        var connector = connectors.ByName(export.Connector);
        ErpPushResult result;
        if (connector is null)
        {
            result = ErpPushResult.TryLater($"Connector '{export.Connector}' is not configured.");
        }
        else
        {
            try
            {
                result = await connector.PushOrderAsync(ErpOrder.FromJson(export.PayloadJson), cancellationToken);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                result = ErpPushResult.TryLater(ex.Message);
            }
        }

        if (result.Success)
        {
            export.Status = ErpExportStatuses.Sent;
            export.ErpOrderNumber = result.ErpOrderNumber;
            export.LastError = null;
            export.SentAt = now;
            export.NextAttemptAt = null;
        }
        else if (result.Retryable && export.Attempts < MaxAttempts)
        {
            export.Status = ErpExportStatuses.Pending;
            export.LastError = result.Error;
            export.NextAttemptAt = now + BackOff(export.Attempts);
        }
        else
        {
            export.Status = ErpExportStatuses.Failed;
            export.LastError = result.Error;
            export.NextAttemptAt = null;

            // An error, so that error reporting (Sentry, when configured) raises it. Ids only: the
            // ERP's message may quote customer data and is on the export for an Admin to read.
            logger.LogError(
                "ERP export {ExportId} of quote {QuoteId} failed after {Attempts} attempt(s) and needs attention",
                export.Id, export.QuoteId, export.Attempts);
        }
    }

    /// <summary>
    /// Saves a new export for a quote that has none, before anything is pushed. Two sends racing to
    /// create it meet at the unique index on the quote: the one that loses goes on with the winner's row.
    /// </summary>
    private async Task CreateExportAsync(int quoteId, string connectorName, CancellationToken cancellationToken)
    {
        var export = await BuildExportAsync(quoteId, connectorName, confirmedAt: null, cancellationToken);
        context.ErpOrderExports.Add(export);
        try
        {
            await context.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException)
        {
            context.ErpOrderExports.Entry(export).State = EntityState.Detached;
            if (!await context.ErpOrderExports.AnyAsync(e => e.QuoteId == quoteId, cancellationToken))
            {
                throw;
            }
        }
    }

    private async Task<ErpOrderExport> BuildExportAsync(
        int quoteId, string connectorName, DateTime? confirmedAt, CancellationToken cancellationToken)
    {
        var query = context.Quotes.AsNoTracking();
        foreach (var path in ErpOrderMapper.IncludeForErp)
        {
            query = query.Include(path);
        }
        var quote = await query.FirstOrDefaultAsync(q => q.Id == quoteId, cancellationToken)
            ?? throw new NotFoundException(nameof(Quote), quoteId);
        var vatLabel = await context.VatOptions.Where(v => v.Code == quote.Vat).Select(v => v.Label).FirstOrDefaultAsync(cancellationToken);

        return new ErpOrderExport
        {
            // The export belongs to the quote's tenant and store, not to whoever triggers it.
            TenantId = quote.TenantId,
            StoreId = quote.StoreId,
            QuoteId = quoteId,
            Connector = connectorName,
            Status = ErpExportStatuses.Pending,
            PayloadJson = ErpOrderMapper.FromQuote(quote, vatLabel, confirmedAt).ToJson(),
            CreatedAt = clock.GetUtcNow().UtcDateTime,
        };
    }

    private static ErpExportDto ToDto(ErpOrderExport e) => new(
        e.QuoteId, e.Status, e.Connector, e.Attempts, e.ErpOrderNumber, e.LastError, e.CreatedAt, e.SentAt, e.NextAttemptAt);
}

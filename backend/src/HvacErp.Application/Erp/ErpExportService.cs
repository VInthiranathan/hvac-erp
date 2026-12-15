using Microsoft.EntityFrameworkCore;
using HvacErp.Application.Common;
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
}

/// <summary>Default <see cref="IErpExportService"/>.</summary>
public class ErpExportService(
    IAppDbContext context,
    IErpExportClaims claims,
    IErpConnectorResolver connectors,
    ICurrentUser currentUser,
    TimeProvider clock) : IErpExportService
{
    /// <summary>Attempts before an export with temporary failures is marked failed.</summary>
    public const int MaxAttempts = 8;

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

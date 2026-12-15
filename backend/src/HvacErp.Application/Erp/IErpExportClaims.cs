using HvacErp.Domain.Entities;

namespace HvacErp.Application.Erp;

/// <summary>
/// Hands an ERP export to one sender at a time. A claimed row stays locked in the database until
/// the claim is completed or disposed, so neither another API instance's worker nor a manual send
/// can push the same order meanwhile.
/// </summary>
public interface IErpExportClaims
{
    /// <summary>
    /// Claims the longest-waiting due export (pending, its next attempt reached) that no other sender
    /// holds, or returns null when there is none. Never waits for a row another sender holds.
    /// </summary>
    Task<IErpExportClaim?> NextDueAsync(DateTime now, CancellationToken cancellationToken = default);

    /// <summary>
    /// Claims the export of a quote, whatever its state, or returns null when it does not exist or
    /// another sender holds it right now. Never waits.
    /// </summary>
    Task<IErpExportClaim?> ForQuoteAsync(int quoteId, CancellationToken cancellationToken = default);
}

/// <summary>An export held by this sender. Disposing it without completing it changes nothing.</summary>
public interface IErpExportClaim : IAsyncDisposable
{
    /// <summary>The export, tracked and read after the lock was taken.</summary>
    ErpOrderExport Export { get; }

    /// <summary>Saves the changes made to <see cref="Export"/> and releases it.</summary>
    Task CompleteAsync(CancellationToken cancellationToken = default);
}

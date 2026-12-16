using HvacErp.Domain.Entities;

namespace HvacErp.Application.Interfaces;

/// <summary>
/// Numbers a new quote with three columns, Number / Version / Revision (replacing the legacy app's
/// single 8-character "NNNNNVRR" id): same client + same external unit bumps the revision; same
/// client + a different external unit bumps the version; a client with no quote in the store takes
/// the store's next number. Numbers run per store, and a number once used is never handed out again.
/// </summary>
public interface IQuoteNumberingService
{
    /// <summary>
    /// Sets <see cref="Quote.Number"/>, <c>Version</c>, <c>Revision</c> and, for follow-ups,
    /// <c>ParentQuoteId</c>, adds the quote and saves every pending change — all while holding the
    /// numbering of the quote's store (<see cref="IQuoteNumberSeries"/>), so a quote created at the
    /// same moment cannot be given the same triplet. Call with the quote's products attached and
    /// everything else about it ready to save; <c>StoreId</c> defaults to the store being worked in.
    /// </summary>
    Task AddNumberedAsync(Quote quote, CancellationToken cancellationToken = default);
}

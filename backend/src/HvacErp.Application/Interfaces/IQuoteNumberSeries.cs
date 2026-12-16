namespace HvacErp.Application.Interfaces;

/// <summary>
/// Serialises quote numbering per store. While a lock is held no other caller numbers a quote in the
/// same store, so reading the store's quotes, deciding the new number / version / revision and
/// saving the quote happen as one step: two quotes created at the same moment cannot be given the
/// same triplet. Other stores are not held up, and nor is anything else written in the store.
/// </summary>
public interface IQuoteNumberSeries
{
    /// <summary>
    /// Waits until no other caller holds the numbering of <paramref name="storeId"/>, then holds it
    /// until the returned lock is completed or disposed.
    /// </summary>
    Task<IQuoteNumberSeriesLock> LockAsync(int storeId, CancellationToken cancellationToken = default);
}

/// <summary>The numbering of one store, held by this caller. Disposing it without completing it saves nothing.</summary>
public interface IQuoteNumberSeriesLock : IAsyncDisposable
{
    /// <summary>The store whose numbering is held.</summary>
    int StoreId { get; }

    /// <summary>
    /// Takes the store's next quote number: one more than the last number it handed out or than the
    /// highest number on file, whichever is larger. Once the quote is saved its number is never
    /// handed out again, even after that quote is deleted.
    /// </summary>
    Task<int> TakeNextNumberAsync(CancellationToken cancellationToken = default);

    /// <summary>Saves every pending change of the context and releases the numbering.</summary>
    Task CompleteAsync(CancellationToken cancellationToken = default);
}

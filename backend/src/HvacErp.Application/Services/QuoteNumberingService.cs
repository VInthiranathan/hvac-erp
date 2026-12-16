using Microsoft.EntityFrameworkCore;
using HvacErp.Application.Common;
using HvacErp.Application.Interfaces;
using HvacErp.Domain.Entities;
using HvacErp.Domain.Enums;

namespace HvacErp.Application.Services;

/// <summary>Default <see cref="Interfaces.IQuoteNumberingService"/>.</summary>
public class QuoteNumberingService(IAppDbContext context, IQuoteNumberSeries series) : IQuoteNumberingService
{
    public async Task AddNumberedAsync(Quote quote, CancellationToken cancellationToken = default)
    {
        // Numbers, versions and revisions run per store: a client quoted in two stores has two series.
        if (quote.StoreId == 0)
        {
            quote.StoreId = context.Tenant.RequireStoreId();
        }

        // From here to the save, nobody else numbers a quote in this store: the read below sees every
        // quote committed before, and the triplet it leads to is still free when the insert runs.
        await using var numbering = await series.LockAsync(quote.StoreId, cancellationToken);
        await AssignAsync(quote, numbering, cancellationToken);
        context.Quotes.Add(quote);
        await numbering.CompleteAsync(cancellationToken);
    }

    private async Task AssignAsync(Quote quote, IQuoteNumberSeriesLock numbering, CancellationToken cancellationToken)
    {
        var externalProductId = quote.Products
            .FirstOrDefault(p => p.Role == ProductRole.ExternalUnit)?.ProductId;

        var existingForClient = await context.Quotes
            .Where(q => q.StoreId == quote.StoreId && q.ClientId == quote.ClientId)
            .Include(q => q.Products)
            .ToListAsync(cancellationToken);

        if (existingForClient.Count == 0)
        {
            quote.Number = await numbering.TakeNextNumberAsync(cancellationToken);
            quote.Version = 1;
            quote.Revision = 0;
            return;
        }

        var sameExternalUnit = externalProductId is not null
            ? existingForClient.FirstOrDefault(q =>
                q.Products.Any(p => p.Role == ProductRole.ExternalUnit && p.ProductId == externalProductId))
            : null;

        if (sameExternalUnit is not null)
        {
            quote.Number = sameExternalUnit.Number;
            quote.Version = sameExternalUnit.Version;
            quote.Revision = existingForClient
                .Where(q => q.Number == sameExternalUnit.Number && q.Version == sameExternalUnit.Version)
                .Max(q => q.Revision) + 1;
            quote.ParentQuoteId ??= sameExternalUnit.ParentQuoteId ?? sameExternalUnit.Id;
            return;
        }

        var latest = existingForClient
            .OrderByDescending(q => q.Number)
            .ThenByDescending(q => q.Version)
            .First();

        quote.Number = latest.Number;
        quote.Version = existingForClient.Where(q => q.Number == latest.Number).Max(q => q.Version) + 1;
        quote.Revision = 0;
        quote.ParentQuoteId ??= latest.ParentQuoteId ?? latest.Id;
    }
}

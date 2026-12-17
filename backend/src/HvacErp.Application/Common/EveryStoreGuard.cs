using Microsoft.EntityFrameworkCore;

namespace HvacErp.Application.Common;

/// <summary>
/// For the few acts that must see the whole company although store-owned rows are filtered to the
/// caller's stores: a client's data export, deleting an operator that quotes of any store may name.
/// </summary>
public static class EveryStoreGuard
{
    /// <summary>
    /// Throws <see cref="BusinessRuleException"/> unless every store of the tenant is in the request's
    /// view (<see cref="ITenantContext.StoreIds"/>), so a query on store-owned rows sees them all.
    /// <paramref name="act"/> names the act in the message, e.g. "A client's data export".
    /// </summary>
    public static async Task EnsureEveryStoreAsync(this IAppDbContext context, string act, CancellationToken cancellationToken)
    {
        var stores = await context.Stores.Select(s => s.Id).ToListAsync(cancellationToken);
        var missing = stores.Except(context.Tenant.StoreIds).Count();
        if (missing > 0)
        {
            throw new BusinessRuleException(
                $"{act} covers every store, and {missing} of the company's {stores.Count} stores are outside your current view. Work across all stores, with access to each, and try again.");
        }
    }
}

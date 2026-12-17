using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using HvacErp.Application.Common;
using HvacErp.Application.Dtos;
using HvacErp.Application.Interfaces;
using HvacErp.Domain.Entities;
using static HvacErp.Application.Services.AdminInput;

namespace HvacErp.Application.Services;

/// <summary>
/// Default <see cref="ICatalogueService"/> over EF Core (the tenant filter keeps other companies out).
/// The tables naming a catalogue entry (quote and repair lines, products, service items) belong to the
/// company rather than a store, so each usage count covers every store.
/// </summary>
public partial class CatalogueService(IAppDbContext context) : ICatalogueService
{
    /// <summary>The most rungs a price list's discount ladder takes.</summary>
    public const int MaxDiscountTiers = 10;

    private static readonly ListSort<ProductType> ProductTypeSort = new ListSort<ProductType>(t => t.Id, "name")
        .Add("name", t => t.Name);

    private static readonly ListSort<ServiceItem> ServiceItemSort = new ListSort<ServiceItem>(s => s.Id, "name")
        .Add("name", s => s.Name)
        .Add("price", s => s.Price)
        .AddOptional("code", s => s.Code);

    private static readonly ListSort<ExtraType> ExtraTypeSort = new ListSort<ExtraType>(e => e.Id, "sortOrder")
        .Add("sortOrder", e => e.SortOrder)
        .Add("label", e => e.Label)
        .Add("code", e => e.Code)
        .Add("defaultPrice", e => e.DefaultPrice);

    private static readonly ListSort<ProductPriceList> PriceListSort = new ListSort<ProductPriceList>(p => p.Id, "description")
        .Add("description", p => p.Description);

    [GeneratedRegex("^[A-Z0-9_]+$")]
    private static partial Regex CodePattern();

    // ---- product types -------------------------------------------------------------------------

    /// <inheritdoc />
    public async Task<PagedResult<ProductTypeAdminDto>> ListProductTypesAsync(PageRequest query, CancellationToken cancellationToken = default)
    {
        var types = context.ProductTypes.AsQueryable();
        if (query.SearchTerm is { } search)
        {
            var term = search.ToLower();
            types = types.Where(t => t.Name.ToLower().Contains(term)
                || (t.Description != null && t.Description.ToLower().Contains(term)));
        }
        return await types.ToPageAsync(query, ProductTypeSort,
            t => new ProductTypeAdminDto(t.Id, t.Name, t.Description,
                context.ServiceItems.Count(s => s.ProductTypeId == t.Id)), cancellationToken);
    }

    /// <inheritdoc />
    public async Task<ProductTypeAdminDto> CreateProductTypeAsync(UpsertProductTypeRequest request, CancellationToken cancellationToken = default)
    {
        var type = new ProductType();
        await ApplyAsync(type, request, cancellationToken);
        context.ProductTypes.Add(type);
        await context.SaveChangesAsync(cancellationToken);
        return await ProductTypeDtoAsync(type, cancellationToken);
    }

    /// <inheritdoc />
    public async Task<ProductTypeAdminDto> UpdateProductTypeAsync(int id, UpsertProductTypeRequest request, CancellationToken cancellationToken = default)
    {
        var type = await FindAsync(context.ProductTypes.Where(t => t.Id == id), nameof(ProductType), id, cancellationToken);
        await ApplyAsync(type, request, cancellationToken);
        await context.SaveChangesAsync(cancellationToken);
        return await ProductTypeDtoAsync(type, cancellationToken);
    }

    /// <inheritdoc />
    public async Task DeleteProductTypeAsync(int id, CancellationToken cancellationToken = default)
    {
        var type = await FindAsync(context.ProductTypes.Where(t => t.Id == id), nameof(ProductType), id, cancellationToken);
        EnsureUnused(type.Name, await context.ServiceItems.CountAsync(s => s.ProductTypeId == id, cancellationToken),
            "Move those service items to another type first.");

        context.ProductTypes.Remove(type);
        await context.SaveChangesAsync(cancellationToken);
    }

    private async Task ApplyAsync(ProductType type, UpsertProductTypeRequest request, CancellationToken cancellationToken)
    {
        var name = Required(request.Name, 100, "A product type needs a name.");
        if (!string.Equals(name, type.Name, StringComparison.OrdinalIgnoreCase)
            && await context.ProductTypes.AnyAsync(t => t.Id != type.Id && t.Name.ToLower() == name.ToLower(), cancellationToken))
        {
            throw new ConflictException($"There is already a product type called '{name}'.");
        }

        type.Name = name;
        type.Description = Optional(request.Description, 500, "description");
    }

    private async Task<ProductTypeAdminDto> ProductTypeDtoAsync(ProductType type, CancellationToken cancellationToken) =>
        new(type.Id, type.Name, type.Description,
            await context.ServiceItems.CountAsync(s => s.ProductTypeId == type.Id, cancellationToken));

    // ---- service items -------------------------------------------------------------------------

    /// <inheritdoc />
    public async Task<PagedResult<ServiceItemDto>> ListServiceItemsAsync(ReferenceListQuery query, CancellationToken cancellationToken = default)
    {
        var items = context.ServiceItems.AsQueryable();
        if (query.Active is { } active)
        {
            items = items.Where(s => s.Active == active);
        }
        if (query.SearchTerm is { } search)
        {
            var term = search.ToLower();
            items = items.Where(s => s.Name.ToLower().Contains(term)
                || (s.Code != null && s.Code.ToLower().Contains(term))
                || (s.Description != null && s.Description.ToLower().Contains(term)));
        }
        return await items.ToPageAsync(query, ServiceItemSort,
            s => new ServiceItemDto(s.Id, s.Code, s.Name, s.Description, s.Price, s.ProductTypeId, s.Active), cancellationToken);
    }

    /// <inheritdoc />
    public async Task<ServiceItemDto> CreateServiceItemAsync(UpsertServiceItemRequest request, CancellationToken cancellationToken = default)
    {
        var item = new ServiceItem();
        await ApplyAsync(item, request, cancellationToken);
        context.ServiceItems.Add(item);
        await context.SaveChangesAsync(cancellationToken);
        return ToDto(item);
    }

    /// <inheritdoc />
    public async Task<ServiceItemDto> UpdateServiceItemAsync(int id, UpsertServiceItemRequest request, CancellationToken cancellationToken = default)
    {
        var item = await FindAsync(context.ServiceItems.Where(t => t.Id == id), nameof(ServiceItem), id, cancellationToken);
        await ApplyAsync(item, request, cancellationToken);
        await context.SaveChangesAsync(cancellationToken);
        return ToDto(item);
    }

    /// <inheritdoc />
    public async Task DeleteServiceItemAsync(int id, CancellationToken cancellationToken = default)
    {
        var item = await FindAsync(context.ServiceItems.Where(t => t.Id == id), nameof(ServiceItem), id, cancellationToken);
        EnsureNotEngineRow(item, "deleted");
        var uses = await context.QuoteServiceItems.CountAsync(l => l.ServiceItemId == id, cancellationToken)
            + await context.RepairServiceItems.CountAsync(l => l.ServiceItemId == id, cancellationToken);
        EnsureUnused(item.Name, uses);

        context.ServiceItems.Remove(item);
        await context.SaveChangesAsync(cancellationToken);
    }

    private async Task ApplyAsync(ServiceItem item, UpsertServiceItemRequest request, CancellationToken cancellationToken)
    {
        var name = Required(request.Name, 150, "A service item needs a name.");
        if (!string.Equals(name, item.Name, StringComparison.OrdinalIgnoreCase)
            && await context.ServiceItems.AnyAsync(s => s.Id != item.Id && s.Name.ToLower() == name.ToLower(), cancellationToken))
        {
            throw new ConflictException($"There is already a service item called '{name}'.");
        }
        if (request.ProductTypeId is { } typeId && !await context.ProductTypes.AnyAsync(t => t.Id == typeId, cancellationToken))
        {
            throw new BusinessRuleException($"Product type {typeId} does not exist.");
        }
        if (!request.Active)
        {
            EnsureNotEngineRow(item, "retired");
        }

        item.Name = name;
        item.Description = Optional(request.Description, 500, "description");
        item.Price = NotNegative(request.Price, "price");
        item.ProductTypeId = request.ProductTypeId;
        item.Active = request.Active;
    }

    // Pricing a quote fails without each row the engine reads (InstallationCostItems).
    private static void EnsureNotEngineRow(ServiceItem item, string what)
    {
        if (item.Code is not null)
        {
            throw new BusinessRuleException(
                $"'{item.Name}' ({item.Code}) is read by the quote pricing, so it cannot be {what}. Its name and price can change.");
        }
    }

    private static ServiceItemDto ToDto(ServiceItem s) => new(s.Id, s.Code, s.Name, s.Description, s.Price, s.ProductTypeId, s.Active);

    // ---- extra types ---------------------------------------------------------------------------

    /// <inheritdoc />
    public async Task<PagedResult<ExtraTypeDto>> ListExtraTypesAsync(ReferenceListQuery query, CancellationToken cancellationToken = default)
    {
        var types = context.ExtraTypes.AsQueryable();
        if (query.Active is { } active)
        {
            types = types.Where(e => e.Active == active);
        }
        if (query.SearchTerm is { } search)
        {
            var term = search.ToLower();
            types = types.Where(e => e.Label.ToLower().Contains(term) || e.Code.ToLower().Contains(term));
        }
        return await types.ToPageAsync(query, ExtraTypeSort,
            e => new ExtraTypeDto(e.Id, e.Code, e.Label, e.Description, e.DefaultPrice, e.QuantityBased, e.ExcludedFromVat, e.SortOrder, e.Active),
            cancellationToken);
    }

    /// <inheritdoc />
    public async Task<ExtraTypeDto> CreateExtraTypeAsync(UpsertExtraTypeRequest request, CancellationToken cancellationToken = default)
    {
        var code = Required(request.Code, 50, "An extra type needs a code.").ToUpperInvariant();
        if (!CodePattern().IsMatch(code))
        {
            throw new BusinessRuleException($"'{code}' is not a code: use letters, digits and underscores.");
        }
        if (await context.ExtraTypes.AnyAsync(e => e.Code == code, cancellationToken))
        {
            throw new ConflictException($"There is already an extra type with code '{code}'.");
        }

        var type = new ExtraType { Code = code };
        await ApplyAsync(type, request, cancellationToken);
        context.ExtraTypes.Add(type);
        await context.SaveChangesAsync(cancellationToken);
        return ToDto(type);
    }

    /// <inheritdoc />
    public async Task<ExtraTypeDto> UpdateExtraTypeAsync(int id, UpsertExtraTypeRequest request, CancellationToken cancellationToken = default)
    {
        var type = await FindAsync(context.ExtraTypes.Where(t => t.Id == id), nameof(ExtraType), id, cancellationToken);
        if (!string.Equals(request.Code?.Trim(), type.Code, StringComparison.OrdinalIgnoreCase))
        {
            throw new BusinessRuleException($"An extra type's code is fixed once it is added ('{type.Code}').");
        }
        await ApplyAsync(type, request, cancellationToken);
        await context.SaveChangesAsync(cancellationToken);
        return ToDto(type);
    }

    /// <inheritdoc />
    public async Task DeleteExtraTypeAsync(int id, CancellationToken cancellationToken = default)
    {
        var type = await FindAsync(context.ExtraTypes.Where(t => t.Id == id), nameof(ExtraType), id, cancellationToken);
        EnsureUnused(type.Label, await context.QuoteExtras.CountAsync(e => e.ExtraTypeId == id, cancellationToken));

        context.ExtraTypes.Remove(type);
        await context.SaveChangesAsync(cancellationToken);
    }

    private async Task ApplyAsync(ExtraType type, UpsertExtraTypeRequest request, CancellationToken cancellationToken)
    {
        var label = Required(request.Label, 150, "An extra type needs a label.");
        if (!string.Equals(label, type.Label, StringComparison.OrdinalIgnoreCase)
            && await context.ExtraTypes.AnyAsync(e => e.Id != type.Id && e.Label.ToLower() == label.ToLower(), cancellationToken))
        {
            throw new ConflictException($"There is already an extra type called '{label}'.");
        }

        type.Label = label;
        type.Description = Optional(request.Description, 500, "description");
        type.DefaultPrice = NotNegative(request.DefaultPrice, "default price");
        type.QuantityBased = request.QuantityBased;
        type.ExcludedFromVat = request.ExcludedFromVat;
        type.SortOrder = request.SortOrder;
        type.Active = request.Active;
    }

    private static ExtraTypeDto ToDto(ExtraType e) =>
        new(e.Id, e.Code, e.Label, e.Description, e.DefaultPrice, e.QuantityBased, e.ExcludedFromVat, e.SortOrder, e.Active);

    // ---- price lists ---------------------------------------------------------------------------

    /// <inheritdoc />
    public async Task<PagedResult<PriceListAdminDto>> ListPriceListsAsync(PageRequest query, CancellationToken cancellationToken = default)
    {
        var lists = context.ProductPriceLists.AsQueryable();
        if (query.SearchTerm is { } search)
        {
            var term = search.ToLower();
            lists = lists.Where(p => p.Description.ToLower().Contains(term));
        }
        return await lists.ToPageAsync(query, PriceListSort,
            p => new PriceListAdminDto(p.Id, p.Description, p.Vat, p.Markup, p.InitialDiscount, p.TransportFee,
                p.WasteDisposalFee, p.DepositFee, p.CoversExternalCode,
                p.DiscountTiers.OrderBy(t => t.TierOrder).Select(t => t.Percentage).ToList(),
                p.Products.Count()),
            cancellationToken);
    }

    /// <inheritdoc />
    public async Task<PriceListAdminDto> CreatePriceListAsync(UpsertPriceListRequest request, CancellationToken cancellationToken = default)
    {
        var list = new ProductPriceList();
        await ApplyAsync(list, request, cancellationToken);
        context.ProductPriceLists.Add(list);
        await context.SaveChangesAsync(cancellationToken);
        return await PriceListDtoAsync(list, cancellationToken);
    }

    /// <inheritdoc />
    public async Task<PriceListAdminDto> UpdatePriceListAsync(int id, UpsertPriceListRequest request, CancellationToken cancellationToken = default)
    {
        var list = await context.ProductPriceLists.Include(p => p.DiscountTiers)
            .FirstOrDefaultAsync(p => p.Id == id, cancellationToken)
            ?? throw new NotFoundException(nameof(ProductPriceList), id);
        await ApplyAsync(list, request, cancellationToken);
        await context.SaveChangesAsync(cancellationToken);
        return await PriceListDtoAsync(list, cancellationToken);
    }

    /// <inheritdoc />
    public async Task DeletePriceListAsync(int id, CancellationToken cancellationToken = default)
    {
        var list = await context.ProductPriceLists.Include(p => p.DiscountTiers)
            .FirstOrDefaultAsync(p => p.Id == id, cancellationToken)
            ?? throw new NotFoundException(nameof(ProductPriceList), id);
        EnsureUnused(list.Description, await context.Products.CountAsync(p => p.PriceListId == id, cancellationToken),
            "Move those products to another price list first.");

        context.ProductPriceLists.Remove(list);
        await context.SaveChangesAsync(cancellationToken);
    }

    private async Task ApplyAsync(ProductPriceList list, UpsertPriceListRequest request, CancellationToken cancellationToken)
    {
        var description = Required(request.Description, 200, "A price list needs a description.");
        if (!string.Equals(description, list.Description, StringComparison.OrdinalIgnoreCase)
            && await context.ProductPriceLists.AnyAsync(p => p.Id != list.Id && p.Description.ToLower() == description.ToLower(), cancellationToken))
        {
            throw new ConflictException($"There is already a price list called '{description}'.");
        }
        var tiers = request.DiscountTiers ?? [];
        if (tiers.Count > MaxDiscountTiers)
        {
            throw new BusinessRuleException($"A discount ladder has at most {MaxDiscountTiers} steps.");
        }

        list.Description = description;
        list.Vat = Percentage(request.Vat, "VAT");
        list.Markup = NotNegative(request.Markup, "markup");
        list.InitialDiscount = Percentage(request.InitialDiscount, "initial discount");
        list.TransportFee = NotNegative(request.TransportFee, "transport fee");
        list.WasteDisposalFee = NotNegative(request.WasteDisposalFee, "waste disposal fee");
        list.DepositFee = NotNegative(request.DepositFee, "deposit fee");
        list.CoversExternalCode = request.CoversExternalCode;

        // Rungs are kept and rewritten in place by position (1, 2, …), so (price list, order) stays
        // unique at every statement and the audit log shows which step changed.
        var existing = list.DiscountTiers.OrderBy(t => t.TierOrder).ToList();
        for (var i = 0; i < tiers.Count; i++)
        {
            var percentage = Percentage(tiers[i], $"discount of step {i + 1}");
            if (i < existing.Count)
            {
                existing[i].TierOrder = i + 1;
                existing[i].Percentage = percentage;
            }
            else
            {
                list.DiscountTiers.Add(new PriceListDiscountTier { TierOrder = i + 1, Percentage = percentage });
            }
        }
        foreach (var surplus in existing.Skip(tiers.Count))
        {
            list.DiscountTiers.Remove(surplus);
            context.PriceListDiscountTiers.Remove(surplus);
        }
    }

    private async Task<PriceListAdminDto> PriceListDtoAsync(ProductPriceList p, CancellationToken cancellationToken) =>
        new(p.Id, p.Description, p.Vat, p.Markup, p.InitialDiscount, p.TransportFee, p.WasteDisposalFee, p.DepositFee,
            p.CoversExternalCode,
            p.DiscountTiers.OrderBy(t => t.TierOrder).Select(t => t.Percentage).ToList(),
            await context.Products.CountAsync(x => x.PriceListId == p.Id, cancellationToken));

    // ---- shared --------------------------------------------------------------------------------

    // A query, not DbSet.Find, so the tenant filter decides what exists.
    private static async Task<T> FindAsync<T>(IQueryable<T> byId, string entity, int id, CancellationToken cancellationToken) where T : class =>
        await byId.FirstOrDefaultAsync(cancellationToken) ?? throw new NotFoundException(entity, id);
}

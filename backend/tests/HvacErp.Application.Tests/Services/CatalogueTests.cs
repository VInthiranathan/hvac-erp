using Microsoft.EntityFrameworkCore;
using HvacErp.Application.Common;
using HvacErp.Application.Dtos;
using HvacErp.Application.Services;
using HvacErp.Application.Tests.Support;
using HvacErp.Domain.Entities;
using HvacErp.Domain.Enums;
using HvacErp.Infrastructure.Persistence;

namespace HvacErp.Application.Tests.Services;

/// <summary>
/// The company's catalogue for its Admin: product types, service items (with the rows the pricing
/// engine reads), extra types (with their fixed code) and price lists with their discount ladder.
/// </summary>
public class CatalogueTests
{
    private readonly AppDbContext _db;
    private readonly CatalogueService _sut;

    public CatalogueTests()
    {
        _db = TestDb.Create(databaseName: $"catalogue-{Guid.NewGuid():N}");
        _sut = new CatalogueService(_db);
    }

    private static UpsertExtraTypeRequest Extra(string code, string label, bool active = true, int sortOrder = 0) =>
        new(code, label, null, 10m, QuantityBased: false, ExcludedFromVat: false, sortOrder, active);

    private static UpsertPriceListRequest PriceList(string description, params decimal[] tiers) =>
        new(description, Vat: 22m, Markup: 30m, InitialDiscount: 0m, TransportFee: 50m, WasteDisposalFee: 15m,
            DepositFee: 100m, CoversExternalCode: false, tiers);

    [Fact]
    public async Task Product_types_count_their_service_items_and_one_in_use_cannot_be_deleted()
    {
        var split = await _sut.CreateProductTypeAsync(new UpsertProductTypeRequest(" Split ", " Wall units "));
        var spare = await _sut.CreateProductTypeAsync(new UpsertProductTypeRequest("Spare", null));
        Assert.Equal(("Split", "Wall units", 0), (split.Name, split.Description, split.ServiceItems));
        await Assert.ThrowsAsync<ConflictException>(() => _sut.CreateProductTypeAsync(new UpsertProductTypeRequest("SPLIT", null)));

        await _sut.CreateServiceItemAsync(new UpsertServiceItemRequest("Bracket", null, 25m, split.Id));
        var page = await _sut.ListProductTypesAsync(new PageRequest());
        Assert.Equal([("Spare", 0), ("Split", 1)], page.Items.Select(t => (t.Name, t.ServiceItems)));

        var error = await Assert.ThrowsAsync<ConflictException>(() => _sut.DeleteProductTypeAsync(split.Id));
        Assert.Contains("another type", error.Message);
        await _sut.DeleteProductTypeAsync(spare.Id);
        Assert.Equal(["Split"], (await _sut.ListProductTypesAsync(new PageRequest())).Items.Select(t => t.Name));
    }

    [Fact]
    public async Task Service_items_are_validated_listed_by_name_price_or_code_and_retired()
    {
        TestDb.SeedBaseInstallationItems(_db);
        await _db.SaveChangesAsync();

        var bracket = await _sut.CreateServiceItemAsync(new UpsertServiceItemRequest(" Bracket ", " ", 25m, null));
        Assert.Equal(("Bracket", null, 25m, null, true), (bracket.Name, bracket.Description, bracket.Price, bracket.Code, bracket.Active));
        await Assert.ThrowsAsync<ConflictException>(() => _sut.CreateServiceItemAsync(new UpsertServiceItemRequest("bracket", null, 1m, null)));
        await Assert.ThrowsAsync<BusinessRuleException>(() => _sut.CreateServiceItemAsync(new UpsertServiceItemRequest("Pipe", null, -1m, null)));
        await Assert.ThrowsAsync<BusinessRuleException>(() => _sut.CreateServiceItemAsync(new UpsertServiceItemRequest("Pipe", null, 1m, 404)));

        var retired = await _sut.UpdateServiceItemAsync(bracket.Id, new UpsertServiceItemRequest("Bracket", "Steel", 30m, null, Active: false));
        Assert.Equal(("Steel", 30m, false), (retired.Description, retired.Price, retired.Active));

        Assert.Equal(["Bracket"], (await _sut.ListServiceItemsAsync(new ReferenceListQuery { Active = false })).Items.Select(s => s.Name));
        Assert.Equal(["Single split"], (await _sut.ListServiceItemsAsync(new ReferenceListQuery { Search = "base_system_1" })).Items.Select(s => s.Name));
        var byPrice = await _sut.ListServiceItemsAsync(new ReferenceListQuery { Sort = "price:desc", Size = 2 });
        Assert.Equal(["Penta split", "Quad split"], byPrice.Items.Select(s => s.Name));
        Assert.Equal(6, byPrice.Total);
        await Assert.ThrowsAsync<BusinessRuleException>(() => _sut.ListServiceItemsAsync(new ReferenceListQuery { Sort = "description" }));

        // The lookup the quote and repair forms read keeps the retired item, flagged.
        Assert.Contains(await new LookupService(_db).GetServiceItemsAsync(), s => s.Name == "Bracket" && !s.Active);
    }

    [Fact]
    public async Task A_row_the_pricing_engine_reads_keeps_its_code_and_can_be_repriced_but_not_retired_or_deleted()
    {
        TestDb.SeedBaseInstallationItems(_db);
        await _db.SaveChangesAsync();
        var single = await _db.ServiceItems.SingleAsync(s => s.Code == InstallationCostItems.BaseSystemPriceFor(1));

        var repriced = await _sut.UpdateServiceItemAsync(single.Id, new UpsertServiceItemRequest("Mono split", null, 450m, null));
        Assert.Equal(("Mono split", 450m, "BASE_SYSTEM_1"), (repriced.Name, repriced.Price, repriced.Code));

        await Assert.ThrowsAsync<BusinessRuleException>(() =>
            _sut.UpdateServiceItemAsync(single.Id, new UpsertServiceItemRequest("Mono split", null, 450m, null, Active: false)));
        var error = await Assert.ThrowsAsync<BusinessRuleException>(() => _sut.DeleteServiceItemAsync(single.Id));
        Assert.Contains("quote pricing", error.Message);
    }

    [Fact]
    public async Task A_service_item_on_a_quote_or_repair_cannot_be_deleted()
    {
        var onQuote = await _sut.CreateServiceItemAsync(new UpsertServiceItemRequest("On a quote", null, 10m, null));
        var onRepair = await _sut.CreateServiceItemAsync(new UpsertServiceItemRequest("On a repair", null, 10m, null));
        var free = await _sut.CreateServiceItemAsync(new UpsertServiceItemRequest("Free", null, 10m, null));

        var client = TestDb.AddClient(_db);
        var quote = new Quote { Client = client, Number = 1 };
        quote.ServiceItems.Add(new QuoteServiceItem { ServiceItemId = onQuote.Id, UnitPrice = 10m });
        var repair = new Repair { Client = client, Description = "Leak", Type = RepairType.Repair };
        repair.ServiceItems.Add(new RepairServiceItem { ServiceItemId = onRepair.Id, UnitPrice = 10m });
        _db.AddRange(quote, repair);
        await _db.SaveChangesAsync();

        foreach (var used in new[] { onQuote, onRepair })
        {
            var error = await Assert.ThrowsAsync<ConflictException>(() => _sut.DeleteServiceItemAsync(used.Id));
            Assert.Contains("1 record(s)", error.Message);
        }
        await _sut.DeleteServiceItemAsync(free.Id);
        await Assert.ThrowsAsync<NotFoundException>(() => _sut.DeleteServiceItemAsync(free.Id));
    }

    [Fact]
    public async Task An_extra_type_gets_an_upper_case_code_fixed_once_added()
    {
        var wiring = await _sut.CreateExtraTypeAsync(Extra(" electrical_wiring ", "Electrical wiring", sortOrder: 2));
        await _sut.CreateExtraTypeAsync(Extra("SCAFFOLD", "Scaffolding", sortOrder: 1));
        Assert.Equal("ELECTRICAL_WIRING", wiring.Code);

        await Assert.ThrowsAsync<ConflictException>(() => _sut.CreateExtraTypeAsync(Extra("Electrical_Wiring", "Other")));
        await Assert.ThrowsAsync<ConflictException>(() => _sut.CreateExtraTypeAsync(Extra("OTHER", "electrical WIRING")));
        await Assert.ThrowsAsync<BusinessRuleException>(() => _sut.CreateExtraTypeAsync(Extra("WITH SPACE", "Spaced")));
        await Assert.ThrowsAsync<BusinessRuleException>(() => _sut.UpdateExtraTypeAsync(wiring.Id, Extra("WIRING", "Electrical wiring")));

        var edited = await _sut.UpdateExtraTypeAsync(wiring.Id,
            new UpsertExtraTypeRequest("electrical_wiring", "Wiring", "Per metre", 12.5m, QuantityBased: true, ExcludedFromVat: true, 3, Active: false));
        Assert.Equal(("ELECTRICAL_WIRING", "Wiring", 12.5m, true, true, 3, false),
            (edited.Code, edited.Label, edited.DefaultPrice, edited.QuantityBased, edited.ExcludedFromVat, edited.SortOrder, edited.Active));

        Assert.Equal(["SCAFFOLD", "ELECTRICAL_WIRING"], (await _sut.ListExtraTypesAsync(new ReferenceListQuery())).Items.Select(e => e.Code));
        Assert.Equal(["SCAFFOLD"], (await _sut.ListExtraTypesAsync(new ReferenceListQuery { Active = true })).Items.Select(e => e.Code));
    }

    [Fact]
    public async Task An_extra_type_on_a_quote_is_retired_not_deleted_and_stays_in_the_lookup()
    {
        var wifi = await _sut.CreateExtraTypeAsync(Extra("WIFI", "WiFi module"));
        var free = await _sut.CreateExtraTypeAsync(Extra("FREE", "Unused"));
        var quote = new Quote { Client = TestDb.AddClient(_db), Number = 1 };
        quote.Extras.Add(new QuoteExtra { ExtraTypeId = wifi.Id, UnitPrice = 10m });
        _db.Quotes.Add(quote);
        await _db.SaveChangesAsync();

        await Assert.ThrowsAsync<ConflictException>(() => _sut.DeleteExtraTypeAsync(wifi.Id));
        await _sut.DeleteExtraTypeAsync(free.Id);
        await _sut.UpdateExtraTypeAsync(wifi.Id, Extra("WIFI", "WiFi module", active: false));

        // A draft naming a retired extra keeps it: the quote form needs the type to show the line.
        Assert.False(Assert.Single(await new LookupService(_db).GetExtraTypesAsync()).Active);
    }

    [Fact]
    public async Task A_price_list_keeps_its_ladder_in_order_and_rewrites_it_in_place()
    {
        var created = await _sut.CreatePriceListAsync(PriceList(" Retail ", 10m, 5m, 2m));
        Assert.Equal(("Retail", 22m, 30m, 50m, 0), (created.Description, created.Vat, created.Markup, created.TransportFee, created.Products));
        Assert.Equal([10m, 5m, 2m], created.DiscountTiers);
        var tierIds = await _db.PriceListDiscountTiers.OrderBy(t => t.TierOrder).Select(t => t.Id).ToListAsync();

        var shorter = await _sut.UpdatePriceListAsync(created.Id, PriceList("Retail", 12m, 4m));
        Assert.Equal([12m, 4m], shorter.DiscountTiers);
        // The first two rungs are the same rows, changed; the third is gone.
        Assert.Equal(tierIds.Take(2), await _db.PriceListDiscountTiers.OrderBy(t => t.TierOrder).Select(t => t.Id).ToListAsync());

        var longer = await _sut.UpdatePriceListAsync(created.Id, PriceList("Retail", 12m, 4m, 3m, 1m));
        Assert.Equal([12m, 4m, 3m, 1m], longer.DiscountTiers);
        Assert.Equal([1, 2, 3, 4], await _db.PriceListDiscountTiers.OrderBy(t => t.TierOrder).Select(t => t.TierOrder).ToListAsync());

        var none = await _sut.UpdatePriceListAsync(created.Id, PriceList("Retail"));
        Assert.Empty(none.DiscountTiers);
        Assert.False(await _db.PriceListDiscountTiers.AnyAsync());

        var listed = Assert.Single((await _sut.ListPriceListsAsync(new PageRequest())).Items);
        Assert.Equal(("Retail", 0), (listed.Description, listed.DiscountTiers.Count));
    }

    [Fact]
    public async Task A_price_list_checks_its_figures_and_one_products_use_cannot_be_deleted()
    {
        await Assert.ThrowsAsync<BusinessRuleException>(() => _sut.CreatePriceListAsync(PriceList("Bad tier", 101m)));
        await Assert.ThrowsAsync<BusinessRuleException>(() => _sut.CreatePriceListAsync(PriceList("Bad VAT") with { Vat = 120m }));
        await Assert.ThrowsAsync<BusinessRuleException>(() => _sut.CreatePriceListAsync(PriceList("Bad fee") with { DepositFee = -1m }));
        await Assert.ThrowsAsync<BusinessRuleException>(() =>
            _sut.CreatePriceListAsync(PriceList("Too many", Enumerable.Repeat(1m, CatalogueService.MaxDiscountTiers + 1).ToArray())));
        Assert.False(await _db.ProductPriceLists.AnyAsync());

        var retail = await _sut.CreatePriceListAsync(PriceList("Retail", 10m));
        var unused = await _sut.CreatePriceListAsync(PriceList("Unused"));
        await Assert.ThrowsAsync<ConflictException>(() => _sut.CreatePriceListAsync(PriceList("RETAIL")));

        TestDb.AddProduct(_db, await _db.ProductPriceLists.SingleAsync(p => p.Id == retail.Id), 1000m);
        await _db.SaveChangesAsync();
        Assert.Equal(1, (await _sut.ListPriceListsAsync(new PageRequest { Search = "ret" })).Items.Single().Products);

        var error = await Assert.ThrowsAsync<ConflictException>(() => _sut.DeletePriceListAsync(retail.Id));
        Assert.Contains("another price list", error.Message);
        await _sut.DeletePriceListAsync(unused.Id);
        Assert.Equal(["Retail"], (await _sut.ListPriceListsAsync(new PageRequest())).Items.Select(p => p.Description));
    }
}

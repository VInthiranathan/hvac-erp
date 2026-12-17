using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using HvacErp.Application.Common;
using HvacErp.Application.Dtos;
using HvacErp.Domain.Entities;
using HvacErp.Infrastructure.Persistence;
using Microsoft.Extensions.DependencyInjection;

namespace HvacErp.Api.Tests;

/// <summary>
/// The company's catalogue (product types, service items, extra types, price lists) through the real
/// HTTP pipeline: the Admin's alone, paged, and kept from deleting what a record names.
/// </summary>
public class CatalogueApiTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private static async Task<T> ReadAsync<T>(HttpResponseMessage response)
    {
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<T>(JsonSerializerOptions.Web))!;
    }

    [Fact]
    public async Task An_admin_keeps_price_lists_with_their_discount_ladder()
    {
        var admin = factory.ClientAs("Admin", tenantId: 51);

        var retail = await ReadAsync<PriceListAdminDto>(await admin.PostAsJsonAsync("/api/admin/price-lists",
            new UpsertPriceListRequest("Retail", 22m, 30m, 0m, 50m, 15m, 100m, false, [10m, 5m])));
        Assert.Equal([10m, 5m], retail.DiscountTiers);

        var edited = await ReadAsync<PriceListAdminDto>(await admin.PutAsJsonAsync($"/api/admin/price-lists/{retail.Id}",
            new UpsertPriceListRequest("Retail", 22m, 35m, 0m, 50m, 15m, 100m, true, [8m])));
        Assert.Equal((35m, true), (edited.Markup, edited.CoversExternalCode));
        Assert.Equal([8m], edited.DiscountTiers);

        var page = await admin.GetFromJsonAsync<PagedResult<PriceListAdminDto>>("/api/admin/price-lists?search=ret", JsonSerializerOptions.Web);
        Assert.Equal([8m], Assert.Single(page!.Items).DiscountTiers);

        Assert.Equal(HttpStatusCode.BadRequest, (await admin.PostAsJsonAsync("/api/admin/price-lists",
            new UpsertPriceListRequest("Bad", 22m, 30m, 0m, 0m, 0m, 0m, false, [150m]))).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await admin.PostAsJsonAsync("/api/admin/price-lists",
            new UpsertPriceListRequest("retail", 22m, 30m, 0m, 0m, 0m, 0m, false, null))).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await admin.GetAsync("/api/admin/price-lists?sort=vat")).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await admin.DeleteAsync($"/api/admin/price-lists/{retail.Id}")).StatusCode);
    }

    [Fact]
    public async Task A_service_item_on_a_quote_is_retired_not_deleted_and_the_lookup_flags_it()
    {
        const int tenantId = 52, storeId = 152;
        var admin = factory.ClientAs("Admin", tenantId, storeId.ToString());
        var type = await ReadAsync<ProductTypeAdminDto>(await admin.PostAsJsonAsync("/api/admin/product-types",
            new UpsertProductTypeRequest("Split", null)));
        var bracket = await ReadAsync<ServiceItemDto>(await admin.PostAsJsonAsync("/api/admin/service-items",
            new UpsertServiceItemRequest("Bracket", null, 25m, type.Id)));

        using (var scope = factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            using var system = db.AsSystem();
            db.Stores.Add(new Store { Id = storeId, TenantId = tenantId, Name = "Main" });
            var quote = new Quote
            {
                TenantId = tenantId, StoreId = storeId, Number = 1,
                Client = new Client { TenantId = tenantId, Code = "CT1", FullName = "Mario Rossi" },
            };
            quote.ServiceItems.Add(new QuoteServiceItem { TenantId = tenantId, ServiceItemId = bracket.Id, UnitPrice = 25m });
            db.Quotes.Add(quote);
            await db.SaveChangesAsync();
        }

        Assert.Equal(HttpStatusCode.Conflict, (await admin.DeleteAsync($"/api/admin/service-items/{bracket.Id}")).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await admin.DeleteAsync($"/api/admin/product-types/{type.Id}")).StatusCode);
        await ReadAsync<ServiceItemDto>(await admin.PutAsJsonAsync($"/api/admin/service-items/{bracket.Id}",
            new UpsertServiceItemRequest("Bracket", null, 25m, type.Id, Active: false)));

        var retired = await admin.GetFromJsonAsync<PagedResult<ServiceItemDto>>("/api/admin/service-items?active=false", JsonSerializerOptions.Web);
        Assert.Equal(["Bracket"], retired!.Items.Select(s => s.Name));
        var lookup = await admin.GetFromJsonAsync<List<ServiceItemDto>>("/api/lookups/service-items", JsonSerializerOptions.Web);
        Assert.False(Assert.Single(lookup!).Active);
    }

    [Fact]
    public async Task An_extra_type_keeps_its_code_and_is_listed_by_position()
    {
        var admin = factory.ClientAs("Admin", tenantId: 53);
        var wiring = await ReadAsync<ExtraTypeDto>(await admin.PostAsJsonAsync("/api/admin/extra-types",
            new UpsertExtraTypeRequest("wiring", "Wiring", null, 12m, true, false, 2)));
        await ReadAsync<ExtraTypeDto>(await admin.PostAsJsonAsync("/api/admin/extra-types",
            new UpsertExtraTypeRequest("SCAFFOLD", "Scaffolding", null, 200m, false, false, 1)));
        Assert.Equal("WIRING", wiring.Code);

        Assert.Equal(HttpStatusCode.BadRequest, (await admin.PutAsJsonAsync($"/api/admin/extra-types/{wiring.Id}",
            new UpsertExtraTypeRequest("CABLE", "Wiring", null, 12m, true, false, 2))).StatusCode);

        var page = await admin.GetFromJsonAsync<PagedResult<ExtraTypeDto>>("/api/admin/extra-types", JsonSerializerOptions.Web);
        Assert.Equal(["SCAFFOLD", "WIRING"], page!.Items.Select(e => e.Code));
    }

    [Theory]
    [InlineData("product-types")]
    [InlineData("service-items")]
    [InlineData("extra-types")]
    [InlineData("price-lists")]
    public async Task Only_an_admin_reads_or_changes_the_catalogue(string list)
    {
        var sales = factory.ClientAs("Sales", tenantId: 54);
        Assert.Equal(HttpStatusCode.Forbidden, (await sales.GetAsync($"/api/admin/{list}")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await sales.DeleteAsync($"/api/admin/{list}/1")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await factory.CreateClient().GetAsync($"/api/admin/{list}")).StatusCode);
    }
}

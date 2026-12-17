using System.Net.Http.Json;
using Microsoft.Extensions.DependencyInjection;
using HvacErp.Application.Dtos;
using HvacErp.Domain.Entities;
using HvacErp.Infrastructure.Persistence;

namespace HvacErp.Api.Tests;

/// <summary><c>GET /api/lookups/products</c> binds its search, limit and repeated ids from the query string.</summary>
public class ProductLookupApiTests : IClassFixture<ApiFactory>
{
    private const int TenantId = 83;
    private const int StoreId = 93;
    private readonly ApiFactory _factory;
    private static int _firstId;

    public ProductLookupApiTests(ApiFactory factory)
    {
        _factory = factory;
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        using var system = db.AsSystem();
        if (db.Tenants.Any(t => t.Id == TenantId))
        {
            return;
        }

        db.Tenants.Add(new Tenant { Id = TenantId, Name = "Catalogue" });
        db.Stores.Add(new Store { Id = StoreId, TenantId = TenantId, Name = "Main" });
        var list = new ProductPriceList { TenantId = TenantId, Description = "List" };
        var products = Enumerable.Range(1, 8).Select(i => new Product
        {
            TenantId = TenantId, PriceList = list, Brand = i % 2 == 0 ? "Even" : "Odd", Model = $"U{i}",
            Category = ProductCategories.Indoor, Price = 100m + i, Active = i != 8,
        }).ToList();
        db.Products.AddRange(products);
        db.SaveChanges();
        _firstId = products[0].Id;
    }

    private HttpClient Caller() => _factory.ClientAs("Sales", TenantId, StoreId.ToString());

    [Fact]
    public async Task Search_limit_and_ids_come_from_the_query_string()
    {
        var even = await Caller().GetFromJsonAsync<List<ProductDto>>("/api/lookups/products?category=Indoor&search=even&limit=2");
        Assert.Equal(["U2", "U4"], even!.Select(p => p.Model));

        var byId = await Caller().GetFromJsonAsync<List<ProductDto>>($"/api/lookups/products?ids={_firstId}&ids={_firstId + 7}");
        Assert.Equal(["U8", "U1"], byId!.Select(p => p.Model)); // Even before Odd; U8 is retired but asked for

        var all = await Caller().GetFromJsonAsync<List<ProductDto>>("/api/lookups/products");
        Assert.Equal(7, all!.Count);
    }
}

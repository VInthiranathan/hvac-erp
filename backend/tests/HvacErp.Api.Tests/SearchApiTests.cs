using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.Extensions.DependencyInjection;
using HvacErp.Application.Dtos;
using HvacErp.Domain.Entities;
using HvacErp.Infrastructure.Persistence;

namespace HvacErp.Api.Tests;

/// <summary>
/// <c>GET /api/search</c>: any signed-in role reads it, a caller sees only their own company and stores,
/// and the limit is clamped. Seeded in a company of its own with two stores.
/// </summary>
public class SearchApiTests : IClassFixture<ApiFactory>
{
    private const int TenantId = 81;
    private const int StoreId = 91;
    private const int OtherStoreId = 92;
    private static readonly JsonSerializerOptions Json = new(JsonSerializerOptions.Web) { Converters = { new JsonStringEnumConverter() } };

    private readonly ApiFactory _factory;

    public SearchApiTests(ApiFactory factory)
    {
        _factory = factory;
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        using var system = db.AsSystem();
        if (db.Tenants.Any(t => t.Id == TenantId))
        {
            return;
        }

        db.Tenants.Add(new Tenant { Id = TenantId, Name = "Search" });
        db.Stores.AddRange(
            new Store { Id = StoreId, TenantId = TenantId, Name = "Main" },
            new Store { Id = OtherStoreId, TenantId = TenantId, Name = "Branch" });
        var client = new Client { TenantId = TenantId, Code = "S1", FullName = "Searchable Srl", Mobile = "347 1112223" };
        db.Clients.Add(client);
        for (var i = 1; i <= 12; i++)
        {
            db.Clients.Add(new Client { TenantId = TenantId, Code = $"SX{i:00}", FullName = $"Searchable Branch {i:00}" });
        }
        db.Quotes.AddRange(
            new Quote { TenantId = TenantId, StoreId = StoreId, Client = client, Number = 501, Version = 1 },
            new Quote { TenantId = TenantId, StoreId = OtherStoreId, Client = client, Number = 501, Version = 1 });
        db.Repairs.Add(new Repair { TenantId = TenantId, StoreId = OtherStoreId, Client = client, Description = "Searchable leak" });
        db.SaveChanges();
    }

    private HttpClient Caller(string stores = "91") => _factory.ClientAs("Warehouse", TenantId, stores);

    [Fact]
    public async Task A_term_finds_clients_quotes_and_repairs_of_the_callers_stores()
    {
        var result = await Caller().GetFromJsonAsync<GlobalSearchDto>("/api/search?q=347%20111", Json);
        Assert.Equal(["Searchable Srl"], result!.Clients.Items.Select(c => c.FullName));

        var quotes = await Caller().GetFromJsonAsync<GlobalSearchDto>("/api/search?q=501", Json);
        Assert.Equal(("Searchable Srl", false), (quotes!.Quotes.Items.Single().ClientName, quotes.Quotes.HasMore));

        Assert.Empty((await Caller().GetFromJsonAsync<GlobalSearchDto>("/api/search?q=leak", Json))!.Repairs.Items);
        var both = await Caller("91,92").GetFromJsonAsync<GlobalSearchDto>("/api/search?q=leak", Json);
        Assert.Equal(["Searchable leak"], both!.Repairs.Items.Select(r => r.Description));
        Assert.Equal(2, (await Caller("91,92").GetFromJsonAsync<GlobalSearchDto>("/api/search?q=501", Json))!.Quotes.Items.Count);
    }

    [Fact]
    public async Task The_limit_defaults_to_five_and_is_clamped_to_ten()
    {
        var byDefault = await Caller().GetFromJsonAsync<GlobalSearchDto>("/api/search?q=searchable", Json);
        var clamped = await Caller().GetFromJsonAsync<GlobalSearchDto>("/api/search?q=searchable&limit=1000", Json);

        Assert.Equal((5, true), (byDefault!.Clients.Items.Count, byDefault.Clients.HasMore));
        Assert.Equal((10, true), (clamped!.Clients.Items.Count, clamped.Clients.HasMore));
    }

    [Fact]
    public async Task Another_company_finds_nothing_and_a_stranger_is_challenged()
    {
        var other = await _factory.ClientAs("Admin").GetFromJsonAsync<GlobalSearchDto>("/api/search?q=searchable", Json);
        Assert.Empty(other!.Clients.Items);

        var anonymous = await _factory.ClientAs(null).GetAsync("/api/search?q=searchable");
        Assert.Equal(HttpStatusCode.Unauthorized, anonymous.StatusCode);
    }
}

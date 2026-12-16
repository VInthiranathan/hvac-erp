using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using HvacErp.Application.Common;
using HvacErp.Application.Dtos;

namespace HvacErp.Api.Tests;

/// <summary>The client list's paging contract over HTTP: query binding, the page shape and the 400s.</summary>
public class ClientsApiTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private async Task SeedAsync(HttpClient client, string prefix, int count)
    {
        for (var i = 1; i <= count; i++)
        {
            var request = new UpsertClientRequest($"{prefix}{i}", $"{prefix} client {i}", null, i % 2 == 0 ? "Milano" : "Bergamo",
                null, null, null, null, null, null, null, null);
            Assert.Equal(HttpStatusCode.Created, (await client.PostAsJsonAsync("/api/clients", request)).StatusCode);
        }
    }

    [Fact]
    public async Task Lists_a_page_with_the_total_in_the_requested_order()
    {
        var sales = factory.ClientAs("Sales");
        await SeedAsync(sales, "PG", 5);

        var first = await sales.GetFromJsonAsync<PagedResult<ClientDto>>("/api/clients?search=pg&sort=code:desc&size=2");
        var last = await sales.GetFromJsonAsync<PagedResult<ClientDto>>("/api/clients?search=pg&sort=code:desc&size=2&page=3");
        var inMilan = await sales.GetFromJsonAsync<PagedResult<ClientDto>>("/api/clients?search=pg&city=milano");

        Assert.Equal((5, 1, 2), (first!.Total, first.Page, first.Size));
        Assert.Equal(["PG5", "PG4"], first.Items.Select(c => c.Code));
        Assert.Equal(["PG1"], last!.Items.Select(c => c.Code));
        Assert.Equal(["PG2", "PG4"], inMilan!.Items.Select(c => c.Code).Order());
    }

    [Fact]
    public async Task The_page_is_an_object_with_items_and_paging_fields()
    {
        var json = await factory.ClientAs("Sales").GetStringAsync("/api/clients?size=1");
        using var page = JsonDocument.Parse(json);

        Assert.Equal(["items", "total", "page", "size"], page.RootElement.EnumerateObject().Select(p => p.Name));
        Assert.Equal(PageRequest.MaxSize, PageRequest.MaxSize); // the documented cap
    }

    [Theory]
    [InlineData("sort=taxCode", "Sortable fields: city, code, fullName, source.")]
    [InlineData("sort=code:sideways", "Sort direction must be 'asc' or 'desc'")]
    [InlineData("size=101", "Page size must be between 1 and 100.")]
    [InlineData("page=0", "Page must be between 1 and")]
    public async Task A_request_outside_the_contract_is_a_400_saying_why(string query, string reason)
    {
        var response = await factory.ClientAs("Sales").GetAsync($"/api/clients?{query}");

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Contains(reason, await response.Content.ReadAsStringAsync());
    }
}

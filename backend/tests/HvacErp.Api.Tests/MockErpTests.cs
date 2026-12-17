using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.Extensions.Options;
using HvacErp.Application.Erp;
using HvacErp.Domain.Entities;
using HvacErp.Infrastructure.Erp;

namespace HvacErp.Api.Tests;

/// <summary>An API host with the mock ERP switched on.</summary>
public sealed class MockErpApiFactory : ApiFactory
{
    public const string Key = "test-mock-erp-key";

    protected override IEnumerable<(string Key, string Value)> ExtraSettings =>
        [("MockErp:Enabled", "true"), ("MockErp:ApiKey", Key)];
}

public class MockErpTests(MockErpApiFactory factory) : IClassFixture<MockErpApiFactory>
{
    private static ErpOrder Order(string reference) => new(
        ErpOrder.CurrentSchemaVersion, reference, "12/1", 12, new DateTime(2026, 11, 9, 0, 0, 0, DateTimeKind.Utc), null,
        "Sam", "Store", "EUR", new ErpVat("Standard22", "VAT 22%"),
        new ErpCustomer("C1", "Alex Morgan", null, null, null, null, null), null,
        [new ErpOrderLine(1, ErpLineKinds.Product, null, "Outdoor unit", 1, 1000, 900, 900)],
        new ErpTotals(900, 0, 0, 0, 1098, null, null), null);

    private HttpRequestMessage Post(ErpOrder order, string? key = MockErpApiFactory.Key)
    {
        var request = new HttpRequestMessage(HttpMethod.Post, "/mock-erp/api/orders")
        {
            Content = JsonContent.Create(order, options: ErpOrder.JsonOptions),
        };
        if (key is not null)
        {
            request.Headers.Add("X-Api-Key", key);
        }
        return request;
    }

    [Fact]
    public async Task Orders_need_the_api_key_and_are_numbered_once_per_reference()
    {
        var client = factory.CreateClient();

        Assert.Equal(HttpStatusCode.Unauthorized, (await client.SendAsync(Post(Order("quote-1"), key: null))).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.SendAsync(Post(Order("quote-1"), key: "wrong"))).StatusCode);

        var first = await client.SendAsync(Post(Order("quote-1")));
        var again = await client.SendAsync(Post(Order("quote-1")));

        Assert.Equal(HttpStatusCode.Created, first.StatusCode);
        Assert.Equal(HttpStatusCode.OK, again.StatusCode);
        var firstNumber = (await first.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("orderNumber").GetString();
        var againNumber = (await again.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("orderNumber").GetString();
        Assert.Matches(@"^ERP-\d{4}-\d{6}$", firstNumber!);
        Assert.Equal(firstNumber, againNumber);
    }

    [Fact]
    public async Task The_page_lists_received_orders_for_the_key_holder_only()
    {
        var client = factory.CreateClient();
        await client.SendAsync(Post(Order("quote-page")));

        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync("/mock-erp")).StatusCode);
        var page = await client.GetStringAsync($"/mock-erp?key={MockErpApiFactory.Key}");

        Assert.Contains("quote-page", page);
        Assert.Contains("Alex Morgan", page);
    }

    [Fact]
    public async Task The_http_connector_pushes_to_the_mock_end_to_end()
    {
        var connector = Connector();

        var accepted = await connector.PushOrderAsync(Mock, Order("quote-http"));
        var repeated = await connector.PushOrderAsync(Mock, Order("quote-http"));
        var rejected = await connector.PushOrderAsync(Mock with { ApiKey = "wrong" }, Order("quote-x"));

        Assert.True(accepted.Success);
        Assert.Equal(accepted.ErpOrderNumber, repeated.ErpOrderNumber);
        Assert.False(rejected.Success);
        Assert.False(rejected.Retryable); // 401: retrying will not help
    }

    /// <summary>A company connection to the mock ERP of the test server (relative to its base address).</summary>
    [Fact]
    public async Task The_http_connector_checks_a_connection_without_touching_orders()
    {
        var connector = Connector();

        var ok = await connector.CheckConnectionAsync(Mock);
        var wrongKey = await connector.CheckConnectionAsync(Mock with { ApiKey = "wrong" });
        var wrongAddress = await connector.CheckConnectionAsync(Mock with { BaseUrl = "/mock-erp/api/orders" });

        Assert.Equal((true, 200), (ok.Success, ok.StatusCode));
        Assert.Equal((ErpConnectionOutcomes.KeyRefused, 401), (wrongKey.Outcome, wrongKey.StatusCode));
        Assert.Equal((ErpConnectionOutcomes.NotFound, 404), (wrongAddress.Outcome, wrongAddress.StatusCode));
    }

    private static readonly ErpConnectionSettings Mock = new(1, "Http", "/mock-erp/api", "X-Api-Key", MockErpApiFactory.Key);

    private HttpJsonErpConnector Connector() =>
        new(factory.CreateClient(), new StaticOptions(new ErpOptions()));

    private HttpRequestMessage Change(string orderNumber, string change, string? key = MockErpApiFactory.Key)
    {
        var request = new HttpRequestMessage(HttpMethod.Post, $"/mock-erp/api/orders/{orderNumber}/{change}");
        if (key is not null)
        {
            request.Headers.Add("X-Api-Key", key);
        }
        return request;
    }

    [Fact]
    public async Task Orders_move_through_their_states_and_the_http_connector_reads_them()
    {
        var connector = Connector();
        var client = factory.CreateClient();
        var number = (await connector.PushOrderAsync(Mock, Order("quote-states"))).ErpOrderNumber!;

        var opened = await connector.GetOrderStatusAsync(Mock, number);
        Assert.Equal(new ErpOrderStatus(ErpOrderStates.Open, "10 Registered", null), opened.Status);

        Assert.Equal(HttpStatusCode.Unauthorized, (await client.SendAsync(Change(number, "advance", key: null))).StatusCode);
        foreach (var _ in Enumerable.Range(0, 3))
        {
            Assert.Equal(HttpStatusCode.OK, (await client.SendAsync(Change(number, "advance"))).StatusCode);
        }
        await client.SendAsync(Change(number, "cancel")); // too late: invoiced is final

        var invoiced = (await connector.GetOrderStatusAsync(Mock, number)).Status!;
        Assert.Equal((ErpOrderStates.Invoiced, "40 Invoiced"), (invoiced.State, invoiced.Label));
        Assert.Matches(@"^FT-\d{4}-\d{6}$", invoiced.InvoiceNumber!);

        var unknown = await connector.GetOrderStatusAsync(Mock, "ERP-0000-999999");
        Assert.False(unknown.Success);
        Assert.Contains("404", unknown.Error);
        Assert.Equal(HttpStatusCode.NotFound, (await client.SendAsync(Change("ERP-0000-999999", "advance"))).StatusCode);
        var refused = await connector.GetOrderStatusAsync(Mock with { ApiKey = "wrong" }, number);
        Assert.Contains("401", refused.Error);
    }

    [Fact]
    public async Task The_page_buttons_change_an_order_and_come_back_to_the_page()
    {
        var connector = Connector();
        var number = (await connector.PushOrderAsync(Mock, Order("quote-buttons"))).ErpOrderNumber!;
        var browser = factory.CreateClient(new Microsoft.AspNetCore.Mvc.Testing.WebApplicationFactoryClientOptions { AllowAutoRedirect = false });

        var page = await browser.GetStringAsync($"/mock-erp?key={MockErpApiFactory.Key}");
        Assert.Contains($"/mock-erp/orders/{number}/cancel?key={MockErpApiFactory.Key}", page);

        Assert.Equal(HttpStatusCode.Unauthorized, (await browser.PostAsync($"/mock-erp/orders/{number}/cancel?key=wrong", null)).StatusCode);
        var cancelled = await browser.PostAsync($"/mock-erp/orders/{number}/cancel?key={MockErpApiFactory.Key}", null);

        Assert.Equal(HttpStatusCode.SeeOther, cancelled.StatusCode);
        Assert.Equal($"/mock-erp?key={MockErpApiFactory.Key}", cancelled.Headers.Location!.OriginalString);
        Assert.Equal(ErpOrderStates.Cancelled, (await connector.GetOrderStatusAsync(Mock, number)).Status!.State);
    }

    [Theory]
    [InlineData("InProgress", ErpOrderStates.InProgress)]
    [InlineData("in_progress", ErpOrderStates.InProgress)]
    [InlineData("In progress", ErpOrderStates.InProgress)]
    [InlineData("INVOICED", ErpOrderStates.Invoiced)]
    [InlineData("Shipped", null)]
    [InlineData("", null)]
    public void The_http_connector_maps_status_values_loosely(string value, string? expected)
    {
        Assert.Equal(expected, HttpJsonErpConnector.ParseState(value));
    }

    private sealed class StaticOptions(ErpOptions value) : IOptionsMonitor<ErpOptions>
    {
        public ErpOptions CurrentValue => value;
        public ErpOptions Get(string? name) => value;
        public IDisposable? OnChange(Action<ErpOptions, string?> listener) => null;
    }
}

public class MockErpDisabledTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    [Fact]
    public async Task The_mock_does_not_exist_unless_enabled()
    {
        var response = await factory.CreateClient().GetAsync("/mock-erp?key=anything");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }
}

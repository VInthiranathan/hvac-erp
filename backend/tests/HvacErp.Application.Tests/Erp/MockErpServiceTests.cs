using Microsoft.Extensions.Options;
using HvacErp.Application.Erp;
using HvacErp.Application.Tests.Support;
using HvacErp.Domain.Entities;
using HvacErp.Infrastructure.Erp;

namespace HvacErp.Application.Tests.Erp;

public class MockErpServiceTests
{
    private readonly ManualClock _clock = new(new DateTimeOffset(2026, 12, 1, 9, 0, 0, TimeSpan.Zero));

    private MockErpService Mock(int advanceMinutes = 0, string environment = "Development", bool allowInProduction = false) =>
        new(TestDb.Create(),
            new StaticOptions(new MockErpOptions { Enabled = true, ApiKey = "k", AdvanceMinutes = advanceMinutes, AllowInProduction = allowInProduction }),
            _clock,
            new Environment(environment));

    [Theory]
    [InlineData("Development", false, true)]
    [InlineData("Staging", false, true)]
    [InlineData("Production", false, false)]
    [InlineData("Production", true, true)]
    public void The_mock_is_refused_in_production_unless_explicitly_allowed(string environment, bool allow, bool enabled) =>
        Assert.Equal(enabled, Mock(environment: environment, allowInProduction: allow).Enabled);

    private sealed class Environment(string name) : Microsoft.Extensions.Hosting.IHostEnvironment
    {
        public string EnvironmentName { get; set; } = name;
        public string ApplicationName { get; set; } = "HvacErp.Api";
        public string ContentRootPath { get; set; } = AppContext.BaseDirectory;
        public Microsoft.Extensions.FileProviders.IFileProvider ContentRootFileProvider { get; set; } =
            new Microsoft.Extensions.FileProviders.NullFileProvider();
    }

    private static ErpOrder Order(string reference) => new(
        ErpOrder.CurrentSchemaVersion, reference, "12/1", 12, new DateTime(2026, 12, 1, 0, 0, 0, DateTimeKind.Utc), null,
        "Sam", "Store", "EUR", new ErpVat("Standard22", "VAT 22%"),
        new ErpCustomer("C1", "Alex Morgan", null, null, null, null, null), null,
        [new ErpOrderLine(1, ErpLineKinds.Product, null, "Outdoor unit", 1, 1000, 900, 900)],
        new ErpTotals(900, 0, 0, 0, 1098, null, null), null);

    [Fact]
    public async Task With_advance_minutes_an_order_moves_one_state_per_interval_up_to_invoiced()
    {
        var mock = Mock(advanceMinutes: 10);
        var number = (await mock.ReceiveAsync(Order("quote-auto"), "{}", default)).OrderNumber;

        var seen = new List<string>();
        for (var i = 0; i < 5; i++)
        {
            seen.Add((await mock.GetAsync(number, default))!.Status);
            _clock.Advance(TimeSpan.FromMinutes(10));
        }

        Assert.Equal(
            [ErpOrderStates.Open, ErpOrderStates.InProgress, ErpOrderStates.Fulfilled, ErpOrderStates.Invoiced, ErpOrderStates.Invoiced],
            seen);
        var invoiced = (await mock.GetAsync(number, default))!;
        Assert.Matches(@"^FT-2026-\d{6}$", invoiced.InvoiceNumber!);
        Assert.Equal(ErpOrderStates.Invoiced, (await mock.ChangeAsync(number, cancel: true, default))!.Status);
    }

    [Fact]
    public async Task Without_advance_minutes_an_order_only_moves_when_told_to()
    {
        var mock = Mock(advanceMinutes: 0);
        var number = (await mock.ReceiveAsync(Order("quote-manual"), "{}", default)).OrderNumber;

        _clock.Advance(TimeSpan.FromDays(30));
        Assert.Equal(ErpOrderStates.Open, (await mock.GetAsync(number, default))!.Status);

        Assert.Equal(ErpOrderStates.InProgress, (await mock.ChangeAsync(number, cancel: false, default))!.Status);
        var cancelled = (await mock.ChangeAsync(number, cancel: true, default))!;
        Assert.Equal((ErpOrderStates.Cancelled, (string?)null), (cancelled.Status, cancelled.InvoiceNumber));
        Assert.Equal(ErpOrderStates.Cancelled, (await mock.ChangeAsync(number, cancel: false, default))!.Status);
        Assert.Null(await mock.ChangeAsync("ERP-0000-000000", cancel: false, default));
    }

    private sealed class StaticOptions(MockErpOptions value) : IOptionsMonitor<MockErpOptions>
    {
        public MockErpOptions CurrentValue => value;
        public MockErpOptions Get(string? name) => value;
        public IDisposable? OnChange(Action<MockErpOptions, string?> listener) => null;
    }

    private sealed class ManualClock(DateTimeOffset start) : TimeProvider
    {
        private DateTimeOffset _now = start;
        public override DateTimeOffset GetUtcNow() => _now;
        public void Advance(TimeSpan by) => _now += by;
    }
}

using System.Diagnostics.Metrics;
using Microsoft.Extensions.DependencyInjection;
using HvacErp.Application.Common;
using HvacErp.Application.Tests.Support;
using HvacErp.Domain.Entities;
using HvacErp.Infrastructure.Telemetry;

namespace HvacErp.Application.Tests.Infrastructure;

/// <summary>The application's own metrics: job outcomes and the ERP outbox across tenants.</summary>
public class AppMetricsTests : IDisposable
{
    private readonly ServiceProvider _services = new ServiceCollection().AddMetrics().BuildServiceProvider();
    private readonly IMeterFactory _meters;
    private readonly AppMetrics _metrics;
    private readonly MeterListener _listener = new();
    private readonly List<(string Name, double Value, Dictionary<string, object?> Tags)> _measured = [];

    public AppMetricsTests()
    {
        _meters = _services.GetRequiredService<IMeterFactory>();
        _metrics = new AppMetrics(_meters);
        // Only this test's meter: others with the same name run in parallel.
        _listener.InstrumentPublished = (instrument, listener) =>
        {
            if (instrument.Meter.Scope == _meters)
            {
                listener.EnableMeasurementEvents(instrument);
            }
        };
        _listener.SetMeasurementEventCallback<long>((i, v, tags, _) => Record(i, v, tags));
        _listener.SetMeasurementEventCallback<double>((i, v, tags, _) => Record(i, v, tags));
        _listener.Start();
    }

    private void Record(Instrument instrument, double value, ReadOnlySpan<KeyValuePair<string, object?>> tags)
    {
        lock (_measured)
        {
            _measured.Add((instrument.Name, value, tags.ToArray().ToDictionary(t => t.Key, t => t.Value)));
        }
    }

    public void Dispose()
    {
        _listener.Dispose();
        _services.Dispose();
    }

    [Fact]
    public void A_job_run_is_counted_and_timed_with_its_outcome()
    {
        _metrics.RecordJobRun(AppMetrics.ErpExportJob, success: false, TimeSpan.FromMilliseconds(1500));

        var run = Assert.Single(_measured, m => m.Name == "hvac.jobs.runs");
        Assert.Equal(1, run.Value);
        Assert.Equal("erp-export", run.Tags["job"]);
        Assert.Equal("failure", run.Tags["outcome"]);
        Assert.Equal(1.5, Assert.Single(_measured, m => m.Name == "hvac.jobs.duration").Value);
    }

    [Fact]
    public void The_outbox_gauges_report_the_last_snapshot_and_say_when_they_are_read()
    {
        Assert.True(_metrics.OutboxObserved);
        _metrics.RecordOutbox(new ErpOutboxSnapshot(4, 1, TimeSpan.FromMinutes(3)));

        _listener.RecordObservableInstruments();

        Assert.Equal(4, _measured.Single(m => m.Name == "hvac.erp.outbox.pending").Value);
        Assert.Equal(1, _measured.Single(m => m.Name == "hvac.erp.outbox.failed").Value);
        Assert.Equal(180, _measured.Single(m => m.Name == "hvac.erp.outbox.oldest_pending_age").Value);
    }

    [Fact]
    public void Nobody_listening_means_no_outbox_query()
    {
        using var services = new ServiceCollection().AddMetrics().BuildServiceProvider();

        Assert.False(new AppMetrics(services.GetRequiredService<IMeterFactory>()).OutboxObserved);
    }

    [Fact]
    public async Task The_snapshot_counts_every_tenants_outbox()
    {
        var now = new DateTime(2026, 12, 16, 12, 0, 0, DateTimeKind.Utc);
        await using var db = TestDb.Create(FixedTenantContext.None);
        using var system = db.AsSystem();
        db.ErpOrderExports.AddRange(
            Export(1, 1, ErpExportStatuses.Pending, now.AddMinutes(-10)),
            Export(2, 2, ErpExportStatuses.Pending, now.AddMinutes(-2)),
            Export(3, 1, ErpExportStatuses.Failed, now.AddHours(-5)),
            Export(4, 2, ErpExportStatuses.Sent, now.AddDays(-1)));
        await db.SaveChangesAsync();

        var snapshot = await ErpOutboxSnapshot.ReadAsync(db, now, default);

        Assert.Equal(new ErpOutboxSnapshot(2, 1, TimeSpan.FromMinutes(10)), snapshot);
        Assert.Equal(new ErpOutboxSnapshot(0, 0, TimeSpan.Zero),
            await ErpOutboxSnapshot.ReadAsync(TestDb.Create(FixedTenantContext.System), now, default));
    }

    private static ErpOrderExport Export(int quoteId, int tenantId, string status, DateTime createdAt) => new()
    {
        TenantId = tenantId, StoreId = tenantId, QuoteId = quoteId, Connector = "Http", Status = status, CreatedAt = createdAt,
    };
}

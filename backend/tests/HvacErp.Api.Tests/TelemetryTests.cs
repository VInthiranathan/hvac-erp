using System.Collections.ObjectModel;
using System.Diagnostics;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.DependencyInjection;
using OpenTelemetry.Trace;

namespace HvacErp.Api.Tests;

/// <summary>Telemetry switched on with an in-memory exporter in place of the OTLP collector.</summary>
public sealed class TelemetryApiFactory : ApiFactory
{
    private readonly SpanLog _spans = new();

    /// <summary>A copy of the spans ended so far: safe to enumerate while other spans keep ending.</summary>
    public IReadOnlyList<Activity> Spans => _spans.Snapshot();

    protected override IEnumerable<(string Key, string Value)> ExtraSettings => [("Telemetry:Enabled", "true")];

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        base.ConfigureWebHost(builder);
        builder.ConfigureServices(services =>
            services.ConfigureOpenTelemetryTracerProvider(tracing => tracing.AddInMemoryExporter(_spans)));
    }

    /// <summary>The server spans of <paramref name="path"/> that have ended so far, oldest first.</summary>
    public IReadOnlyList<Activity> ServerSpans(string path) =>
        Spans.Where(s => s.Kind == ActivityKind.Server && (s.GetTagItem("url.path") as string) == path).ToList();

    /// <summary>
    /// The server span of the next request to <paramref name="path"/> after the <paramref name="seen"/>
    /// already recorded, once it has ended (spans end after the response); null after a second.
    /// </summary>
    public async Task<Activity?> ServerSpanAsync(string path, int seen = 0)
    {
        for (var i = 0; i < 50; i++)
        {
            var spans = ServerSpans(path);
            if (spans.Count > seen)
            {
                return spans[seen];
            }
            await Task.Delay(20);
        }
        return null;
    }

    /// <summary>
    /// The exporter's list. It appends from whichever thread ends a span — after the response has gone
    /// out, so while a test may be reading — hence every write and every read takes the same lock.
    /// </summary>
    private sealed class SpanLog : Collection<Activity>
    {
        private readonly object _gate = new();

        public Activity[] Snapshot()
        {
            lock (_gate)
            {
                return [.. this];
            }
        }

        protected override void InsertItem(int index, Activity item)
        {
            lock (_gate)
            {
                base.InsertItem(index, item);
            }
        }

        protected override void ClearItems()
        {
            lock (_gate)
            {
                base.ClearItems();
            }
        }
    }
}

public class TelemetryTests(TelemetryApiFactory factory) : IClassFixture<TelemetryApiFactory>
{
    [Fact]
    public async Task A_request_is_traced()
    {
        var seen = factory.ServerSpans("/api/branding").Count;
        using var response = await factory.CreateClient().GetAsync("/api/branding");

        var span = await factory.ServerSpanAsync("/api/branding", seen);
        Assert.NotNull(span);
        Assert.Equal((int)response.StatusCode, span.GetTagItem("http.response.status_code"));
    }

    [Fact]
    public async Task A_token_in_the_query_string_never_reaches_a_span()
    {
        var seen = factory.ServerSpans("/api/branding").Count;
        using var response = await factory.CreateClient().GetAsync("/api/branding?access_token=secret-token-value");

        // This request's own span, not one left by another test of the shared factory.
        var span = await factory.ServerSpanAsync("/api/branding", seen);
        Assert.NotNull(span);
        Assert.DoesNotContain(factory.Spans.SelectMany(s => s.TagObjects), t => t.Value?.ToString()?.Contains("secret-token-value") == true);
    }

    [Fact]
    public async Task Health_probes_are_not_traced()
    {
        using var response = await factory.CreateClient().GetAsync("/health/live");
        await factory.ServerSpanAsync("/api/does-not-exist-just-wait");

        Assert.DoesNotContain(factory.Spans, s => (s.GetTagItem("url.path") as string)?.StartsWith("/health") == true);
    }
}

public class TelemetryOffTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    [Fact]
    public void Without_an_endpoint_no_telemetry_is_registered() =>
        Assert.Null(factory.Services.GetService<TracerProvider>());
}

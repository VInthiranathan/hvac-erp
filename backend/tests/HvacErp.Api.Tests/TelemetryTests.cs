using System.Collections;
using System.Diagnostics;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.DependencyInjection;
using OpenTelemetry.Trace;

namespace HvacErp.Api.Tests;

/// <summary>
/// The spans the in-memory exporter collects. The exporter adds them from the server's threads while
/// a test reads them, so every access takes the same lock and enumerating walks a copy.
/// </summary>
public sealed class SpanLog : ICollection<Activity>
{
    private readonly List<Activity> items = [];
    private readonly Lock gate = new();

    public int Count { get { lock (gate) { return items.Count; } } }
    public bool IsReadOnly => false;

    public void Add(Activity item) { lock (gate) { items.Add(item); } }
    public void Clear() { lock (gate) { items.Clear(); } }
    public bool Contains(Activity item) { lock (gate) { return items.Contains(item); } }
    public void CopyTo(Activity[] array, int arrayIndex) { lock (gate) { items.CopyTo(array, arrayIndex); } }
    public bool Remove(Activity item) { lock (gate) { return items.Remove(item); } }

    public IEnumerator<Activity> GetEnumerator()
    {
        Activity[] copy;
        lock (gate) { copy = [.. items]; }
        return ((IEnumerable<Activity>)copy).GetEnumerator();
    }

    IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();
}

/// <summary>Telemetry switched on with an in-memory exporter in place of the OTLP collector.</summary>
public sealed class TelemetryApiFactory : ApiFactory
{
    public SpanLog Spans { get; } = new();

    protected override IEnumerable<(string Key, string Value)> ExtraSettings => [("Telemetry:Enabled", "true")];

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        base.ConfigureWebHost(builder);
        builder.ConfigureServices(services =>
            services.ConfigureOpenTelemetryTracerProvider(tracing => tracing.AddInMemoryExporter(Spans)));
    }

    /// <summary>The server spans of <paramref name="path"/> that have ended so far, oldest first.</summary>
    public IReadOnlyList<Activity> ServerSpans(string path) =>
        Spans.Where(s => s.Kind == ActivityKind.Server && (s.GetTagItem("url.path") as string) == path).ToList();

    /// <summary>
    /// The server span of the next request to <paramref name="path"/> after the <paramref name="seen"/>
    /// already recorded, once it has ended (spans end after the response); null after a second. The
    /// tests share the factory, so without <paramref name="seen"/> another test's span would do.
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

        // This request's own span, so the check below covers it and not only an earlier test's.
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

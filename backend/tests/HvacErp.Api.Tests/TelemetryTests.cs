using System.Diagnostics;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.DependencyInjection;
using OpenTelemetry.Trace;

namespace HvacErp.Api.Tests;

/// <summary>Telemetry switched on with an in-memory exporter in place of the OTLP collector.</summary>
public sealed class TelemetryApiFactory : ApiFactory
{
    public List<Activity> Spans { get; } = [];

    protected override IEnumerable<(string Key, string Value)> ExtraSettings => [("Telemetry:Enabled", "true")];

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        base.ConfigureWebHost(builder);
        builder.ConfigureServices(services =>
            services.ConfigureOpenTelemetryTracerProvider(tracing => tracing.AddInMemoryExporter(Spans)));
    }

    /// <summary>The server span of <paramref name="path"/>, once it has ended (spans end after the response).</summary>
    public async Task<Activity?> ServerSpanAsync(string path)
    {
        for (var i = 0; i < 50; i++)
        {
            lock (Spans)
            {
                var span = Spans.LastOrDefault(s => s.Kind == ActivityKind.Server && (s.GetTagItem("url.path") as string) == path);
                if (span is not null)
                {
                    return span;
                }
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
        using var response = await factory.CreateClient().GetAsync("/api/branding");

        var span = await factory.ServerSpanAsync("/api/branding");
        Assert.NotNull(span);
        Assert.Equal((int)response.StatusCode, span.GetTagItem("http.response.status_code"));
    }

    [Fact]
    public async Task A_token_in_the_query_string_never_reaches_a_span()
    {
        using var response = await factory.CreateClient().GetAsync("/api/branding?access_token=secret-token-value");

        var span = await factory.ServerSpanAsync("/api/branding");
        Assert.NotNull(span);
        lock (factory.Spans)
        {
            Assert.DoesNotContain(factory.Spans.SelectMany(s => s.TagObjects), t => t.Value?.ToString()?.Contains("secret-token-value") == true);
        }
    }

    [Fact]
    public async Task Health_probes_are_not_traced()
    {
        using var response = await factory.CreateClient().GetAsync("/health/live");
        await factory.ServerSpanAsync("/api/does-not-exist-just-wait");

        lock (factory.Spans)
        {
            Assert.DoesNotContain(factory.Spans, s => (s.GetTagItem("url.path") as string)?.StartsWith("/health") == true);
        }
    }
}

public class TelemetryOffTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    [Fact]
    public void Without_an_endpoint_no_telemetry_is_registered() =>
        Assert.Null(factory.Services.GetService<TracerProvider>());
}

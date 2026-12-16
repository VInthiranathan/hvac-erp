using System.Globalization;
using System.Security.Claims;
using System.Threading.RateLimiting;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.AspNetCore.RateLimiting;

namespace HvacErp.Api.Edge;

/// <summary>How the API sits behind its hosting proxy, and how hard it may be called. Section <c>Edge</c>.</summary>
public sealed class EdgeOptions
{
    /// <summary>Configuration section.</summary>
    public const string Section = "Edge";

    /// <summary>
    /// How many proxies in front of the API append to <c>X-Forwarded-For</c> (one on Render, which
    /// terminates TLS). Set, the client address and scheme are read from those headers, trusting
    /// exactly that many hops; 0 means clients connect directly. Unset, the headers are ignored and
    /// anonymous requests are not rate limited, because every client would share the proxy's address.
    /// </summary>
    public int? ForwardedHops { get; set; }

    /// <summary>Sends <c>Strict-Transport-Security</c> outside Development. Default on.</summary>
    public bool Hsts { get; set; } = true;

    /// <summary>Request limits.</summary>
    public RateLimitOptions RateLimit { get; set; } = new();

    /// <summary>Request limits, in fixed one-minute windows.</summary>
    public sealed class RateLimitOptions
    {
        /// <summary>Default on.</summary>
        public bool Enabled { get; set; } = true;

        /// <summary>Requests a signed-in user may make per minute, across every device and tab.</summary>
        public int PerUserPerMinute { get; set; } = 600;

        /// <summary>Requests per minute from one address without a valid sign-in (branding, invitation landing, mock ERP).</summary>
        public int AnonymousPerIpPerMinute { get; set; } = 120;
    }
}

/// <summary>
/// The edge of the API: forwarded headers from the hosting proxy, HSTS and rate limiting.
/// Health checks are never limited, so the platform's probe keeps working under load.
/// </summary>
public static class EdgeProtection
{
    /// <summary>Registers the services; reads <see cref="EdgeOptions"/> once, at startup.</summary>
    public static EdgeOptions AddEdgeProtection(this IServiceCollection services, IConfiguration configuration)
    {
        var edge = configuration.GetSection(EdgeOptions.Section).Get<EdgeOptions>() ?? new EdgeOptions();
        if (edge.ForwardedHops is < 0 or > 5)
        {
            throw new InvalidOperationException("Edge:ForwardedHops must be between 0 and 5.");
        }
        if (edge.RateLimit.PerUserPerMinute < 1 || edge.RateLimit.AnonymousPerIpPerMinute < 1)
        {
            throw new InvalidOperationException("Edge:RateLimit limits must be at least 1 per minute.");
        }

        services.Configure<ForwardedHeadersOptions>(options =>
        {
            options.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto;
            options.ForwardLimit = edge.ForwardedHops ?? 0;
            // The hosting proxy's addresses are not fixed, so the hop count is the trust boundary:
            // only the last ForwardedHops entries are read, and the API must not be reachable around
            // the proxy (true on Render, where only the proxy routes to the service).
            options.KnownIPNetworks.Clear();
            options.KnownProxies.Clear();
        });

        services.AddHsts(options =>
        {
            options.MaxAge = TimeSpan.FromDays(180);
            options.IncludeSubDomains = false;
            options.Preload = false;
        });

        services.AddRateLimiter(options =>
        {
            options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
            options.GlobalLimiter = PartitionedRateLimiter.Create<HttpContext, string>(context => Partition(context, edge));
            options.OnRejected = async (rejected, cancellationToken) =>
            {
                var response = rejected.HttpContext.Response;
                if (rejected.Lease.TryGetMetadata(MetadataName.RetryAfter, out var retryAfter))
                {
                    response.Headers.RetryAfter = ((int)Math.Ceiling(retryAfter.TotalSeconds)).ToString(CultureInfo.InvariantCulture);
                }
                await Results.Problem(
                        title: "Too many requests",
                        detail: "Wait a moment and try again.",
                        statusCode: StatusCodes.Status429TooManyRequests)
                    .ExecuteAsync(rejected.HttpContext);
            };
        });

        return edge;
    }

    /// <summary>Forwarded headers; first in the pipeline, so everything after sees the real client.</summary>
    public static WebApplication UseEdgeForwarding(this WebApplication app, EdgeOptions edge)
    {
        if (edge.ForwardedHops is > 0)
        {
            app.UseForwardedHeaders();
        }
        else if (edge.ForwardedHops is null && !app.Environment.IsDevelopment())
        {
            app.Logger.LogWarning(
                "Edge:ForwardedHops is not set: client addresses are the proxy's and anonymous requests are not rate limited. Set it to the number of proxies in front of the API (1 on Render).");
        }
        return app;
    }

    /// <summary>HSTS, outside Development.</summary>
    public static WebApplication UseEdgeHsts(this WebApplication app, EdgeOptions edge)
    {
        if (edge.Hsts && !app.Environment.IsDevelopment())
        {
            app.UseHsts();
        }
        return app;
    }

    // Signed-in callers are limited per user, which no proxy can blur; anonymous ones per address,
    // only once that address can be trusted.
    internal static RateLimitPartition<string> Partition(HttpContext context, EdgeOptions edge)
    {
        if (!edge.RateLimit.Enabled || context.Request.Path.StartsWithSegments("/health"))
        {
            return RateLimitPartition.GetNoLimiter("off");
        }

        var user = context.User.Identity?.IsAuthenticated == true ? context.User.FindFirstValue("sub") : null;
        if (user is not null)
        {
            return Window("user:" + user, edge.RateLimit.PerUserPerMinute);
        }

        if (edge.ForwardedHops is null)
        {
            return RateLimitPartition.GetNoLimiter("anonymous");
        }

        return Window("ip:" + (context.Connection.RemoteIpAddress?.ToString() ?? "unknown"), edge.RateLimit.AnonymousPerIpPerMinute);
    }

    private static RateLimitPartition<string> Window(string key, int perMinute) =>
        RateLimitPartition.GetFixedWindowLimiter(key, _ => new FixedWindowRateLimiterOptions
        {
            PermitLimit = perMinute,
            Window = TimeSpan.FromMinutes(1),
            QueueLimit = 0,
        });
}

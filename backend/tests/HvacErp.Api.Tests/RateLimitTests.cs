using System.Net;

namespace HvacErp.Api.Tests;

/// <summary>Behind one proxy hop, with tiny limits so a test can reach them.</summary>
public sealed class RateLimitedApiFactory : ApiFactory
{
    protected override IEnumerable<(string Key, string Value)> ExtraSettings =>
    [
        ("Edge:RateLimit:Enabled", "true"),
        ("Edge:RateLimit:PerUserPerMinute", "3"),
        ("Edge:RateLimit:AnonymousPerIpPerMinute", "2"),
        ("Edge:ForwardedHops", "1"),
    ];
}

/// <summary>The same limits, with the proxy topology left unset.</summary>
public sealed class UnknownProxyApiFactory : ApiFactory
{
    protected override IEnumerable<(string Key, string Value)> ExtraSettings =>
    [
        ("Edge:RateLimit:Enabled", "true"),
        ("Edge:RateLimit:PerUserPerMinute", "3"),
        ("Edge:RateLimit:AnonymousPerIpPerMinute", "2"),
    ];
}

/// <summary>
/// Signed-in callers are limited per user, anonymous ones per client address read through the
/// configured proxy hops; health checks are never limited.
/// </summary>
public class RateLimitTests(RateLimitedApiFactory factory) : IClassFixture<RateLimitedApiFactory>
{
    private static async Task<HttpStatusCode[]> Hit(HttpClient client, int times, string path = "/api/branding", string? forwardedFor = null)
    {
        var codes = new HttpStatusCode[times];
        for (var i = 0; i < times; i++)
        {
            using var request = new HttpRequestMessage(HttpMethod.Get, path);
            if (forwardedFor is not null)
            {
                request.Headers.Add("X-Forwarded-For", forwardedFor);
            }
            using var response = await client.SendAsync(request);
            codes[i] = response.StatusCode;
        }
        return codes;
    }

    private HttpClient User(Guid id)
    {
        var client = factory.ClientAs("Sales");
        client.DefaultRequestHeaders.Add(ApiFactory.UserHeader, id.ToString());
        return client;
    }

    [Fact]
    public async Task A_user_past_the_limit_gets_429_with_retry_after_and_others_are_unaffected()
    {
        var anna = User(Guid.NewGuid());
        Assert.DoesNotContain(HttpStatusCode.TooManyRequests, await Hit(anna, 3));

        using var refused = await anna.GetAsync("/api/branding");
        Assert.Equal(HttpStatusCode.TooManyRequests, refused.StatusCode);
        Assert.True(refused.Headers.RetryAfter?.Delta > TimeSpan.Zero);
        Assert.Equal("application/problem+json", refused.Content.Headers.ContentType?.MediaType);

        Assert.DoesNotContain(HttpStatusCode.TooManyRequests, await Hit(User(Guid.NewGuid()), 3));
    }

    [Fact]
    public async Task A_users_limit_holds_whatever_address_they_come_from()
    {
        var anna = User(Guid.NewGuid());
        await Hit(anna, 3, forwardedFor: "198.51.100.1");

        Assert.Equal([HttpStatusCode.TooManyRequests], await Hit(anna, 1, forwardedFor: "198.51.100.2"));
    }

    [Fact]
    public async Task Anonymous_callers_are_limited_per_forwarded_address()
    {
        var anonymous = factory.CreateClient();

        var codes = await Hit(anonymous, 3, forwardedFor: "203.0.113.10");
        Assert.Equal(HttpStatusCode.TooManyRequests, codes[2]);
        Assert.DoesNotContain(HttpStatusCode.TooManyRequests, codes[..2]);

        Assert.DoesNotContain(HttpStatusCode.TooManyRequests, await Hit(anonymous, 2, forwardedFor: "203.0.113.11"));
    }

    [Fact]
    public async Task Only_the_trusted_hop_counts_so_a_spoofed_address_does_not_open_a_new_bucket()
    {
        var anonymous = factory.CreateClient();

        // The proxy appends the real address last; whatever the client put before it is ignored.
        var codes = await Hit(anonymous, 3, forwardedFor: "10.0.0.1, 203.0.113.20");
        var spoofed = await Hit(anonymous, 1, forwardedFor: "10.0.0.2, 203.0.113.20");

        Assert.Equal(HttpStatusCode.TooManyRequests, codes[2]);
        Assert.Equal([HttpStatusCode.TooManyRequests], spoofed);
    }

    [Fact]
    public async Task Health_checks_are_never_limited()
    {
        var anonymous = factory.CreateClient();

        Assert.DoesNotContain(HttpStatusCode.TooManyRequests, await Hit(anonymous, 6, "/health/live", "203.0.113.30"));
    }
}

/// <summary>Without the proxy topology every anonymous caller shares one address, so none is limited.</summary>
public class UnknownProxyRateLimitTests(UnknownProxyApiFactory factory) : IClassFixture<UnknownProxyApiFactory>
{
    [Fact]
    public async Task Anonymous_callers_are_not_limited_but_users_still_are()
    {
        var anonymous = factory.CreateClient();
        for (var i = 0; i < 5; i++)
        {
            using var response = await anonymous.GetAsync("/api/branding");
            Assert.NotEqual(HttpStatusCode.TooManyRequests, response.StatusCode);
        }

        var user = factory.ClientAs("Sales");
        user.DefaultRequestHeaders.Add(ApiFactory.UserHeader, Guid.NewGuid().ToString());
        var codes = new List<HttpStatusCode>();
        for (var i = 0; i < 4; i++)
        {
            using var response = await user.GetAsync("/api/branding");
            codes.Add(response.StatusCode);
        }
        Assert.Equal(HttpStatusCode.TooManyRequests, codes[3]);
    }
}

using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.DependencyInjection;
using HvacErp.Application.Common;
using HvacErp.Application.Dtos;
using HvacErp.Domain.Entities;
using HvacErp.Domain.Enums;
using HvacErp.Infrastructure.Auth;
using HvacErp.Infrastructure.Persistence;

namespace HvacErp.Api.Tests;

/// <summary>Admins must use a second factor; whose factors exist is decided by the test.</summary>
public sealed class MfaApiFactory : ApiFactory
{
    public StubFactorLookup Factors { get; } = new();

    protected override IEnumerable<(string Key, string Value)> ExtraSettings =>
        [("Auth:RequireMfaForAdmins", "true"), ("Auth:AccessCacheSeconds", "0")];

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        base.ConfigureWebHost(builder);
        builder.ConfigureServices(services => services.AddSingleton<IMfaFactorLookup>(Factors));
    }

    public sealed class StubFactorLookup : IMfaFactorLookup
    {
        public HashSet<Guid> Enrolled { get; } = [];

        public Task<bool> HasVerifiedFactorAsync(Guid userId, CancellationToken cancellationToken = default) =>
            Task.FromResult(Enrolled.Contains(userId));
    }
}

/// <summary>
/// Optional TOTP: someone who enrolled an authenticator, or an Admin when the deployment requires
/// it, gets nothing on a password-only (<c>aal1</c>) session but a 403 saying what to do.
/// </summary>
public class MfaApiTests(MfaApiFactory factory) : IClassFixture<MfaApiFactory>
{
    private async Task<Guid> Member(UserRole role, bool enrolled)
    {
        var userId = Guid.NewGuid();
        using (var scope = factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            using var system = db.AsSystem();
            if (!db.Tenants.Any(t => t.Id == 51))
            {
                db.Tenants.Add(new Tenant { Id = 51, Name = "Epsilon" });
                db.Stores.Add(new Store { Id = 61, TenantId = 51, Name = "Epsilon" });
            }
            db.Users.Add(new AppUser { Id = userId, Email = $"{userId}@example.com", DisplayName = role.ToString() });
            db.TenantMemberships.Add(new TenantMembership { TenantId = 51, UserId = userId, Role = role, AllStores = true });
            await db.SaveChangesAsync();
        }
        if (enrolled)
        {
            factory.Factors.Enrolled.Add(userId);
        }
        return userId;
    }

    private HttpClient As(Guid userId, string aal)
    {
        var client = factory.CreateClient();
        client.DefaultRequestHeaders.Add(ApiFactory.SupabaseIdentityHeader, userId.ToString());
        client.DefaultRequestHeaders.Add(ApiFactory.AssuranceHeader, aal);
        return client;
    }

    private static async Task<string?> OwedFactor(HttpResponseMessage response)
    {
        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        using var body = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        return body.RootElement.GetProperty("mfa").GetString();
    }

    [Fact]
    public async Task An_enrolled_person_must_enter_their_code()
    {
        var sales = await Member(UserRole.Sales, enrolled: true);

        Assert.Equal(AppClaimTypes.MfaVerify, await OwedFactor(await As(sales, "aal1").GetAsync("/api/me")));
        Assert.Equal(AppClaimTypes.MfaVerify, await OwedFactor(await As(sales, "aal1").GetAsync("/api/clients")));

        var me = await As(sales, "aal2").GetFromJsonAsync<CurrentUserDto>("/api/me");
        Assert.Equal(("Sales", 51), (me!.Role, me.TenantId));
        Assert.Equal(HttpStatusCode.OK, (await As(sales, "aal2").GetAsync("/api/clients")).StatusCode);
    }

    [Fact]
    public async Task Without_a_factor_a_password_is_enough_unless_the_role_requires_one()
    {
        var warehouse = await Member(UserRole.Warehouse, enrolled: false);
        Assert.Equal(HttpStatusCode.OK, (await As(warehouse, "aal1").GetAsync("/api/me")).StatusCode);

        var admin = await Member(UserRole.Admin, enrolled: false);
        Assert.Equal(AppClaimTypes.MfaEnrol, await OwedFactor(await As(admin, "aal1").GetAsync("/api/me")));

        // Once enrolled, the admin is asked for the code instead, and the code opens everything.
        factory.Factors.Enrolled.Add(admin);
        Assert.Equal(AppClaimTypes.MfaVerify, await OwedFactor(await As(admin, "aal1").GetAsync("/api/me")));
        var me = await As(admin, "aal2").GetFromJsonAsync<CurrentUserDto>("/api/me");
        Assert.Equal("Admin", me!.Role);
    }

    [Fact]
    public async Task Anonymous_endpoints_still_answer_a_session_that_owes_a_factor()
    {
        var sales = await Member(UserRole.Sales, enrolled: true);

        Assert.Equal(HttpStatusCode.OK, (await As(sales, "aal1").GetAsync("/api/branding")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await As(sales, "aal1").GetAsync("/health/live")).StatusCode);
    }
}

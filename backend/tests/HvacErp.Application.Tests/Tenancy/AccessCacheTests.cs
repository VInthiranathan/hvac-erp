using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Options;
using HvacErp.Application.Common;
using HvacErp.Domain.Entities;
using HvacErp.Domain.Enums;
using HvacErp.Infrastructure;
using HvacErp.Infrastructure.Auth;
using HvacErp.Infrastructure.Persistence;
using HvacErp.Infrastructure.Persistence.Auditing;

namespace HvacErp.Application.Tests.Tenancy;

/// <summary>
/// Sign-in answers are reused for a few seconds, but a change to who may do what is never served
/// stale by the instance that made it.
/// </summary>
public class AccessCacheTests
{
    private static readonly Guid Anna = Guid.Parse("00000000-0000-0000-0000-00000000000a");

    private readonly string _database = $"access-cache-{Guid.NewGuid():N}";
    private readonly FakeClock _clock = new();
    private readonly AccessCache _cache;
    private readonly AccessChangeInterceptor _interceptor;

    public AccessCacheTests()
    {
        _cache = NewCache(seconds: 5);
        _interceptor = new AccessChangeInterceptor(_cache);

        using var db = Context(tracked: false);
        using var system = db.AsSystem();
        db.Tenants.AddRange(new Tenant { Id = 1, Name = "Alfa" }, new Tenant { Id = 2, Name = "Beta" });
        db.Stores.AddRange(
            new Store { Id = 1, TenantId = 1, Name = "Alfa centre" },
            new Store { Id = 2, TenantId = 2, Name = "Beta" });
        db.Users.Add(new AppUser { Id = Anna, Email = "anna@example.com", DisplayName = "Anna" });
        db.TenantMemberships.Add(new TenantMembership { TenantId = 1, UserId = Anna, Role = UserRole.Sales, AllStores = true });
        db.SaveChanges();
    }

    private AccessCache NewCache(int seconds) =>
        new(Options.Create(new AccessCacheOptions { AccessCacheSeconds = seconds }), _clock);

    // With the interceptor: this API instance. Without: a write this instance did not see (another
    // instance, or SQL), which only the expiry catches.
    private AppDbContext Context(bool tracked = true, ITenantContext? tenant = null)
    {
        var builder = new DbContextOptionsBuilder<AppDbContext>().UseInMemoryDatabase(_database);
        if (tracked)
        {
            builder.AddInterceptors(_interceptor);
        }
        return new AppDbContext(builder.Options, tenant ?? FixedTenantContext.None);
    }

    private async Task<ResolvedAccess> Resolve(int? tenantId = null, int? storeId = null, AccessCache? cache = null)
    {
        await using var db = Context();
        return await new TenantAccessResolver(db, new ConfigurationBuilder().Build(), cache ?? _cache)
            .ResolveAsync(Anna, "anna@example.com", tenantId, storeId);
    }

    private static void ChangeRole(AppDbContext db, UserRole role)
    {
        using var system = db.AsSystem();
        db.TenantMemberships.Single(m => m.UserId == Anna).Role = role;
        db.SaveChanges();
    }

    [Fact]
    public async Task A_repeated_sign_in_is_answered_from_the_cache_until_it_expires()
    {
        Assert.Equal(UserRole.Sales, (await Resolve()).Role);

        using (var elsewhere = Context(tracked: false))
        {
            ChangeRole(elsewhere, UserRole.Admin);
        }

        Assert.Equal(UserRole.Sales, (await Resolve()).Role);
        _clock.Advance(TimeSpan.FromSeconds(5));
        Assert.Equal(UserRole.Admin, (await Resolve()).Role);
    }

    [Fact]
    public async Task Revoking_a_membership_here_applies_to_the_next_request()
    {
        Assert.Equal(1, (await Resolve()).TenantId);

        await using (var db = Context())
        {
            using var system = db.AsSystem();
            db.TenantMemberships.Remove(db.TenantMemberships.Single(m => m.UserId == Anna));
            await db.SaveChangesAsync();
        }

        Assert.Null((await Resolve()).TenantId);
    }

    [Fact]
    public async Task Suspending_a_tenant_or_deactivating_a_user_here_applies_at_once()
    {
        Assert.Equal(1, (await Resolve()).TenantId);
        await using (var db = Context())
        {
            using var system = db.AsSystem();
            db.Tenants.Single(t => t.Id == 1).IsActive = false;
            await db.SaveChangesAsync();
        }
        Assert.Null((await Resolve()).TenantId);

        await using (var db = Context())
        {
            using var system = db.AsSystem();
            db.Tenants.Single(t => t.Id == 1).IsActive = true;
            db.Users.Single(u => u.Id == Anna).IsActive = false;
            await db.SaveChangesAsync();
        }
        Assert.Null((await Resolve()).TenantId);
    }

    [Fact]
    public async Task A_new_store_reaches_an_all_stores_member_at_once()
    {
        Assert.Equal([1], (await Resolve()).StoreIds);

        await using (var db = Context())
        {
            using var system = db.AsSystem();
            db.Stores.Add(new Store { Id = 3, TenantId = 1, Name = "Alfa north" });
            await db.SaveChangesAsync();
        }

        Assert.Equal([1, 3], (await Resolve()).StoreIds);
    }

    [Fact]
    public async Task Each_tenant_and_store_selection_is_cached_on_its_own()
    {
        Assert.Equal(1, (await Resolve()).TenantId);
        Assert.Null((await Resolve(tenantId: 2)).TenantId);
        Assert.Equal([1], (await Resolve(tenantId: 1, storeId: 1)).StoreIds);
        Assert.Null((await Resolve(tenantId: 1, storeId: 2)).TenantId);
        Assert.Equal(4, _cache.Count);
    }

    [Fact]
    public async Task Business_writes_leave_the_cache_alone()
    {
        await Resolve();
        var generation = _cache.Generation;

        await using (var db = Context(tenant: FixedTenantContext.For(1, 1)))
        {
            db.Clients.Add(new Client { Code = "CP0001", FullName = "Mario Rossi", City = "Milano" });
            await db.SaveChangesAsync();
        }

        Assert.Equal(generation, _cache.Generation);
        Assert.Equal(1, _cache.Count);
    }

    [Fact]
    public void An_answer_computed_while_access_changed_is_not_kept()
    {
        var generation = _cache.Generation;
        _cache.Invalidate();

        _cache.Set(generation, new AccessKey(Anna, null, null), ResolvedAccess.NoTenant(Anna, false));

        Assert.False(_cache.TryGet(new AccessKey(Anna, null, null), out _));
    }

    [Fact]
    public async Task Zero_seconds_turns_the_cache_off()
    {
        var off = NewCache(seconds: 0);
        await Resolve(cache: off);
        using (var elsewhere = Context(tracked: false))
        {
            ChangeRole(elsewhere, UserRole.Admin);
        }

        Assert.Equal(UserRole.Admin, (await Resolve(cache: off)).Role);
        Assert.Equal(0, off.Count);
    }

    [Fact]
    public void The_cache_stays_bounded()
    {
        for (var i = 0; i < AccessCache.MaxEntries + 10; i++)
        {
            _cache.Set(_cache.Generation, new AccessKey(Guid.NewGuid(), null, null), ResolvedAccess.NoTenant(Anna, false));
        }

        Assert.True(_cache.Count <= AccessCache.MaxEntries);
    }

    [Fact]
    public void The_production_registration_clears_the_cache_on_access_changes_and_audits_saves()
    {
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["ConnectionStrings:Postgres"] = "Host=unused",
                ["Supabase:Url"] = "https://test.supabase.co",
                ["Supabase:ServiceRoleKey"] = "test-key",
            })
            .Build();
        var services = new ServiceCollection().AddLogging();
        services.AddInfrastructure(configuration);
        using var provider = services.BuildServiceProvider();
        using var scope = provider.CreateScope();

        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var interceptors = db.GetService<IDbContextOptions>().FindExtension<CoreOptionsExtension>()!.Interceptors ?? [];

        Assert.Contains(provider.GetRequiredService<AccessChangeInterceptor>(), interceptors);
        Assert.Contains(provider.GetRequiredService<AuditInterceptor>(), interceptors);
        Assert.Same(provider.GetRequiredService<AccessCache>(), scope.ServiceProvider.GetRequiredService<AccessCache>());
    }

    private sealed class FakeClock : TimeProvider
    {
        private DateTimeOffset _now = new(2026, 1, 1, 8, 0, 0, TimeSpan.Zero);

        public override DateTimeOffset GetUtcNow() => _now;

        public void Advance(TimeSpan by) => _now += by;
    }
}

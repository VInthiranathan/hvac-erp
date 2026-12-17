using System.Net;
using System.Net.Sockets;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using HvacErp.Application.Common;
using HvacErp.Application.Erp;
using HvacErp.Application.Tests.Support;
using HvacErp.Domain.Entities;
using HvacErp.Domain.Enums;
using HvacErp.Infrastructure.Erp;
using HvacErp.Infrastructure.Persistence;

namespace HvacErp.Application.Tests.Erp;

/// <summary>A company's ERP connection: who edits it, how its key is kept, which addresses it may use.</summary>
public class ErpConnectionTests
{
    private const int TenantB = 2;
    private readonly string _database = $"erp-connection-{Guid.NewGuid():N}";
    private readonly ManualClock _clock = new(new DateTimeOffset(2026, 12, 16, 9, 0, 0, TimeSpan.Zero));

    private AppDbContext Db(int tenantId = Tenant.DefaultId)
    {
        var db = TestDb.Create(FixedTenantContext.For(tenantId, Store.DefaultId), _database);
        TestDb.EnsureTenant(db, tenantId);
        db.SaveChanges();
        return db;
    }

    private readonly CheckingConnector _connector = new();

    private ErpConnectionService Service(
        AppDbContext? db = null, UserRole role = UserRole.Admin, ISecretProtector? secrets = null, ErpOptions? options = null) =>
        new(db ?? Db(), secrets ?? TestSecrets.Protector(), new ErpNetworkGuard(new StaticMonitor<ErpOptions>(options ?? new ErpOptions())),
            new FakeCurrentUser("admin@example.com", "u1", role), _clock, new ErpConnectorResolver([_connector]));

    private static UpdateErpConnectionRequest Request(
        string baseUrl = "https://erp.example.com/api/", string? apiKey = "s3cret-key", string? header = null, bool enabled = true) =>
        new(enabled, baseUrl, header, apiKey);

    [Fact]
    public async Task The_key_is_stored_encrypted_for_its_company_and_never_returned()
    {
        var saved = await Service().UpdateAsync(Request());

        Assert.Equal((true, true, "https://erp.example.com/api", "X-Api-Key", true, false), (
            saved.Configured, saved.Enabled, saved.BaseUrl, saved.ApiKeyHeader, saved.HasApiKey, saved.ApiKeyUnreadable));
        Assert.Equal(("admin@example.com", _clock.GetUtcNow().UtcDateTime), (saved.UpdatedBy, saved.UpdatedAt));

        var row = await Db().TenantErpConnections.AsNoTracking().SingleAsync();
        Assert.StartsWith("v1:", row.ApiKeyProtected);
        Assert.DoesNotContain("s3cret", row.ApiKeyProtected);

        var connection = await new ErpConnections(Db(), TestSecrets.Protector()).ForTenantAsync(Tenant.DefaultId);
        Assert.Equal(("https://erp.example.com/api", "s3cret-key"), (connection!.BaseUrl, connection.ApiKey));
        Assert.DoesNotContain("s3cret", connection.ToString());

        // The same ciphertext moved to another company does not decrypt there.
        Assert.Null(TestSecrets.Protector().Unprotect(row.ApiKeyProtected!, ErpConnections.ApiKeyPurpose(TenantB)));
    }

    [Fact]
    public async Task An_empty_key_keeps_the_stored_one_and_it_can_be_removed()
    {
        await Service().UpdateAsync(Request());

        var kept = await Service().UpdateAsync(Request(baseUrl: "https://erp2.example.com", apiKey: null));
        var stillThere = await new ErpConnections(Db(), TestSecrets.Protector()).ForTenantAsync(Tenant.DefaultId);
        var removed = await Service().UpdateAsync(Request(apiKey: null) with { RemoveApiKey = true });

        Assert.True(kept.HasApiKey);
        Assert.Equal(("https://erp2.example.com", "s3cret-key"), (stillThere!.BaseUrl, stillThere.ApiKey));
        Assert.False(removed.HasApiKey);
        await Assert.ThrowsAsync<BusinessRuleException>(() => Service().UpdateAsync(Request() with { RemoveApiKey = true }));
    }

    [Fact]
    public async Task A_key_the_server_can_no_longer_read_is_flagged_and_stops_the_sends()
    {
        await Service().UpdateAsync(Request());

        var otherKey = TestSecrets.Protector("another-encryption-key-of-32-chars-or-more");
        var view = await Service(secrets: otherKey).GetAsync();
        var connection = await new ErpConnections(Db(), otherKey).ForTenantAsync(Tenant.DefaultId);

        Assert.Equal((true, true), (view.HasApiKey, view.ApiKeyUnreadable));
        Assert.Equal((null, true), (connection!.ApiKey, connection.ApiKeyUnreadable));
    }

    [Fact]
    public async Task Without_an_encryption_key_a_connection_can_be_saved_but_not_its_api_key()
    {
        var unconfigured = TestSecrets.Unconfigured();

        var error = await Assert.ThrowsAsync<BusinessRuleException>(() => Service(secrets: unconfigured).UpdateAsync(Request()));
        var saved = await Service(secrets: unconfigured).UpdateAsync(Request(apiKey: null));

        Assert.Contains("cannot be saved", error.Message);
        Assert.Equal((true, false, false), (saved.Configured, saved.HasApiKey, saved.CanStoreApiKey));
    }

    [Theory]
    [InlineData("http://erp.example.com/api")]
    [InlineData("https://localhost:5299/mock-erp/api")]
    [InlineData("https://127.0.0.1/api")]
    [InlineData("https://10.1.2.3/api")]
    [InlineData("https://192.168.1.10/api")]
    [InlineData("https://169.254.169.254/latest/meta-data")]
    [InlineData("https://[::1]/api")]
    [InlineData("https://[fd00::1]/api")]
    [InlineData("https://erp/api")]
    [InlineData("https://erp.internal/api")]
    [InlineData("https://user:pass@erp.example.com/api")]
    [InlineData("https://erp.example.com/api?key=1")]
    [InlineData("ftp://erp.example.com")]
    [InlineData("erp.example.com/api")]
    [InlineData("")]
    public async Task Addresses_off_the_public_internet_or_in_clear_are_refused(string baseUrl)
    {
        await Assert.ThrowsAsync<BusinessRuleException>(() => Service().UpdateAsync(Request(baseUrl: baseUrl)));
        Assert.False(await Db().TenantErpConnections.AnyAsync());
    }

    [Fact]
    public async Task Development_can_reach_the_mock_erp_on_localhost_when_configured()
    {
        var development = new ErpOptions { AllowInsecureHttp = true, AllowPrivateNetworks = true };

        var saved = await Service(options: development).UpdateAsync(Request(baseUrl: "http://localhost:5299/mock-erp/api"));

        Assert.Equal("http://localhost:5299/mock-erp/api", saved.BaseUrl);
    }

    [Theory]
    [InlineData("Host")]
    [InlineData("Content-Type")]
    [InlineData("Cookie")]
    [InlineData("X Api Key")]
    [InlineData("X-Api-Key\r\nX-Other")]
    public async Task Headers_that_would_change_the_request_cannot_carry_the_key(string header)
    {
        await Assert.ThrowsAsync<BusinessRuleException>(() => Service().UpdateAsync(Request(header: header)));
    }

    [Fact]
    public async Task Authorization_can_carry_a_bearer_key()
    {
        var saved = await Service().UpdateAsync(Request(header: "Authorization", apiKey: "Bearer abc.def"));

        var connection = await new ErpConnections(Db(), TestSecrets.Protector()).ForTenantAsync(Tenant.DefaultId);
        Assert.Equal(("Authorization", "Bearer abc.def"), (saved.ApiKeyHeader, connection!.ApiKey));
        await Assert.ThrowsAsync<BusinessRuleException>(() => Service().UpdateAsync(Request(apiKey: "two\nlines")));
    }

    [Fact]
    public async Task Each_company_sees_and_uses_only_its_own_connection()
    {
        await Service().UpdateAsync(Request());

        var otherView = await Service(Db(TenantB)).GetAsync();
        var otherConnection = await new ErpConnections(Db(TenantB), TestSecrets.Protector()).ForTenantAsync(Tenant.DefaultId);

        Assert.False(otherView.Configured);
        Assert.Null(otherConnection); // a request only reads its own company's row, whatever id it asks for
    }

    [Fact]
    public async Task A_paused_or_suspended_company_has_no_connection_to_send_through()
    {
        await Service().UpdateAsync(Request(enabled: false));
        Assert.Null(await new ErpConnections(Db(), TestSecrets.Protector()).ForTenantAsync(Tenant.DefaultId));

        await Service().UpdateAsync(Request());
        var db = Db();
        (await db.Tenants.SingleAsync(t => t.Id == Tenant.DefaultId)).IsActive = false;
        await db.SaveChangesAsync();
        Assert.Null(await new ErpConnections(Db(), TestSecrets.Protector()).ForTenantAsync(Tenant.DefaultId));
    }

    [Fact]
    public async Task Only_the_companys_admin_manages_the_connection()
    {
        foreach (var role in new[] { UserRole.Sales, UserRole.Warehouse })
        {
            await Assert.ThrowsAsync<ForbiddenException>(() => Service(role: role).GetAsync());
            await Assert.ThrowsAsync<ForbiddenException>(() => Service(role: role).UpdateAsync(Request()));
            await Assert.ThrowsAsync<ForbiddenException>(() => Service(role: role).DeleteAsync());
            await Assert.ThrowsAsync<ForbiddenException>(() => Service(role: role).TestAsync());
        }

        await Service().UpdateAsync(Request());
        await Service().DeleteAsync();
        Assert.False((await Service().GetAsync()).Configured);
    }

    [Theory]
    [InlineData("8.8.8.8", true)]
    [InlineData("2606:4700:4700::1111", true)]
    [InlineData("127.0.0.1", false)]
    [InlineData("10.0.0.1", false)]
    [InlineData("100.64.0.1", false)]
    [InlineData("172.16.0.1", false)]
    [InlineData("172.31.255.255", false)]
    [InlineData("172.32.0.1", true)]
    [InlineData("192.168.0.1", false)]
    [InlineData("169.254.169.254", false)]
    [InlineData("0.0.0.0", false)]
    [InlineData("224.0.0.1", false)]
    [InlineData("::1", false)]
    [InlineData("::", false)]
    [InlineData("fe80::1", false)]
    [InlineData("fd12:3456::1", false)]
    [InlineData("::ffff:10.0.0.1", false)]
    [InlineData("::ffff:8.8.8.8", true)]
    [InlineData("64:ff9b::a9fe:a9fe", false)]
    [InlineData("2001:db8::1", false)]
    public void Only_public_addresses_are_called(string address, bool expected)
    {
        Assert.Equal(expected, ErpNetworkGuard.IsPublic(IPAddress.Parse(address)));
    }

    [Fact]
    public async Task A_connection_to_a_private_address_is_refused_even_when_the_name_looked_public()
    {
        using var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        var port = ((IPEndPoint)listener.LocalEndpoint).Port;
        using var http = new HttpClient(new SocketsHttpHandler
        {
            UseProxy = false,
            ConnectCallback = new ErpNetworkGuard(new StaticMonitor<ErpOptions>(new ErpOptions())).ConnectAsync,
        });

        // "localhost" stands in for a public-looking name that resolves to the server's own network.
        var error = await Assert.ThrowsAsync<HttpRequestException>(() => http.GetAsync($"http://localhost:{port}/orders"));

        Assert.Contains("private or local network", error.ToString());
    }

    [Fact]
    public void A_protected_value_decrypts_only_with_its_key_and_purpose_and_detects_tampering()
    {
        var protector = TestSecrets.Protector();
        var first = protector.Protect("value", "purpose/1");
        var second = protector.Protect("value", "purpose/1");

        Assert.NotEqual(first, second); // a fresh nonce each time
        Assert.Equal("value", protector.Unprotect(first, "purpose/1"));
        Assert.Null(protector.Unprotect(first, "purpose/2"));
        Assert.Null(TestSecrets.Protector("a-different-key-that-is-long-enough!").Unprotect(first, "purpose/1"));
        Assert.Null(TestSecrets.Unconfigured().Unprotect(first, "purpose/1"));

        var bytes = Convert.FromBase64String(first[3..]);
        bytes[^1] ^= 1;
        Assert.Null(protector.Unprotect("v1:" + Convert.ToBase64String(bytes), "purpose/1"));
        Assert.Null(protector.Unprotect("v1:not-base64", "purpose/1"));
        Assert.Throws<InvalidOperationException>(() => TestSecrets.Unconfigured().Protect("value", "purpose/1"));
        Assert.Throws<InvalidOperationException>(() => TestSecrets.Protector("too-short"));
    }

    private sealed class ManualClock(DateTimeOffset now) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => now;
    }

    [Fact]
    public async Task The_test_checks_the_saved_connection_even_while_it_is_switched_off()
    {
        await Service().UpdateAsync(Request(enabled: false));

        var result = await Service().TestAsync();

        Assert.Equal((true, ErpConnectionOutcomes.Ok, 200), (result.Success, result.Outcome, result.StatusCode));
        Assert.Equal(("https://erp.example.com/api", "s3cret-key"), (_connector.Checked!.BaseUrl, _connector.Checked.ApiKey));
    }

    [Fact]
    public async Task The_test_says_when_there_is_nothing_to_check_or_the_key_cannot_be_read()
    {
        Assert.Equal(ErpConnectionOutcomes.NotConfigured, (await Service().TestAsync()).Outcome);

        await Service().UpdateAsync(Request());
        var unreadable = await Service(secrets: TestSecrets.Protector("another-encryption-key-of-32-chars-or-more")).TestAsync();

        Assert.Equal((false, ErpConnectionOutcomes.KeyUnreadable), (unreadable.Success, unreadable.Outcome));
        Assert.Null(_connector.Checked);
    }

    private sealed class CheckingConnector : IErpConnector
    {
        public ErpConnectionSettings? Checked { get; private set; }

        public string Name => "Http";

        public Task<ErpPushResult> PushOrderAsync(ErpConnectionSettings connection, ErpOrder order, CancellationToken cancellationToken = default) =>
            throw new InvalidOperationException("A test sends no order.");

        public Task<ErpStatusResult> GetOrderStatusAsync(ErpConnectionSettings connection, string erpOrderNumber, CancellationToken cancellationToken = default) =>
            throw new InvalidOperationException("A test reads no order.");

        public Task<ErpCheckResult> CheckConnectionAsync(ErpConnectionSettings connection, CancellationToken cancellationToken = default)
        {
            Checked = connection;
            return Task.FromResult(new ErpCheckResult(ErpConnectionOutcomes.Ok, "ok", 200));
        }
    }
}

/// <summary>An options monitor that always answers <paramref name="value"/>.</summary>
public sealed class StaticMonitor<T>(T value) : IOptionsMonitor<T>
{
    public T CurrentValue => value;
    public T Get(string? name) => value;
    public IDisposable? OnChange(Action<T, string?> listener) => null;
}

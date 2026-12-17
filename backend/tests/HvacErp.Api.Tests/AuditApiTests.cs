using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.Extensions.DependencyInjection;
using HvacErp.Application.Common;
using HvacErp.Application.Dtos;
using HvacErp.Domain.Entities;
using HvacErp.Domain.Enums;
using HvacErp.Infrastructure.Persistence;

namespace HvacErp.Api.Tests;

/// <summary>
/// The audit trail over HTTP: a change made through the API is recorded under the caller, only the
/// company's Admin reads it, and a client's data export is the Admin's and is recorded too. Runs in a
/// company of its own.
/// </summary>
public class AuditApiTests : IClassFixture<ApiFactory>
{
    private const int TenantId = 81;
    private const int StoreId = 91;
    private static readonly JsonSerializerOptions Json = new(JsonSerializerOptions.Web) { Converters = { new JsonStringEnumConverter() } };

    private readonly ApiFactory _factory;

    public AuditApiTests(ApiFactory factory)
    {
        _factory = factory;
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        using var system = db.AsSystem();
        if (db.Tenants.Any(t => t.Id == TenantId))
        {
            return;
        }

        db.Tenants.Add(new Tenant { Id = TenantId, Name = "Audit" });
        db.Stores.Add(new Store { Id = StoreId, TenantId = TenantId, Name = "Main" });
        db.SaveChanges();
    }

    private HttpClient As(string role) => _factory.ClientAs(role, TenantId, StoreId.ToString());

    private async Task<ClientDto> CreateClientAsync(string code)
    {
        var response = await As("Sales").PostAsJsonAsync("/api/clients", new UpsertClientRequest(
            code, "Mario Rossi", "Via Roma 1", "Milano", "02 123", null, "mario@example.com", null, null, null, null, null));
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<ClientDto>())!;
    }

    [Fact]
    public async Task A_change_made_through_the_api_is_recorded_under_the_caller()
    {
        var client = await CreateClientAsync("AU1");

        var page = await As("Admin").GetFromJsonAsync<PagedResult<AuditEntryDto>>(
            $"/api/admin/audit?entityType=Client&entityId={client.Id}", Json);

        var entry = Assert.Single(page!.Items);
        Assert.Equal((AuditAction.Created, "sales@example.com", Guid.Parse(ApiFactory.DefaultUserId)),
            (entry.Action, entry.UserName, entry.UserId));
        Assert.Equal("AU1", entry.Changes.Single(c => c.Field == "code").New!.Value.GetString());
        var name = entry.Changes.Single(c => c.Field == "fullName");
        Assert.False(name.Recorded);
        Assert.Null(name.New);
    }

    [Theory]
    [InlineData("Sales")]
    [InlineData("Warehouse")]
    public async Task Only_the_admin_reads_the_trail_or_exports_a_client(string role)
    {
        var client = await CreateClientAsync($"AU-{role}");

        Assert.Equal(HttpStatusCode.Forbidden, (await As(role).GetAsync("/api/admin/audit")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await As(role).GetAsync($"/api/clients/{client.Id}/export")).StatusCode);
    }

    [Fact]
    public async Task A_client_export_returns_their_data_and_is_recorded()
    {
        var client = await CreateClientAsync("AU2");

        var export = await As("Admin").GetFromJsonAsync<ClientDataExportDto>($"/api/clients/{client.Id}/export", Json);

        Assert.Equal(("AU2", "Mario Rossi", "mario@example.com"), (export!.Client.Code, export.Client.FullName, export.Client.Email));
        Assert.Empty(export.Quotes);
        Assert.Equal("admin@example.com", export.ExportedBy);

        var page = await As("Admin").GetFromJsonAsync<PagedResult<AuditEntryDto>>(
            $"/api/admin/audit?entityType=Client&entityId={client.Id}&action=Exported", Json);
        Assert.Equal("admin@example.com", Assert.Single(page!.Items).UserName);
    }

    [Fact]
    public async Task A_time_range_is_read_with_its_offset()
    {
        // The SPA sends a picked day as its local midnights with their offset; '+' travels as %2B.
        var client = await CreateClientAsync("AU3");
        var now = DateTimeOffset.UtcNow;
        string At(DateTimeOffset instant) =>
            Uri.EscapeDataString(instant.ToOffset(TimeSpan.FromHours(5)).ToString("yyyy-MM-dd'T'HH:mm:sszzz", System.Globalization.CultureInfo.InvariantCulture));

        var around = await As("Admin").GetFromJsonAsync<PagedResult<AuditEntryDto>>(
            $"/api/admin/audit?entityType=Client&entityId={client.Id}&from={At(now.AddMinutes(-5))}&to={At(now.AddMinutes(5))}", Json);
        var later = await As("Admin").GetFromJsonAsync<PagedResult<AuditEntryDto>>(
            $"/api/admin/audit?entityType=Client&entityId={client.Id}&from={At(now.AddMinutes(5))}", Json);

        // Read without its offset, the window would sit five hours ahead and miss the entry.
        Assert.Single(around!.Items);
        Assert.Empty(later!.Items);
    }

    [Theory]
    [InlineData("sort=changes", "Sortable fields: at, entityType, user")]
    [InlineData("action=Renamed", "'Renamed' is not valid")]
    [InlineData("from=2026-12-17T10:00:00Z&to=2026-12-17T09:00:00Z", "'to' must be after 'from'")]
    public async Task A_bad_query_is_a_400_that_says_why(string query, string message)
    {
        var response = await As("Admin").GetAsync($"/api/admin/audit?{query}");

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Contains(message, await response.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task An_export_from_a_single_store_view_of_a_larger_company_is_a_400()
    {
        // A company of its own with two stores, so the other tests keep a single-store company.
        const int tenantId = TenantId + 1;
        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            using var system = db.AsSystem();
            db.Tenants.Add(new Tenant { Id = tenantId, Name = "Audit, two stores" });
            db.Stores.AddRange(
                new Store { Id = 101, TenantId = tenantId, Name = "Centre" },
                new Store { Id = 102, TenantId = tenantId, Name = "Airport" });
            db.Clients.Add(new Client { Id = 1001, TenantId = tenantId, Code = "AU3", FullName = "Luigi Verdi" });
            db.SaveChanges();
        }

        var narrow = await _factory.ClientAs("Admin", tenantId, "101").GetAsync("/api/clients/1001/export");
        Assert.Equal(HttpStatusCode.BadRequest, narrow.StatusCode);
        Assert.Contains("covers every store", await narrow.Content.ReadAsStringAsync());

        var everywhere = await _factory.ClientAs("Admin", tenantId, "101,102").GetAsync("/api/clients/1001/export");
        Assert.Equal(HttpStatusCode.OK, everywhere.StatusCode);
    }
}

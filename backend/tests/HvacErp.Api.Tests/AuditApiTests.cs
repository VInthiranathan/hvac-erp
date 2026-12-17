using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.Extensions.DependencyInjection;
using HvacErp.Application.Common;
using HvacErp.Application.Dtos;
using HvacErp.Application.Erp;
using HvacErp.Domain.Entities;
using HvacErp.Infrastructure.Persistence;

namespace HvacErp.Api.Tests;

/// <summary>
/// The audit log through the real HTTP pipeline: a change made over the API, read back by the
/// company's Admin — and a client's data export, which is the Admin's and is logged too.
/// </summary>
public class AuditApiTests(SecretsApiFactory factory) : IClassFixture<SecretsApiFactory>
{
    private static async Task<PagedResult<AuditEntryDto>> LogAsync(HttpClient client, string query = "")
    {
        var page = await client.GetFromJsonAsync<PagedResult<AuditEntryDto>>($"/api/audit-entries{query}", JsonSerializerOptions.Web);
        return page!;
    }

    [Fact]
    public async Task An_admins_change_is_logged_with_who_made_it_and_never_its_secret()
    {
        var admin = factory.ClientAs("Admin", tenantId: 21);
        var put = await admin.PutAsJsonAsync("/api/admin/erp-connection",
            new UpdateErpConnectionRequest(true, "https://erp.example.com/api", null, "audit-secret-key"));
        put.EnsureSuccessStatusCode();

        var body = await admin.GetStringAsync("/api/audit-entries?entity=TenantErpConnection");
        Assert.DoesNotContain("audit-secret-key", body);

        var entry = Assert.Single((await LogAsync(admin, "?entity=TenantErpConnection")).Items);
        Assert.Equal(("Created", "admin@example.com"), (entry.Action, entry.UserName));
        Assert.Equal("https://erp.example.com/api", entry.Changes.GetProperty("BaseUrl").GetProperty("new").GetString());
        Assert.True(entry.Changes.GetProperty("ApiKeyProtected").GetProperty("changed").GetBoolean());
    }

    [Fact]
    public async Task The_log_is_the_admins_own_company_only()
    {
        var admin = factory.ClientAs("Admin", tenantId: 22);
        (await admin.PutAsJsonAsync("/api/admin/erp-connection",
            new UpdateErpConnectionRequest(false, "https://erp.example.com/api", null, null))).EnsureSuccessStatusCode();

        Assert.NotEmpty((await LogAsync(admin)).Items);
        Assert.Empty((await LogAsync(factory.ClientAs("Admin", tenantId: 23))).Items);
        Assert.Equal(HttpStatusCode.Forbidden, (await factory.ClientAs("Sales", tenantId: 22).GetAsync("/api/audit-entries")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await factory.ClientAs(null).GetAsync("/api/audit-entries")).StatusCode);
    }

    [Theory]
    [InlineData("?action=Renamed")]
    [InlineData("?sort=changes")]
    [InlineData("?size=1000")]
    public async Task A_bad_filter_sort_or_page_is_refused(string query)
    {
        var response = await factory.ClientAs("Admin", tenantId: 24).GetAsync($"/api/audit-entries{query}");
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    private static async Task<ClientDto> CreateClientAsync(HttpClient sales, string code)
    {
        var response = await sales.PostAsJsonAsync("/api/clients", new UpsertClientRequest(
            code, "Mario Rossi", "Via Roma 1", "Milano", "02 123", null, "mario@example.com", null, null, null, null, null));
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<ClientDto>())!;
    }

    [Fact]
    public async Task A_client_export_returns_their_data_and_is_logged()
    {
        var client = await CreateClientAsync(factory.ClientAs("Sales", tenantId: 25), "EX1");
        var admin = factory.ClientAs("Admin", tenantId: 25);

        var export = await admin.GetFromJsonAsync<ClientDataExportDto>(
            $"/api/clients/{client.Id}/export", new JsonSerializerOptions(JsonSerializerOptions.Web) { Converters = { new JsonStringEnumConverter() } });

        Assert.Equal(("EX1", "Mario Rossi", "mario@example.com"), (export!.Client.Code, export.Client.FullName, export.Client.Email));
        Assert.Empty(export.Quotes);
        Assert.Equal("admin@example.com", export.ExportedBy);
        var entry = Assert.Single((await LogAsync(admin, $"?entity=Client&entityKey={client.Id}&action=Exported")).Items);
        Assert.Equal("admin@example.com", entry.UserName);
    }

    [Theory]
    [InlineData("Sales")]
    [InlineData("Warehouse")]
    public async Task Only_the_admin_exports_a_client(string role)
    {
        var client = await CreateClientAsync(factory.ClientAs("Sales", tenantId: 26), $"EX-{role}");

        var response = await factory.ClientAs(role, tenantId: 26).GetAsync($"/api/clients/{client.Id}/export");

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task An_export_from_a_single_store_view_of_a_larger_company_is_refused()
    {
        const int tenantId = 27;
        using (var scope = factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            using var system = db.AsSystem();
            db.Stores.AddRange(
                new Store { Id = 271, TenantId = tenantId, Name = "Centre" },
                new Store { Id = 272, TenantId = tenantId, Name = "Airport" });
            db.Clients.Add(new Client { Id = 2701, TenantId = tenantId, Code = "EX3", FullName = "Luigi Verdi" });
            db.SaveChanges();
        }

        var narrow = await factory.ClientAs("Admin", tenantId, "271").GetAsync("/api/clients/2701/export");
        Assert.Equal(HttpStatusCode.BadRequest, narrow.StatusCode);
        Assert.Contains("covers every store", await narrow.Content.ReadAsStringAsync());

        var everywhere = await factory.ClientAs("Admin", tenantId, "271,272").GetAsync("/api/clients/2701/export");
        Assert.Equal(HttpStatusCode.OK, everywhere.StatusCode);
    }
}

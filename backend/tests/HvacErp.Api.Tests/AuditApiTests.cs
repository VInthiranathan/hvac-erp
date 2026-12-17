using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using HvacErp.Application.Common;
using HvacErp.Application.Dtos;
using HvacErp.Application.Erp;

namespace HvacErp.Api.Tests;

/// <summary>The audit log through the real HTTP pipeline: a change made over the API, read back by the company's Admin.</summary>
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
}

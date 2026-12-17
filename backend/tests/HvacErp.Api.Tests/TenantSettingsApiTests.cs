using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using HvacErp.Application.Dtos;
using HvacErp.Application.Erp;
using HvacErp.Infrastructure.Persistence;

namespace HvacErp.Api.Tests;

/// <summary>A server configured with an encryption key for stored secrets.</summary>
public sealed class SecretsApiFactory : ApiFactory
{
    protected override IEnumerable<(string Key, string Value)> ExtraSettings =>
        [("Secrets:EncryptionKey", "api-tests-encryption-key-of-32-characters")];
}

/// <summary>A company's own look and ERP connection through the real HTTP pipeline.</summary>
public class TenantSettingsApiTests(SecretsApiFactory factory) : IClassFixture<SecretsApiFactory>
{
    [Fact]
    public async Task A_companys_look_reaches_its_members_after_sign_in_and_not_the_login_page()
    {
        var admin = factory.ClientAs("Admin", tenantId: 7);
        var saved = await admin.PutAsJsonAsync("/api/admin/branding", new UpdatePortalBrandingRequest("#112233", "#445566", "#778899", "Company seven"));
        saved.EnsureSuccessStatusCode();

        var member = await factory.ClientAs("Warehouse", tenantId: 7).GetFromJsonAsync<PortalBrandingDto>("/api/branding/current");
        var otherCompany = await factory.ClientAs("Warehouse", tenantId: 8).GetFromJsonAsync<PortalBrandingDto>("/api/branding/current");
        var noCompany = await factory.ClientAs(ApiFactory.NoMembership).GetFromJsonAsync<PortalBrandingDto>("/api/branding/current");
        var login = await factory.ClientAs(null).GetFromJsonAsync<PortalBrandingDto>("/api/branding");

        Assert.Equal((true, "Company seven"), (member!.Company, member.PortalTitle));
        Assert.False(otherCompany!.Company);
        Assert.False(noCompany!.Company);
        Assert.NotEqual("Company seven", login!.PortalTitle);
        Assert.Equal(HttpStatusCode.Unauthorized, (await factory.ClientAs(null).GetAsync("/api/branding/current")).StatusCode);

        Assert.Equal(HttpStatusCode.NoContent, (await admin.DeleteAsync("/api/admin/branding")).StatusCode);
        Assert.False((await factory.ClientAs("Sales", tenantId: 7).GetFromJsonAsync<PortalBrandingDto>("/api/branding/current"))!.Company);
    }

    [Fact]
    public async Task The_erp_api_key_is_write_only_and_stored_encrypted()
    {
        var admin = factory.ClientAs("Admin", tenantId: 9);
        var put = await admin.PutAsJsonAsync("/api/admin/erp-connection",
            new UpdateErpConnectionRequest(true, "https://erp.example.com/api", null, "super-secret-key"));
        put.EnsureSuccessStatusCode();

        var body = await admin.GetStringAsync("/api/admin/erp-connection");
        var view = JsonSerializer.Deserialize<ErpConnectionDto>(body, JsonSerializerOptions.Web)!;
        Assert.Equal((true, true, "https://erp.example.com/api"), (view.Configured, view.HasApiKey, view.BaseUrl));
        Assert.DoesNotContain("super-secret-key", body);
        Assert.DoesNotContain("super-secret-key", await put.Content.ReadAsStringAsync());

        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        using var system = db.AsSystem();
        var stored = await db.TenantErpConnections.SingleAsync(c => c.TenantId == 9);
        Assert.StartsWith("v1:", stored.ApiKeyProtected);
        Assert.DoesNotContain("super-secret-key", stored.ApiKeyProtected);
    }

    [Fact]
    public async Task Testing_a_missing_connection_says_so_without_calling_anything()
    {
        var response = await factory.ClientAs("Admin", tenantId: 12).PostAsync("/api/admin/erp-connection/test", null);

        response.EnsureSuccessStatusCode();
        var result = (await response.Content.ReadFromJsonAsync<ErpConnectionTestDto>(JsonSerializerOptions.Web))!;
        Assert.Equal((false, ErpConnectionOutcomes.NotConfigured, (int?)null), (result.Success, result.Outcome, result.StatusCode));
    }

    [Theory]
    [InlineData("http://erp.example.com/api")]
    [InlineData("https://169.254.169.254/latest")]
    [InlineData("https://localhost/api")]
    public async Task The_server_refuses_to_call_erp_addresses_in_clear_or_on_private_networks(string baseUrl)
    {
        var response = await factory.ClientAs("Admin", tenantId: 10).PutAsJsonAsync("/api/admin/erp-connection",
            new UpdateErpConnectionRequest(true, baseUrl, null, null));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }
}

/// <summary>A server without an encryption key cannot store an API key, and says so.</summary>
public class TenantSettingsWithoutSecretsApiTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    [Fact]
    public async Task Saving_an_api_key_is_refused_with_a_reason()
    {
        var admin = factory.ClientAs("Admin", tenantId: 11);

        var refused = await admin.PutAsJsonAsync("/api/admin/erp-connection",
            new UpdateErpConnectionRequest(true, "https://erp.example.com/api", null, "key"));
        var withoutKey = await admin.PutAsJsonAsync("/api/admin/erp-connection",
            new UpdateErpConnectionRequest(true, "https://erp.example.com/api", null, null));

        Assert.Equal(HttpStatusCode.BadRequest, refused.StatusCode);
        Assert.Contains("cannot be saved", await refused.Content.ReadAsStringAsync());
        Assert.False((await withoutKey.Content.ReadFromJsonAsync<ErpConnectionDto>())!.CanStoreApiKey);
    }
}

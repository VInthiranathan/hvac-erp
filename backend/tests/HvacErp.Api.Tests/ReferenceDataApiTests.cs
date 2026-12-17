using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using HvacErp.Application.Dtos;
using HvacErp.Domain.Entities;
using HvacErp.Infrastructure.Persistence;

namespace HvacErp.Api.Tests;

/// <summary>
/// Installers, operators and client sources edited by the company's Admin through the real HTTP
/// pipeline: the pickers' lookups carry the active flag, a row a record names answers 409 to a delete,
/// and a deactivated one is refused on a new record.
/// </summary>
public class ReferenceDataApiTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private static async Task<T> ReadAsync<T>(HttpResponseMessage response)
    {
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<T>(JsonSerializerOptions.Web))!;
    }

    private void Seed(Action<AppDbContext> seed)
    {
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        using var system = db.AsSystem();
        seed(db);
        db.SaveChanges();
    }

    [Fact]
    public async Task An_admin_adds_and_deactivates_an_installer_and_the_pickers_see_the_flag()
    {
        var admin = factory.ClientAs("Admin", tenantId: 41);

        var created = await ReadAsync<InstallerAdminDto>(await admin.PostAsJsonAsync("/api/admin/installers",
            new UpsertInstallerRequest("Aldo Neri", "333 111", "aldo@example.com", null, 2)));
        Assert.Equal(("Aldo Neri", 2, true, false), (created.Name, created.Crew, created.Active, created.InUse));

        var updated = await ReadAsync<InstallerAdminDto>(await admin.PutAsJsonAsync($"/api/admin/installers/{created.Id}",
            new UpsertInstallerRequest("Aldo Neri", "333 111", "aldo@example.com", null, 3, Active: false)));
        Assert.Equal((3, false), (updated.Crew, updated.Active));

        var picker = await factory.ClientAs("Sales", tenantId: 41).GetFromJsonAsync<List<InstallerDto>>("/api/lookups/installers", JsonSerializerOptions.Web);
        Assert.False(Assert.Single(picker!).Active);

        var missingName = await admin.PostAsJsonAsync("/api/admin/installers", new UpsertInstallerRequest(" ", null, null, null, null));
        Assert.Equal(HttpStatusCode.BadRequest, missingName.StatusCode);
        Assert.Empty((await factory.ClientAs("Admin", tenantId: 42).GetFromJsonAsync<List<InstallerAdminDto>>("/api/admin/installers", JsonSerializerOptions.Web))!);
    }

    [Fact]
    public async Task An_installer_on_an_installation_is_kept_and_an_unused_one_deleted()
    {
        const int tenantId = 43;
        Seed(db =>
        {
            db.Installers.AddRange(
                new Installer { Id = 4301, TenantId = tenantId, Name = "On a job" },
                new Installer { Id = 4302, TenantId = tenantId, Name = "Idle" });
            var quote = new Quote
            {
                Id = 4301, TenantId = tenantId, StoreId = 1, Number = 1,
                Client = new Client { Id = 4301, TenantId = tenantId, Code = "RD1", FullName = "Mario Rossi" },
            };
            var installation = new ScheduledInstallation { Id = 4301, TenantId = tenantId, StoreId = 1, Quote = quote, Date = DateTime.UtcNow.AddDays(2) };
            installation.Installers.Add(new InstallationInstaller { TenantId = tenantId, InstallerId = 4301 });
            db.ScheduledInstallations.Add(installation);
        });
        var admin = factory.ClientAs("Admin", tenantId);

        var inUse = await admin.DeleteAsync("/api/admin/installers/4301");
        Assert.Equal(HttpStatusCode.Conflict, inUse.StatusCode);
        Assert.Contains("Deactivate", await inUse.Content.ReadAsStringAsync());

        Assert.Equal(HttpStatusCode.NoContent, (await admin.DeleteAsync("/api/admin/installers/4302")).StatusCode);
        var left = await admin.GetFromJsonAsync<List<InstallerAdminDto>>("/api/admin/installers", JsonSerializerOptions.Web);
        Assert.True(Assert.Single(left!).InUse);
    }

    [Fact]
    public async Task Deleting_an_operator_from_a_single_store_view_of_a_larger_company_is_refused()
    {
        const int tenantId = 44;
        Seed(db =>
        {
            db.Stores.AddRange(
                new Store { Id = 441, TenantId = tenantId, Name = "Centre" },
                new Store { Id = 442, TenantId = tenantId, Name = "Airport" });
            db.Operators.Add(new Operator { Id = 4401, TenantId = tenantId, Code = "OP", Name = "Olga Pini" });
        });

        var duplicate = await factory.ClientAs("Admin", tenantId, "441,442").PostAsJsonAsync("/api/admin/operators",
            new UpsertOperatorRequest("op", "Oscar Pace", null, null));
        Assert.Equal(HttpStatusCode.Conflict, duplicate.StatusCode);

        var narrow = await factory.ClientAs("Admin", tenantId, "441").DeleteAsync("/api/admin/operators/4401");
        Assert.Equal(HttpStatusCode.BadRequest, narrow.StatusCode);
        Assert.Contains("covers every store", await narrow.Content.ReadAsStringAsync());

        var everywhere = await factory.ClientAs("Admin", tenantId, "441,442").DeleteAsync("/api/admin/operators/4401");
        Assert.Equal(HttpStatusCode.NoContent, everywhere.StatusCode);
    }

    [Fact]
    public async Task A_deactivated_client_source_is_refused_on_a_new_client()
    {
        const int tenantId = 45;
        var admin = factory.ClientAs("Admin", tenantId);
        var source = await ReadAsync<ClientSourceAdminDto>(await admin.PostAsJsonAsync("/api/admin/client-sources",
            new UpsertClientSourceRequest("Radio", Active: false)));
        Assert.Equal(HttpStatusCode.Conflict,
            (await admin.PostAsJsonAsync("/api/admin/client-sources", new UpsertClientSourceRequest("RADIO"))).StatusCode);

        var client = await factory.ClientAs("Sales", tenantId).PostAsJsonAsync("/api/clients",
            new UpsertClientRequest("RD9", "Anna Bianchi", null, null, null, null, null, null, null, null, source.Id, null));
        Assert.Equal(HttpStatusCode.BadRequest, client.StatusCode);
        Assert.Contains("Radio", await client.Content.ReadAsStringAsync());

        var sources = await factory.ClientAs("Sales", tenantId).GetFromJsonAsync<List<ClientSourceDto>>("/api/lookups/client-sources", JsonSerializerOptions.Web);
        Assert.Equal(("Radio", false), (Assert.Single(sources!).Description, sources![0].Active));
    }
}

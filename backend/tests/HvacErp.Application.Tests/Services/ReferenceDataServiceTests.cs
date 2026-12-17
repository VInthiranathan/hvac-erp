using Microsoft.EntityFrameworkCore;
using HvacErp.Application.Common;
using HvacErp.Application.Dtos;
using HvacErp.Application.Services;
using HvacErp.Application.Tests.Support;
using HvacErp.Domain.Entities;
using HvacErp.Domain.Enums;
using HvacErp.Infrastructure.Persistence;

namespace HvacErp.Application.Tests.Services;

/// <summary>
/// Installers, operators and client sources kept up to date by the company's Admin: what a record
/// names is deactivated, never deleted, and a deactivated one stays on its records without being
/// offered for new ones.
/// </summary>
public class ReferenceDataServiceTests
{
    private readonly string _database = $"reference-data-{Guid.NewGuid():N}";
    private readonly AppDbContext _db;
    private readonly FakeCurrentUser _admin = new("admin@example.com", "00000000-0000-0000-0000-00000000000a", UserRole.Admin);

    public ReferenceDataServiceTests()
    {
        _db = TestDb.Create(databaseName: _database, user: _admin);
    }

    private ReferenceDataService Service(AppDbContext? db = null, FakeCurrentUser? user = null) => new(db ?? _db, user ?? _admin);

    private static UpsertClientRequest ClientRequest(string code, string name, int? sourceId) =>
        new(code, name, null, null, null, null, null, null, null, null, sourceId, null);

    private static UpsertInstallerRequest Installer(string name, int? crew = null, bool active = true) =>
        new(name, "333 123", null, null, crew, active);

    // ---- installers ---------------------------------------------------------------------------

    [Fact]
    public async Task Installers_are_listed_by_crew_then_name_with_those_without_a_crew_last()
    {
        var service = Service();
        await service.CreateInstallerAsync(Installer("Zeno", crew: 1));
        await service.CreateInstallerAsync(Installer("Bruno"));
        await service.CreateInstallerAsync(Installer("Aldo", crew: 2));
        await service.CreateInstallerAsync(Installer("Carlo", crew: 1, active: false));

        var list = await service.GetInstallersAsync();

        Assert.Equal(["Carlo", "Zeno", "Aldo", "Bruno"], list.Select(i => i.Name));
        Assert.False(list.Single(i => i.Name == "Carlo").Active);
        Assert.All(list, i => Assert.False(i.InUse));
    }

    [Fact]
    public async Task An_installer_is_trimmed_and_checked()
    {
        var service = Service();
        var created = await service.CreateInstallerAsync(new UpsertInstallerRequest("  Aldo  ", " ", " aldo@example.com ", "Field", 3));
        Assert.Equal(("Aldo", null, "aldo@example.com", "Field", 3, true), (created.Name, created.Mobile, created.Email, created.Department, created.Crew, created.Active));

        await Assert.ThrowsAsync<BusinessRuleException>(() => service.CreateInstallerAsync(Installer(" ")));
        await Assert.ThrowsAsync<BusinessRuleException>(() => service.CreateInstallerAsync(Installer("Bruno", crew: 0)));
        await Assert.ThrowsAsync<BusinessRuleException>(() => service.CreateInstallerAsync(Installer("Bruno", crew: ReferenceDataService.MaxCrew + 1)));
        await Assert.ThrowsAsync<BusinessRuleException>(() => service.CreateInstallerAsync(new UpsertInstallerRequest("Bruno", null, "not-an-address", null, null)));
        await Assert.ThrowsAsync<BusinessRuleException>(() => service.CreateInstallerAsync(Installer(new string('x', 101))));
        await Assert.ThrowsAsync<NotFoundException>(() => service.UpdateInstallerAsync(404, Installer("Bruno")));
    }

    [Fact]
    public async Task An_installer_named_on_an_installation_a_repair_visit_or_a_member_is_deactivated_not_deleted()
    {
        var service = Service();
        var onInstallation = await service.CreateInstallerAsync(Installer("Aldo", crew: 1));
        var onRepair = await service.CreateInstallerAsync(Installer("Bruno", crew: 1));
        var onMember = await service.CreateInstallerAsync(Installer("Carlo", crew: 2));
        var unused = await service.CreateInstallerAsync(Installer("Dario", crew: 2));

        var client = TestDb.AddClient(_db);
        var quote = new Quote { Client = client, Number = 1 };
        var installation = new ScheduledInstallation { Quote = quote, Date = DateTime.UtcNow.AddDays(2) };
        installation.Installers.Add(new InstallationInstaller { InstallerId = onInstallation.Id });
        _db.ScheduledInstallations.Add(installation);
        var repair = new Repair { Client = client, Description = "Noise", Type = RepairType.Repair };
        repair.ScheduleEntries.Add(new RepairScheduleEntry { InstallerId = onRepair.Id, Date = DateTime.UtcNow });
        _db.Repairs.Add(repair);
        _db.TenantMemberships.Add(new TenantMembership
        {
            User = new AppUser { Id = Guid.NewGuid(), Email = "carlo@example.com", DisplayName = "Carlo" },
            InstallerId = onMember.Id,
        });
        await _db.SaveChangesAsync();

        var list = await service.GetInstallersAsync();
        Assert.Equal([true, true, true, false], list.Select(i => i.InUse));

        foreach (var named in new[] { onInstallation, onRepair, onMember })
        {
            var error = await Assert.ThrowsAsync<ConflictException>(() => service.DeleteInstallerAsync(named.Id));
            Assert.Contains("Deactivate", error.Message);
        }

        var deactivated = await service.UpdateInstallerAsync(onInstallation.Id, Installer("Aldo", crew: 1, active: false));
        Assert.False(deactivated.Active);
        Assert.True(deactivated.InUse);

        await service.DeleteInstallerAsync(unused.Id);
        Assert.Equal(3, await _db.Installers.CountAsync());
        await Assert.ThrowsAsync<NotFoundException>(() => service.DeleteInstallerAsync(unused.Id));
    }

    // ---- operators ----------------------------------------------------------------------------

    [Fact]
    public async Task An_operators_code_is_unique_whatever_its_case()
    {
        var service = Service();
        var anna = await service.CreateOperatorAsync(new UpsertOperatorRequest(" AB ", "Anna Bianchi", 21, null));
        Assert.Equal(("AB", 21, true, false), (anna.Code, anna.Extension, anna.Active, anna.InUse));

        await Assert.ThrowsAsync<ConflictException>(() => service.CreateOperatorAsync(new UpsertOperatorRequest("ab", "Alberto Bassi", null, null)));
        var alberto = await service.CreateOperatorAsync(new UpsertOperatorRequest("AL", "Alberto Bassi", null, null));
        await Assert.ThrowsAsync<ConflictException>(() => service.UpdateOperatorAsync(alberto.Id, new UpsertOperatorRequest("Ab", "Alberto Bassi", null, null)));

        // Keeping one's own code is no conflict.
        var renamed = await service.UpdateOperatorAsync(anna.Id, new UpsertOperatorRequest("ab", "Anna Bianchi Rossi", 22, "anna@example.com"));
        Assert.Equal(("ab", "Anna Bianchi Rossi", 22, "anna@example.com"), (renamed.Code, renamed.Name, renamed.Extension, renamed.Email));

        await Assert.ThrowsAsync<BusinessRuleException>(() => service.CreateOperatorAsync(new UpsertOperatorRequest("NE", "Negative", -1, null)));
        await Assert.ThrowsAsync<BusinessRuleException>(() => service.CreateOperatorAsync(new UpsertOperatorRequest("NN", " ", null, null)));
    }

    [Fact]
    public async Task An_operator_on_a_quote_is_not_deleted_and_the_delete_needs_every_store()
    {
        var service = Service();
        var seller = await service.CreateOperatorAsync(new UpsertOperatorRequest("S1", "Seller", null, null));
        var idle = await service.CreateOperatorAsync(new UpsertOperatorRequest("S2", "Idle", null, null));
        _db.Quotes.Add(new Quote { Client = TestDb.AddClient(_db), Number = 1, OperatorId = seller.Id });
        await _db.SaveChangesAsync();

        Assert.True((await service.GetOperatorsAsync()).Single(o => o.Id == seller.Id).InUse);
        await Assert.ThrowsAsync<ConflictException>(() => service.DeleteOperatorAsync(seller.Id));

        // A second store the request does not see could hold quotes naming the operator.
        _db.Stores.AddRange(new Store { Id = Store.DefaultId, Name = "Centre" }, new Store { Id = 2, Name = "Airport" });
        await _db.SaveChangesAsync();
        var narrow = await Assert.ThrowsAsync<BusinessRuleException>(() => service.DeleteOperatorAsync(idle.Id));
        Assert.Contains("covers every store", narrow.Message);

        await using var everywhere = TestDb.Create(FixedTenantContext.For(Tenant.DefaultId, [Store.DefaultId, 2], Store.DefaultId), _database, _admin);
        await Service(everywhere).DeleteOperatorAsync(idle.Id);
        Assert.Equal(["Seller"], await everywhere.Operators.Select(o => o.Name).ToListAsync());
    }

    // ---- client sources -----------------------------------------------------------------------

    [Fact]
    public async Task A_client_source_is_unique_and_kept_while_a_client_names_it()
    {
        var service = Service();
        var web = await service.CreateClientSourceAsync(new UpsertClientSourceRequest("Website"));
        var fair = await service.CreateClientSourceAsync(new UpsertClientSourceRequest("Trade fair"));
        await Assert.ThrowsAsync<ConflictException>(() => service.CreateClientSourceAsync(new UpsertClientSourceRequest(" website ")));
        await Assert.ThrowsAsync<BusinessRuleException>(() => service.CreateClientSourceAsync(new UpsertClientSourceRequest("")));

        var client = TestDb.AddClient(_db);
        client.SourceId = web.Id;
        await _db.SaveChangesAsync();

        Assert.Equal([("Trade fair", false), ("Website", true)], (await service.GetClientSourcesAsync()).Select(s => (s.Description, s.InUse)));
        await Assert.ThrowsAsync<ConflictException>(() => service.DeleteClientSourceAsync(web.Id));
        Assert.False((await service.UpdateClientSourceAsync(web.Id, new UpsertClientSourceRequest("Website", Active: false))).Active);

        await service.DeleteClientSourceAsync(fair.Id);
        Assert.Equal(["Website"], await _db.ClientSources.Select(s => s.Description).ToListAsync());
    }

    [Fact]
    public async Task Only_the_admin_manages_reference_data()
    {
        var sales = Service(user: new FakeCurrentUser(role: UserRole.Sales));

        await Assert.ThrowsAsync<ForbiddenException>(() => sales.GetInstallersAsync());
        await Assert.ThrowsAsync<ForbiddenException>(() => sales.CreateOperatorAsync(new UpsertOperatorRequest("X", "X", null, null)));
        await Assert.ThrowsAsync<ForbiddenException>(() => sales.DeleteClientSourceAsync(1));
    }

    // ---- what a record may be given ------------------------------------------------------------

    [Fact]
    public async Task A_client_keeps_a_deactivated_source_but_cannot_be_given_one()
    {
        var web = new ClientSource { Description = "Website", Active = false };
        var fair = new ClientSource { Description = "Trade fair", Active = false };
        _db.ClientSources.AddRange(web, fair);
        await _db.SaveChangesAsync();
        var clients = new ClientService(_db);

        await Assert.ThrowsAsync<BusinessRuleException>(() => clients.CreateAsync(ClientRequest("C1", "Mario Rossi", web.Id)));
        await Assert.ThrowsAsync<NotFoundException>(() => clients.CreateAsync(ClientRequest("C1", "Mario Rossi", 404)));

        var client = TestDb.AddClient(_db);
        client.SourceId = web.Id;
        await _db.SaveChangesAsync();

        var kept = await clients.UpdateAsync(client.Id, ClientRequest(client.Code, "Mario Rossi Jr", web.Id));
        Assert.Equal(("Mario Rossi Jr", web.Id), (kept.FullName, kept.SourceId));
        await Assert.ThrowsAsync<BusinessRuleException>(() => clients.UpdateAsync(client.Id, ClientRequest(client.Code, "Mario Rossi", fair.Id)));
    }

    [Fact]
    public async Task A_quote_keeps_a_deactivated_operator_but_cannot_be_given_one()
    {
        TestDb.SeedVatOptions(_db);
        TestDb.SeedBaseInstallationItems(_db);
        var product = TestDb.AddProduct(_db, TestDb.AddPriceList(_db), 1000m);
        var client = TestDb.AddClient(_db);
        var seller = new Operator { Code = "S1", Name = "Seller" };
        var gone = new Operator { Code = "S2", Name = "Gone", Active = false };
        _db.Operators.AddRange(seller, gone);
        await _db.SaveChangesAsync();
        var quotes = new QuoteService(_db, new QuoteNumberingService(_db), new QuotePricingService(_db), _admin);

        UpsertQuoteRequest Request(int? operatorId) => new(
            client.Id, operatorId, null, QuoteDepartmentCodes.Store, true, VatCodes.Standard22, 0m, null, null, null,
            [new QuoteProductInput(product.Id, ProductRole.ExternalUnit, 1)], [], [], []);

        var error = await Assert.ThrowsAsync<BusinessRuleException>(() => quotes.CreateAsync(Request(gone.Id)));
        Assert.Contains("Gone", error.Message);

        var quote = await quotes.CreateAsync(Request(seller.Id));
        _db.Operators.Single(o => o.Id == seller.Id).Active = false;
        await _db.SaveChangesAsync();

        var kept = await quotes.UpdateAsync(quote.Id, Request(seller.Id));
        Assert.Equal(seller.Id, kept.OperatorId);
        await Assert.ThrowsAsync<BusinessRuleException>(() => quotes.UpdateAsync(quote.Id, Request(gone.Id)));
    }

    [Fact]
    public async Task An_installation_keeps_a_deactivated_installer_but_cannot_be_given_one()
    {
        var aldo = new Installer { Name = "Aldo", Crew = 1 };
        var bruno = new Installer { Name = "Bruno", Crew = 1, Active = false };
        _db.Installers.AddRange(aldo, bruno);
        var quote = new Quote { Client = TestDb.AddClient(_db), Number = 1, CurrentStatus = QuoteStatusCodes.Confirmed };
        _db.Quotes.Add(quote);
        await _db.SaveChangesAsync();
        var installations = new InstallationService(_db, _admin, new RecordingCalendarNotifier());
        var date = DateTime.UtcNow.Date.AddDays(3);

        var refused = await Assert.ThrowsAsync<BusinessRuleException>(() => installations.CreateAsync(
            new UpsertScheduledInstallationRequest(quote.Id, date, DaySlotCodes.Morning, null, [aldo.Id, bruno.Id])));
        Assert.Contains("Bruno", refused.Message);
        await Assert.ThrowsAsync<NotFoundException>(() => installations.CreateAsync(
            new UpsertScheduledInstallationRequest(quote.Id, date, DaySlotCodes.Morning, null, [404])));

        var created = await installations.CreateAsync(new UpsertScheduledInstallationRequest(quote.Id, date, DaySlotCodes.Morning, null, [aldo.Id]));
        aldo.Active = false;
        await _db.SaveChangesAsync();

        // Moving the job keeps its crew, deactivated or not; adding a deactivated installer does not.
        var moved = await installations.UpdateAsync(created.Id,
            new UpsertScheduledInstallationRequest(quote.Id, date.AddDays(1), DaySlotCodes.Afternoon, null, [aldo.Id]));
        Assert.Equal([aldo.Id], moved.Installers.Select(i => i.Id));
        await Assert.ThrowsAsync<BusinessRuleException>(() => installations.UpdateAsync(created.Id,
            new UpsertScheduledInstallationRequest(quote.Id, date, DaySlotCodes.Morning, null, [aldo.Id, bruno.Id])));
    }

    [Fact]
    public async Task A_repair_visit_cannot_be_given_a_deactivated_installer()
    {
        var gone = new Installer { Name = "Gone", Active = false };
        var repair = new Repair { Client = TestDb.AddClient(_db), Description = "Noise", Type = RepairType.Repair };
        _db.AddRange(gone, repair);
        await _db.SaveChangesAsync();
        var repairs = new RepairService(_db, _admin);

        await Assert.ThrowsAsync<BusinessRuleException>(() =>
            repairs.AddScheduleEntryAsync(repair.Id, new AddRepairScheduleEntryRequest(gone.Id, DateTime.UtcNow, null)));
        var visit = await repairs.AddScheduleEntryAsync(repair.Id, new AddRepairScheduleEntryRequest(null, DateTime.UtcNow, "Anyone"));
        Assert.Null(visit.InstallerId);
    }
}

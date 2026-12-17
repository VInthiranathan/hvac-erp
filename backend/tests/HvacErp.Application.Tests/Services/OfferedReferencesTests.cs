using HvacErp.Application.Common;
using HvacErp.Application.Dtos;
using HvacErp.Application.Services;
using HvacErp.Application.Tests.Support;
using HvacErp.Domain.Entities;
using HvacErp.Domain.Enums;
using HvacErp.Infrastructure.Persistence;

namespace HvacErp.Application.Tests.Services;

/// <summary>
/// The server side of the pickers' rule: a retired installer, operator or client source stays on the
/// records that already name it, but a record cannot be newly given one — whoever calls the API.
/// </summary>
public class OfferedReferencesTests
{
    private readonly AppDbContext _db;
    private readonly FakeCurrentUser _admin = new("admin@example.com", "00000000-0000-0000-0000-00000000000a", UserRole.Admin);

    public OfferedReferencesTests()
    {
        _db = TestDb.Create(databaseName: $"offered-{Guid.NewGuid():N}", user: _admin);
    }

    private static UpsertClientRequest ClientRequest(string code, string name, int? sourceId) =>
        new(code, name, null, null, null, null, null, null, null, null, sourceId, null);

    [Fact]
    public async Task A_client_keeps_a_retired_source_but_cannot_be_given_one()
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
    public async Task A_quote_keeps_a_retired_operator_but_cannot_be_given_one()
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
    public async Task An_installation_keeps_a_retired_installer_but_cannot_be_given_one()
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

        // Moving the job keeps its crew, retired or not; adding a retired installer does not.
        var moved = await installations.UpdateAsync(created.Id,
            new UpsertScheduledInstallationRequest(quote.Id, date.AddDays(1), DaySlotCodes.Afternoon, null, [aldo.Id]));
        Assert.Equal([aldo.Id], moved.Installers.Select(i => i.Id));
        await Assert.ThrowsAsync<BusinessRuleException>(() => installations.UpdateAsync(created.Id,
            new UpsertScheduledInstallationRequest(quote.Id, date, DaySlotCodes.Morning, null, [aldo.Id, bruno.Id])));
    }

    [Fact]
    public async Task A_repair_visit_cannot_be_given_a_retired_installer()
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

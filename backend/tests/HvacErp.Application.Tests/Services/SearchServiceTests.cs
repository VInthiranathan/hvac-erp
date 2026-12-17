using HvacErp.Application.Common;
using HvacErp.Application.Services;
using HvacErp.Application.Tests.Support;
using HvacErp.Domain.Entities;
using HvacErp.Domain.Enums;
using HvacErp.Infrastructure.Persistence;

namespace HvacErp.Application.Tests.Services;

/// <summary>The toolbar search: what each kind matches on, its order, the limit and the store filter.</summary>
public class SearchServiceTests
{
    private readonly string _database = $"search-{Guid.NewGuid():N}";
    private readonly AppDbContext _db;
    private readonly Client _rossi;
    private readonly Client _bianchi;

    public SearchServiceTests()
    {
        _db = TestDb.Create(FixedTenantContext.For(1, 1), _database);
        _rossi = TestDb.AddClient(_db, "CP0001", "Mario Rossi");
        _rossi.Mobile = "333 1234567";
        _bianchi = TestDb.AddClient(_db, "CP0002", "Rossana Bianchi");
        _bianchi.TaxCode = "BNCRSN80A41F205X";
        TestDb.AddClient(_db, "ROSSI", "Verdi Impianti");
        _db.SaveChanges();
    }

    private SearchService Sut(AppDbContext? db = null) => new(db ?? _db);

    [Fact]
    public async Task Clients_match_name_code_phone_and_tax_code_the_exact_code_first()
    {
        var byName = await Sut().SearchAsync("ROSS", 5);
        Assert.Equal(["Rossana Bianchi", "Verdi Impianti", "Mario Rossi"], byName.Clients.Items.Select(c => c.FullName));

        Assert.Equal("Verdi Impianti", (await Sut().SearchAsync("rossi", 5)).Clients.Items[0].FullName);
        Assert.Equal(["Mario Rossi"], (await Sut().SearchAsync("1234567", 5)).Clients.Items.Select(c => c.FullName));
        Assert.Equal(["Rossana Bianchi"], (await Sut().SearchAsync("bncrsn", 5)).Clients.Items.Select(c => c.FullName));
        Assert.Equal("333 1234567", (await Sut().SearchAsync("1234567", 5)).Clients.Items[0].Phone);
    }

    [Fact]
    public async Task Each_kind_stops_at_the_limit_and_says_there_is_more()
    {
        var result = await Sut().SearchAsync("ross", 2);

        Assert.Equal(2, result.Clients.Items.Count);
        Assert.True(result.Clients.HasMore);
        Assert.False((await Sut().SearchAsync("ross", 3)).Clients.HasMore);
        Assert.Equal(3, (await Sut().SearchAsync("ross", 500)).Clients.Items.Count); // clamped to the maximum, not refused
    }

    [Fact]
    public async Task Quotes_match_their_number_version_and_revision()
    {
        _db.Quotes.AddRange(
            new Quote { ClientId = _rossi.Id, Number = 12, Version = 1, Revision = 0, CreatedAt = new DateTime(2026, 1, 1) },
            new Quote { ClientId = _rossi.Id, Number = 12, Version = 1, Revision = 1, CreatedAt = new DateTime(2026, 1, 2) },
            new Quote { ClientId = _rossi.Id, Number = 12, Version = 2, Revision = 0, CreatedAt = new DateTime(2026, 1, 3) },
            new Quote { ClientId = _rossi.Id, Number = 120, Version = 1, Revision = 0 });
        await _db.SaveChangesAsync();

        Assert.Equal([(2, 0), (1, 1), (1, 0)], (await Sut().SearchAsync("12", 5)).Quotes.Items.Select(q => (q.Version, q.Revision)));
        Assert.Equal([(1, 1), (1, 0)], (await Sut().SearchAsync("#12/1", 5)).Quotes.Items.Select(q => (q.Version, q.Revision)));
        Assert.Equal([(1, 1)], (await Sut().SearchAsync("12/1.1", 5)).Quotes.Items.Select(q => (q.Version, q.Revision)));
        Assert.Equal("Mario Rossi", (await Sut().SearchAsync("12/1.1", 5)).Quotes.Items[0].ClientName);
        Assert.Empty((await Sut().SearchAsync("rossi", 5)).Quotes.Items);
    }

    [Fact]
    public async Task Repairs_match_their_id_first_then_their_description_newest_first()
    {
        var old = new Repair { ClientId = _bianchi.Id, Description = "Leak on the outdoor unit", InsertedAt = new DateTime(2026, 1, 1) };
        var recent = new Repair { ClientId = _rossi.Id, Description = "Outdoor unit noisy", InsertedAt = new DateTime(2026, 6, 1) };
        var other = new Repair { ClientId = _rossi.Id, Description = "Remote " + new string('x', 300), Type = RepairType.Revision };
        _db.Repairs.AddRange(old, recent, other);
        await _db.SaveChangesAsync();

        var byText = await Sut().SearchAsync("OUTDOOR", 5);
        Assert.Equal([recent.Id, old.Id], byText.Repairs.Items.Select(r => r.Id));
        Assert.Equal("Mario Rossi", byText.Repairs.Items[0].ClientName);

        var byId = await Sut().SearchAsync(other.Id.ToString(), 5);
        Assert.Equal(other.Id, byId.Repairs.Items[0].Id);
        Assert.Equal(RepairType.Revision, byId.Repairs.Items[0].Type);
        Assert.EndsWith("…", byId.Repairs.Items[0].Description);
        Assert.True(byId.Repairs.Items[0].Description.Length <= 161);
    }

    [Fact]
    public async Task A_one_character_term_finds_only_numbers_and_an_empty_one_nothing()
    {
        var repair = new Repair { ClientId = _rossi.Id, Description = "a" };
        _db.Repairs.Add(repair);
        await _db.SaveChangesAsync();

        var single = await Sut().SearchAsync("r", 5);
        Assert.Empty(single.Clients.Items);
        Assert.Empty(single.Repairs.Items);

        var digit = await Sut().SearchAsync(repair.Id.ToString(), 5);
        Assert.Equal([repair.Id], digit.Repairs.Items.Select(r => r.Id));

        foreach (var blank in new[] { null, "", "   " })
        {
            var none = await Sut().SearchAsync(blank, 5);
            Assert.Empty(none.Clients.Items.Concat<object>(none.Quotes.Items).Concat(none.Repairs.Items));
        }
    }

    [Fact]
    public async Task Another_store_does_not_see_the_quotes_and_repairs_of_this_one()
    {
        _db.Quotes.Add(new Quote { ClientId = _rossi.Id, Number = 7 });
        _db.Repairs.Add(new Repair { ClientId = _rossi.Id, Description = "Store one only" });
        await _db.SaveChangesAsync();

        var otherStore = TestDb.Create(FixedTenantContext.For(1, 2), _database);
        var result = await Sut(otherStore).SearchAsync("7", 5);
        Assert.Empty(result.Quotes.Items);
        Assert.Empty((await Sut(otherStore).SearchAsync("store one", 5)).Repairs.Items);
        Assert.Equal(2, (await Sut(otherStore).SearchAsync("cp000", 5)).Clients.Items.Count); // clients belong to the company

        var otherCompany = TestDb.Create(FixedTenantContext.For(2, 3), _database);
        Assert.Empty((await Sut(otherCompany).SearchAsync("ross", 5)).Clients.Items);
    }
}

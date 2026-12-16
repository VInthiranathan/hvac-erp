using HvacErp.Application.Services;
using HvacErp.Application.Tests.Support;
using HvacErp.Domain.Entities;
using HvacErp.Domain.Enums;
using HvacErp.Infrastructure.Persistence;

namespace HvacErp.Application.Tests.Services;

public class QuoteNumberingServiceTests
{
    private readonly AppDbContext _db = TestDb.Create();
    private readonly QuoteNumberingService _sut;
    private readonly Product _unitA;
    private readonly Product _unitB;

    public QuoteNumberingServiceTests()
    {
        var list = TestDb.AddPriceList(_db);
        _unitA = TestDb.AddProduct(_db, list, 1000m);
        _unitB = TestDb.AddProduct(_db, list, 1200m);
        _db.SaveChanges();
        _sut = TestDb.Numbering(_db);
    }

    private Quote Saved(Client client, int number, int version, int revision, Product external, int? parentId = null)
    {
        var quote = NewQuote(client, external);
        quote.Number = number;
        quote.Version = version;
        quote.Revision = revision;
        quote.ParentQuoteId = parentId;
        _db.Quotes.Add(quote);
        _db.SaveChanges();
        return quote;
    }

    private Store AddStore(int lastQuoteNumber)
    {
        var store = new Store { Id = Store.DefaultId, TenantId = Tenant.DefaultId, Name = "Centre", LastQuoteNumber = lastQuoteNumber };
        _db.Stores.Add(store);
        _db.SaveChanges();
        return store;
    }

    private static Quote NewQuote(Client client, Product? external)
    {
        var quote = new Quote { ClientId = client.Id };
        if (external is not null)
        {
            quote.Products.Add(new QuoteProduct { ProductId = external.Id, Role = ProductRole.ExternalUnit });
        }
        return quote;
    }

    [Fact]
    public async Task The_quote_is_saved_in_the_store_being_worked_in()
    {
        var client = TestDb.AddClient(_db);
        _db.SaveChanges();
        var quote = NewQuote(client, _unitA);

        await _sut.AddNumberedAsync(quote);

        Assert.True(quote.Id > 0);
        Assert.Equal(Store.DefaultId, quote.StoreId);
        Assert.Single(_db.Quotes);
    }

    [Fact]
    public async Task A_deleted_quotes_number_is_never_handed_out_again()
    {
        var store = AddStore(lastQuoteNumber: 0);
        var first = TestDb.AddClient(_db, "CP0001", "First");
        var second = TestDb.AddClient(_db, "CP0002", "Second");
        _db.SaveChanges();
        var deleted = NewQuote(first, _unitA);
        await _sut.AddNumberedAsync(deleted);
        Assert.Equal(1, deleted.Number);

        _db.Quotes.Remove(deleted);
        _db.SaveChanges();
        var quote = NewQuote(second, _unitA);
        await _sut.AddNumberedAsync(quote);

        Assert.Equal((2, 1, 0), (quote.Number, quote.Version, quote.Revision));
        Assert.Equal(2, store.LastQuoteNumber);
    }

    [Fact]
    public async Task The_next_number_follows_whichever_is_higher_the_counter_or_the_quotes_on_file()
    {
        var store = AddStore(lastQuoteNumber: 10);
        var other = TestDb.AddClient(_db, "CP0001", "Other");
        var client = TestDb.AddClient(_db, "CP0002", "New");
        var later = TestDb.AddClient(_db, "CP0003", "Later");
        _db.SaveChanges();
        Saved(other, 7, 1, 0, _unitA);

        var quote = NewQuote(client, _unitA);
        await _sut.AddNumberedAsync(quote);
        Assert.Equal(11, quote.Number); // the counter is ahead (quotes 8–10 were deleted)

        Saved(other, 30, 1, 0, _unitB); // inserted without the counter, e.g. by an import
        var next = NewQuote(later, _unitA);
        await _sut.AddNumberedAsync(next);
        Assert.Equal(31, next.Number);
        Assert.Equal(31, store.LastQuoteNumber);
    }

    [Fact]
    public async Task First_quote_in_an_empty_database_is_number_1_version_1_revision_0()
    {
        var client = TestDb.AddClient(_db);
        _db.SaveChanges();
        var quote = NewQuote(client, _unitA);

        await _sut.AddNumberedAsync(quote);

        Assert.Equal((1, 1, 0), (quote.Number, quote.Version, quote.Revision));
        Assert.Null(quote.ParentQuoteId);
    }

    [Fact]
    public async Task New_client_allocates_the_next_unused_number()
    {
        var other = TestDb.AddClient(_db, "CP0001", "Other");
        var client = TestDb.AddClient(_db, "CP0002", "New");
        _db.SaveChanges();
        Saved(other, 7, 1, 0, _unitA);
        Saved(other, 3, 1, 0, _unitB);

        var quote = NewQuote(client, _unitA);
        await _sut.AddNumberedAsync(quote);

        Assert.Equal((8, 1, 0), (quote.Number, quote.Version, quote.Revision));
    }

    [Fact]
    public async Task Same_client_and_same_external_unit_bumps_the_revision()
    {
        var client = TestDb.AddClient(_db);
        _db.SaveChanges();
        var original = Saved(client, 5, 1, 0, _unitA);
        Saved(client, 5, 1, 1, _unitA, original.Id);

        var quote = NewQuote(client, _unitA);
        await _sut.AddNumberedAsync(quote);

        Assert.Equal((5, 1, 2), (quote.Number, quote.Version, quote.Revision));
        Assert.Equal(original.Id, quote.ParentQuoteId);
    }

    [Fact]
    public async Task Same_client_with_a_different_external_unit_bumps_the_version()
    {
        var client = TestDb.AddClient(_db);
        _db.SaveChanges();
        var original = Saved(client, 5, 1, 0, _unitA);
        Saved(client, 5, 1, 1, _unitA, original.Id);

        var quote = NewQuote(client, _unitB);
        await _sut.AddNumberedAsync(quote);

        Assert.Equal((5, 2, 0), (quote.Number, quote.Version, quote.Revision));
        Assert.NotNull(quote.ParentQuoteId);
    }

    [Fact]
    public async Task Explicit_parent_quote_is_preserved()
    {
        var client = TestDb.AddClient(_db);
        _db.SaveChanges();
        var first = Saved(client, 2, 1, 0, _unitA);
        var second = Saved(client, 2, 2, 0, _unitB, first.Id);

        var quote = NewQuote(client, _unitA);
        quote.ParentQuoteId = second.Id;
        await _sut.AddNumberedAsync(quote);

        Assert.Equal(second.Id, quote.ParentQuoteId);
    }
}

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using HvacErp.Application.Common;
using HvacErp.Application.Tests.Support;
using HvacErp.Domain.Entities;
using HvacErp.Domain.Enums;
using HvacErp.Infrastructure.Persistence;
using HvacErp.Infrastructure.Persistence.Seed;

namespace HvacErp.Application.Tests.Infrastructure;

// The only values interpolated into SQL in this file are the test's own constants and ids.
#pragma warning disable EF1002

/// <summary>
/// Quote numbering with several users at once, on a real Postgres (the in-memory provider has no
/// transactions or row locks): quotes created at the same moment never collide on a number, version
/// or revision, each store keeps its own series, and holding one store's numbering holds up nothing
/// else. Runs only when <c>POSTGRES_TEST_CONNECTION</c> is set.
/// </summary>
public class QuoteNumberingPostgresTests
{
    private const int Callers = 12;
    private const int SecondStoreId = 2;
    private static readonly string? Server = Environment.GetEnvironmentVariable("POSTGRES_TEST_CONNECTION");
    private static readonly ITenantContext BothStores = FixedTenantContext.For(Tenant.DefaultId, [Store.DefaultId, SecondStoreId]);

    private static AppDbContext Open(string database, ITenantContext? tenant = null) =>
        new(new DbContextOptionsBuilder<AppDbContext>()
            .UseNpgsql($"{Server};Database={database}")
            .UseSnakeCaseNamingConvention()
            .Options, tenant ?? BothStores);

    [Fact]
    public async Task Quotes_for_new_clients_created_at_once_get_consecutive_numbers_per_store()
    {
        if (Server is null) return;

        var database = await CreateDatabaseAsync();
        try
        {
            var (unitA, _) = await ProductsAsync(database);
            var clients = await ClientIdsAsync(database);

            // Every caller its own connection; all released together so they meet at the lock.
            var go = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            var firstStore = clients.Select(c => CreateAsync(database, c, unitA, Store.DefaultId, go.Task));
            var secondStore = clients.Take(4).Select(c => CreateAsync(database, c, unitA, SecondStoreId, go.Task));
            var running = firstStore.Concat(secondStore).ToList();
            go.SetResult();
            var quotes = await Task.WhenAll(running);

            Assert.Equal(Enumerable.Range(1, Callers), quotes.Where(q => q.StoreId == Store.DefaultId).Select(q => q.Number).Order());
            Assert.Equal(Enumerable.Range(1, 4), quotes.Where(q => q.StoreId == SecondStoreId).Select(q => q.Number).Order());
            Assert.All(quotes, q => Assert.Equal((1, 0), (q.Version, q.Revision)));

            await using var check = Open(database);
            Assert.Equal(Callers, await LastNumberAsync(check, Store.DefaultId));
            Assert.Equal(4, await LastNumberAsync(check, SecondStoreId));
        }
        finally
        {
            await DropAsync(database);
        }
    }

    [Fact]
    public async Task Revisions_of_one_client_created_at_once_are_consecutive()
    {
        if (Server is null) return;

        var database = await CreateDatabaseAsync();
        try
        {
            var (unitA, unitB) = await ProductsAsync(database);
            var client = (await ClientIdsAsync(database))[0];
            var original = await CreateAsync(database, client, unitA, Store.DefaultId, Task.CompletedTask);

            var go = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            var running = Enumerable.Range(0, Callers)
                .Select(i => CreateAsync(database, client, i < Callers - 2 ? unitA : unitB, Store.DefaultId, go.Task))
                .ToList();
            go.SetResult();
            var quotes = await Task.WhenAll(running);

            // Same outdoor unit: the original's number and version, revisions 1…n. The other unit: the
            // first such quote opens version 2, the second is its revision.
            Assert.All(quotes, q => Assert.Equal(original.Number, q.Number));
            Assert.Equal(Enumerable.Range(1, Callers - 2), quotes.Where(q => q.Version == 1).Select(q => q.Revision).Order());
            Assert.Equal([(2, 0), (2, 1)], quotes.Where(q => q.Version != 1).Select(q => (q.Version, q.Revision)).Order());
            Assert.All(quotes, q => Assert.Equal(original.Id, q.ParentQuoteId));
        }
        finally
        {
            await DropAsync(database);
        }
    }

    [Fact]
    public async Task A_held_numbering_holds_up_its_own_store_only()
    {
        if (Server is null) return;

        var database = await CreateDatabaseAsync();
        try
        {
            var client = (await ClientIdsAsync(database))[0];
            await using var first = Open(database);
            await using var second = Open(database);
            await using var otherStore = Open(database);
            await using var writer = Open(database);

            await using var held = await new QuoteNumberSeries(first).LockAsync(Store.DefaultId);
            Assert.Equal(1, await held.TakeNextNumberAsync());

            var waiting = new QuoteNumberSeries(second).LockAsync(Store.DefaultId);
            await using (var elsewhere = await new QuoteNumberSeries(otherStore).LockAsync(SecondStoreId)
                             .WaitAsync(TimeSpan.FromSeconds(10)))
            {
                Assert.Equal(1, await elsewhere.TakeNextNumberAsync());
            }

            // A row inserted into the store checks its foreign key to it (KEY SHARE): not blocked.
            await writer.Database.ExecuteSqlRawAsync($"""
                INSERT INTO repairs (tenant_id, store_id, type, status, client_id, description, urgent, predisposed,
                    all_inclusive, unit_count, split_count, rounding, inserted_at)
                VALUES (1, {Store.DefaultId}, 'Repair', 'New', {client}, 'Leak', false, false, false, 1, 1, 0, now())
                """).WaitAsync(TimeSpan.FromSeconds(10));

            await Task.Delay(500);
            Assert.False(waiting.IsCompleted);

            await held.CompleteAsync();
            await using var next = await waiting.WaitAsync(TimeSpan.FromSeconds(10));
            Assert.Equal(2, await next.TakeNextNumberAsync());
        }
        finally
        {
            await DropAsync(database);
        }
    }

    [Fact]
    public async Task The_migration_starts_each_counter_at_the_highest_number_on_file()
    {
        if (Server is null) return;

        var database = $"hvac_erp_numbering_{Guid.NewGuid():N}";
        await using var db = Open(database);
        try
        {
            var migrator = db.GetService<IMigrator>();
            await migrator.MigrateAsync("20261216105936_TenantSettings");
            await db.Database.ExecuteSqlRawAsync($"""
                INSERT INTO stores (id, tenant_id, name, is_active, created_at) VALUES ({SecondStoreId}, 1, 'North', true, now());
                INSERT INTO clients (tenant_id, code, full_name) VALUES (1, 'C1', 'Client');
                INSERT INTO quotes (tenant_id, store_id, number, version, revision, client_id, department, created_at, predisposed, vat,
                    manual_discount, machines_price, installation_price, rounding, final_price, current_status)
                SELECT 1, 1, n, 1, 0, c.id, 'Store', now(), false, 'Standard22', 0, 0, 0, 0, 0, 'Draft'
                FROM clients c, generate_series(3, 7) AS n;
                """);

            await migrator.MigrateAsync();

            Assert.Equal(7, await LastNumberAsync(db, Store.DefaultId));
            Assert.Equal(0, await LastNumberAsync(db, SecondStoreId));

            await migrator.MigrateAsync("20261216105936_TenantSettings");
            Assert.Equal(0, await db.Database.SqlQuery<int>($"""
                SELECT count(*)::int AS "Value" FROM information_schema.columns
                WHERE table_name = 'stores' AND column_name = 'last_quote_number'
                """).SingleAsync());
        }
        finally
        {
            await db.Database.EnsureDeletedAsync();
        }
    }

    /// <summary>A new quote for <paramref name="clientId"/> in <paramref name="storeId"/>, numbered and saved once <paramref name="start"/> completes.</summary>
    private static async Task<Quote> CreateAsync(string database, int clientId, int externalUnitId, int storeId, Task start)
    {
        await using var db = Open(database, FixedTenantContext.For(Tenant.DefaultId, [Store.DefaultId, SecondStoreId], storeId));
        await db.Database.OpenConnectionAsync();
        var quote = new Quote { ClientId = clientId, StoreId = storeId };
        quote.Products.Add(new QuoteProduct { ProductId = externalUnitId, Role = ProductRole.ExternalUnit });

        await start;
        await TestDb.Numbering(db).AddNumberedAsync(quote);
        return quote;
    }

    private static async Task<int> LastNumberAsync(AppDbContext db, int storeId) =>
        await db.Database.SqlQuery<int>($"SELECT last_quote_number AS \"Value\" FROM stores WHERE id = {storeId}").SingleAsync();

    private static async Task<(int UnitA, int UnitB)> ProductsAsync(string database)
    {
        await using var db = Open(database);
        var ids = await db.Products.OrderBy(p => p.Id).Select(p => p.Id).Take(2).ToListAsync();
        return (ids[0], ids[1]);
    }

    private static async Task<List<int>> ClientIdsAsync(string database)
    {
        await using var db = Open(database);
        return await db.Clients.OrderBy(c => c.Id).Select(c => c.Id).ToListAsync();
    }

    /// <summary>A migrated, seeded database with a second store and <see cref="Callers"/> clients with no quote yet.</summary>
    private static async Task<string> CreateDatabaseAsync()
    {
        var database = $"hvac_erp_numbering_{Guid.NewGuid():N}";
        await using var db = Open(database, TestDb.DefaultTenant);
        await db.Database.MigrateAsync();
        await DevDataSeeder.SeedAsync(db);
        await db.Database.ExecuteSqlRawAsync($"""
            INSERT INTO stores (id, tenant_id, name, is_active, created_at) VALUES ({SecondStoreId}, 1, 'North', true, now());
            INSERT INTO clients (tenant_id, code, full_name)
            SELECT 1, 'NUM' || n, 'Numbering client ' || n FROM generate_series(1, {Callers}) AS n;
            """);
        return database;
    }

    private static async Task DropAsync(string database)
    {
        await using var db = Open(database);
        await db.Database.EnsureDeletedAsync();
    }
}

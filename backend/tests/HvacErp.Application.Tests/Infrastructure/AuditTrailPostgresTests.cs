using System.Data.Common;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.Options;
using HvacErp.Application.Common;
using HvacErp.Application.Tests.Support;
using HvacErp.Domain.Entities;
using HvacErp.Domain.Enums;
using HvacErp.Infrastructure.Auth;
using HvacErp.Infrastructure.Persistence;

namespace HvacErp.Application.Tests.Infrastructure;

/// <summary>
/// The audit trail on a real Postgres, where it runs in a transaction: a change and its entry are
/// stored together or not at all, inside the caller's transaction as well as on their own, and the
/// table refuses to change or lose a row. Runs only when <c>POSTGRES_TEST_CONNECTION</c> is set.
/// </summary>
public class AuditTrailPostgresTests
{
    private static readonly string? Server = Environment.GetEnvironmentVariable("POSTGRES_TEST_CONNECTION");
    private static readonly FakeCurrentUser Anna = new("anna@example.com", "00000000-0000-0000-0000-00000000000a", UserRole.Admin);

    private static AppDbContext Open(string database, params IInterceptor[] more) =>
        new(new DbContextOptionsBuilder<AppDbContext>()
            .UseNpgsql($"{Server};Database={database}")
            .UseSnakeCaseNamingConvention()
            .AddInterceptors([.. more, TestDb.Audit])
            .Options, TestDb.DefaultTenant, Anna);

    private static async Task<string> CreateDatabaseAsync()
    {
        var database = $"hvac_erp_audit_{Guid.NewGuid():N}";
        await using var db = Open(database);
        await db.Database.MigrateAsync();
        return database;
    }

    private static async Task DropAsync(string database)
    {
        await using var db = Open(database);
        await db.Database.EnsureDeletedAsync();
    }

    [Fact]
    public async Task A_new_row_and_its_entry_are_stored_together_with_the_key_the_database_gave()
    {
        if (Server is null) return;

        var database = await CreateDatabaseAsync();
        try
        {
            int clientId;
            await using (var db = Open(database))
            {
                var client = new Client { Code = "C1", FullName = "Mario Rossi" };
                db.Clients.Add(client);
                await db.SaveChangesAsync();
                clientId = client.Id;
                Assert.Null(db.Database.CurrentTransaction);
            }

            await using var check = Open(database);
            var entry = await check.AuditEntries.SingleAsync();
            Assert.Equal((AuditAction.Created, "Client", clientId.ToString(), "anna@example.com"),
                (entry.Action, entry.EntityType, entry.EntityId, entry.UserName));
            Assert.Contains("\"code\"", entry.Changes);
            Assert.DoesNotContain("Mario", entry.Changes);
        }
        finally
        {
            await DropAsync(database);
        }
    }

    [Fact]
    public async Task When_the_entry_cannot_be_written_the_change_is_rolled_back()
    {
        if (Server is null) return;

        var database = await CreateDatabaseAsync();
        try
        {
            await using (var db = Open(database))
            {
                await db.Database.ExecuteSqlRawAsync("""
                    CREATE FUNCTION fail_insert() RETURNS trigger LANGUAGE plpgsql AS $$ BEGIN RAISE EXCEPTION 'audit store down'; END $$;
                    CREATE TRIGGER audit_down BEFORE INSERT ON audit_entries FOR EACH ROW EXECUTE FUNCTION fail_insert();
                    """);
                db.Clients.Add(new Client { Code = "C1", FullName = "Mario Rossi" });
                await Assert.ThrowsAnyAsync<DbUpdateException>(() => db.SaveChangesAsync());
                Assert.Null(db.Database.CurrentTransaction);
            }

            await using var check = Open(database);
            Assert.Equal(0, await check.Clients.CountAsync());
        }
        finally
        {
            await DropAsync(database);
        }
    }

    [Fact]
    public async Task When_the_change_fails_no_entry_is_written()
    {
        if (Server is null) return;

        var database = await CreateDatabaseAsync();
        try
        {
            await using (var setup = Open(database))
            {
                setup.Clients.Add(new Client { Code = "C1", FullName = "Mario Rossi" });
                await setup.SaveChangesAsync();
            }

            await using (var db = Open(database))
            {
                db.Clients.Add(new Client { Code = "C1", FullName = "Someone else" }); // the code is taken
                await Assert.ThrowsAsync<DbUpdateException>(() => db.SaveChangesAsync());
                Assert.Null(db.Database.CurrentTransaction);

                // The context is usable afterwards and the next save is audited normally.
                db.ChangeTracker.Clear();
                db.Clients.Add(new Client { Code = "C2", FullName = "Luigi Verdi" });
                await db.SaveChangesAsync();
            }

            await using var check = Open(database);
            Assert.Equal(2, await check.AuditEntries.CountAsync());
        }
        finally
        {
            await DropAsync(database);
        }
    }

    [Fact]
    public async Task Inside_the_callers_transaction_the_entries_follow_its_commit_or_rollback()
    {
        if (Server is null) return;

        var database = await CreateDatabaseAsync();
        try
        {
            await using (var db = Open(database))
            {
                await using (var rolledBack = await db.BeginExclusiveAsync(ExclusiveScope.QuoteNumbers, 1))
                {
                    db.Clients.Add(new Client { Code = "C1", FullName = "Mario Rossi" });
                    await db.SaveChangesAsync();
                    Assert.NotNull(db.Database.CurrentTransaction); // still the caller's
                }

                db.ChangeTracker.Clear();
                await using var committed = await db.BeginExclusiveAsync(ExclusiveScope.QuoteNumbers, 1);
                db.Clients.Add(new Client { Code = "C2", FullName = "Luigi Verdi" });
                await db.SaveChangesAsync();
                await committed.CommitAsync();
            }

            await using var check = Open(database);
            Assert.Equal(["C2"], await check.Clients.Select(c => c.Code).ToListAsync());
            var entry = await check.AuditEntries.SingleAsync();
            Assert.Equal((await check.Clients.Select(c => c.Id).SingleAsync()).ToString(), entry.EntityId);
        }
        finally
        {
            await DropAsync(database);
        }
    }

    [Fact]
    public async Task The_table_refuses_to_change_or_delete_an_entry()
    {
        if (Server is null) return;

        var database = await CreateDatabaseAsync();
        try
        {
            await using var db = Open(database);
            db.Installers.Add(new Installer { Name = "Zeno" });
            await db.SaveChangesAsync();

            var update = await Assert.ThrowsAnyAsync<Exception>(() => db.Database.ExecuteSqlRawAsync("UPDATE audit_entries SET user_name = 'someone else'"));
            Assert.Contains("append-only", update.Message);
            var delete = await Assert.ThrowsAnyAsync<Exception>(() => db.Database.ExecuteSqlRawAsync("DELETE FROM audit_entries"));
            Assert.Contains("append-only", delete.Message);
            Assert.Equal("anna@example.com", await db.AuditEntries.Select(e => e.UserName).SingleAsync());
        }
        finally
        {
            await DropAsync(database);
        }
    }

    [Fact]
    public async Task The_viewers_filters_sorts_and_search_run_in_sql()
    {
        if (Server is null) return;

        var database = await CreateDatabaseAsync();
        try
        {
            await using var db = Open(database);
            var item = new ServiceItem { Code = "LABOUR", Name = "Labour", Price = 40m };
            db.ServiceItems.Add(item);
            await db.SaveChangesAsync();
            item.Price = 45m;
            await db.SaveChangesAsync();
            db.ServiceItems.Remove(item);
            await db.SaveChangesAsync();

            var sut = new HvacErp.Application.Services.AuditService(db, Anna);
            var all = await sut.ListAsync(new() { EntityType = nameof(ServiceItem), EntityId = item.Id.ToString() });
            Assert.Equal([AuditAction.Deleted, AuditAction.Updated, AuditAction.Created], all.Items.Select(e => e.Action));
            Assert.Equal((40m, 45m), (all.Items[1].Changes.Single().Old!.Value.GetDecimal(), all.Items[1].Changes.Single().New!.Value.GetDecimal()));

            Assert.Equal(1, (await sut.ListAsync(new() { Action = AuditAction.Updated })).Total);
            Assert.Equal(3, (await sut.ListAsync(new() { Search = "ANNA", UserId = Guid.Parse(Anna.Id!) })).Total);
            Assert.Equal(3, (await sut.ListAsync(new() { From = DateTimeOffset.UtcNow.AddMinutes(-5), To = DateTimeOffset.UtcNow.AddMinutes(5) })).Total);
            foreach (var sort in new[] { "at", "entityType:desc", "user" })
            {
                Assert.Equal(3, (await sut.ListAsync(new() { Sort = sort })).Items.Count);
            }
        }
        finally
        {
            await DropAsync(database);
        }
    }

    [Fact]
    public async Task An_access_change_saved_in_a_transaction_clears_the_cache_again_when_it_commits()
    {
        if (Server is null) return;

        var database = await CreateDatabaseAsync();
        try
        {
            var cache = new AccessCache(Options.Create(new AccessCacheOptions { AccessCacheSeconds = 60 }), TimeProvider.System);
            var key = new AccessKey(Guid.NewGuid(), null, null);
            // The audit trail wraps the save in a transaction: the new store is committed only after
            // the entry is written. A sign-in resolved just before the commit still reads the old rows...
            var resolvedBeforeCommit = new BeforeCommit(() => cache.Set(cache.Generation, key, ResolvedAccess.NoTenant(key.UserId, false)));
            await using var db = Open(database, resolvedBeforeCommit, new AccessChangeInterceptor(cache));

            db.Stores.Add(new Store { Name = "Second shop" });
            await db.SaveChangesAsync();

            // ...and its answer must not outlive the commit.
            Assert.True(resolvedBeforeCommit.Ran);
            Assert.False(cache.TryGet(key, out _));
        }
        finally
        {
            await DropAsync(database);
        }
    }

    /// <summary>Runs an action just before a transaction commits.</summary>
    private sealed class BeforeCommit(Action action) : DbTransactionInterceptor
    {
        public bool Ran { get; private set; }

        public override ValueTask<InterceptionResult> TransactionCommittingAsync(
            DbTransaction transaction, TransactionEventData eventData,
            InterceptionResult result, CancellationToken cancellationToken = default)
        {
            action();
            Ran = true;
            return ValueTask.FromResult(result);
        }
    }
}

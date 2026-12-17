using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using HvacErp.Application.Common;
using HvacErp.Application.Tests.Support;
using HvacErp.Domain.Entities;
using HvacErp.Domain.Enums;
using HvacErp.Infrastructure.Persistence;
using HvacErp.Infrastructure.Persistence.Seed;

namespace HvacErp.Application.Tests.Infrastructure;

/// <summary>
/// The audit log on a real Postgres: entries land in the <c>jsonb</c> column with the change, in one
/// transaction — and inside a caller's transaction they roll back with it. Runs only when
/// <c>POSTGRES_TEST_CONNECTION</c> is set.
/// </summary>
public class AuditTrailPostgresTests
{
    private static readonly string? Server = Environment.GetEnvironmentVariable("POSTGRES_TEST_CONNECTION");
    private static readonly FakeCurrentUser Admin = new("admin@example.com", "user-admin", UserRole.Admin);

    private static AppDbContext Open(string database, ICurrentUser? user = null) =>
        new(new DbContextOptionsBuilder<AppDbContext>()
            .UseNpgsql($"{Server};Database={database}")
            .UseSnakeCaseNamingConvention()
            .Options, TestDb.DefaultTenant, user);

    [Fact]
    public async Task A_change_and_its_entry_commit_together_and_roll_back_together()
    {
        if (Server is null) return;

        var database = $"hvac_erp_audit_{Guid.NewGuid():N}";
        await using (var setup = Open(database))
        {
            await setup.Database.MigrateAsync();
            await DevDataSeeder.SeedAsync(setup);
        }

        try
        {
            // A plain save: the change and its entry, with the values in jsonb.
            await using (var db = Open(database, Admin))
            {
                var item = await db.ServiceItems.OrderBy(i => i.Id).FirstAsync();
                item.Price += 10m;
                await db.SaveChangesAsync();
            }
            await using (var db = Open(database))
            {
                var entry = await db.AuditEntries.SingleAsync();
                Assert.Equal((nameof(ServiceItem), AuditActions.Updated, "admin@example.com"), (entry.Entity, entry.Action, entry.UserName));
                var price = JsonDocument.Parse(entry.Changes).RootElement.GetProperty("Price");
                Assert.Equal(price.GetProperty("old").GetDecimal() + 10m, price.GetProperty("new").GetDecimal());

                // jsonb, so the log can be queried by column.
                var byColumn = await db.Database.SqlQueryRaw<int>(
                    "SELECT count(*)::int AS \"Value\" FROM audit_entries WHERE changes ? 'Price'").SingleAsync();
                Assert.Equal(1, byColumn);
            }

            // Inside a caller's transaction that never commits: neither the change nor its entry stays.
            int clientsBefore;
            await using (var db = Open(database))
            {
                clientsBefore = await db.Clients.CountAsync();
            }
            await using (var db = Open(database, Admin))
            {
                await using (await db.BeginExclusiveAsync(ExclusiveScope.QuoteNumbers, Store.DefaultId))
                {
                    db.Clients.Add(new Client { Code = "AUDIT-1", FullName = "Rolled back" });
                    await db.SaveChangesAsync();
                }
            }
            await using (var db = Open(database))
            {
                Assert.Equal(clientsBefore, await db.Clients.CountAsync());
                Assert.Equal(1, await db.AuditEntries.CountAsync());
            }
        }
        finally
        {
            await using var cleanup = Open(database);
            await cleanup.Database.EnsureDeletedAsync();
        }
    }
}

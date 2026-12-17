using Microsoft.EntityFrameworkCore;
using HvacErp.Application.Tests.Support;
using HvacErp.Infrastructure.Persistence;

namespace HvacErp.Application.Tests.Infrastructure;

/// <summary>
/// The <c>migrate</c> deploy step on a real server (<c>POSTGRES_TEST_CONNECTION</c>, as in CI): it
/// lists, applies, is a no-op the second time, and warns about migrations newer than the release.
/// </summary>
public class DatabaseMigratorPostgresTests
{
    private static readonly string? Server = Environment.GetEnvironmentVariable("POSTGRES_TEST_CONNECTION");

    private static AppDbContext Scratch(string database) => new(
        new DbContextOptionsBuilder<AppDbContext>()
            .UseNpgsql($"{Server};Database={database}")
            .UseSnakeCaseNamingConvention()
            .Options,
        TestDb.DefaultTenant);

    [Fact]
    public async Task Migrate_lists_then_applies_then_has_nothing_left()
    {
        if (Server is null) return;

        await using var db = Scratch($"hvac_erp_migrate_{Guid.NewGuid():N}");
        try
        {
            var all = db.Database.GetMigrations().ToList();

            var listed = await DatabaseMigrator.RunAsync(db, TextWriter.Null, listOnly: true);
            Assert.Equal(all, listed.Pending);
            Assert.False(listed.Migrated);

            var output = new StringWriter();
            var applied = await DatabaseMigrator.RunAsync(db, output, listOnly: false);
            Assert.True(applied.Migrated);
            Assert.Contains($"Applied {all.Count} migration(s); the database is at {all[^1]}.", output.ToString());

            var again = await DatabaseMigrator.RunAsync(db, TextWriter.Null, listOnly: false);
            Assert.Empty(again.Pending);
            Assert.False(again.Migrated);
            Assert.Equal(all, again.Applied);
        }
        finally
        {
            await db.Database.EnsureDeletedAsync();
        }
    }

    [Fact]
    public async Task A_database_newer_than_the_release_is_reported_not_touched()
    {
        if (Server is null) return;

        await using var db = Scratch($"hvac_erp_migrate_{Guid.NewGuid():N}");
        try
        {
            await db.Database.MigrateAsync();
            const string newer = "29991231000000_FromANewerRelease";
            await db.Database.ExecuteSqlAsync(
                $"INSERT INTO \"__EFMigrationsHistory\" (migration_id, product_version) VALUES ({newer}, '10.0.0')");

            var output = new StringWriter();
            var report = await DatabaseMigrator.RunAsync(db, output, listOnly: false);

            Assert.Equal([newer], report.Unknown);
            Assert.False(report.Migrated);
            Assert.Contains($"warning  the database has {newer}", output.ToString());
        }
        finally
        {
            await db.Database.EnsureDeletedAsync();
        }
    }
}

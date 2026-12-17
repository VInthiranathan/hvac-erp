using Microsoft.EntityFrameworkCore;

namespace HvacErp.Infrastructure.Persistence;

/// <summary>What <see cref="DatabaseMigrator"/> found and did.</summary>
/// <param name="Applied">Migrations the database had before the run.</param>
/// <param name="Pending">Migrations this release has and the database had not.</param>
/// <param name="Unknown">Migrations the database has and this release does not know (it is older than the database).</param>
/// <param name="Migrated">Whether the pending migrations were applied.</param>
public sealed record MigrationReport(
    IReadOnlyList<string> Applied, IReadOnlyList<string> Pending, IReadOnlyList<string> Unknown, bool Migrated);

/// <summary>
/// Brings the database up to this release's migrations: the <c>migrate</c> command of the API, run
/// as the host's pre-deploy step (Render: <c>dotnet HvacErp.Api.dll migrate</c>) so a failing
/// migration stops the deploy before the new release takes traffic. EF Core takes a database lock
/// while it migrates, so two deploys cannot apply the same migration twice.
/// </summary>
public static class DatabaseMigrator
{
    /// <summary>Longest a single migration statement may run (a backfill on a large table).</summary>
    public static readonly TimeSpan CommandTimeout = TimeSpan.FromMinutes(10);

    /// <summary>
    /// Lists what is applied and pending, then applies the pending migrations unless
    /// <paramref name="listOnly"/>. Writes a human-readable account to <paramref name="output"/>;
    /// throws when a migration fails, so the process exits non-zero and the deploy stops.
    /// </summary>
    public static async Task<MigrationReport> RunAsync(AppDbContext db, TextWriter output, bool listOnly, CancellationToken cancellationToken = default)
    {
        var known = db.Database.GetMigrations().ToList();
        var applied = (await db.Database.GetAppliedMigrationsAsync(cancellationToken)).ToList();
        var pending = known.Except(applied).ToList();
        var unknown = applied.Except(known).ToList();

        await output.WriteLineAsync($"Database: {applied.Count} migration(s) applied, {pending.Count} pending.");
        foreach (var name in pending)
        {
            await output.WriteLineAsync($"  pending  {name}");
        }
        foreach (var name in unknown)
        {
            // A rollback to an older release: its code must still work on the newer schema, which is
            // what the two-release rule for destructive changes guarantees (see ARCHITECTURE.md).
            await output.WriteLineAsync($"  warning  the database has {name}, which this release does not know");
        }

        if (listOnly || pending.Count == 0)
        {
            await output.WriteLineAsync(pending.Count == 0 ? "Nothing to apply." : "Listed only; nothing applied.");
            return new MigrationReport(applied, pending, unknown, Migrated: false);
        }

        db.Database.SetCommandTimeout(CommandTimeout);
        await db.Database.MigrateAsync(cancellationToken);
        await output.WriteLineAsync($"Applied {pending.Count} migration(s); the database is at {known[^1]}.");
        return new MigrationReport(applied, pending, unknown, Migrated: true);
    }
}

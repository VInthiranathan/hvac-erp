using Microsoft.EntityFrameworkCore;
using Npgsql;
using HvacErp.Application.Services;
using HvacErp.Application.Tests.Support;
using HvacErp.Domain.Entities;
using HvacErp.Infrastructure.Persistence;

namespace HvacErp.Application.Tests.Infrastructure;

/// <summary>
/// The toolbar search on a real Postgres: migration <c>GlobalSearchIndexes</c> enables <c>pg_trgm</c>
/// (in an <c>extensions</c> schema where there is one, as on Supabase), the queries translate, and the
/// planner can answer <c>lower(column) LIKE '%term%'</c> from the trigram indexes. Runs only when
/// <c>POSTGRES_TEST_CONNECTION</c> is set.
/// </summary>
public class SearchPostgresTests
{
    private static readonly string? Server = Environment.GetEnvironmentVariable("POSTGRES_TEST_CONNECTION");

    private static AppDbContext Open(string database) =>
        new(new DbContextOptionsBuilder<AppDbContext>()
            .UseNpgsql($"{Server};Database={database}")
            .UseSnakeCaseNamingConvention()
            .Options, TestDb.DefaultTenant);

    private static async Task<List<string>> ReadAsync(AppDbContext db, string sql)
    {
        var connection = (NpgsqlConnection)db.Database.GetDbConnection();
        await db.Database.OpenConnectionAsync();
        await using var command = new NpgsqlCommand(sql, connection);
        await using var reader = await command.ExecuteReaderAsync();
        var rows = new List<string>();
        while (await reader.ReadAsync())
        {
            rows.Add(reader.GetString(0));
        }
        return rows;
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Search_runs_on_trigram_indexes_with_or_without_an_extensions_schema(bool extensionsSchema)
    {
        if (Server is null) return;

        var database = $"hvac_erp_search_{Guid.NewGuid():N}";
        try
        {
            // Created empty, not migrated: the schema below has to exist before the migration runs.
            await using (var admin = new NpgsqlConnection(Server))
            {
                await admin.OpenAsync();
                await using var create = new NpgsqlCommand($"CREATE DATABASE {database}", admin);
                await create.ExecuteNonQueryAsync();
            }

            await using (var db = Open(database))
            {
                if (extensionsSchema)
                {
                    await db.Database.ExecuteSqlRawAsync("CREATE SCHEMA extensions");
                }
                await db.Database.MigrateAsync();

                var schema = await ReadAsync(db, "SELECT n.nspname::text FROM pg_extension e JOIN pg_namespace n ON n.oid = e.extnamespace WHERE e.extname = 'pg_trgm'");
                Assert.Equal([extensionsSchema ? "extensions" : "public"], schema);
                var indexes = await ReadAsync(db, "SELECT indexname::text FROM pg_indexes WHERE indexname LIKE '%_trgm' ORDER BY indexname");
                Assert.Equal(6, indexes.Count);

                var client = new Client { Code = "PG1", FullName = "Rossana Bianchi", Mobile = "333 7654321", TaxCode = "BNCRSN80A41F205X" };
                db.Clients.Add(client);
                db.Clients.Add(new Client { Code = "ROSSI", FullName = "Verdi Impianti" });
                db.Quotes.Add(new Quote { Client = client, Number = 42, Version = 1, Revision = 2 });
                db.Repairs.Add(new Repair { Client = client, Description = "Outdoor unit 50% noisier" });
                await db.SaveChangesAsync();
            }

            await using (var db = Open(database))
            {
                var sut = new SearchService(db);
                var byName = await sut.SearchAsync("ROSS", 5);
                Assert.Equal(["Rossana Bianchi", "Verdi Impianti"], byName.Clients.Items.Select(c => c.FullName));
                Assert.Equal("333 7654321", (await sut.SearchAsync("7654", 5)).Clients.Items.Single().Phone);
                Assert.Equal((42, 1, 2), (await sut.SearchAsync("42/1.2", 5)).Quotes.Items.Select(q => (q.Number, q.Version, q.Revision)).Single());
                Assert.Single((await sut.SearchAsync("50%", 5)).Repairs.Items);
                Assert.Empty((await sut.SearchAsync("5_%", 5)).Repairs.Items); // LIKE wildcards are matched literally

                await db.Database.OpenConnectionAsync(); // SET lasts for this session only
                await db.Database.ExecuteSqlRawAsync("ANALYZE clients; ANALYZE repairs");
                await db.Database.ExecuteSqlRawAsync("SET enable_seqscan = off");
                var clientPlan = string.Join("\n", await ReadAsync(db, "EXPLAIN SELECT id FROM clients WHERE lower(full_name) LIKE '%ross%' OR lower(tax_code) LIKE '%ross%'"));
                Assert.Contains("ix_clients_full_name_trgm", clientPlan);
                Assert.Contains("ix_clients_tax_code_trgm", clientPlan);
                var repairPlan = string.Join("\n", await ReadAsync(db, "EXPLAIN SELECT id FROM repairs WHERE lower(description) LIKE '%noisy%'"));
                Assert.Contains("ix_repairs_description_trgm", repairPlan);
            }
        }
        finally
        {
            await using var drop = Open(database);
            await drop.Database.EnsureDeletedAsync();
        }
    }
}

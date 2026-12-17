using Microsoft.EntityFrameworkCore;
using HvacErp.Application.Tests.Support;
using HvacErp.Infrastructure.Persistence;
using HvacErp.Infrastructure.Persistence.Import;

namespace HvacErp.Application.Tests.Infrastructure;

/// <summary>
/// The legacy importer on a real Postgres: the rows land in the tenant with the database's own
/// indexes and constraints, every file in one save, and a second run of the same files changes
/// nothing. Runs only when <c>POSTGRES_TEST_CONNECTION</c> is set.
/// </summary>
public class LegacyImportPostgresTests
{
    private static readonly string? Server = Environment.GetEnvironmentVariable("POSTGRES_TEST_CONNECTION");

    private static AppDbContext Open(string database) =>
        new(new DbContextOptionsBuilder<AppDbContext>()
            .UseNpgsql($"{Server};Database={database}")
            .UseSnakeCaseNamingConvention()
            .Options, TestDb.DefaultTenant);

    private static readonly ImportFile[] Files =
    [
        new(ImportKind.PriceLists, "lists.csv", "description;vat;markup;discount_tiers\nImported 2027;22;1,3;10|5\n"),
        new(ImportKind.Products, "units.csv", "price_list;brand;model;category;price\nImported 2027;Acme;OUT-9;Outdoor;1.099,00\nImported 2027;Acme;IN-9;Indoor;399\n"),
        new(ImportKind.Clients, "clients.csv", "code;full_name;city;source;referred_by\nIMP1;First Client;Milano;Fair;IMP2\nIMP2;Second Client;Roma;Fair;\n"),
    ];

    [Fact]
    public async Task Importing_writes_every_file_in_one_save_and_a_second_run_changes_nothing()
    {
        if (Server is null) return;

        var database = $"hvac_erp_import_{Guid.NewGuid():N}";
        try
        {
            await using (var setup = Open(database))
            {
                await setup.Database.MigrateAsync();
            }

            ImportReport first;
            await using (var db = Open(database))
            {
                first = await new LegacyImporter(db).RunAsync(Files, apply: true);
            }

            Assert.True(first.Applied, string.Join("; ", first.Files.SelectMany(f => f.Rejected).Select(r => $"{r.Line}: {r.Reason}")));
            Assert.Equal([1, 2, 2], first.Files.Select(f => f.Added));

            await using (var check = Open(database))
            {
                var clients = await check.Clients.Include(c => c.Source).Include(c => c.ReferredByClient).OrderBy(c => c.Code).ToListAsync();
                Assert.Equal(["IMP1", "IMP2"], clients.Select(c => c.Code));
                Assert.Equal("IMP2", clients[0].ReferredByClient?.Code);
                Assert.All(clients, c => Assert.Equal((1, "Fair"), (c.TenantId, c.Source!.Description)));
                Assert.Equal(1099m, (await check.Products.SingleAsync(p => p.Model == "OUT-9")).Price);
                Assert.Equal(2, await check.PriceListDiscountTiers.CountAsync());
            }

            await using (var again = Open(database))
            {
                var second = await new LegacyImporter(again).RunAsync(Files, apply: true);
                Assert.All(second.Files, f => Assert.Equal((0, 0), (f.Added, f.Updated)));
            }
        }
        finally
        {
            await using var drop = Open(database);
            await drop.Database.EnsureDeletedAsync();
        }
    }
}

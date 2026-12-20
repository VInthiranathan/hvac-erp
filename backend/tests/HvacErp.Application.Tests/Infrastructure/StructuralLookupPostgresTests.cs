using Microsoft.EntityFrameworkCore;
using HvacErp.Application.Dtos;
using HvacErp.Application.Services;
using HvacErp.Application.Tests.Support;
using HvacErp.Domain.Enums;
using HvacErp.Infrastructure.Persistence;

namespace HvacErp.Application.Tests.Infrastructure;

/// <summary>
/// The structural lookup editor on a real Postgres: every kind reads the rows the migrations seed through one
/// generic query, and an edit is stored. Runs only when <c>POSTGRES_TEST_CONNECTION</c> is set.
/// </summary>
public class StructuralLookupPostgresTests
{
    private static readonly string? Server = Environment.GetEnvironmentVariable("POSTGRES_TEST_CONNECTION");

    private static AppDbContext Open(string database) =>
        new(new DbContextOptionsBuilder<AppDbContext>()
            .UseNpgsql($"{Server};Database={database}")
            .UseSnakeCaseNamingConvention()
            .Options, TestDb.DefaultTenant);

    [Fact]
    public async Task Every_kind_lists_the_seeded_rows_and_an_edit_is_stored()
    {
        if (Server is null) return;

        var database = $"hvac_erp_lookups_{Guid.NewGuid():N}";
        await using var db = Open(database);
        try
        {
            await db.Database.MigrateAsync();
            var sut = new StructuralLookupService(db);

            foreach (var kind in sut.Kinds)
            {
                var rows = await sut.ListAsync(kind);
                Assert.NotEmpty(rows);
                Assert.All(StructuralLookupService.RequiredCodes[kind], code => Assert.Contains(rows, r => r.Code == code && r.Required));
            }

            await sut.UpdateAsync("repair-statuses", RepairStatusCodes.Urgent, new UpdateStructuralLookupRequest("Very urgent", null, "#B71C1C", 1, false));
            await using var reread = Open(database);
            var stored = await reread.RepairStatuses.AsNoTracking().SingleAsync(s => s.Code == RepairStatusCodes.Urgent);
            Assert.Equal(("Very urgent", "#B71C1C", false), (stored.Label, stored.Color, stored.Active));
        }
        finally
        {
            await db.Database.EnsureDeletedAsync();
        }
    }
}

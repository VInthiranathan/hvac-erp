using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using HvacErp.Application.Services;
using HvacErp.Application.Tests.Support;
using HvacErp.Domain.Enums;
using HvacErp.Infrastructure.Persistence;

namespace HvacErp.Application.Tests.Infrastructure;

/// <summary>
/// Migration <c>ReferenceDataActiveFlags</c> on a real Postgres: rows that exist before it, and rows
/// the previous release inserts after it (it does not know the column), are active; and the Admin's
/// lists, whose <c>inUse</c> is a sub-query per row under the tenant and store filters, translate.
/// Runs only when <c>POSTGRES_TEST_CONNECTION</c> is set.
/// </summary>
public class ReferenceDataPostgresTests
{
    private static readonly string? Server = Environment.GetEnvironmentVariable("POSTGRES_TEST_CONNECTION");

    [Fact]
    public async Task Existing_and_previous_release_rows_are_active_and_the_admin_lists_translate()
    {
        if (Server is null) return;

        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseNpgsql($"{Server};Database=hvac_erp_it_{Guid.NewGuid():N}")
            .UseSnakeCaseNamingConvention()
            .Options;

        await using var db = new AppDbContext(options, TestDb.DefaultTenant, new FakeCurrentUser(role: UserRole.Admin));
        try
        {
            await db.GetService<IMigrator>().MigrateAsync("20261217104110_GlobalSearchIndexes");
            await db.Database.ExecuteSqlRawAsync("""
                INSERT INTO installers (tenant_id, name, crew) VALUES (1, 'Before', 1);
                INSERT INTO operators (tenant_id, code, name) VALUES (1, 'B', 'Before');
                INSERT INTO client_sources (tenant_id, description) VALUES (1, 'Before');
                """);

            await db.Database.MigrateAsync();

            // What the previous release still sends once the column exists: no `active`.
            await db.Database.ExecuteSqlRawAsync("""
                INSERT INTO installers (tenant_id, name) VALUES (1, 'After');
                INSERT INTO operators (tenant_id, code, name) VALUES (1, 'A', 'After');
                INSERT INTO client_sources (tenant_id, description) VALUES (1, 'After');
                """);

            var service = new ReferenceDataService(db, new FakeCurrentUser(role: UserRole.Admin));
            var installers = await service.GetInstallersAsync();
            var operators = await service.GetOperatorsAsync();
            var sources = await service.GetClientSourcesAsync();

            Assert.Equal(["Before", "After"], installers.Select(i => i.Name));
            Assert.Equal(["After", "Before"], operators.Select(o => o.Name));
            Assert.Equal(["After", "Before"], sources.Select(s => s.Description));
            Assert.All(installers, i => Assert.True(i.Active && !i.InUse));
            Assert.All(operators, o => Assert.True(o.Active && !o.InUse));
            Assert.All(sources, s => Assert.True(s.Active && !s.InUse));

            await service.DeleteOperatorAsync(operators[0].Id);
            Assert.Equal(1, await db.Operators.CountAsync());
        }
        finally
        {
            await db.Database.EnsureDeletedAsync();
        }
    }
}

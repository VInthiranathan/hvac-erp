using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using HvacErp.Application.Tests.Support;
using HvacErp.Infrastructure.Auth;
using HvacErp.Infrastructure.Persistence;

namespace HvacErp.Application.Tests.Infrastructure;

/// <summary>
/// The factor lookup against a real server (<c>POSTGRES_TEST_CONNECTION</c>): Supabase's
/// <c>auth.mfa_factors</c> is rebuilt in its essentials in a scratch database.
/// </summary>
public class MfaFactorLookupPostgresTests
{
    private static readonly string? Server = Environment.GetEnvironmentVariable("POSTGRES_TEST_CONNECTION");

    private static AppDbContext Scratch(string database) => new(
        new DbContextOptionsBuilder<AppDbContext>()
            .UseNpgsql($"{Server};Database={database}")
            .UseSnakeCaseNamingConvention()
            .Options,
        TestDb.DefaultTenant);

    [Fact]
    public async Task Only_a_verified_factor_counts_and_a_database_without_supabase_auth_has_none()
    {
        if (Server is null) return;

        await using var db = Scratch($"hvac_erp_mfa_{Guid.NewGuid():N}");
        try
        {
            await db.Database.EnsureCreatedAsync();
            var lookup = new SupabaseMfaFactorLookup(db, NullLogger<SupabaseMfaFactorLookup>.Instance);
            Guid verified = Guid.NewGuid(), pending = Guid.NewGuid(), none = Guid.NewGuid();

            Assert.False(await lookup.HasVerifiedFactorAsync(verified));

            await db.Database.ExecuteSqlRawAsync("""
                CREATE SCHEMA auth;
                CREATE TYPE auth.factor_status AS ENUM ('unverified', 'verified');
                CREATE TABLE auth.mfa_factors (id uuid PRIMARY KEY, user_id uuid NOT NULL, status auth.factor_status NOT NULL);
                """);
            await db.Database.ExecuteSqlAsync(
                $"INSERT INTO auth.mfa_factors VALUES (gen_random_uuid(), {verified}, 'verified'), (gen_random_uuid(), {pending}, 'unverified')");

            Assert.True(await lookup.HasVerifiedFactorAsync(verified));
            Assert.False(await lookup.HasVerifiedFactorAsync(pending));
            Assert.False(await lookup.HasVerifiedFactorAsync(none));
        }
        finally
        {
            await db.Database.EnsureDeletedAsync();
        }
    }
}

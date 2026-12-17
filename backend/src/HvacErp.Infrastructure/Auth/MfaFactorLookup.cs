using System.Data;
using System.Data.Common;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using Microsoft.Extensions.Logging;
using Npgsql;
using HvacErp.Infrastructure.Persistence;

namespace HvacErp.Infrastructure.Auth;

/// <summary>Whether a person has a second sign-in factor they must use.</summary>
public interface IMfaFactorLookup
{
    /// <summary>True when <paramref name="userId"/> has at least one verified factor (TOTP).</summary>
    Task<bool> HasVerifiedFactorAsync(Guid userId, CancellationToken cancellationToken = default);
}

/// <summary>
/// Reads Supabase Auth's own factor table (<c>auth.mfa_factors</c>) in the same database, so a
/// factor enrolled from the browser counts at the next request without the API being told. A
/// database without the <c>auth</c> schema (a local or test server) has no factors; any other
/// failure — a role that may not read the table, say — is not swallowed: a person who enrolled a
/// factor must never be let in on their password alone.
/// </summary>
public sealed class SupabaseMfaFactorLookup(AppDbContext context, ILogger<SupabaseMfaFactorLookup> logger) : IMfaFactorLookup
{
    private const string Sql =
        "SELECT EXISTS (SELECT 1 FROM auth.mfa_factors WHERE user_id = @user_id AND status = 'verified')";

    private static int _warnedNoSchema;

    /// <inheritdoc />
    public async Task<bool> HasVerifiedFactorAsync(Guid userId, CancellationToken cancellationToken = default)
    {
        if (!context.Database.IsRelational())
        {
            return false;
        }

        var connection = context.Database.GetDbConnection();
        var opened = connection.State != ConnectionState.Open;
        if (opened)
        {
            await connection.OpenAsync(cancellationToken);
        }

        try
        {
            await using DbCommand command = connection.CreateCommand();
            command.CommandText = Sql;
            command.Transaction = context.Database.CurrentTransaction?.GetDbTransaction();
            var parameter = command.CreateParameter();
            parameter.ParameterName = "user_id";
            parameter.Value = userId;
            command.Parameters.Add(parameter);
            return await command.ExecuteScalarAsync(cancellationToken) is true;
        }
        catch (PostgresException e) when (e.SqlState is PostgresErrorCodes.UndefinedTable or PostgresErrorCodes.InvalidSchemaName)
        {
            if (Interlocked.Exchange(ref _warnedNoSchema, 1) == 0)
            {
                logger.LogWarning("auth.mfa_factors does not exist: not a Supabase database, so nobody has a second factor.");
            }
            return false;
        }
        finally
        {
            if (opened)
            {
                await connection.CloseAsync();
            }
        }
    }
}

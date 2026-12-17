using Microsoft.EntityFrameworkCore;
using HvacErp.Domain.Entities;

namespace HvacErp.Application.Common;

/// <summary>
/// Which installers, operators and client sources a record may be given — the server side of the
/// pickers' rule. Each must exist (404), and one newly put on the record must be active (400); one the
/// record already names may stay, so retiring an entry never blocks editing the records that name it.
/// </summary>
public static class OfferedReferences
{
    /// <summary>Checks the installers of <paramref name="ids"/> that <paramref name="current"/> does not already hold.</summary>
    public static async Task EnsureOfferedInstallersAsync(
        this IAppDbContext context, IEnumerable<int> ids, IEnumerable<int> current, CancellationToken cancellationToken)
    {
        var added = ids.Distinct().Except(current).ToList();
        if (added.Count == 0)
        {
            return;
        }

        var found = await context.Installers.Where(i => added.Contains(i.Id))
            .Select(i => new { i.Id, i.Name, i.Active })
            .ToListAsync(cancellationToken);

        foreach (var id in added.Where(id => found.All(f => f.Id != id)))
        {
            throw new NotFoundException(nameof(Installer), id);
        }

        var retired = found.Where(f => !f.Active).Select(f => $"'{f.Name}'").ToList();
        if (retired.Count > 0)
        {
            throw new BusinessRuleException(
                $"{string.Join(", ", retired)} {(retired.Count == 1 ? "is" : "are")} no longer active, so cannot be newly assigned.");
        }
    }

    /// <summary>One installer, unless it is <paramref name="current"/> or none.</summary>
    public static Task EnsureOfferedInstallerAsync(
        this IAppDbContext context, int? id, int? current, CancellationToken cancellationToken) =>
        id is { } installerId && installerId != current
            ? context.EnsureOfferedInstallersAsync([installerId], [], cancellationToken)
            : Task.CompletedTask;

    /// <summary>An operator, unless it is <paramref name="current"/> or none.</summary>
    public static async Task EnsureOfferedOperatorAsync(
        this IAppDbContext context, int? id, int? current, CancellationToken cancellationToken)
    {
        if (id is not { } operatorId || operatorId == current)
        {
            return;
        }

        var op = await context.Operators.Where(o => o.Id == operatorId)
            .Select(o => new { o.Name, o.Active })
            .FirstOrDefaultAsync(cancellationToken)
            ?? throw new NotFoundException(nameof(Operator), operatorId);
        if (!op.Active)
        {
            throw new BusinessRuleException($"'{op.Name}' is no longer active, so cannot be chosen as the operator.");
        }
    }

    /// <summary>A client source, unless it is <paramref name="current"/> or none.</summary>
    public static async Task EnsureOfferedClientSourceAsync(
        this IAppDbContext context, int? id, int? current, CancellationToken cancellationToken)
    {
        if (id is not { } sourceId || sourceId == current)
        {
            return;
        }

        var source = await context.ClientSources.Where(s => s.Id == sourceId)
            .Select(s => new { s.Description, s.Active })
            .FirstOrDefaultAsync(cancellationToken)
            ?? throw new NotFoundException(nameof(ClientSource), sourceId);
        if (!source.Active)
        {
            throw new BusinessRuleException($"'{source.Description}' is no longer active, so cannot be chosen as a client source.");
        }
    }
}

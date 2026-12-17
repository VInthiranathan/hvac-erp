using System.Text.Json;
using HvacErp.Application.Common;
using HvacErp.Application.Dtos;
using HvacErp.Application.Interfaces;
using HvacErp.Domain.Entities;

namespace HvacErp.Application.Services;

/// <summary>Default <see cref="IAuditService"/> over EF Core.</summary>
public class AuditService(IAppDbContext context, ICurrentUser currentUser) : IAuditService
{
    private static readonly ListSort<AuditEntry> Sort = new ListSort<AuditEntry>(e => e.Id, "at", defaultDescending: true)
        .Add("at", e => e.At)
        .Add("entityType", e => e.EntityType)
        .AddOptional("user", e => e.UserName);

    /// <inheritdoc />
    public async Task<PagedResult<AuditEntryDto>> ListAsync(AuditListQuery request, CancellationToken cancellationToken = default)
    {
        currentUser.EnsureInRole("read the audit trail", Domain.Enums.UserRole.Admin);
        if (request.From is { } from && request.To is { } to && to <= from)
        {
            throw new BusinessRuleException("'to' must be after 'from'.");
        }

        var query = context.AuditEntries.AsQueryable();
        if (request.SearchTerm is { } search)
        {
            var term = search.ToLower();
            query = query.Where(e => (e.UserName != null && e.UserName.ToLower().Contains(term)) || e.EntityId.ToLower().Contains(term));
        }
        if (!string.IsNullOrWhiteSpace(request.EntityType))
        {
            var type = request.EntityType.Trim();
            query = query.Where(e => e.EntityType == type);
        }
        if (!string.IsNullOrWhiteSpace(request.EntityId))
        {
            var id = request.EntityId.Trim();
            query = query.Where(e => e.EntityId == id);
        }
        if (request.UserId is { } userId)
        {
            query = query.Where(e => e.UserId == userId);
        }
        if (request.Action is { } action)
        {
            query = query.Where(e => e.Action == action);
        }
        if (request.From is { } since)
        {
            var at = since.UtcDateTime;
            query = query.Where(e => e.At >= at);
        }
        if (request.To is { } before)
        {
            var at = before.UtcDateTime;
            query = query.Where(e => e.At < at);
        }

        var page = await query.ToPageAsync(request, Sort,
            e => new Row(e.Id, e.At, e.UserId, e.UserName, e.EntityType, e.EntityId, e.Action, e.Changes), cancellationToken);
        return new PagedResult<AuditEntryDto>([.. page.Items.Select(ToDto)], page.Total, page.Page, page.Size);
    }

    private static AuditEntryDto ToDto(Row row) =>
        new(row.Id, row.At, row.UserId, row.UserName, row.EntityType, row.EntityId, row.Action, Changes(row.Changes));

    // The interceptor writes [{ field, old?, new? }] or [{ field, recorded: false }].
    private static List<AuditChangeDto> Changes(string json)
    {
        using var document = JsonDocument.Parse(json);
        return [.. document.RootElement.EnumerateArray().Select(change => new AuditChangeDto(
            change.GetProperty("field").GetString()!,
            !change.TryGetProperty("recorded", out var recorded) || recorded.GetBoolean(),
            change.TryGetProperty("old", out var old) ? old.Clone() : null,
            change.TryGetProperty("new", out var @new) ? @new.Clone() : null))];
    }

    private sealed record Row(
        long Id, DateTime At, Guid? UserId, string? UserName, string EntityType, string EntityId, Domain.Enums.AuditAction Action, string Changes);
}

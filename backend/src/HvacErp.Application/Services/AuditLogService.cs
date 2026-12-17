using System.Text.Json;
using HvacErp.Application.Common;
using HvacErp.Application.Dtos;
using HvacErp.Application.Interfaces;
using HvacErp.Domain.Entities;

namespace HvacErp.Application.Services;

/// <summary>Default <see cref="IAuditLogService"/> over EF Core (the tenant filter keeps other companies out).</summary>
public class AuditLogService(IAppDbContext context) : IAuditLogService
{
    private static readonly ListSort<AuditEntry> Sort = new ListSort<AuditEntry>(e => e.Id, "at", defaultDescending: true)
        .Add("at", e => e.At)
        .Add("entity", e => e.Entity)
        .Add("action", e => e.Action)
        .AddOptional("user", e => e.UserName);

    /// <inheritdoc />
    public async Task<PagedResult<AuditEntryDto>> ListAsync(AuditLogQuery request, CancellationToken cancellationToken = default)
    {
        var query = context.AuditEntries.AsQueryable();

        if (!string.IsNullOrWhiteSpace(request.Action))
        {
            var action = AuditActions.All.FirstOrDefault(a => string.Equals(a, request.Action.Trim(), StringComparison.OrdinalIgnoreCase))
                ?? throw new BusinessRuleException($"Action must be one of: {string.Join(", ", AuditActions.All)}.");
            query = query.Where(e => e.Action == action);
        }
        if (!string.IsNullOrWhiteSpace(request.Entity))
        {
            var entity = request.Entity.Trim();
            query = query.Where(e => e.Entity == entity);
        }
        if (!string.IsNullOrWhiteSpace(request.EntityKey))
        {
            var key = request.EntityKey.Trim();
            query = query.Where(e => e.EntityKey == key);
        }
        if (request.From is { } from)
        {
            query = query.Where(e => e.At >= from);
        }
        if (request.To is { } to)
        {
            query = query.Where(e => e.At < to);
        }
        if (request.SearchTerm is { } search)
        {
            var term = search.ToLower();
            query = query.Where(e => (e.UserName != null && e.UserName.ToLower().Contains(term)) || e.EntityKey.ToLower() == term);
        }

        var page = await query.ToPageAsync(request, Sort,
            e => new { e.Id, e.At, e.UserName, e.Entity, e.EntityKey, e.Action, e.Changes }, cancellationToken);

        var items = page.Items
            .Select(e => new AuditEntryDto(e.Id, e.At, e.UserName, e.Entity, e.EntityKey, e.Action, ParseChanges(e.Changes)))
            .ToList();
        return new PagedResult<AuditEntryDto>(items, page.Total, page.Page, page.Size);
    }

    private static JsonElement ParseChanges(string changes)
    {
        using var document = JsonDocument.Parse(changes);
        return document.RootElement.Clone();
    }
}

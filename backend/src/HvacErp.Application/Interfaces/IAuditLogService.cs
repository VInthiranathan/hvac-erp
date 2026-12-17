using HvacErp.Application.Common;
using HvacErp.Application.Dtos;

namespace HvacErp.Application.Interfaces;

/// <summary>Reads the current company's audit log. Entries are written by the database context, never here.</summary>
public interface IAuditLogService
{
    /// <summary>
    /// A page of the log, filtered by record, action and period; the search matches who made the
    /// change and the record's key. 400 for an unknown action or sort field.
    /// </summary>
    Task<PagedResult<AuditEntryDto>> ListAsync(AuditLogQuery request, CancellationToken cancellationToken = default);
}

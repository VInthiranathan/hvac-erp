using HvacErp.Application.Common;
using HvacErp.Application.Dtos;

namespace HvacErp.Application.Interfaces;

/// <summary>Reading the company's audit trail (the context writes it; nothing here does).</summary>
public interface IAuditService
{
    /// <summary>One page of the audit trail, searched, filtered and sorted as <paramref name="request"/> asks (see <see cref="AuditListQuery"/>).</summary>
    Task<PagedResult<AuditEntryDto>> ListAsync(AuditListQuery request, CancellationToken cancellationToken = default);
}

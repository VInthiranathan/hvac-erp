using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using HvacErp.Api.Authorization;
using HvacErp.Application.Common;
using HvacErp.Application.Dtos;
using HvacErp.Application.Interfaces;

namespace HvacErp.Api.Controllers;

/// <summary>The company's audit trail (<c>/api/admin/audit</c>): read-only, Admin of the current tenant only.</summary>
[ApiController]
[Authorize(Policy = Policies.AdminOnly)]
[Route("api/admin/audit")]
public class AuditController(IAuditService audit) : ControllerBase
{
    /// <summary>
    /// One page of the audit trail: <c>page</c>, <c>size</c>, <c>sort</c> (<c>at</c> — the default,
    /// newest first — <c>entityType</c> or <c>user</c>), <c>search</c> (the user's e-mail or the row's
    /// key), and the filters <c>entityType</c>, <c>entityId</c>, <c>userId</c>, <c>action</c>
    /// (<c>Created</c>, <c>Updated</c>, <c>Deleted</c>, <c>Exported</c>), <c>from</c> (inclusive) and
    /// <c>to</c> (exclusive) as instants. Each entry lists the changed fields with their old and new
    /// values, or only that a field changed when its value is personal data, a secret or a document.
    /// 400 for an unknown sort field or a range that ends before it starts.
    /// </summary>
    [HttpGet]
    public async Task<ActionResult<PagedResult<AuditEntryDto>>> List([FromQuery] AuditListQuery query, CancellationToken cancellationToken) =>
        Ok(await audit.ListAsync(query, cancellationToken));
}

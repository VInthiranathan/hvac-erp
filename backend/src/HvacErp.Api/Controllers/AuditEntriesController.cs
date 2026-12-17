using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using HvacErp.Api.Authorization;
using HvacErp.Application.Common;
using HvacErp.Application.Dtos;
using HvacErp.Application.Interfaces;

namespace HvacErp.Api.Controllers;

/// <summary>
/// The current company's audit log (<c>/api/audit-entries</c>), for its Admin: who changed which
/// record — access, settings, the catalogue and prices, clients — when and how, and which business
/// records were deleted. Read-only: entries are written with the changes themselves.
/// </summary>
[ApiController]
[Authorize(Policy = Policies.AdminOnly)]
[Route("api/audit-entries")]
public class AuditEntriesController(IAuditLogService auditLog) : ControllerBase
{
    /// <summary>
    /// A page of the log, newest first by default (sort <c>at</c>, <c>entity</c>, <c>action</c>,
    /// <c>user</c>). Filters: <c>entity</c> with <c>entityKey</c> for one record's history,
    /// <c>action</c>, and the period <c>from</c> / <c>to</c>. 400 for an unknown action or sort field.
    /// </summary>
    [HttpGet]
    public async Task<ActionResult<PagedResult<AuditEntryDto>>> List([FromQuery] AuditLogQuery query, CancellationToken cancellationToken) =>
        Ok(await auditLog.ListAsync(query, cancellationToken));
}

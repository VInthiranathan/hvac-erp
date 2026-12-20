using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using HvacErp.Api.Authorization;
using HvacErp.Application.Dtos;
using HvacErp.Application.Interfaces;

namespace HvacErp.Api.Controllers;

/// <summary>
/// The structural lookups every company shares (<c>/api/platform/lookups/{kind}</c>), for platform
/// administrators: <c>repair-statuses</c>, <c>quote-statuses</c>, <c>vat-options</c>, <c>day-slots</c>,
/// <c>quote-departments</c> and <c>duct-system-types</c>. Labels, colours, order and the active flag
/// change; codes are fixed, and the codes the application relies on cannot be retired. The read-only
/// lists the app uses stay at <c>/api/lookups/*</c> and offer active rows only.
/// </summary>
[ApiController]
[Authorize(Policy = Policies.PlatformAdmin)]
[Route("api/platform/lookups")]
public class PlatformLookupsController(IStructuralLookupService lookups) : ControllerBase
{
    /// <summary>The kinds of lookup this editor covers.</summary>
    [HttpGet]
    public ActionResult<IReadOnlyList<string>> GetKinds() => Ok(lookups.Kinds);

    /// <summary>Every row of one kind, retired ones included, in their order, each saying whether the application requires it. 404 for an unknown kind.</summary>
    [HttpGet("{kind}")]
    public async Task<ActionResult<List<StructuralLookupDto>>> GetList(string kind, CancellationToken cancellationToken) =>
        Ok(await lookups.ListAsync(kind, cancellationToken));

    /// <summary>
    /// Edits one row's label, description, colour (<c>#RRGGBB</c> or empty), order and active flag. 404 for an
    /// unknown kind or code; 400 for a missing or long label, a bad colour, or retiring a code the application requires.
    /// </summary>
    [HttpPut("{kind}/{code}")]
    public async Task<ActionResult<StructuralLookupDto>> Update(string kind, string code, UpdateStructuralLookupRequest request, CancellationToken cancellationToken) =>
        Ok(await lookups.UpdateAsync(kind, code, request, cancellationToken));
}

using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using HvacErp.Api.Authorization;
using HvacErp.Application.Dtos;
using HvacErp.Application.Interfaces;

namespace HvacErp.Api.Controllers;

/// <summary>
/// The company's installers (and crews), sales operators and client sources, kept up to date by its
/// Admin (<c>/api/admin/installers</c>, <c>…/operators</c>, <c>…/client-sources</c>). Pickers read
/// the same rows from <c>/api/lookups</c>. A row that a record names can be deactivated, not deleted
/// (409).
/// </summary>
[ApiController]
[Authorize(Policy = Policies.AdminOnly)]
[Route("api/admin")]
public class ReferenceDataController(IReferenceDataService referenceData) : ControllerBase
{
    /// <summary>Every installer, inactive ones included, by crew then name; <c>inUse</c> says whether one can be deleted.</summary>
    [HttpGet("installers")]
    public async Task<ActionResult<List<InstallerAdminDto>>> GetInstallers(CancellationToken cancellationToken) =>
        Ok(await referenceData.GetInstallersAsync(cancellationToken));

    /// <summary>Adds an installer. 400 when the name is missing, a field is too long or the crew is outside 1–999.</summary>
    [HttpPost("installers")]
    public async Task<ActionResult<InstallerAdminDto>> CreateInstaller(UpsertInstallerRequest request, CancellationToken cancellationToken) =>
        Ok(await referenceData.CreateInstallerAsync(request, cancellationToken));

    /// <summary>Edits an installer: details, crew, and whether they are offered for new work.</summary>
    [HttpPut("installers/{id:int}")]
    public async Task<ActionResult<InstallerAdminDto>> UpdateInstaller(int id, UpsertInstallerRequest request, CancellationToken cancellationToken) =>
        Ok(await referenceData.UpdateInstallerAsync(id, request, cancellationToken));

    /// <summary>Deletes an installer. 409 while an installation, a repair visit or a member names them.</summary>
    [HttpDelete("installers/{id:int}")]
    public async Task<IActionResult> DeleteInstaller(int id, CancellationToken cancellationToken)
    {
        await referenceData.DeleteInstallerAsync(id, cancellationToken);
        return NoContent();
    }

    /// <summary>Every sales operator, inactive ones included, by name.</summary>
    [HttpGet("operators")]
    public async Task<ActionResult<List<OperatorAdminDto>>> GetOperators(CancellationToken cancellationToken) =>
        Ok(await referenceData.GetOperatorsAsync(cancellationToken));

    /// <summary>Adds an operator. 409 when another operator has the code.</summary>
    [HttpPost("operators")]
    public async Task<ActionResult<OperatorAdminDto>> CreateOperator(UpsertOperatorRequest request, CancellationToken cancellationToken) =>
        Ok(await referenceData.CreateOperatorAsync(request, cancellationToken));

    /// <summary>Edits an operator. 409 when another operator has the code.</summary>
    [HttpPut("operators/{id:int}")]
    public async Task<ActionResult<OperatorAdminDto>> UpdateOperator(int id, UpsertOperatorRequest request, CancellationToken cancellationToken) =>
        Ok(await referenceData.UpdateOperatorAsync(id, request, cancellationToken));

    /// <summary>
    /// Deletes an operator. 409 while a quote names them; 400 unless the request sees every store
    /// (no <c>X-Store-Id</c>), since quotes are per store.
    /// </summary>
    [HttpDelete("operators/{id:int}")]
    public async Task<IActionResult> DeleteOperator(int id, CancellationToken cancellationToken)
    {
        await referenceData.DeleteOperatorAsync(id, cancellationToken);
        return NoContent();
    }

    /// <summary>Every client source, inactive ones included, by description.</summary>
    [HttpGet("client-sources")]
    public async Task<ActionResult<List<ClientSourceAdminDto>>> GetClientSources(CancellationToken cancellationToken) =>
        Ok(await referenceData.GetClientSourcesAsync(cancellationToken));

    /// <summary>Adds a client source. 409 when the description is taken.</summary>
    [HttpPost("client-sources")]
    public async Task<ActionResult<ClientSourceAdminDto>> CreateClientSource(UpsertClientSourceRequest request, CancellationToken cancellationToken) =>
        Ok(await referenceData.CreateClientSourceAsync(request, cancellationToken));

    /// <summary>Edits a client source. 409 when the description is taken.</summary>
    [HttpPut("client-sources/{id:int}")]
    public async Task<ActionResult<ClientSourceAdminDto>> UpdateClientSource(int id, UpsertClientSourceRequest request, CancellationToken cancellationToken) =>
        Ok(await referenceData.UpdateClientSourceAsync(id, request, cancellationToken));

    /// <summary>Deletes a client source. 409 while a client names it.</summary>
    [HttpDelete("client-sources/{id:int}")]
    public async Task<IActionResult> DeleteClientSource(int id, CancellationToken cancellationToken)
    {
        await referenceData.DeleteClientSourceAsync(id, cancellationToken);
        return NoContent();
    }
}

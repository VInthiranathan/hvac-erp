using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using HvacErp.Api.Authorization;
using HvacErp.Api.Modules;
using HvacErp.Application.Erp;
using HvacErp.Application.Modules;

namespace HvacErp.Api.Controllers;

/// <summary>
/// The company's connection to its ERP (<c>/api/admin/erp-connection</c>): where confirmed quotes are
/// sent and their status read back. Admin of the current tenant only. The API key is write-only: it
/// is stored encrypted and never returned.
/// </summary>
[ApiController]
[RequiresModule(AppModules.Erp)]
[Authorize(Policy = Policies.AdminOnly)]
[Route("api/admin/erp-connection")]
public class ErpConnectionController(IErpConnectionService connections) : ControllerBase
{
    /// <summary>The connection, with <c>hasApiKey</c> in place of the key; <c>configured: false</c> when there is none.</summary>
    [HttpGet]
    public async Task<ActionResult<ErpConnectionDto>> Get(CancellationToken cancellationToken) =>
        Ok(await connections.GetAsync(cancellationToken));

    /// <summary>
    /// Creates or changes the connection. The address must be <c>https</c> on the public internet; an
    /// empty <c>apiKey</c> keeps the stored one. 400 when the address or key cannot be used.
    /// </summary>
    [HttpPut]
    public async Task<ActionResult<ErpConnectionDto>> Update(
        UpdateErpConnectionRequest request, CancellationToken cancellationToken) =>
        Ok(await connections.UpdateAsync(request, cancellationToken));

    /// <summary>
    /// Tests the saved connection, switched on or not: the ERP is asked something that changes
    /// nothing (<c>GET {address}/ping</c> for the <c>Http</c> connector). Always 200; <c>success</c>
    /// and <c>outcome</c> say what was found (<c>ok</c>, <c>notConfigured</c>, <c>keyUnreadable</c>,
    /// <c>unreachable</c>, <c>keyRefused</c>, <c>notFound</c>, <c>erpError</c>, <c>notSupported</c>).
    /// </summary>
    [HttpPost("test")]
    public async Task<ActionResult<ErpConnectionTestDto>> Test(CancellationToken cancellationToken) =>
        Ok(await connections.TestAsync(cancellationToken));

    /// <summary>Removes the connection and its key; queued orders wait until a connection is set again.</summary>
    [HttpDelete]
    public async Task<IActionResult> Delete(CancellationToken cancellationToken)
    {
        await connections.DeleteAsync(cancellationToken);
        return NoContent();
    }
}

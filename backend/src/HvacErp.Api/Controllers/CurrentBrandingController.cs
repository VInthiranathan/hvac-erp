using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using HvacErp.Api.Authorization;
using HvacErp.Application.Dtos;
using HvacErp.Application.Interfaces;

namespace HvacErp.Api.Controllers;

/// <summary>
/// The look the signed-in caller works with (<c>/api/branding/current</c>). A controller of its own
/// because it answers anyone signed in, with or without a company, unlike the rest of
/// <c>/api/branding</c>.
/// </summary>
[ApiController]
[Authorize(Policy = Policies.SignedIn)]
[Route("api/branding/current")]
public class CurrentBrandingController(IBrandingService branding) : ControllerBase
{
    /// <summary>
    /// The caller's company's own look when its Admin set one, else the deployment's (also for
    /// someone with no company yet). The login background is always the deployment's.
    /// </summary>
    [HttpGet]
    public async Task<ActionResult<PortalBrandingDto>> Get(CancellationToken cancellationToken) =>
        Ok(await branding.GetCurrentAsync(cancellationToken));
}

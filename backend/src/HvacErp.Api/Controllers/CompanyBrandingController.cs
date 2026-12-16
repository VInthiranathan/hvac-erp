using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using HvacErp.Api.Authorization;
using HvacErp.Application.Dtos;
using HvacErp.Application.Interfaces;

namespace HvacErp.Api.Controllers;

/// <summary>
/// The company's own look after sign-in (<c>/api/admin/branding</c>): colours, title, logos and
/// favicon. Admin of the current tenant only. The login page keeps the deployment's look.
/// </summary>
[ApiController]
[Authorize(Policy = Policies.AdminOnly)]
[Route("api/admin/branding")]
public class CompanyBrandingController(IBrandingService branding) : ControllerBase
{
    /// <summary>The company's look; <c>customized: false</c> while it uses the deployment's.</summary>
    [HttpGet]
    public async Task<ActionResult<CompanyBrandingDto>> Get(CancellationToken cancellationToken) =>
        Ok(await branding.GetCompanyAsync(cancellationToken));

    /// <summary>Sets the company's colours and title (making the look the company's own if it was not).</summary>
    [HttpPut]
    public async Task<ActionResult<CompanyBrandingDto>> Update(
        UpdatePortalBrandingRequest request, CancellationToken cancellationToken) =>
        Ok(await branding.UpdateCompanyAsync(request, cancellationToken));

    /// <summary>Goes back to the deployment's look.</summary>
    [HttpDelete]
    public async Task<IActionResult> Reset(CancellationToken cancellationToken)
    {
        await branding.ResetCompanyAsync(cancellationToken);
        return NoContent();
    }

    /// <summary>
    /// Uploads the company's logo, dark logo or favicon (<paramref name="kind"/>: <c>logo</c>,
    /// <c>logo-dark</c>, <c>favicon</c>). PNG, JPEG, WebP or ICO; 5 MB max.
    /// </summary>
    [HttpPost("assets/{kind}")]
    [RequestSizeLimit(5_100_000)]
    public async Task<ActionResult<CompanyBrandingDto>> UploadAsset(
        string kind, IFormFile file, CancellationToken cancellationToken)
    {
        await using var stream = file.OpenReadStream();
        return Ok(await branding.UploadCompanyAssetAsync(kind, stream, cancellationToken));
    }

    /// <summary>Removes the company's logo, dark logo or favicon (<paramref name="kind"/>).</summary>
    [HttpDelete("assets/{kind}")]
    public async Task<ActionResult<CompanyBrandingDto>> RemoveAsset(string kind, CancellationToken cancellationToken) =>
        Ok(await branding.RemoveCompanyAssetAsync(kind, cancellationToken));
}

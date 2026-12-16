using HvacErp.Application.Dtos;

namespace HvacErp.Application.Interfaces;

/// <summary>
/// The deployment's look (the single <c>PortalBranding</c> row, edited by a platform administrator
/// and shown on the login page) and each company's own look after sign-in (<c>TenantBranding</c>,
/// edited by the company's Admin).
/// </summary>
public interface IBrandingService
{
    /// <summary>The deployment's branding, or the built-in defaults when the row has never been saved.</summary>
    Task<PortalBrandingDto> GetAsync(CancellationToken cancellationToken = default);

    /// <summary>
    /// The look a signed-in member works with: their company's own when it has one, else the
    /// deployment's. The login background is always the deployment's.
    /// </summary>
    Task<PortalBrandingDto> GetCurrentAsync(CancellationToken cancellationToken = default);

    /// <summary>Validates the three seed hexes, upserts row 1, stamps the auditing columns.</summary>
    Task<PortalBrandingDto> UpdateAsync(UpdatePortalBrandingRequest request, CancellationToken cancellationToken = default);

    /// <summary>
    /// Uploads one branding asset to storage and records its public URL on row 1.
    /// <paramref name="kind"/> is one of <c>logo</c>, <c>logo-dark</c>, <c>favicon</c>, <c>login-background</c>.
    /// </summary>
    Task<BrandingAssetDto> UploadAssetAsync(
        string kind, Stream content, string contentType, string? fileName, CancellationToken cancellationToken = default);

    /// <summary>The company's own look, or a starting point when it has none. Admin only.</summary>
    Task<CompanyBrandingDto> GetCompanyAsync(CancellationToken cancellationToken = default);

    /// <summary>Sets the company's colours and title, creating its own look if needed. Admin only.</summary>
    Task<CompanyBrandingDto> UpdateCompanyAsync(UpdatePortalBrandingRequest request, CancellationToken cancellationToken = default);

    /// <summary>Drops the company's own look: its members see the deployment's again. Admin only.</summary>
    Task ResetCompanyAsync(CancellationToken cancellationToken = default);

    /// <summary>
    /// Uploads the company's logo, dark logo or favicon (<paramref name="kind"/>: <c>logo</c>,
    /// <c>logo-dark</c>, <c>favicon</c>) — PNG, JPEG, WebP or ICO, recognised by its bytes — and
    /// links it to the company's look, creating it if needed. Admin only.
    /// </summary>
    Task<CompanyBrandingDto> UploadCompanyAssetAsync(string kind, Stream content, CancellationToken cancellationToken = default);

    /// <summary>Removes the company's logo, dark logo or favicon. Admin only.</summary>
    Task<CompanyBrandingDto> RemoveCompanyAssetAsync(string kind, CancellationToken cancellationToken = default);
}

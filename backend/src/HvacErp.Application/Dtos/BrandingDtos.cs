namespace HvacErp.Application.Dtos;

/// <summary>
/// A white-label look: the deployment's (<c>GET /api/branding</c> — anonymous, the login page), or
/// the one a signed-in member works with (<c>GET /api/branding/current</c>).
/// </summary>
/// <param name="PrimarySeed">Primary brand seed, <c>#RRGGBB</c>.</param>
/// <param name="TertiarySeed">Tertiary / accent seed, <c>#RRGGBB</c>.</param>
/// <param name="NeutralSeed">Neutral surface / text seed, <c>#RRGGBB</c>.</param>
/// <param name="PortalTitle">Title in the toolbar, the sidenav, the browser tab and the documents.</param>
/// <param name="LogoUrl">Public URL of the logo, or null (the title is shown as text).</param>
/// <param name="LogoDarkUrl">Public URL of the dark-theme logo, or null (the logo is used).</param>
/// <param name="FaviconUrl">Public URL of the favicon, or null (the app's own).</param>
/// <param name="LoginBackgroundUrl">Public URL of the login page background (always the deployment's).</param>
/// <param name="UpdatedAt">When it was last saved.</param>
/// <param name="Company">True when it is the member's company's own look rather than the deployment's.</param>
public record PortalBrandingDto(
    string PrimarySeed,
    string TertiarySeed,
    string NeutralSeed,
    string PortalTitle,
    string? LogoUrl,
    string? LogoDarkUrl,
    string? FaviconUrl,
    string? LoginBackgroundUrl,
    DateTime UpdatedAt,
    bool Company = false);

/// <summary>A company's own look as its Admin edits it (<c>/api/admin/branding</c>).</summary>
/// <param name="Customized">
/// False while the company uses the deployment's look; the other fields are then a starting point
/// (the deployment's colours, the company's name, no assets) and nothing is stored yet.
/// </param>
/// <param name="PrimarySeed">Primary brand seed, <c>#RRGGBB</c>.</param>
/// <param name="TertiarySeed">Tertiary / accent seed, <c>#RRGGBB</c>.</param>
/// <param name="NeutralSeed">Neutral surface / text seed, <c>#RRGGBB</c>.</param>
/// <param name="PortalTitle">Title in the toolbar, the sidenav, the browser tab and the documents.</param>
/// <param name="LogoUrl">Public URL of the logo, or null (the title is shown as text).</param>
/// <param name="LogoDarkUrl">Public URL of the dark-theme logo, or null (the logo is used).</param>
/// <param name="FaviconUrl">Public URL of the favicon, or null (the app's own).</param>
/// <param name="UpdatedAt">When it was last saved; null while not customized.</param>
public record CompanyBrandingDto(
    bool Customized,
    string PrimarySeed,
    string TertiarySeed,
    string NeutralSeed,
    string PortalTitle,
    string? LogoUrl,
    string? LogoDarkUrl,
    string? FaviconUrl,
    DateTime? UpdatedAt);

/// <summary>Edit of the seed colours + title (<c>PUT /api/branding</c>, <c>PUT /api/admin/branding</c>). Assets are set via upload.</summary>
public record UpdatePortalBrandingRequest(
    string PrimarySeed,
    string TertiarySeed,
    string NeutralSeed,
    string PortalTitle);

/// <summary>The public URL of a freshly uploaded branding asset.</summary>
public record BrandingAssetDto(string Url);

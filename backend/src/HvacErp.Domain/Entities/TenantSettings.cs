namespace HvacErp.Domain.Entities;

/// <summary>
/// A company's own look once its members have signed in: seed colours, title, logos and favicon.
/// One row per tenant at most; without it the company uses the deployment's
/// <see cref="PortalBranding"/>. The login page is anonymous and always shows the deployment's look.
/// The row is taken as a whole: an asset left empty here means none, not the deployment's.
/// </summary>
public class TenantBranding : ITenantOwned
{
    public int Id { get; set; }
    public int TenantId { get; set; }

    /// <summary>Primary brand seed, <c>#RRGGBB</c>.</summary>
    public string PrimarySeed { get; set; } = "#2B6CB0";

    /// <summary>Tertiary / accent seed, <c>#RRGGBB</c>.</summary>
    public string TertiarySeed { get; set; } = "#DD6B20";

    /// <summary>Neutral surface / text seed, <c>#RRGGBB</c>.</summary>
    public string NeutralSeed { get; set; } = "#5F6368";

    /// <summary>Shown in the toolbar, the sidenav header, the browser tab and the documents' header.</summary>
    public string PortalTitle { get; set; } = PortalBranding.DefaultPortalTitle;

    /// <summary>Public URL of the company logo. Null → the title is shown as text.</summary>
    public string? LogoUrl { get; set; }

    /// <summary>Optional dark-theme logo; falls back to <see cref="LogoUrl"/>.</summary>
    public string? LogoDarkUrl { get; set; }

    /// <summary>Public URL of the favicon. Null → the app's own icon.</summary>
    public string? FaviconUrl { get; set; }

    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;

    /// <summary>E-mail of the Admin who last saved, when known.</summary>
    public string? UpdatedBy { get; set; }
}

/// <summary>
/// How a company reaches its main ERP. One row per tenant at most; without it, or while it is
/// switched off, the company's confirmed quotes are not sent anywhere. Read only by the API: the
/// table has no Data API policy, and the API key is stored encrypted.
/// </summary>
public class TenantErpConnection : ITenantOwned
{
    /// <summary>Column sizes, shared by the mapping and the edit rules.</summary>
    public const int BaseUrlMaxLength = 500, ApiKeyHeaderMaxLength = 100, ApiKeyMaxLength = 500;

    public int Id { get; set; }
    public int TenantId { get; set; }

    /// <summary>The connector that speaks to the ERP (<c>Http</c>).</summary>
    public string Provider { get; set; } = "Http";

    /// <summary>False pauses the integration: nothing is queued or sent, and what is queued waits.</summary>
    public bool Enabled { get; set; } = true;

    /// <summary>Base URL of the ERP's order API, e.g. <c>https://erp.example.com/api</c>.</summary>
    public string BaseUrl { get; set; } = string.Empty;

    /// <summary>Header carrying the API key.</summary>
    public string ApiKeyHeader { get; set; } = "X-Api-Key";

    /// <summary>The API key, encrypted by the server's secret protector; null when the ERP needs none.</summary>
    public string? ApiKeyProtected { get; set; }

    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;

    /// <summary>E-mail of the Admin who last saved, when known.</summary>
    public string? UpdatedBy { get; set; }
}

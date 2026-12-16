using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using HvacErp.Application.Common;
using HvacErp.Application.Dtos;
using HvacErp.Application.Interfaces;
using HvacErp.Domain.Entities;
using HvacErp.Domain.Enums;

namespace HvacErp.Application.Services;

/// <summary>
/// Reads and edits the deployment's one-row portal branding and each company's own look, and
/// uploads their assets.
/// </summary>
public partial class BrandingService(
    IAppDbContext context,
    IFileStorageService storage,
    ICurrentUser currentUser) : IBrandingService
{
    private const int SingletonId = 1;
    private const string CompanyOperation = "edit the company's look";

    /// <summary>The largest company asset accepted, in bytes.</summary>
    public const int MaxCompanyAssetBytes = 5_000_000;

    private static readonly HashSet<string> AssetKinds =
        new(StringComparer.OrdinalIgnoreCase) { "logo", "logo-dark", "favicon", "login-background" };

    // The login background belongs to the login page, which is the deployment's.
    private static readonly HashSet<string> CompanyAssetKinds =
        new(StringComparer.OrdinalIgnoreCase) { "logo", "logo-dark", "favicon" };

    // content type -> file extension for the image formats we accept.
    private static readonly Dictionary<string, string> AllowedContentTypes = new(StringComparer.OrdinalIgnoreCase)
    {
        ["image/png"] = ".png",
        ["image/jpeg"] = ".jpg",
        ["image/webp"] = ".webp",
        ["image/svg+xml"] = ".svg",
        ["image/x-icon"] = ".ico",
        ["image/vnd.microsoft.icon"] = ".ico",
    };

    public async Task<PortalBrandingDto> GetAsync(CancellationToken cancellationToken = default)
    {
        var row = await context.PortalBrandings.AsNoTracking()
            .FirstOrDefaultAsync(b => b.Id == SingletonId, cancellationToken);
        return ToDto(row ?? new PortalBranding());
    }

    public async Task<PortalBrandingDto> GetCurrentAsync(CancellationToken cancellationToken = default)
    {
        var deployment = await GetAsync(cancellationToken);
        var company = await FindCompanyRowAsync(tracked: false, cancellationToken);
        return company is null
            ? deployment
            : new PortalBrandingDto(
                company.PrimarySeed, company.TertiarySeed, company.NeutralSeed, company.PortalTitle,
                company.LogoUrl, company.LogoDarkUrl, company.FaviconUrl, deployment.LoginBackgroundUrl,
                company.UpdatedAt, Company: true);
    }

    public async Task<PortalBrandingDto> UpdateAsync(
        UpdatePortalBrandingRequest request, CancellationToken cancellationToken = default)
    {
        var (primary, tertiary, neutral, title) = Validate(request);

        var row = await GetOrCreateRowAsync(cancellationToken);
        row.PrimarySeed = primary;
        row.TertiarySeed = tertiary;
        row.NeutralSeed = neutral;
        row.PortalTitle = title;
        Stamp(row);

        await context.SaveChangesAsync(cancellationToken);
        return ToDto(row);
    }

    public async Task<CompanyBrandingDto> GetCompanyAsync(CancellationToken cancellationToken = default)
    {
        currentUser.EnsureInRole(CompanyOperation, UserRole.Admin);
        var row = await FindCompanyRowAsync(tracked: false, cancellationToken);
        if (row is not null)
        {
            return ToCompanyDto(row);
        }

        var start = await NewCompanyRowAsync(cancellationToken);
        return ToCompanyDto(start) with { Customized = false, UpdatedAt = null };
    }

    public async Task<CompanyBrandingDto> UpdateCompanyAsync(
        UpdatePortalBrandingRequest request, CancellationToken cancellationToken = default)
    {
        currentUser.EnsureInRole(CompanyOperation, UserRole.Admin);
        var (primary, tertiary, neutral, title) = Validate(request);

        var row = await GetOrCreateCompanyRowAsync(cancellationToken);
        row.PrimarySeed = primary;
        row.TertiarySeed = tertiary;
        row.NeutralSeed = neutral;
        row.PortalTitle = title;
        StampCompany(row);

        await context.SaveChangesAsync(cancellationToken);
        return ToCompanyDto(row);
    }

    public async Task ResetCompanyAsync(CancellationToken cancellationToken = default)
    {
        currentUser.EnsureInRole(CompanyOperation, UserRole.Admin);
        var row = await FindCompanyRowAsync(tracked: true, cancellationToken);
        if (row is null)
        {
            return;
        }

        // The uploaded files stay in the public bucket: they were public already, and a look put
        // back by a later upload never points at them again.
        context.TenantBrandings.Remove(row);
        await context.SaveChangesAsync(cancellationToken);
    }

    public async Task<CompanyBrandingDto> UploadCompanyAssetAsync(
        string kind, Stream content, CancellationToken cancellationToken = default)
    {
        currentUser.EnsureInRole(CompanyOperation, UserRole.Admin);
        var normalizedKind = RequireCompanyAssetKind(kind);

        using var buffer = new MemoryStream();
        await content.CopyToAsync(buffer, cancellationToken);
        if (buffer.Length == 0)
        {
            throw new BusinessRuleException("The file is empty.");
        }
        if (buffer.Length > MaxCompanyAssetBytes)
        {
            throw new BusinessRuleException("The image must be at most 5 MB.");
        }

        // The bytes decide, not the name or the type the browser sent: a company's upload is
        // published on the storage host, so only plain raster images are accepted (no SVG, which
        // can carry script).
        var (contentType, extension) = DetectCompanyAssetType(buffer.GetBuffer().AsSpan(0, (int)Math.Min(buffer.Length, UploadedFileInspector.HeaderLength)))
            ?? throw new BusinessRuleException("Unsupported image type. Use PNG, JPEG, WebP or ICO.");

        var tenantId = context.Tenant.RequireTenantId();
        buffer.Position = 0;
        var path = $"branding/tenants/{tenantId}/{normalizedKind}-{DateTime.UtcNow:yyyyMMddHHmmssfff}{extension}";
        var url = await storage.UploadPublicAsync(path, buffer, contentType, cancellationToken);

        var row = await GetOrCreateCompanyRowAsync(cancellationToken);
        SetCompanyAsset(row, normalizedKind, url);
        StampCompany(row);

        await context.SaveChangesAsync(cancellationToken);
        return ToCompanyDto(row);
    }

    public async Task<CompanyBrandingDto> RemoveCompanyAssetAsync(string kind, CancellationToken cancellationToken = default)
    {
        currentUser.EnsureInRole(CompanyOperation, UserRole.Admin);
        var normalizedKind = RequireCompanyAssetKind(kind);

        var row = await FindCompanyRowAsync(tracked: true, cancellationToken)
            ?? throw new BusinessRuleException("The company uses the deployment's look; there is nothing to remove.");
        SetCompanyAsset(row, normalizedKind, url: null);
        StampCompany(row);

        await context.SaveChangesAsync(cancellationToken);
        return ToCompanyDto(row);
    }

    public async Task<BrandingAssetDto> UploadAssetAsync(
        string kind, Stream content, string contentType, string? fileName, CancellationToken cancellationToken = default)
    {
        if (!AssetKinds.Contains(kind))
        {
            throw new BusinessRuleException(
                $"Unknown branding asset '{kind}'. Expected one of: {string.Join(", ", AssetKinds)}.");
        }

        var extension = ResolveExtension(contentType, fileName)
            ?? throw new BusinessRuleException(
                "Unsupported image type. Use PNG, JPEG, WebP, SVG or ICO.");

        var normalizedKind = kind.ToLowerInvariant();
        var path = $"branding/{normalizedKind}-{DateTime.UtcNow:yyyyMMddHHmmssfff}{extension}";
        // Shown on the login page before anyone signs in: a public asset by nature.
        var url = await storage.UploadPublicAsync(path, content, contentType, cancellationToken);

        var row = await GetOrCreateRowAsync(cancellationToken);
        switch (normalizedKind)
        {
            case "logo": row.LogoUrl = url; break;
            case "logo-dark": row.LogoDarkUrl = url; break;
            case "favicon": row.FaviconUrl = url; break;
            case "login-background": row.LoginBackgroundUrl = url; break;
        }
        Stamp(row);

        await context.SaveChangesAsync(cancellationToken);
        return new BrandingAssetDto(url);
    }

    private async Task<PortalBranding> GetOrCreateRowAsync(CancellationToken cancellationToken)
    {
        var row = await context.PortalBrandings.FirstOrDefaultAsync(b => b.Id == SingletonId, cancellationToken);
        if (row is null)
        {
            row = new PortalBranding { Id = SingletonId };
            context.PortalBrandings.Add(row);
        }
        return row;
    }

    private void Stamp(PortalBranding row)
    {
        row.UpdatedAt = DateTime.UtcNow;
        row.UpdatedBy = currentUser.Name;
    }

    private void StampCompany(TenantBranding row)
    {
        row.UpdatedAt = DateTime.UtcNow;
        row.UpdatedBy = currentUser.Name;
    }

    /// <summary>
    /// The caller's company look, or null. Picked by the request's own tenant (on top of the context's
    /// filter), so no other company's row is ever returned — not even in the system context.
    /// </summary>
    private async Task<TenantBranding?> FindCompanyRowAsync(bool tracked, CancellationToken cancellationToken)
    {
        if (context.Tenant.TenantId is not { } tenantId)
        {
            return null;
        }

        var rows = tracked ? context.TenantBrandings : context.TenantBrandings.AsNoTracking();
        return await rows.FirstOrDefaultAsync(b => b.TenantId == tenantId, cancellationToken);
    }

    private async Task<TenantBranding> GetOrCreateCompanyRowAsync(CancellationToken cancellationToken)
    {
        var row = await FindCompanyRowAsync(tracked: true, cancellationToken);
        if (row is null)
        {
            row = await NewCompanyRowAsync(cancellationToken);
            context.TenantBrandings.Add(row);
        }
        return row;
    }

    /// <summary>
    /// A company's first own look: the deployment's colours and the company's name, without the
    /// deployment's logos (they are someone else's).
    /// </summary>
    private async Task<TenantBranding> NewCompanyRowAsync(CancellationToken cancellationToken)
    {
        var tenantId = context.Tenant.RequireTenantId();
        var deployment = await GetAsync(cancellationToken);
        var name = await context.Tenants.AsNoTracking()
            .Where(t => t.Id == tenantId)
            .Select(t => t.Name)
            .FirstOrDefaultAsync(cancellationToken);

        return new TenantBranding
        {
            PrimarySeed = deployment.PrimarySeed,
            TertiarySeed = deployment.TertiarySeed,
            NeutralSeed = deployment.NeutralSeed,
            PortalTitle = string.IsNullOrWhiteSpace(name) ? deployment.PortalTitle : name.Trim(),
        };
    }

    private static string RequireCompanyAssetKind(string kind) =>
        CompanyAssetKinds.Contains(kind)
            ? kind.ToLowerInvariant()
            : throw new BusinessRuleException(
                $"Unknown branding asset '{kind}'. Expected one of: {string.Join(", ", CompanyAssetKinds)}.");

    private static void SetCompanyAsset(TenantBranding row, string kind, string? url)
    {
        switch (kind)
        {
            case "logo": row.LogoUrl = url; break;
            case "logo-dark": row.LogoDarkUrl = url; break;
            case "favicon": row.FaviconUrl = url; break;
        }
    }

    /// <summary>PNG, JPEG or WebP (by <see cref="UploadedFileInspector"/>) or a Windows icon, by its first bytes.</summary>
    private static (string ContentType, string Extension)? DetectCompanyAssetType(ReadOnlySpan<byte> header)
    {
        if (header.StartsWith<byte>([0x00, 0x00, 0x01, 0x00]))
        {
            return ("image/x-icon", ".ico");
        }

        return UploadedFileInspector.DetectAttachmentType(header) switch
        {
            "image/png" => ("image/png", ".png"),
            "image/jpeg" => ("image/jpeg", ".jpg"),
            "image/webp" => ("image/webp", ".webp"),
            _ => null,
        };
    }

    private static (string Primary, string Tertiary, string Neutral, string Title) Validate(UpdatePortalBrandingRequest request)
    {
        var primary = NormalizeHex(request.PrimarySeed, nameof(request.PrimarySeed));
        var tertiary = NormalizeHex(request.TertiarySeed, nameof(request.TertiarySeed));
        var neutral = NormalizeHex(request.NeutralSeed, nameof(request.NeutralSeed));

        var title = request.PortalTitle?.Trim();
        if (string.IsNullOrEmpty(title))
        {
            throw new BusinessRuleException("Portal title must not be empty.");
        }
        if (title.Length > 200)
        {
            throw new BusinessRuleException("Portal title must be at most 200 characters.");
        }

        return (primary, tertiary, neutral, title);
    }

    private static string NormalizeHex(string? value, string field)
    {
        var trimmed = value?.Trim() ?? string.Empty;
        if (!HexColor().IsMatch(trimmed))
        {
            throw new BusinessRuleException($"{field} must be a hex colour in #RRGGBB form.");
        }
        return trimmed.ToUpperInvariant();
    }

    private static string? ResolveExtension(string? contentType, string? fileName)
    {
        if (!string.IsNullOrWhiteSpace(contentType) && AllowedContentTypes.TryGetValue(contentType.Trim(), out var ext))
        {
            return ext;
        }

        var fromName = Path.GetExtension(fileName ?? string.Empty).ToLowerInvariant();
        return AllowedContentTypes.Values.Contains(fromName) || fromName == ".jpeg" ? Normalize(fromName) : null;

        static string Normalize(string e) => e == ".jpeg" ? ".jpg" : e;
    }

    private static PortalBrandingDto ToDto(PortalBranding b) => new(
        b.PrimarySeed, b.TertiarySeed, b.NeutralSeed, b.PortalTitle,
        b.LogoUrl, b.LogoDarkUrl, b.FaviconUrl, b.LoginBackgroundUrl, b.UpdatedAt);

    private static CompanyBrandingDto ToCompanyDto(TenantBranding b) => new(
        true, b.PrimarySeed, b.TertiarySeed, b.NeutralSeed, b.PortalTitle,
        b.LogoUrl, b.LogoDarkUrl, b.FaviconUrl, b.UpdatedAt);

    [GeneratedRegex("^#[0-9a-fA-F]{6}$")]
    private static partial Regex HexColor();
}

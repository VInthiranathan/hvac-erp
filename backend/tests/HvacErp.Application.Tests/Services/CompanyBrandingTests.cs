using Microsoft.EntityFrameworkCore;
using HvacErp.Application.Common;
using HvacErp.Application.Dtos;
using HvacErp.Application.Services;
using HvacErp.Application.Tests.Support;
using HvacErp.Domain.Entities;
using HvacErp.Domain.Enums;

namespace HvacErp.Application.Tests.Services;

/// <summary>A company's own look after sign-in, next to the deployment's on the login page.</summary>
public class CompanyBrandingTests
{
    private const int TenantB = 2;
    private static readonly byte[] Png = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 0, 0, 0, 0x0D, 1, 2, 3];
    private static readonly byte[] Icon = [0x00, 0x00, 0x01, 0x00, 0x01, 0x00, 0x10, 0x10, 0, 0, 0, 0];
    private static readonly byte[] Svg = "<svg xmlns=\"http://www.w3.org/2000/svg\"><script>alert(1)</script></svg>"u8.ToArray();

    private readonly string _database = $"company-branding-{Guid.NewGuid():N}";
    private readonly FakeStorage _storage = new();

    private static UpdatePortalBrandingRequest Look(string title, string primary = "#112233") =>
        new(primary, "#445566", "#778899", title);

    private BrandingService Branding(int tenantId = Tenant.DefaultId, UserRole role = UserRole.Admin)
    {
        var db = TestDb.Create(FixedTenantContext.For(tenantId, Store.DefaultId), _database);
        TestDb.EnsureTenant(db, tenantId, name: tenantId == Tenant.DefaultId ? "Clima Nord" : "Freddo Sud");
        db.SaveChanges();
        return new BrandingService(db, _storage, new FakeCurrentUser("admin@example.com", "u1", role));
    }

    private async Task SeedDeploymentAsync()
    {
        var deployment = new BrandingService(TestDb.Create(FixedTenantContext.System, _database), _storage, new FakeCurrentUser(id: null));
        await deployment.UpdateAsync(Look("Product name", "#2B6CB0"));
    }

    [Fact]
    public async Task Without_its_own_look_a_company_starts_from_the_deployment_colours_and_its_own_name()
    {
        await SeedDeploymentAsync();

        var start = await Branding().GetCompanyAsync();
        var current = await Branding().GetCurrentAsync();

        Assert.Equal((false, "#2B6CB0", "Clima Nord", null), (start.Customized, start.PrimarySeed, start.PortalTitle, start.UpdatedAt));
        Assert.Equal((false, "Product name"), (current.Company, current.PortalTitle));
    }

    [Fact]
    public async Task A_companys_look_is_seen_by_its_members_only_and_the_login_page_keeps_the_deployments()
    {
        await SeedDeploymentAsync();

        var saved = await Branding().UpdateCompanyAsync(Look("Clima Nord srl"));

        var mine = await Branding(role: UserRole.Warehouse).GetCurrentAsync();
        var other = await Branding(TenantB, UserRole.Warehouse).GetCurrentAsync();
        var login = await Branding().GetAsync();
        var noCompany = await new BrandingService(TestDb.Create(FixedTenantContext.None, _database), _storage, new FakeCurrentUser())
            .GetCurrentAsync();

        Assert.True(saved.Customized);
        Assert.Equal((true, "Clima Nord srl", "#112233"), (mine.Company, mine.PortalTitle, mine.PrimarySeed));
        Assert.Equal((false, "Product name"), (other.Company, other.PortalTitle));
        Assert.Equal("Product name", login.PortalTitle);
        Assert.Equal("Product name", noCompany.PortalTitle);
    }

    [Fact]
    public async Task Resetting_goes_back_to_the_deployments_look()
    {
        await Branding().UpdateCompanyAsync(Look("Clima Nord srl"));

        await Branding().ResetCompanyAsync();

        Assert.False((await Branding().GetCurrentAsync()).Company);
        Assert.False((await Branding().GetCompanyAsync()).Customized);
    }

    [Fact]
    public async Task Assets_are_recognised_by_their_bytes_and_stored_under_the_company()
    {
        var withLogo = await Branding().UploadCompanyAssetAsync("logo", new MemoryStream(Png));
        var withIcon = await Branding().UploadCompanyAssetAsync("favicon", new MemoryStream(Icon));

        var logo = Assert.Single(_storage.PublicAssets, a => a.Key.Contains("/logo-"));
        Assert.StartsWith($"branding/tenants/{Tenant.DefaultId}/logo-", logo.Key);
        Assert.EndsWith(".png", logo.Key);
        Assert.Equal("image/png", logo.Value.ContentType);
        Assert.True(withLogo.Customized);
        Assert.EndsWith(logo.Key, withLogo.LogoUrl);
        Assert.EndsWith(".ico", withIcon.FaviconUrl);
        Assert.Equal(withLogo.LogoUrl, withIcon.LogoUrl);

        // SVG can carry script and would be published on the storage host; a renamed file is still SVG.
        var svg = await Assert.ThrowsAsync<BusinessRuleException>(() => Branding().UploadCompanyAssetAsync("logo", new MemoryStream(Svg)));
        Assert.Contains("PNG", svg.Message);
        await Assert.ThrowsAsync<BusinessRuleException>(() => Branding().UploadCompanyAssetAsync("login-background", new MemoryStream(Png)));
        await Assert.ThrowsAsync<BusinessRuleException>(() => Branding().UploadCompanyAssetAsync("logo", new MemoryStream()));

        var removed = await Branding().RemoveCompanyAssetAsync("logo");
        Assert.Null(removed.LogoUrl);
        Assert.NotNull(removed.FaviconUrl);
    }

    [Fact]
    public async Task Only_the_companys_admin_edits_its_look()
    {
        var sales = Branding(role: UserRole.Sales);

        await Assert.ThrowsAsync<ForbiddenException>(() => sales.GetCompanyAsync());
        await Assert.ThrowsAsync<ForbiddenException>(() => sales.UpdateCompanyAsync(Look("Mine")));
        await Assert.ThrowsAsync<ForbiddenException>(() => sales.UploadCompanyAssetAsync("logo", new MemoryStream(Png)));
        await Assert.ThrowsAsync<ForbiddenException>(() => sales.ResetCompanyAsync());
        await Assert.ThrowsAsync<BusinessRuleException>(() => Branding().UpdateCompanyAsync(Look("Bad", primary: "blue")));
    }

    [Fact]
    public async Task Documents_carry_the_issuing_companys_title_and_logo()
    {
        await SeedDeploymentAsync();
        await Branding().UpdateCompanyAsync(Look("Clima Nord srl"));
        await Branding().UploadCompanyAssetAsync("logo", new MemoryStream(Png));

        var mine = await RenderContextAsync(Tenant.DefaultId);
        var other = await RenderContextAsync(TenantB);

        Assert.Equal("Clima Nord srl", mine.PortalTitle);
        Assert.Equal(Png, mine.LogoImage);
        Assert.Equal(("Product name", (byte[]?)null), (other.PortalTitle, other.LogoImage));
    }

    private async Task<PdfRenderContext> RenderContextAsync(int tenantId)
    {
        var db = TestDb.Create(FixedTenantContext.For(tenantId, Store.DefaultId), _database);
        var templates = new PdfTemplateService(db, new FakeCurrentUser(), null!, null!, null!);
        return await PdfRenderContextFactory.CreateAsync(PdfDocumentType.Quote, db, templates, _storage, CancellationToken.None);
    }
}

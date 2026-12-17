using System.Security.Claims;
using Microsoft.Extensions.Configuration;
using HvacErp.Application.Common;
using HvacErp.Application.Tests.Support;
using HvacErp.Domain.Entities;
using HvacErp.Domain.Enums;
using HvacErp.Infrastructure.Auth;
using HvacErp.Infrastructure.Persistence;

namespace HvacErp.Application.Tests.Tenancy;

/// <summary>Which sessions owe a second factor, and that sign-in resolution says who has one.</summary>
public class MfaRuleTests
{
    private static readonly Guid Anna = Guid.Parse("00000000-0000-0000-0000-00000000000b");

    private static ClaimsPrincipal Session(string? aal) => new(new ClaimsIdentity(
        aal is null ? [] : [new Claim(AppClaimTypes.AssuranceLevel, aal)], "test"));

    private static ResolvedAccess Access(UserRole? role, bool factor = false, bool platformAdmin = false) =>
        new(Anna, platformAdmin, role is null ? null : 1, role, role is null ? [] : [1], role is null ? null : 1, factor);

    private static readonly MfaOptions Optional = new();
    private static readonly MfaOptions AdminsMustEnrol = new() { RequireMfaForAdmins = true };

    [Theory]
    [InlineData("aal1")]
    [InlineData(null)]
    public void A_person_with_a_factor_owes_the_code_on_a_password_session(string? aal)
    {
        Assert.Equal(AppClaimTypes.MfaVerify, SupabaseUserClaimsTransformation.MfaOwed(Session(aal), Access(UserRole.Sales, factor: true), Optional));
    }

    [Fact]
    public void A_second_factor_session_owes_nothing()
    {
        Assert.Null(SupabaseUserClaimsTransformation.MfaOwed(Session("aal2"), Access(UserRole.Admin, factor: true), AdminsMustEnrol));
        Assert.Null(SupabaseUserClaimsTransformation.MfaOwed(Session("aal2"), Access(UserRole.Admin), AdminsMustEnrol));
    }

    [Fact]
    public void Without_a_factor_only_admins_owe_one_and_only_when_required()
    {
        Assert.Null(SupabaseUserClaimsTransformation.MfaOwed(Session("aal1"), Access(UserRole.Admin), Optional));
        Assert.Null(SupabaseUserClaimsTransformation.MfaOwed(Session("aal1"), Access(UserRole.Warehouse), AdminsMustEnrol));
        Assert.Equal(AppClaimTypes.MfaEnrol, SupabaseUserClaimsTransformation.MfaOwed(Session("aal1"), Access(UserRole.Admin), AdminsMustEnrol));
        Assert.Equal(AppClaimTypes.MfaEnrol,
            SupabaseUserClaimsTransformation.MfaOwed(Session("aal1"), Access(null, platformAdmin: true), AdminsMustEnrol));
    }

    [Fact]
    public async Task Resolution_reports_the_factor_with_or_without_a_tenant()
    {
        var db = TestDb.Create(FixedTenantContext.None);
        using (db.AsSystem())
        {
            db.Tenants.Add(new Tenant { Id = 1, Name = "Alfa" });
            db.Stores.Add(new Store { Id = 1, TenantId = 1, Name = "Alfa" });
            db.Users.Add(new AppUser { Id = Anna, Email = "anna@example.com", DisplayName = "Anna" });
            db.TenantMemberships.Add(new TenantMembership { TenantId = 1, UserId = Anna, Role = UserRole.Sales, AllStores = true });
            db.SaveChanges();
        }
        var lookup = new Enrolled(Anna);
        var resolver = new TenantAccessResolver(db, new ConfigurationBuilder().Build(), mfa: lookup);

        Assert.True((await resolver.ResolveAsync(Anna, null, null, null)).HasVerifiedFactor);
        Assert.True((await resolver.ResolveAsync(Anna, null, 99, null)).HasVerifiedFactor);
        Assert.False((await resolver.ResolveAsync(Guid.NewGuid(), "new@example.com", null, null)).HasVerifiedFactor);
    }

    private sealed class Enrolled(Guid userId) : IMfaFactorLookup
    {
        public Task<bool> HasVerifiedFactorAsync(Guid id, CancellationToken cancellationToken = default) =>
            Task.FromResult(id == userId);
    }
}

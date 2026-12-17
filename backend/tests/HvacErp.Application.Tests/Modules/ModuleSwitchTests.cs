using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using HvacErp.Application.Modules;
using HvacErp.Application.Services;
using HvacErp.Application.Tests.Erp;
using HvacErp.Application.Tests.Support;
using HvacErp.Infrastructure;
using HvacErp.Infrastructure.Modules;

namespace HvacErp.Application.Tests.Modules;

public class ModuleSwitchTests
{
    private static ConfiguredModuleSwitches Switches(string? disabled) =>
        new(new StaticMonitor<ModuleOptions>(new ModuleOptions { Disabled = disabled }));

    [Theory]
    [InlineData(null, new[] { "Erp", "FGas" })]
    [InlineData("", new[] { "Erp", "FGas" })]
    [InlineData("fgas", new[] { "Erp" })]
    [InlineData(" Erp ; FGAS ", new string[0])]
    [InlineData("Erp,Erp", new[] { "FGas" })]
    public void Disabled_names_any_case_and_separator_switch_modules_off(string? disabled, string[] enabled)
    {
        var switches = Switches(disabled);

        Assert.Equal(enabled, switches.Enabled);
        Assert.All(AppModules.All, m => Assert.Equal(enabled.Contains(m), switches.IsEnabled(m)));
    }

    [Fact]
    public void Without_switches_every_module_is_on()
    {
        Assert.Equal(AppModules.All, AllModulesOn.Instance.Enabled);
        Assert.True(AllModulesOn.Instance.IsEnabled(AppModules.FGas));
    }

    [Fact]
    public void An_unknown_module_name_stops_the_start()
    {
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["ConnectionStrings:Postgres"] = "Host=unused",
                ["Supabase:Url"] = "https://test.supabase.co",
                ["Supabase:ServiceRoleKey"] = "test-key",
                ["Modules:Disabled"] = "Erp,Warehose",
            })
            .Build();
        var provider = new ServiceCollection().AddLogging().AddInfrastructure(configuration).BuildServiceProvider();

        var error = Assert.Throws<OptionsValidationException>(() => provider.GetRequiredService<IOptions<ModuleOptions>>().Value);
        Assert.Contains("Erp, FGas", error.Message);
    }

    [Fact]
    public async Task The_signed_in_profile_lists_the_modules_that_are_on()
    {
        await using var db = TestDb.Create();

        var me = await new AccessService(db, new FakeCurrentUser(), TestDb.DefaultTenant, Switches("FGas")).GetCurrentUserAsync();
        var everything = await new AccessService(db, new FakeCurrentUser(), TestDb.DefaultTenant).GetCurrentUserAsync();

        Assert.Equal(["Erp"], me.Modules);
        Assert.Equal(["Erp", "FGas"], everything.Modules);
    }
}

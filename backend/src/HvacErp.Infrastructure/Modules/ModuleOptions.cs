using Microsoft.Extensions.Options;
using HvacErp.Application.Modules;

namespace HvacErp.Infrastructure.Modules;

/// <summary>Configuration section <c>Modules</c>: the modules this deployment switches off.</summary>
public sealed class ModuleOptions
{
    /// <summary>The configuration section name.</summary>
    public const string Section = "Modules";

    /// <summary>
    /// <see cref="AppModules"/> names to switch off, separated by commas, semicolons or spaces, in any
    /// letter case (e.g. <c>Erp,FGas</c>). Empty: every module on. An unknown name stops the API at
    /// start, so a typo never leaves a module on unnoticed.
    /// </summary>
    public string? Disabled { get; set; }

    /// <summary>The names in <see cref="Disabled"/>, as written.</summary>
    public IEnumerable<string> DisabledNames =>
        (Disabled ?? string.Empty).Split([',', ';', ' '], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
}

/// <summary><see cref="IModuleSwitches"/> read from <see cref="ModuleOptions"/> (a configuration reload applies).</summary>
public sealed class ConfiguredModuleSwitches(IOptionsMonitor<ModuleOptions> options) : IModuleSwitches
{
    /// <inheritdoc />
    public bool IsEnabled(string module) => !Off().Contains(module);

    /// <inheritdoc />
    public IReadOnlyList<string> Enabled => AppModules.All.Where(IsEnabled).ToList();

    private HashSet<string> Off() =>
        options.CurrentValue.DisabledNames.Select(AppModules.Find).OfType<string>().ToHashSet();
}

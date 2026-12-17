namespace HvacErp.Application.Modules;

/// <summary>
/// The parts of the product a deployment can switch off when its companies do not use them
/// (configuration <c>Modules:Disabled</c>). A switched-off module disappears from the navigation and
/// settings, and its endpoints answer 404. The core (clients, quotes, repairs, installations) is
/// always on.
/// </summary>
public static class AppModules
{
    /// <summary>The main-ERP integration: the ERP connection, the order outbox and its worker, ERP status on quotes.</summary>
    public const string Erp = "Erp";

    /// <summary>F-Gas refrigerant-handling records on quotes and repairs.</summary>
    public const string FGas = "FGas";

    /// <summary>Every switchable module, in display order.</summary>
    public static readonly IReadOnlyList<string> All = [Erp, FGas];

    /// <summary>The known module named <paramref name="name"/> in any letter case, or null.</summary>
    public static string? Find(string name) =>
        All.FirstOrDefault(m => string.Equals(m, name.Trim(), StringComparison.OrdinalIgnoreCase));
}

/// <summary>Which <see cref="AppModules"/> are on for this deployment.</summary>
public interface IModuleSwitches
{
    /// <summary>Whether <paramref name="module"/> (an <see cref="AppModules"/> name) is on.</summary>
    bool IsEnabled(string module);

    /// <summary>The modules that are on, in <see cref="AppModules.All"/> order.</summary>
    IReadOnlyList<string> Enabled { get; }
}

/// <summary>Every module on: what a deployment gets without <c>Modules:Disabled</c>, and what services assume without switches.</summary>
public sealed class AllModulesOn : IModuleSwitches
{
    /// <summary>The shared instance.</summary>
    public static readonly AllModulesOn Instance = new();

    /// <inheritdoc />
    public bool IsEnabled(string module) => true;

    /// <inheritdoc />
    public IReadOnlyList<string> Enabled => AppModules.All;
}

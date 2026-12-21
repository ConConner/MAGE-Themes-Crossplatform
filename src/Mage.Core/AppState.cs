using mage.Options;
using mage.Properties;
using mage.Warnings;
using Microsoft.Extensions.DependencyInjection;
using System;
using System.Linq;
using System.Reflection;

namespace mage;

/// <summary>
/// Application wide state that the WinForms version kept as static members of <c>Program</c>.
/// Core code uses <c>AppState.*</c>; the desktop application keeps a thin <c>mage.Program</c> facade that forwards here.
/// </summary>
public static class AppState
{
    private static IServiceProvider services;

    /// <summary>DI container with all rule (<see cref="IRule"/>) implementations of the Core assembly registered.
    /// Built lazily on first access (AppState.ConfigureServices in the original); the desktop may also call <see cref="ConfigureServices"/> at start-up.</summary>
    public static IServiceProvider Services
    {
        get => services ??= ConfigureServices();
        set => services = value;
    }

    /// <summary>Builds the service provider by scanning the Core assembly for rule implementations.</summary>
    public static IServiceProvider ConfigureServices()
    {
        var serviceCollection = new ServiceCollection();

        // Every rule is registered once as a singleton and exposed under IRule (all rules,
        // used by the settings page) and under its specific rule interface (used by the validator).
        Type[] ruleInterfaces = [typeof(IRule), typeof(IClipdataRule), typeof(IRoomObjectRule)];
        var ruleTypes = Assembly.GetExecutingAssembly()
            .GetTypes()
            .Where(t => typeof(IRule).IsAssignableFrom(t) && !t.IsInterface && !t.IsAbstract);

        foreach (var ruleType in ruleTypes)
        {
            serviceCollection.AddSingleton(ruleType);
            foreach (var ruleInterface in ruleInterfaces.Where(i => i.IsAssignableFrom(ruleType)))
                serviceCollection.AddSingleton(ruleInterface, sp => sp.GetRequiredService(ruleType));
        }

        services = serviceCollection.BuildServiceProvider();
        return services;
    }

    private static string version;
    /// <summary>Application version string, e.g. "1.27.0.0". Defaults to the version of the Core assembly;
    /// the desktop application may overwrite it with its own assembly version at start-up.</summary>
    public static string Version
    {
        get => version ??= Assembly.GetExecutingAssembly().GetName().Version.ToString();
        set => version = value;
    }

    public static string ShortVersion
    {
        get
        {
            string[] parts = Version.Split('.');
            return $"{parts[0]}.{parts[1]}";
        }
    }

    private static bool experimentalFeaturesEnabled = false;
    /// <summary>Setting a value that differs from the persisted setting raises <see cref="ExperimentalFeaturesChanged"/>
    /// (the original showed a "You may need to restart the program for all changes to take effect." message box here).</summary>
    public static bool ExperimentalFeaturesEnabled
    {
        get => experimentalFeaturesEnabled;
        set
        {
            experimentalFeaturesEnabled = value;
            if (Settings.Default.experimentalFeatures == value) return;
            ExperimentalFeaturesChanged?.Invoke(value);
        }
    }

    private static bool legacyEditor = false;
    public static bool LegacyEditors
    {
        get => legacyEditor;
        set
        {
            legacyEditor = value;
            if (Settings.Default.legacyEditors == value) return;
        }
    }

    private static bool vibecodedFeatures = false;
    /// <summary>
    /// Enables features that were largely written by AI and are not fully understood or maintained by the authors.
    /// Setting it raises <see cref="VibecodedFeaturesChanged"/> (original: FormMain.Instance?.UpdateVibecodedFeatures()).
    /// </summary>
    public static bool VibecodedFeatures
    {
        get => vibecodedFeatures;
        set
        {
            vibecodedFeatures = value;
            VibecodedFeaturesChanged?.Invoke(value);
        }
    }

    /// <summary>UI hook: the desktop shows the "restart required" message box. Argument = new value.</summary>
    public static event Action<bool> ExperimentalFeaturesChanged;

    /// <summary>UI hook: the desktop refreshes the vibecoded-feature menu items (FormMain.UpdateVibecodedFeatures). Argument = new value.</summary>
    public static event Action<bool> VibecodedFeaturesChanged;

    private static Config config;
    /// <summary>The application wide <see cref="Options.Config"/>. The desktop replaces it with the deserialized
    /// Settings.config at start-up; until then (CLI / tests) a default instance is created on first use.</summary>
    public static Config Config
    {
        get => config ??= new Config();
        set => config = value;
    }

    /// <summary>The rule validator of the currently loaded room (FormMain.roomRuleValidator in the original).
    /// UI hook: the main window must assign it whenever it creates / clears its own validator.</summary>
    public static RuleValidator RoomRuleValidator { get; set; }
}

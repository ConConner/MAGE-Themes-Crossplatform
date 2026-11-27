using Avalonia;
using mage.Options;
using mage.Properties;
using System;
using System.Reflection;

namespace mage;

/// <summary>
/// Application entry point and the thin facade of the original <c>mage.Program</c> statics. The state itself lives in Core
/// (<see cref="AppState"/>); UI code can keep writing <c>Program.Version</c>, <c>Program.Config</c>,
/// <c>Program.ExperimentalFeaturesEnabled</c> ... exactly as in the WinForms version.
/// <para>Side effects of the original setters that touched the UI are events on <see cref="AppState"/> now and are wired by
/// <c>mage.UI.CoreHooks.Install()</c> (restart message box, <c>FormMain.UpdateVibecodedFeatures</c>).</para>
/// </summary>
public static class Program
{
    /// <summary>The command line arguments (without the executable); set by <see cref="Main"/>.</summary>
    public static string[] CommandLineArgs { get; private set; } = Array.Empty<string>();

    // Initialization code. Don't use any Avalonia, third-party APIs or any
    // SynchronizationContext-reliant code before AppMain is called: things aren't initialized yet.
    [STAThread]
    public static void Main(string[] args)
    {
        CommandLineArgs = args ?? Array.Empty<string>();
        BuildAvaloniaApp().StartWithClassicDesktopLifetime(args);
    }

    // Avalonia configuration, don't remove; also used by the visual designer.
    public static AppBuilder BuildAvaloniaApp()
        => AppBuilder.Configure<App>()
            .UsePlatformDetect()
            .WithInterFont()
            .LogToTrace();

    // ---- original Program statics (forwarded to Core) -------------------------------------------------------------

    /// <summary>DI container with all clipdata rules (<see cref="AppState.Services"/>).</summary>
    public static IServiceProvider Services => AppState.Services;

    /// <summary>"1.27.0.0" - the version of the desktop assembly (set at start-up, see <c>AppStartup</c>).</summary>
    public static string Version
    {
        get => AppState.Version;
        private set => AppState.Version = value;
    }

    /// <summary>"1.27"</summary>
    public static string ShortVersion => AppState.ShortVersion;

    /// <summary>Setting a value that differs from the saved setting shows the "restart required" message (via the
    /// <see cref="AppState.ExperimentalFeaturesChanged"/> event, see <c>CoreHooks</c>).</summary>
    public static bool ExperimentalFeaturesEnabled
    {
        get => AppState.ExperimentalFeaturesEnabled;
        set => AppState.ExperimentalFeaturesEnabled = value;
    }

    public static bool LegacyEditors
    {
        get => AppState.LegacyEditors;
        set => AppState.LegacyEditors = value;
    }

    /// <summary>Enables features that were largely written by AI and are not fully understood or maintained by the authors.
    /// Setting it refreshes the main window (<c>FormMain.UpdateVibecodedFeatures</c>, via <see cref="AppState.VibecodedFeaturesChanged"/>).</summary>
    public static bool VibecodedFeatures
    {
        get => AppState.VibecodedFeatures;
        set => AppState.VibecodedFeatures = value;
    }

    public static Config Config
    {
        get => AppState.Config;
        set => AppState.Config = value;
    }

    /// <summary>Version of the running desktop assembly, "1.27.0.0".</summary>
    internal static string AssemblyVersion => Assembly.GetExecutingAssembly().GetName().Version.ToString();

    internal static void InitVersion() => Version = AssemblyVersion;
}

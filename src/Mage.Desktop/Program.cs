using Avalonia;
using System;

namespace mage;

/// <summary>
/// Application entry point. PORT-NOTE: the original <c>mage.Program</c> also carried the global state
/// (<c>Program.Version</c>, <c>Program.Config</c>, ...). That state lives in Core (<c>mage.AppState</c>);
/// TODO-PORT: WP-Main adds the thin <c>Program</c> facade members here once Core has landed.
/// </summary>
public static class Program
{
    // Initialization code. Don't use any Avalonia, third-party APIs or any
    // SynchronizationContext-reliant code before AppMain is called: things aren't initialized yet.
    [STAThread]
    public static void Main(string[] args) => BuildAvaloniaApp()
        .StartWithClassicDesktopLifetime(args);

    // Avalonia configuration, don't remove; also used by the visual designer.
    public static AppBuilder BuildAvaloniaApp()
        => AppBuilder.Configure<App>()
            .UsePlatformDetect()
            .WithInterFont()
            .LogToTrace();
}

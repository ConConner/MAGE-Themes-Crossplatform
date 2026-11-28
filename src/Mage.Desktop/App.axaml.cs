using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Markup.Xaml;
using Avalonia.Threading;
using mage.Platform;
using mage.Theming;
using mage.UI;
using System;
using System.IO;

namespace mage;

public partial class App : Application
{
    public override void Initialize()
    {
        AvaloniaXamlLoader.Load(this);
        ThemeManager.Initialize(this);
        WindowManager.Initialize();
        HotKeys.InstallPlatformGestureLabels();   // macOS: "Ctrl+X" menu labels written in XAML show Cmd
    }

    public override void OnFrameworkInitializationCompleted()
    {
        // Core code talks to the UI through mage.Platform.Ui.Services.
        Ui.Services = new AvaloniaUiServices();

        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
        {
            // Global exception handlers show a message box; only for the real application (not in headless tests).
            Dispatcher.UIThread.UnhandledException += OnUnhandledUiException;
            AppDomain.CurrentDomain.UnhandledException += OnUnhandledDomainException;

            // application wide settings (themes, Config, Hex defaults, ...) and the Core UI hooks
            AppStartup.Initialize();

            var form = new FormMain();
            desktop.MainWindow = form;
            MacDockIcon.Apply();   // Dock icon also when not started from MAGE.app
            // WinForms' Application.Run(new FormMain()) ended with the main form: editors that were opened without an owner (the static
            // FormGraphicsNew / FormPaletteNew helpers) must not keep the process alive after the main window was closed.
            desktop.ShutdownMode = ShutdownMode.OnMainWindowClose;

            // check for opening rom directly (first command line argument), like the original Program.Main
            string[] args = Program.CommandLineArgs;
            if (args.Length > 0 && File.Exists(args[0]))
            {
                string path = args[0];
                Dispatcher.UIThread.Post(() => form.OpenROM(path));
            }

            Sound.PlaySound("mage.wav");
        }

        base.OnFrameworkInitializationCompleted();
    }

    private static void OnUnhandledUiException(object sender, DispatcherUnhandledExceptionEventArgs e)
    {
        e.Handled = true;
        ShowUnhandled(e.Exception);
    }

    private static void OnUnhandledDomainException(object sender, UnhandledExceptionEventArgs e)
    {
        if (e.ExceptionObject is Exception ex)
            ShowUnhandled(ex);
    }

    private static bool showingError;

    /// <summary>Shows an "unexpected error" message box (never throws, never nests).</summary>
    public static void ShowUnhandled(Exception ex)
    {
        if (showingError) return;
        showingError = true;
        try
        {
            Console.Error.WriteLine(ex);
            if (Dispatcher.UIThread.CheckAccess())
                Ui.Services.ShowMessage(ex.Message + "\n\n" + ex.StackTrace, "Unexpected error",
                    MessageBoxButtons.OK, MessageBoxIcon.Error, MessageBoxDefaultButton.Button1);
            else
                Dispatcher.UIThread.Post(() => ShowUnhandled(ex));
        }
        catch { /* nothing more we can do */ }
        finally { showingError = false; }
    }
}

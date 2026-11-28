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

    private static System.Runtime.InteropServices.PosixSignalRegistration sigterm;

    /// <summary>
    /// SIGTERM (an IDE's stop button, <c>kill</c>, logout): write the settings first - they are otherwise only saved when the main window
    /// is closed. The process still terminates afterwards. (SIGKILL cannot be caught.)
    /// </summary>
    private static void SaveSettingsOnTerminate(FormMain form)
    {
        if (OperatingSystem.IsWindows()) return;
        sigterm = System.Runtime.InteropServices.PosixSignalRegistration.Create(System.Runtime.InteropServices.PosixSignal.SIGTERM, _ =>
        {
            try { Dispatcher.UIThread.Invoke(form.SaveSettings, DispatcherPriority.Send, default, TimeSpan.FromSeconds(3)); }
            catch (Exception ex) { Console.Error.WriteLine("Could not save settings on SIGTERM: " + ex.Message); }
        });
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

            // a failing settings save used to be silent (all changes lost at the next start): tell the user once per session
            Console.WriteLine("MAGE settings: " + mage.Properties.Settings.SettingsFilePath);
            string loadError = mage.Properties.Settings.LoadError;   // (the line above loaded the settings)
            if (loadError != null)
                Dispatcher.UIThread.Post(() => MessageBox.Show("The settings could not be read, MAGE starts with the default settings.\n\n" + loadError,
                    "Settings", MessageBoxButtons.OK, MessageBoxIcon.Warning));
            bool saveErrorShown = false;
            mage.Properties.Settings.SaveFailed += error =>
            {
                if (saveErrorShown) return;
                saveErrorShown = true;
                MessageBox.Show("Settings could not be saved, changes will be lost when MAGE is closed.\n\n" + error,
                    "Settings", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            };

            // application wide settings (themes, Config, Hex defaults, ...) and the Core UI hooks
            AppStartup.Initialize();

            var form = new FormMain();
            desktop.MainWindow = form;
            MacDockIcon.Apply();   // Dock icon also when not started from the .app bundle
            SaveSettingsOnTerminate(form);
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

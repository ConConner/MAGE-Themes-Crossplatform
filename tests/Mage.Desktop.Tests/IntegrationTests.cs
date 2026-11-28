using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Styling;
using mage.Bookmarks;
using mage.Compiling;
using mage.Controls;
using mage.Options;
using mage.Platform;
using mage.Properties;
using mage.Theming;
using mage.UI;
using mage.Updates;
using mage.Utility;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Xunit;

namespace mage.Desktop.Tests;

public class IntegrationTests
{
    // ---------------------------------------------------------------- theming

    [AvaloniaFact]
    public void ThemeManagerAppliesACoreColorTheme()
    {
        try
        {
            ThemeManager.Apply(ThemeSwitcher.StandardDarkTheme);
            Assert.True(ThemeManager.Current.IsDarkTheme);
            Assert.Equal(ThemeVariant.Dark, Application.Current.RequestedThemeVariant);
            Assert.Equal(ThemeSwitcher.StandardDarkTheme.AccentColor, ThemeManager.Current.AccentColor);

            ThemeManager.Apply(ThemeSwitcher.StandardTheme);
            Assert.False(ThemeManager.Current.IsDarkTheme);
            Assert.Equal(ThemeVariant.Light, Application.Current.RequestedThemeVariant);
        }
        finally { ThemeManager.Apply(ThemeColors.StandardLight); }
    }

    [AvaloniaFact]
    public void ThemeSwitcherLoadsTheSelectedThemeFromTheSettings()
    {
        Settings s = Settings.Default;
        string oldThemes = s.themes, oldSelected = s.selectedTheme;
        int changes = 0;
        EventHandler<EventArgs> counter = (_, _) => changes++;
        ThemeSwitcher.ThemeChanged += counter;
        try
        {
            s.themes = ThemeSwitcher.Serialize(new Dictionary<string, ColorTheme>
            {
                [ThemeSwitcher.StandardThemeName] = ThemeSwitcher.StandardTheme,
                [ThemeSwitcher.StandardDarkThemeName] = ThemeSwitcher.StandardDarkTheme,
            });
            s.selectedTheme = ThemeSwitcher.StandardDarkThemeName;
            ThemeSwitcher.LoadFromSettings();
            Assert.Equal("Mage Dark", ThemeSwitcher.ProjectThemeName);
            Assert.True(ThemeManager.Current.IsDarkTheme);
            Assert.Equal(2, ThemeSwitcher.Themes.Count);
            Assert.True(changes > 0);

            // unknown / empty names fall back to the standard theme, corrupt JSON to the two built-in themes
            s.themes = "{ not json";
            s.selectedTheme = "does not exist";
            ThemeSwitcher.LoadFromSettings();
            Assert.Equal(ThemeSwitcher.StandardThemeName, ThemeSwitcher.ProjectThemeName);
            Assert.False(ThemeManager.Current.IsDarkTheme);
            Assert.Equal(2, ThemeSwitcher.Themes.Count);

            // round trip through the JSON helpers keeps the colours
            var back = ThemeSwitcher.Deserialize<Dictionary<string, ColorTheme>>(ThemeSwitcher.Serialize(ThemeSwitcher.Themes));
            Assert.Equal(ThemeSwitcher.StandardDarkTheme.AccentColor, back["Mage Dark"].AccentColor);

            // WinForms leftovers are harmless
            ThemeSwitcher.ChangeTheme(new Window());
            ThemeSwitcher.InjectPaintOverrides(new Panel());
        }
        finally
        {
            ThemeSwitcher.ThemeChanged -= counter;
            s.themes = oldThemes; s.selectedTheme = oldSelected;
            ThemeManager.Apply(ThemeColors.StandardLight);
        }
    }

    // ---------------------------------------------------------------- StatusAdapter

    [AvaloniaFact]
    public void StatusAdapterBindsTheCoreStatusToControls()
    {
        var label = new TextBlock();
        var apply = new Button { IsEnabled = false };
        var second = new Button { IsEnabled = false };
        Status status = StatusAdapter.Create(label, apply, second);

        status.ChangeMade();
        Assert.Equal("Unsaved changes", label.Text);
        Assert.True(apply.IsEnabled && second.IsEnabled);
        Assert.True(status.UnsavedChanges);

        status.Save();
        Assert.Equal("Changes saved", label.Text);
        Assert.False(apply.IsEnabled);
        Assert.False(status.UnsavedChanges);

        status.ChangeMade();
        status.LoadNew();
        Assert.Equal("Changes discarded", label.Text);
        Assert.False(second.IsEnabled);

        // host variant (e.g. a status bar item) and null tolerance
        var host = new ContentControl();
        Status s2 = StatusAdapter.Create(host);
        s2.ChangeMade();
        Assert.Equal("Unsaved changes", host.Content);
        StatusAdapter.Create((TextBlock)null).ChangeMade();
    }

    // ---------------------------------------------------------------- Program facade / start-up

    [AvaloniaFact]
    public void ProgramFacadeForwardsToAppState()
    {
        bool oldLegacy = AppState.LegacyEditors;
        var oldConfig = AppState.Config;
        try
        {
            Assert.Same(AppState.Services, Program.Services);
            Assert.Equal(AppState.ShortVersion, Program.ShortVersion);
            var config = new Config();
            Program.Config = config;
            Assert.Same(config, AppState.Config);
            Program.LegacyEditors = true;
            Assert.True(AppState.LegacyEditors);
            Assert.NotNull(Program.Version);
        }
        finally { AppState.LegacyEditors = oldLegacy; AppState.Config = oldConfig; }
    }

    [AvaloniaFact]
    public void AppStartupInitializesVersionHexDefaultsAndConfig()
    {
        Settings s = Settings.Default;
        bool oldHex = s.hexadecimal, oldExp = s.experimentalFeatures, oldVibe = s.vibecodedFeatures;
        string oldConfig = s.config;
        bool hex = Hex.ToHex;
        var oldAppConfig = AppState.Config;
        try
        {
            AppStartup.Initialize();
            Assert.Equal(typeof(Program).Assembly.GetName().Version.ToString(), Program.Version);

            s.hexadecimal = false;
            s.config = "{ \"MaxRecentOffsets\": 7 }";
            AppStartup.LoadGlobalSettings();
            Assert.False(Hex.ToHex);
            Assert.False(HexNumericUpDown.DefaultHexadecimal);
            Assert.False(HexTextBox.DefaultHexadecimal);
            Assert.False(new HexNumericUpDown().Hexadecimal);
            Assert.False(new HexTextBox().Hexadecimal);
            Assert.Equal(7, AppState.Config.MaxRecentOffsets);

            s.hexadecimal = true;
            s.config = "garbage";
            AppStartup.LoadGlobalSettings();
            Assert.True(new HexNumericUpDown().Hexadecimal);
            Assert.NotNull(AppState.Config);   // corrupt json -> default Config
        }
        finally
        {
            s.hexadecimal = oldHex; s.experimentalFeatures = oldExp; s.vibecodedFeatures = oldVibe; s.config = oldConfig;
            AppStartup.ApplyHexadecimalDefault(true);
            Hex.ToHex = hex;
            AppState.Config = oldAppConfig;
            ThemeManager.Apply(ThemeColors.StandardLight);
        }
    }

    // ---------------------------------------------------------------- Core hooks

    private static void RaiseStaticEvent(Type type, string name, params object[] args)
    {
        var field = type.GetField(name, BindingFlags.NonPublic | BindingFlags.Static);
        Assert.NotNull(field);
        var d = (Delegate)field.GetValue(null);
        Assert.NotNull(d);   // CoreHooks subscribed
        d.DynamicInvoke(args);
    }

    [AvaloniaFact]
    public void CoreHooksAreInstalledOnceAndIdempotent()
    {
        CoreHooks.Install();
        CoreHooks.Install();
        Assert.NotNull(Test.ShowEmulatorPreferences);
        Assert.NotNull(ScriptOutputHook.ShowScriptOutput);
        // exactly one subscriber per event
        foreach (var (type, name) in new[] { (typeof(BackupService), "BackupRequested"), (typeof(UpdateChecker), "UpdateAvailable"),
                                             (typeof(BookmarkManager), "BookmarksChanged"), (typeof(AppState), "VibecodedFeaturesChanged"),
                                             (typeof(AppState), "ExperimentalFeaturesChanged") })
        {
            var d = (Delegate)type.GetField(name, BindingFlags.NonPublic | BindingFlags.Static).GetValue(null);
            Assert.Single(d.GetInvocationList());
        }
    }

    [AvaloniaFact]
    public void EmulatorPreferencesHookShowsTheOptionsDialog()
    {
        CoreHooks.Install();
        TestUtil.WhenShown<FormOption>(d => d.DialogResult = DialogResult.Cancel);
        Test.ShowEmulatorPreferences();
        TestUtil.CloseAllWindows();
    }

    [AvaloniaFact]
    public void ScriptOutputHookShowsTheDialogAndReturnsItsResult()
    {
        CoreHooks.Install();
        TestUtil.WhenShown<FormScriptOutput>(d => d.DialogResult = DialogResult.Cancel);
        ScriptOutputResult r = ScriptOutputHook.ShowScriptOutput("script.ps1", "rom.gba");
        Assert.Equal(DialogResult.Cancel, r.Result);
        Assert.Null(r.NewOutputPath);
        TestUtil.CloseAllWindows();
    }

    [AvaloniaFact]
    public void UpdateAvailableEventShowsTheDialog()
    {
        CoreHooks.Install();
        TestUtil.WhenShown<FormUpdateAvailable>(d => d.DialogResult = DialogResult.Cancel);
        RaiseStaticEvent(typeof(UpdateChecker), "UpdateAvailable", new UpdateInfo("9.9", "https://example.invalid/x.zip", false));
        TestUtil.CloseAllWindows();
    }

    [AvaloniaFact]
    public void ExperimentalFeaturesToggleShowsTheRestartMessage()
    {
        CoreHooks.Install();
        Settings s = Settings.Default;
        bool old = s.experimentalFeatures;
        try
        {
            s.experimentalFeatures = false;
            string title = null;
            TestUtil.WhenShown<MessageBoxWindow>(w => { title = w.Title; MageDialog.Click(w.Buttons[0]); });
            Program.ExperimentalFeaturesEnabled = true;    // differs from the saved setting -> message
            Assert.Equal("Restart required", title);

            // same value as the saved setting -> no message (would block forever otherwise)
            Program.ExperimentalFeaturesEnabled = false;
        }
        finally { AppState.ExperimentalFeaturesEnabled = old; TestUtil.CloseAllWindows(); }
    }

    [AvaloniaFact]
    public void BackupAndVibecodedHooksReachTheMainWindow()
    {
        CoreHooks.Install();
        TestUtil.CloseAllWindows();
        var main = new FormMain();
        main.Show();
        AppState.VibecodedFeatures = true;     // -> FormMain.Instance.UpdateVibecodedFeatures() (no-op in the stub, must not throw)
        AppState.VibecodedFeatures = false;
        RaiseStaticEvent(typeof(BackupService), "BackupRequested");    // thread-pool event -> posted to the UI thread -> FormMain.CreateBackup()
        HeadlessTestHelper.Pump();
        main.Close();
    }

    [AvaloniaFact]
    public void BookmarksChangedReloadsOpenBookmarkEditors()
    {
        CoreHooks.Install();
        TestUtil.CloseAllWindows();
        var editor = new FormBookmarks();
        editor.Show();
        RaiseStaticEvent(typeof(BookmarkManager), "BookmarksChanged");
        HeadlessTestHelper.Pump();
        editor.Close();
    }

    // ---------------------------------------------------------------- test helper / ROM / FormMain

    [AvaloniaFact]
    public void WithRomOpensACopyOfTheTestRom()
    {
        string observedPath = null;
        bool ran = HeadlessTestHelper.WithRom(path =>
        {
            observedPath = path;
            Assert.NotNull(ROM.Stream);
            Assert.False(Version.IsMF);
            Assert.Equal(Version.AreaNames.Length, Version.RoomsPerArea.Length);
            Assert.True(Version.AreaNames.Length >= 7);
            Assert.NotEqual(HeadlessTestHelper.RomPath, path);   // never the original
            Assert.True(System.IO.File.Exists(path));
        });
        Assert.Equal(HeadlessTestHelper.RomPath != null, ran);
        if (ran) Assert.False(System.IO.File.Exists(observedPath));   // temp copy removed
    }

    [AvaloniaFact]
    public void MainWindowStubOpensRomsAndImplementsTheCoreInterfaces()
    {
        TestUtil.CloseAllWindows();
        var main = new FormMain();
        main.Show();
        Assert.Same(main, FormMain.Instance);
        IRoomTestHost host = main;
        IRoomViewOptions options = main;
        Assert.Null(host.Room);
        Assert.Null(host.filename);
        Assert.False(options.ViewSprites);
        Assert.IsAssignableFrom<Editor>(main);

        var menu = main.FindControl<Menu>("menuStrip_main");
        var debug = menu.Items.OfType<MenuItem>().Single(m => ((string)m.Header).Contains("Debug"));
        var stubs = debug.Items.OfType<MenuItem>().Single(m => m.Name == "menuItem_stubs");
        Assert.True(stubs.Items.Count >= 1);   // one sub menu per owning work package that still has stubs (shrinks while the window ports are merged)

        Assert.True(FormMain.FindOpenForm(typeof(FormMain), false));
        Assert.False(FormMain.FindOpenForm(typeof(FormHeader), false));

        HeadlessTestHelper.WithRom(path =>
        {
            // the helper has already loaded a copy; FormMain.OpenROM opens it again (like Program does for the command line argument)
            int loaded = 0;
            main.NewRomLoaded += (_, _) => loaded++;
            main.OpenROM(path);
            Assert.Equal(1, loaded);
            Assert.Equal(path, main.filename);
            Assert.Equal("test.gba - MAGE", main.Title);
            Assert.NotNull(ROM.Stream);
            HeadlessTestHelper.Screenshot(main, "formmain-stub-rom.png");
        });

        main.Close();
        Assert.Null(FormMain.Instance);
    }

    private sealed class EditorWindow : Window, Editor
    {
        public int Updates;
        public void UpdateEditor() => Updates++;
    }

    [AvaloniaFact]
    public void UpdateEditorsCallsEveryOpenEditor()
    {
        TestUtil.CloseAllWindows();
        var a = new EditorWindow(); var b = new EditorWindow(); var other = new Window();
        a.Show(); b.Show(); other.Show();
        FormMain.UpdateEditors();
        Assert.Equal(1, a.Updates);
        Assert.Equal(1, b.Updates);
        Assert.True(FormMain.FindOpenForm(typeof(EditorWindow), true));   // closes the first match
        HeadlessTestHelper.Pump();
        TestUtil.CloseAllWindows();
    }

    [AvaloniaFact]
    public void StubWindowsShowTheirOwnerForScreenshots()
    {
        Type stub = StubInfo.AllStubTypes().First(t => typeof(Window).IsAssignableFrom(t) && !typeof(MageDialog).IsAssignableFrom(t) && t != typeof(FormMain));
        var w = (Window)StubInfo.Instantiate(stub);
        Assert.Contains(stub.Name, w.Title);
        HeadlessTestHelper.Screenshot(w, "stub-" + stub.Name.ToLowerInvariant() + ".png");
        w.Close();
    }
}

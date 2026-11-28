using mage.Controls;
using mage.Options;
using mage.Properties;
using mage.Theming;
using System;
using System.Text.Json;

namespace mage.UI;

/// <summary>
/// Application start-up that is not tied to a window (the parts of the WinForms <c>Program.Main</c> and of
/// <c>FormMain.InitializeSettings</c> that configure application wide state). Called once by <c>App</c> before the
/// main window is created; idempotent.
/// <para>Does: assembly version → <c>AppState.Version</c>, settings migration, DI container, <see cref="CoreHooks.Install"/>,
/// <c>Hex.ToHex</c> + <c>HexNumericUpDown/HexTextBox.DefaultHexadecimal</c>, feature flags, <c>Program.Config</c>,
/// emulator path migration, themes (<c>ThemeSwitcher</c>), sound pack and music list paths.</para>
/// <para>NOT done here (stays in <c>FormMain.InitializeSettings</c>, needs the window): view-option menu check states, zoom,
/// Bg3Color, test room settings (<c>testRoomSRAM/testRoomSramMF</c>), global bookmark collections.</para>
/// </summary>
public static class AppStartup
{
    private static bool initialized;

    public static void Initialize()
    {
        if (initialized) return;
        initialized = true;

        Program.InitVersion();
        MigrateSettings();
        AppState.ConfigureServices();
        CoreHooks.Install();
        LoadGlobalSettings();
    }

    /// <summary>Original <c>Program.MigrateSettings</c>.</summary>
    private static void MigrateSettings()
    {
        if (!Settings.Default.UpgradeRequired) return;
        Settings.Default.Upgrade();
        Settings.Default.UpgradeRequired = false;
        Settings.Default.Save();
    }

    /// <summary>Loads the application wide settings (see class remarks).</summary>
    public static void LoadGlobalSettings()
    {
        Settings s = Settings.Default;

        Hex.ToHex = s.hexadecimal;
        ApplyHexadecimalDefault(s.hexadecimal);
        AppState.ExperimentalFeaturesEnabled = s.experimentalFeatures;   // equal to the setting → no "restart" message
        AppState.LegacyEditors = s.legacyEditors;
        AppState.VibecodedFeatures = s.vibecodedFeatures;

        // Config object
        var configOptions = new JsonSerializerOptions { Converters = { new ColorJsonConverter() } };
        try { AppState.Config = JsonSerializer.Deserialize<Config>(s.config, configOptions) ?? new Config(); }
        catch { AppState.Config = new Config(); }
        MigrateEmulatorPath();

        // Loading themes (also applies the selected one to the application)
        ThemeSwitcher.LoadFromSettings();

        // Sound path
        Sound.SoundPacksPath = s.soundPackPath;
        Sound.SoundPackName = s.soundPackName;

        // Music list paths
        MusicList.ListsPath = s.musiclistsPath;
        MusicList.SelectedListName = s.musiclistName;
    }

    /// <summary>Makes newly created hex controls start in hexadecimal / decimal mode (also call after the option changed).</summary>
    public static void ApplyHexadecimalDefault(bool hexadecimal)
    {
        HexNumericUpDown.DefaultHexadecimal = hexadecimal;
        HexTextBox.DefaultHexadecimal = hexadecimal;
    }

    /// <summary>The old single <c>emulatorPath</c> setting moves into <c>Config.EmulatorPaths</c> (FormMain.MigrateSettings).</summary>
    private static void MigrateEmulatorPath()
    {
        // emulator .app bundles picked on macOS by earlier builds were stored as "/Applications/Mesen.app/" (empty name in the lists)
        var paths = AppState.Config.EmulatorPaths;
        for (int i = 0; i < paths.Count; i++) paths[i] = Test.NormalizeEmulatorPath(paths[i]);
        AppState.Config.SelectedEmulatorPath = Test.NormalizeEmulatorPath(AppState.Config.SelectedEmulatorPath);

        Settings s = Settings.Default;
        if (string.IsNullOrEmpty(s.emulatorPath)) return;
        string path = s.emulatorPath;
        if (AppState.Config.EmulatorPaths.Count == 0)
        {
            AppState.Config.EmulatorPaths.Add(path);
            AppState.Config.SelectedEmulatorPath = path;
        }
        s.emulatorPath = string.Empty;
    }
}

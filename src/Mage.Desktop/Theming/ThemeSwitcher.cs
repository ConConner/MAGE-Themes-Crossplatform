using System;
using System.Collections.Generic;
using System.Drawing;
using System.Text.Json;

namespace mage.Theming;

/// <summary>
/// Port of <c>mage/Theming/ThemeSwitcher.cs</c> for the Avalonia UI. The static theme registry (<see cref="Themes"/>,
/// <see cref="ProjectThemeName"/>, <see cref="ProjectTheme"/>, <see cref="ThemeChanged"/>, the two built-in themes and the
/// JSON helpers) keeps its original API; setting the project theme applies it through <see cref="ThemeManager"/>.
/// <para>The WinForms-only parts (<c>ChangeTheme(Control.ControlCollection, Form)</c>, <c>InjectPaintOverrides</c>,
/// <c>DrawCheckBox</c> ... that walked the control tree and recoloured everything) are not needed in Avalonia - the
/// <see cref="ThemeManager"/> resources / Fluent palette style all controls. The Avalonia overloads below are
/// <b>no-ops</b> so that ported window constructors can keep their <c>ThemeSwitcher.ChangeTheme(this)</c> lines
/// (delete them whenever convenient).</para>
/// </summary>
public static class ThemeSwitcher
{
    /// <summary>Project wide dictionary with all colour themes (persisted as JSON in <c>Settings.themes</c>).</summary>
    public static Dictionary<string, ColorTheme> Themes = new Dictionary<string, ColorTheme>();

    public const string StandardThemeName = "Mage Old";
    /// <summary>The old colour scheme of MAGE.</summary>
    public static ColorTheme StandardTheme { get; } = new ColorTheme()
    {
        Colors = new Dictionary<string, Color>()
        {
            { "TextColor", ColorTranslator.FromHtml("#000000") },
            { "BackgroundColor", ColorTranslator.FromHtml("#F0F0F0") },
            { "PrimaryOutline", ColorTranslator.FromHtml("#BCBCBC") },
            { "SecondaryOutline", ColorTranslator.FromHtml("#DCDCDC") },
            { "AccentColor", ColorTranslator.FromHtml("#0078D7") },
        }
    };

    public const string StandardDarkThemeName = "Mage Dark";
    /// <summary>A dark colour scheme for MAGE, based on Visual Studio 2022.</summary>
    public static ColorTheme StandardDarkTheme { get; } = new ColorTheme()
    {
        Colors = new Dictionary<string, Color>()
        {
            { "TextColor", ColorTranslator.FromHtml("#DCDCDC") },
            { "BackgroundColor", ColorTranslator.FromHtml("#1E1E1E") },
            { "PrimaryOutline", ColorTranslator.FromHtml("#5F5F5F") },
            { "SecondaryOutline", ColorTranslator.FromHtml("#3D3D3D") },
            { "AccentColor", ColorTranslator.FromHtml("#7160e8") },
        }
    };

    private static ColorTheme projectTheme;
    private static string projectThemeName;

    /// <summary>Name of the currently used theme (same fallback rules as the original: unknown names select "Mage Old").</summary>
    public static string ProjectThemeName
    {
        get => projectThemeName;
        set
        {
            Themes ??= new Dictionary<string, ColorTheme>();
            if (value == null || !Themes.ContainsKey(value))
            {
                if (value == StandardThemeName) Themes.Add(StandardThemeName, StandardTheme);
                else if (value == StandardDarkThemeName) Themes.Add(StandardDarkThemeName, StandardDarkTheme);
                else
                {
                    ProjectThemeName = StandardThemeName;
                    return;
                }
            }
            projectThemeName = value;
            ProjectTheme = Themes[value];
        }
    }

    /// <summary>The currently used colour theme. Setting it applies it to the running application and raises <see cref="ThemeChanged"/>.</summary>
    public static ColorTheme ProjectTheme
    {
        get => projectTheme;
        set
        {
            projectTheme = value;
            if (value != null) ThemeManager.Apply(value);
            ThemeChanged?.Invoke(null, EventArgs.Empty);
        }
    }

    public static event EventHandler<EventArgs> ThemeChanged;

    /// <summary>
    /// Makes sure <see cref="Themes"/> contains at least the two standard themes (FormMain.CheckIfThemesExist of the original).
    /// </summary>
    public static void EnsureThemesExist()
    {
        Themes ??= new Dictionary<string, ColorTheme>();
        if (Themes.Count == 0)
        {
            Themes.Add(StandardThemeName, StandardTheme);
            Themes.Add(StandardDarkThemeName, StandardDarkTheme);
        }
    }

    /// <summary>
    /// Loads <see cref="Themes"/> from <c>Settings.themes</c> and selects <c>Settings.selectedTheme</c>
    /// (the "Loading themes" block of the original <c>FormMain.LoadSettings</c>). Called once at start-up by
    /// <c>mage.UI.AppStartup</c>.
    /// </summary>
    public static void LoadFromSettings()
    {
        try { Themes = Deserialize<Dictionary<string, ColorTheme>>(Properties.Settings.Default.themes); }
        catch { Themes = null; }
        EnsureThemesExist();
        ProjectThemeName = Properties.Settings.Default.selectedTheme;
    }

    /// <summary>Stores <see cref="Themes"/> and the selected theme into the settings (not saved to disk; call <c>Settings.Save()</c>).</summary>
    public static void SaveToSettings()
    {
        Properties.Settings.Default.themes = Serialize(Themes);
        Properties.Settings.Default.selectedTheme = ProjectThemeName;
    }

    /// <summary>
    /// Stores the themes into the settings and writes settings.json right away. The original only saved on closing the main window, so
    /// theme edits were lost whenever MAGE did not exit normally (killed by the IDE's stop button, crash, power loss).
    /// </summary>
    public static void Persist()
    {
        SaveToSettings();
        Properties.Settings.Default.Save();
    }

    // ---- WinForms leftovers (no-ops) ---------------------------------------------------------------------------------

    /// <summary>No-op (Avalonia styles are driven by <see cref="ThemeManager"/>). Kept so ported code compiles.</summary>
    public static void ChangeTheme(Avalonia.Controls.Control control) { }

    /// <summary>No-op, see <see cref="ChangeTheme(Avalonia.Controls.Control)"/>. (Original: <c>ChangeTheme(Control.ControlCollection, Form)</c>.)</summary>
    public static void ChangeTheme(Avalonia.Controls.Control container, Avalonia.Controls.Window baseWindow) { }

    /// <summary>No-op (original injected owner-draw paint handlers into WinForms controls).</summary>
    public static void InjectPaintOverrides(Avalonia.Controls.Control container) { }

    // ---- JSON conversion -------------------------------------------------------------------------------------------

    private static readonly JsonSerializerOptions jsonOptions = new JsonSerializerOptions()
    {
        Converters = { new ColorJsonConverter() },
        WriteIndented = true,
    };

    public static string Serialize(object obj) => JsonSerializer.Serialize(obj, jsonOptions);

    public static Type Deserialize<Type>(string json) => JsonSerializer.Deserialize<Type>(json, jsonOptions);
}

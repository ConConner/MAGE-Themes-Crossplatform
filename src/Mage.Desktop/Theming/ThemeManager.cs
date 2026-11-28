using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Media.Immutable;
using Avalonia.Styling;
using Avalonia.Themes.Fluent;
using System;
using System.Linq;
using DColor = System.Drawing.Color;

namespace mage.Theming;

/// <summary>
/// Applies a <see cref="ThemeColors"/> to the running Avalonia application: switches Fluent's light/dark variant,
/// replaces the Fluent palette (accent, region, text, chrome ...) and publishes the <see cref="ThemeKeys"/>.
/// Windows inherit everything automatically; nothing has to be applied per window.
/// <para>Both variants are kept: <c>Apply(darkColors)</c> fills the Dark slot and selects it, <c>Apply(lightColors)</c>
/// fills the Light slot. Controls inside a subtree with its own <c>RequestedThemeVariant</c> (see the control gallery)
/// therefore get the matching colours via <see cref="GetColors(ThemeVariant)"/>.</para>
/// </summary>
public static class ThemeManager
{
    private static Application app;
    private static FluentTheme fluent;
    private static ThemeColors light = ThemeColors.StandardLight;
    private static ThemeColors dark = ThemeColors.StandardDark;
    private static ThemeColors current = ThemeColors.StandardLight;

    /// <summary>The colours of the currently active theme.</summary>
    public static ThemeColors Current => current;

    /// <summary>Raised after <see cref="Apply"/> / <see cref="SetVariantColors"/> changed something.</summary>
    public static event EventHandler ThemeChanged;

    /// <summary>Colours stored for a Fluent variant (Light/Dark). <c>ThemeVariant.Default</c> returns <see cref="Current"/>.</summary>
    public static ThemeColors GetColors(ThemeVariant variant)
    {
        if (variant == ThemeVariant.Dark) return dark;
        if (variant == ThemeVariant.Light) return light;
        return current;
    }

    /// <summary>Colours that apply for <paramref name="control"/> (looks at its actual theme variant).</summary>
    public static ThemeColors GetColors(StyledElement control)
        => control == null ? current : GetColors(control.ActualThemeVariant);

    internal static void Initialize(Application application)
    {
        app = application;
        fluent = application.Styles.OfType<FluentTheme>().FirstOrDefault();
        SetVariantColors(ThemeVariant.Light, ThemeColors.StandardLight, false);
        SetVariantColors(ThemeVariant.Dark, ThemeColors.StandardDark, false);
        Apply(ThemeColors.StandardLight);
    }

    /// <summary>
    /// Make <paramref name="colors"/> the application theme. The Fluent variant (light/dark) is chosen from the
    /// background luminance exactly like <c>ColorTheme.IsDarkTheme</c>.
    /// </summary>
    public static void Apply(ThemeColors colors)
    {
        if (colors == null) throw new ArgumentNullException(nameof(colors));
        ThemeVariant variant = colors.IsDarkTheme ? ThemeVariant.Dark : ThemeVariant.Light;
        SetVariantColors(variant, colors, false);
        current = colors;
        if (app != null) app.RequestedThemeVariant = variant;
        ThemeChanged?.Invoke(null, EventArgs.Empty);
    }

    /// <summary>Applies a Core <see cref="ColorTheme"/> (maps its five colours onto <see cref="ThemeColors"/>).</summary>
    public static void Apply(ColorTheme theme) => Apply(ThemeColors.FromTheme(theme));

    /// <summary>
    /// Define the colours used for one variant without selecting it (used by the control gallery to show light and dark
    /// side by side).
    /// </summary>
    public static void SetVariantColors(ThemeVariant variant, ThemeColors colors) => SetVariantColors(variant, colors, true);

    private static void SetVariantColors(ThemeVariant variant, ThemeColors colors, bool raise)
    {
        if (variant == ThemeVariant.Dark) dark = colors; else light = colors;
        if (app == null) return;

        PublishKeys(variant, colors);
        if (fluent != null && fluent.Palettes.TryGetValue(variant, out ColorPaletteResources palette))
            FillPalette(palette, colors);
        if (raise) ThemeChanged?.Invoke(null, EventArgs.Empty);
    }

    // ------------------------------------------------------------------------------------------

    private static Color A(DColor c) => Color.FromArgb(c.A, c.R, c.G, c.B);
    private static Color A(DColor c, byte alpha) => Color.FromArgb(alpha, c.R, c.G, c.B);

    private static void PublishKeys(ThemeVariant variant, ThemeColors t)
    {
        ResourceDictionary dict = GetVariantDictionary(variant);
        bool isDark = t.IsDarkTheme;
        DColor panel = ThemeMath.Blend(t.BackgroundColor, t.TextColor, isDark ? 0.05 : 0.04);
        DColor input = isDark ? ThemeMath.Blend(t.BackgroundColor, DColor.Black, 0.25) : ThemeMath.Blend(t.BackgroundColor, DColor.White, 0.65);
        DColor canvas = DColor.FromArgb(32, 32, 32);

        void Set(string key, Color c)
        {
            dict[key] = c;
            dict[key + "Brush"] = new ImmutableSolidColorBrush(c);
        }
        Set(ThemeKeys.Background, A(t.BackgroundColor));
        Set(ThemeKeys.Foreground, A(t.TextColor));
        Set(ThemeKeys.ForegroundDisabled, A(t.TextColorDisabled));
        Set(ThemeKeys.Accent, A(t.AccentColor));
        Set(ThemeKeys.AccentForeground, A(t.TextColorHighlight));
        Set(ThemeKeys.PrimaryOutline, A(t.PrimaryOutline));
        Set(ThemeKeys.SecondaryOutline, A(t.SecondaryOutline));
        Set(ThemeKeys.InputBackground, A(input));
        Set(ThemeKeys.PanelBackground, A(panel));
        Set(ThemeKeys.CanvasBackground, A(canvas));
        Set(ThemeKeys.Selection, A(t.AccentColor, 0x3F));
    }

    private static ResourceDictionary GetVariantDictionary(ThemeVariant variant)
    {
        var themeDicts = app.Resources.ThemeDictionaries;
        if (themeDicts.TryGetValue(variant, out IThemeVariantProvider existing) && existing is ResourceDictionary rd)
            return rd;
        var created = new ResourceDictionary();
        themeDicts[variant] = created;
        return created;
    }

    /// <summary>Maps the five MAGE colours onto Fluent's colour palette (see Fluent "ColorPaletteResources").</summary>
    private static void FillPalette(ColorPaletteResources p, ThemeColors t)
    {
        bool isDark = t.IsDarkTheme;
        DColor text = t.TextColor, bg = t.BackgroundColor;
        DColor alt = isDark ? ThemeMath.Blend(bg, DColor.Black, 0.35) : DColor.White;   // "inverse" of the text colour (input / grid surfaces)

        p.Accent = A(t.AccentColor);
        p.RegionColor = A(bg);
        p.ErrorText = isDark ? Color.FromRgb(0xFF, 0x99, 0xA4) : Color.FromRgb(0xC4, 0x2B, 0x1C);

        p.BaseHigh = A(text);
        p.BaseMediumHigh = A(text, 0xCC);
        p.BaseMedium = A(text, 0x99);
        p.BaseMediumLow = A(text, 0x66);
        p.BaseLow = A(text, 0x33);

        p.AltHigh = A(alt);
        p.AltMediumHigh = A(alt, 0xCC);
        p.AltMedium = A(alt, 0x99);
        p.AltMediumLow = A(alt, 0x66);
        p.AltLow = A(alt, 0x33);

        p.ListLow = A(text, 0x19);
        p.ListMedium = A(text, 0x33);

        p.ChromeLow = A(bg);
        p.ChromeMediumLow = A(bg);
        p.ChromeMedium = A(ThemeMath.Blend(bg, text, 0.07));
        p.ChromeHigh = A(t.PrimaryOutline);
        p.ChromeAltLow = A(ThemeMath.Blend(text, bg, 0.1));
        p.ChromeDisabledLow = A(ThemeMath.Blend(bg, text, 0.5));
        p.ChromeDisabledHigh = A(ThemeMath.Blend(bg, text, 0.12));
        p.ChromeBlackHigh = A(isDark ? DColor.Black : text);
        p.ChromeBlackMedium = A(isDark ? DColor.Black : text, 0xCC);
        p.ChromeBlackMediumLow = A(isDark ? DColor.Black : text, 0x66);
        p.ChromeBlackLow = A(isDark ? DColor.Black : text, 0x33);
        p.ChromeWhite = A(DColor.White);
        p.ChromeGray = A(ThemeMath.Blend(bg, text, 0.5));
    }
}

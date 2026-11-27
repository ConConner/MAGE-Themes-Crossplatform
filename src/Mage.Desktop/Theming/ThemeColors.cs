using System;
using System.Drawing;

namespace mage.Theming;

/// <summary>
/// The colours of a MAGE colour theme. Names mirror <c>mage/Theming/ColorTheme.cs</c> (dictionary keys
/// <c>BackgroundColor</c>, <c>TextColor</c>, <c>PrimaryOutline</c>, <c>SecondaryOutline</c>, <c>AccentColor</c>),
/// so mapping a Core <c>ColorTheme</c> is a one-liner:
/// <code>new ThemeColors(t.BackgroundColor, t.TextColor, t.PrimaryOutline, t.SecondaryOutline, t.AccentColor)</code>
/// </summary>
public sealed record ThemeColors(
    Color BackgroundColor,
    Color TextColor,
    Color PrimaryOutline,
    Color SecondaryOutline,
    Color AccentColor)
{
    private const int DisabledAlpha = 0x50;

    /// <summary>"Mage Old" - the original light MAGE colours.</summary>
    public static ThemeColors StandardLight { get; } = new(
        ColorTranslator.FromHtml("#F0F0F0"), ColorTranslator.FromHtml("#000000"),
        ColorTranslator.FromHtml("#BCBCBC"), ColorTranslator.FromHtml("#DCDCDC"),
        ColorTranslator.FromHtml("#0078D7"));

    /// <summary>"Mage Dark" - the standard dark theme (Visual Studio 2022 like).</summary>
    public static ThemeColors StandardDark { get; } = new(
        ColorTranslator.FromHtml("#1E1E1E"), ColorTranslator.FromHtml("#DCDCDC"),
        ColorTranslator.FromHtml("#5F5F5F"), ColorTranslator.FromHtml("#3D3D3D"),
        ColorTranslator.FromHtml("#7160E8"));

    /// <summary>Maps a Core <see cref="ColorTheme"/> onto the UI colours.</summary>
    public static ThemeColors FromTheme(ColorTheme t)
    {
        if (t == null) throw new ArgumentNullException(nameof(t));
        return new ThemeColors(t.BackgroundColor, t.TextColor, t.PrimaryOutline, t.SecondaryOutline, t.AccentColor);
    }

    public Color TextColorDisabled => Color.FromArgb(DisabledAlpha, TextColor);
    public Color PrimaryOutlineDisabled => Color.FromArgb(DisabledAlpha, PrimaryOutline);

    /// <summary>Black or white or one of the theme colours, whichever contrasts best with the accent colour
    /// (same algorithm as <c>ColorTheme.GetContrastingColor</c>).</summary>
    public Color TextColorHighlight => GetContrastingColor(AccentColor);

    /// <summary>True if the background is dark (relative luminance &lt; 0.5) - selects Fluent's dark variant.</summary>
    public bool IsDarkTheme => ThemeMath.GetRelativeLuminance(BackgroundColor) < 0.5;

    public Color GetContrastingColor(Color color)
    {
        Color best = Color.White;
        double contrast = 0;
        foreach (Color c in new[] { TextColor, BackgroundColor, PrimaryOutline, SecondaryOutline, AccentColor, Color.White, Color.Black })
        {
            double v = ThemeMath.Contrast(c, color);
            if (v > contrast) { contrast = v; best = c; }
        }
        return best;
    }
}

/// <summary>Colour math copied from <c>mage/Theming/ColorOperations.cs</c> (kept private to the UI layer).</summary>
internal static class ThemeMath
{
    public static double GetRelativeLuminance(Color c)
    {
        static double Gamma(double v) => v <= 0.03928 ? v / 12.92 : Math.Pow((v + 0.055) / 1.055, 2.4);
        return 0.2126 * Gamma(c.R / 255.0) + 0.7152 * Gamma(c.G / 255.0) + 0.0722 * Gamma(c.B / 255.0);
    }

    public static double Contrast(Color c1, Color c2)
    {
        double l1 = GetRelativeLuminance(c1), l2 = GetRelativeLuminance(c2);
        return (Math.Max(l1, l2) + 0.05) / (Math.Min(l1, l2) + 0.05);
    }

    /// <summary>Linear blend: 0 = a, 1 = b (alpha is ignored, result opaque).</summary>
    public static Color Blend(Color a, Color b, double t)
    {
        return Color.FromArgb(255,
            (int)Math.Round(a.R + (b.R - a.R) * t),
            (int)Math.Round(a.G + (b.G - a.G) * t),
            (int)Math.Round(a.B + (b.B - a.B) * t));
    }
}

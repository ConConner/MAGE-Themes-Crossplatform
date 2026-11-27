namespace mage.Theming;

/// <summary>
/// Resource keys installed by <see cref="ThemeManager"/>. Use them from XAML with
/// <c>{DynamicResource MageBackgroundBrush}</c> (brushes) or <c>{DynamicResource MageBackground}</c> (colours),
/// so the UI follows theme changes. Editors must not hard-code colours.
/// <para>Standard Fluent keys (<c>SystemAccentColor</c>, <c>ButtonBackground</c>, <c>TextControlBackground</c>, ...)
/// are themed as well, so normal controls need no special handling.</para>
/// </summary>
public static class ThemeKeys
{
    // ---- colours (Avalonia.Media.Color) -------------------------------------------------------
    /// <summary>Window / panel background (ColorTheme.BackgroundColor).</summary>
    public const string Background = "MageBackground";
    /// <summary>Default text colour (ColorTheme.TextColor).</summary>
    public const string Foreground = "MageForeground";
    /// <summary>Text colour with the "disabled" alpha.</summary>
    public const string ForegroundDisabled = "MageForegroundDisabled";
    /// <summary>Accent colour (ColorTheme.AccentColor).</summary>
    public const string Accent = "MageAccent";
    /// <summary>Text colour that contrasts with <see cref="Accent"/> (ColorTheme.TextColorHighlight).</summary>
    public const string AccentForeground = "MageAccentForeground";
    /// <summary>Main border colour for inputs, buttons, group boxes (ColorTheme.PrimaryOutline).</summary>
    public const string PrimaryOutline = "MagePrimaryOutline";
    /// <summary>Subtle separators / grid lines (ColorTheme.SecondaryOutline).</summary>
    public const string SecondaryOutline = "MageSecondaryOutline";
    /// <summary>Background of text boxes / list boxes / editable surfaces.</summary>
    public const string InputBackground = "MageInputBackground";
    /// <summary>Slightly offset background for toolbars, headers and side panels.</summary>
    public const string PanelBackground = "MagePanelBackground";
    /// <summary>Background of graphics views (the "gray" 32,32,32 of the original TileView/TileDisplay).</summary>
    public const string CanvasBackground = "MageCanvasBackground";
    /// <summary>Selected row / item background: accent with 25 % alpha.</summary>
    public const string Selection = "MageSelection";

    // ---- brushes (Avalonia.Media.IBrush) - same names + "Brush" ------------------------------
    public const string BackgroundBrush = Background + "Brush";
    public const string ForegroundBrush = Foreground + "Brush";
    public const string ForegroundDisabledBrush = ForegroundDisabled + "Brush";
    public const string AccentBrush = Accent + "Brush";
    public const string AccentForegroundBrush = AccentForeground + "Brush";
    public const string PrimaryOutlineBrush = PrimaryOutline + "Brush";
    public const string SecondaryOutlineBrush = SecondaryOutline + "Brush";
    public const string InputBackgroundBrush = InputBackground + "Brush";
    public const string PanelBackgroundBrush = PanelBackground + "Brush";
    public const string CanvasBackgroundBrush = CanvasBackground + "Brush";
    public const string SelectionBrush = Selection + "Brush";

    internal static readonly string[] AllColorKeys =
    {
        Background, Foreground, ForegroundDisabled, Accent, AccentForeground, PrimaryOutline, SecondaryOutline,
        InputBackground, PanelBackground, CanvasBackground, Selection,
    };
}

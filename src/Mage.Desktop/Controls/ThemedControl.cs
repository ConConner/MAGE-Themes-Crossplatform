using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.VisualTree;
using mage.Theming;
using System;

namespace mage.Controls;

/// <summary>
/// Base for the custom drawn colour controls. Their "theme colour" defaults (e.g. <c>BorderColor</c> = primary outline)
/// replace what <c>ThemeSwitcher.ChangeTheme(Control)</c> assigned in the WinForms version: an explicitly assigned colour
/// wins, otherwise the colour is taken from <see cref="ThemeManager"/> and the control repaints on theme changes.
/// </summary>
public abstract class ThemedControl : Control
{
    /// <summary>Theme colours that apply to this control (follows <c>RequestedThemeVariant</c> of ancestors).</summary>
    protected ThemeColors Palette => ThemeManager.GetColors(this);

    protected ThemedControl()
    {
        ActualThemeVariantChanged += (_, _) => OnThemeChanged();
    }

    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        ThemeManager.ThemeChanged += ThemeChangedHandler;
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnDetachedFromVisualTree(e);
        ThemeManager.ThemeChanged -= ThemeChangedHandler;
    }

    private void ThemeChangedHandler(object sender, EventArgs e) => OnThemeChanged();

    /// <summary>Called when the theme changed; default repaints.</summary>
    protected virtual void OnThemeChanged() => InvalidateVisual();

    protected static Avalonia.Media.Color A(System.Drawing.Color c) => Avalonia.Media.Color.FromArgb(c.A, c.R, c.G, c.B);

    protected static Avalonia.Media.IBrush Brush(System.Drawing.Color c)
        => new Avalonia.Media.Immutable.ImmutableSolidColorBrush(A(c));

    /// <summary>Sets <paramref name="field"/> and repaints if the value changed.</summary>
    protected bool Set<T>(ref T field, T value)
    {
        if (Equals(field, value)) return false;
        field = value;
        InvalidateVisual();
        return true;
    }

    protected static readonly Cursor HandCursor = new(StandardCursorType.Hand);
}

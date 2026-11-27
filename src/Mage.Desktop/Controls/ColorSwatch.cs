using Avalonia;
using Avalonia.Input;
using Avalonia.Media;
using System;
using DColor = System.Drawing.Color;

namespace mage.Controls;

/// <summary>A single colour box with outline; raises <see cref="Click"/>. Not in the original (WinForms used Panels with BackColor).</summary>
public class ColorSwatch : ThemedControl
{
    private DColor color = DColor.Black;
    private DColor? outlineColor;
    private bool selected;
    private bool hot;

    public ColorSwatch()
    {
        Focusable = false;
    }

    /// <summary>The shown colour (alpha is ignored when drawing).</summary>
    public DColor Color
    {
        get => color;
        set { if (Set(ref color, value)) ColorChanged?.Invoke(this, EventArgs.Empty); }
    }

    /// <summary>Outline colour; unset = <c>ThemeColors.PrimaryOutline</c>.</summary>
    public DColor OutlineColor
    {
        get => outlineColor ?? Palette.PrimaryOutline;
        set { outlineColor = value; InvalidateVisual(); }
    }

    /// <summary>Draws a highlight (accent) outline.</summary>
    public bool IsSelected { get => selected; set => Set(ref selected, value); }

    public event EventHandler ColorChanged;
    /// <summary>Raised on a left click; <see cref="PointerPressedEventArgs"/> available through the sender's last event.</summary>
    public event EventHandler Click;

    protected override Size MeasureOverride(Size availableSize) => new(24, 24);

    public override void Render(DrawingContext ctx)
    {
        Rect r = new Rect(Bounds.Size).Deflate(0.5);
        ctx.DrawRectangle(Brush(DColor.FromArgb(255, color)), null, new Rect(Bounds.Size));
        DColor line = selected || hot ? Palette.AccentColor : OutlineColor;
        ctx.DrawRectangle(null, new Pen(Brush(line), selected ? 2 : 1), selected ? r.Deflate(0.5) : r);
    }

    protected override void OnPointerEntered(PointerEventArgs e) { hot = true; Cursor = HandCursor; InvalidateVisual(); base.OnPointerEntered(e); }
    protected override void OnPointerExited(PointerEventArgs e) { hot = false; InvalidateVisual(); base.OnPointerExited(e); }

    protected override void OnPointerReleased(PointerReleasedEventArgs e)
    {
        base.OnPointerReleased(e);
        if (e.InitialPressMouseButton == MouseButton.Left && new Rect(Bounds.Size).Contains(e.GetPosition(this)))
            Click?.Invoke(this, EventArgs.Empty);
    }
}

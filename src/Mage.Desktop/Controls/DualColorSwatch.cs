using Avalonia;
using Avalonia.Input;
using Avalonia.Media;
using System;
using DColor = System.Drawing.Color;

namespace mage.Controls;

/// <summary>
/// Primary / secondary colour pair (like paint programs). Clicking the secondary swatch or the swap arrows swaps the colours.
/// Port of <c>mage/Controls/DualColorSwatch.cs</c>: same properties and events.
/// </summary>
public class DualColorSwatch : ThemedControl
{
    private DColor primaryColor = DColor.Black;
    private DColor secondaryColor = DColor.White;
    private DColor? swatchOutlineColor, swapGlyphColor, swapGlyphHotColor;
    private Rect primaryRect, secondaryRect, swapRect;
    private bool swapHot;

    /// <summary>Currently selected colour.</summary>
    public DColor PrimaryColor
    {
        get => primaryColor;
        set
        {
            if (primaryColor == value) return;
            primaryColor = value;
            OnPrimaryColorChanged(EventArgs.Empty);
            OnColorsChanged(EventArgs.Empty);
            InvalidateVisual();
        }
    }

    public DColor SecondaryColor
    {
        get => secondaryColor;
        set
        {
            if (secondaryColor == value) return;
            secondaryColor = value;
            OnSecondaryColorChanged(EventArgs.Empty);
            OnColorsChanged(EventArgs.Empty);
            InvalidateVisual();
        }
    }

    /// <summary>Outline of both swatches. Unset = theme secondary outline (as set by ThemeSwitcher).</summary>
    public DColor SwatchOutlineColor { get => swatchOutlineColor ?? Palette.SecondaryOutline; set { swatchOutlineColor = value; InvalidateVisual(); } }
    /// <summary>Swap arrows colour. Unset = theme primary outline.</summary>
    public DColor SwapGlyphColor { get => swapGlyphColor ?? Palette.PrimaryOutline; set { swapGlyphColor = value; InvalidateVisual(); } }
    /// <summary>Swap arrows colour when hovered. Unset = theme accent.</summary>
    public DColor SwapGlyphHotColor { get => swapGlyphHotColor ?? Palette.AccentColor; set { swapGlyphHotColor = value; InvalidateVisual(); } }

    public event EventHandler PrimaryColorChanged;
    public event EventHandler SecondaryColorChanged;
    public event EventHandler ColorsChanged;
    public event EventHandler ColorsSwapped;

    protected virtual void OnPrimaryColorChanged(EventArgs e) => PrimaryColorChanged?.Invoke(this, e);
    protected virtual void OnSecondaryColorChanged(EventArgs e) => SecondaryColorChanged?.Invoke(this, e);
    protected virtual void OnColorsChanged(EventArgs e) => ColorsChanged?.Invoke(this, e);
    protected virtual void OnColorsSwapped(EventArgs e) => ColorsSwapped?.Invoke(this, e);

    public void SwapColors()
    {
        (primaryColor, secondaryColor) = (secondaryColor, primaryColor);
        OnPrimaryColorChanged(EventArgs.Empty);
        OnSecondaryColorChanged(EventArgs.Empty);
        OnColorsSwapped(EventArgs.Empty);
        OnColorsChanged(EventArgs.Empty);
        InvalidateVisual();
    }

    /// <summary>Sets both colours, raising each event only once.</summary>
    public void SetColors(DColor primary, DColor secondary)
    {
        bool p = primaryColor != primary, s = secondaryColor != secondary;
        if (!p && !s) return;
        primaryColor = primary;
        secondaryColor = secondary;
        if (p) OnPrimaryColorChanged(EventArgs.Empty);
        if (s) OnSecondaryColorChanged(EventArgs.Empty);
        OnColorsChanged(EventArgs.Empty);
        InvalidateVisual();
    }

    protected override Size MeasureOverride(Size availableSize) => new(60, 60);

    private void UpdateRects()
    {
        const int pad = 2, glyph = 12;
        double box = Math.Min(Bounds.Width - 2 * pad, Bounds.Height - 2 * pad) - 1;
        if (box < 4) box = 4;
        double swatch = Math.Max(4, Math.Round(box * 0.72));
        double offset = box - swatch;
        primaryRect = new Rect(pad, pad, swatch, swatch);
        secondaryRect = new Rect(pad + offset, pad + offset, swatch, swatch);
        swapRect = new Rect(primaryRect.Right + pad, secondaryRect.Top - glyph - pad, glyph, glyph);
    }

    public override void Render(DrawingContext ctx)
    {
        UpdateRects();
        DrawSwatch(ctx, secondaryRect, secondaryColor);
        DrawSwatch(ctx, primaryRect, primaryColor);
        DrawSwapGlyph(ctx, swapRect, swapHot);
    }

    private void DrawSwatch(DrawingContext ctx, Rect r, DColor c)
    {
        ctx.DrawRectangle(Brush(DColor.FromArgb(255, c)), null, r);
        ctx.DrawRectangle(null, new Pen(Brush(SwatchOutlineColor), 1), new Rect(r.X + 0.5, r.Y + 0.5, r.Width - 1, r.Height - 1));
    }

    private void DrawSwapGlyph(DrawingContext ctx, Rect r, bool hot)
    {
        IBrush b = Brush(hot ? SwapGlyphHotColor : SwapGlyphColor);
        var pen = new Pen(b, 1.2);
        // top arrow points right, bottom arrow points left
        Arrow(ctx, pen, b, new Point(r.Left + 1, r.Top + 4), new Point(r.Right - 2, r.Top + 4));
        Arrow(ctx, pen, b, new Point(r.Right - 2, r.Bottom - 4), new Point(r.Left + 1, r.Bottom - 4));
    }

    private static void Arrow(DrawingContext ctx, Pen pen, IBrush brush, Point from, Point to)
    {
        double dir = Math.Sign(to.X - from.X);
        ctx.DrawLine(pen, from, new Point(to.X - dir * 2, to.Y));
        var g = new StreamGeometry();
        using (StreamGeometryContext c = g.Open())
        {
            c.BeginFigure(to, true);
            c.LineTo(new Point(to.X - dir * 4, to.Y - 2.5));
            c.LineTo(new Point(to.X - dir * 4, to.Y + 2.5));
            c.EndFigure(true);
        }
        ctx.DrawGeometry(brush, null, g);
    }

    protected override void OnPointerMoved(PointerEventArgs e)
    {
        base.OnPointerMoved(e);
        UpdateRects();
        Point p = e.GetPosition(this);
        bool hot = swapRect.Contains(p);
        bool overSecondary = secondaryRect.Contains(p) && !primaryRect.Contains(p);
        Cursor = hot || overSecondary ? HandCursor : Cursor.Default;
        if (hot != swapHot) { swapHot = hot; InvalidateVisual(); }
    }

    protected override void OnPointerExited(PointerEventArgs e)
    {
        base.OnPointerExited(e);
        if (swapHot) { swapHot = false; InvalidateVisual(); }
    }

    protected override void OnPointerReleased(PointerReleasedEventArgs e)
    {
        base.OnPointerReleased(e);
        if (e.InitialPressMouseButton != MouseButton.Left) return;
        UpdateRects();
        Point p = e.GetPosition(this);
        if (swapRect.Contains(p) || (secondaryRect.Contains(p) && !primaryRect.Contains(p)))
            SwapColors();
    }
}

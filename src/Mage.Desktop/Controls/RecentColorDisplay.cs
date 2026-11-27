using Avalonia;
using Avalonia.Input;
using Avalonia.Media;
using System;
using System.Collections.Generic;
using System.Linq;
using DColor = System.Drawing.Color;

namespace mage.Controls;

public enum ColorMouseButton
{
    Left,
    Right,
    Middle,
}

public sealed class RecentColorClickedEventArgs : EventArgs
{
    public RecentColorClickedEventArgs(DColor color, int index, ColorMouseButton button)
    {
        Color = color;
        Index = index;
        Button = button;
    }

    public DColor Color { get; }
    public int Index { get; }
    public ColorMouseButton Button { get; }
    public bool IsLeftClick => Button == ColorMouseButton.Left;
    public bool IsRightClick => Button == ColorMouseButton.Right;
}

/// <summary>Grid of recently used colours (most recent first). Port of <c>mage/Controls/RecentColorDisplay.cs</c>.</summary>
public class RecentColorDisplay : ThemedControl
{
    private readonly List<DColor> colors = new();
    private int swatchSize = 23;
    private int swatchSpacing = 2;
    private DColor? outlineColor, highlightColor;
    private int outlineWidth = 1;
    private int capacity = 32;
    private int hoverIndex = -1;
    private int highlightWidth = 1;

    public event EventHandler<RecentColorClickedEventArgs> ColorClicked;

    public int SwatchSize { get => swatchSize; set { value = Math.Max(4, value); if (swatchSize == value) return; swatchSize = value; InvalidateVisual(); } }
    public int SwatchSpacing { get => swatchSpacing; set { value = Math.Max(0, value); if (swatchSpacing == value) return; swatchSpacing = value; InvalidateVisual(); } }
    /// <summary>Unset = theme secondary outline.</summary>
    public DColor OutlineColor { get => outlineColor ?? Palette.SecondaryOutline; set { outlineColor = value; InvalidateVisual(); } }
    public int OutlineWidth { get => outlineWidth; set { value = Math.Max(0, value); if (outlineWidth == value) return; outlineWidth = value; InvalidateVisual(); } }
    /// <summary>Hover highlight. Unset = theme accent colour.</summary>
    public DColor HighlightColor { get => highlightColor ?? Palette.AccentColor; set { highlightColor = value; InvalidateVisual(); } }
    public int HighlightWidth { get => highlightWidth; set { value = Math.Max(0, value); if (highlightWidth == value) return; highlightWidth = value; InvalidateVisual(); } }

    /// <summary>Maximum number of colours kept in the history. Only as many as fit into the control are drawn.</summary>
    public int Capacity
    {
        get => capacity;
        set { value = Math.Max(1, value); if (capacity == value) return; capacity = value; TrimToCapacity(); InvalidateVisual(); }
    }

    /// <summary>Colours in history, most recent first.</summary>
    public IReadOnlyList<DColor> Colors => colors;

    private int Columns => Math.Max(0, ((int)Bounds.Width + swatchSpacing) / (swatchSize + swatchSpacing));
    private int Rows => Math.Max(0, ((int)Bounds.Height + swatchSpacing) / (swatchSize + swatchSpacing));

    /// <summary>Number of swatches that currently fit into the control.</summary>
    public int VisibleCapacity => Columns * Rows;

    /// <summary>Adds a colour as the most recent entry; existing duplicates are moved to the front.</summary>
    public void AddColor(DColor color)
    {
        color = Normalize(color);
        int existing = IndexOf(color);
        if (existing == 0) return;
        if (existing > 0) colors.RemoveAt(existing);
        colors.Insert(0, color);
        TrimToCapacity();
        InvalidateVisual();
    }

    public void AddColors(IEnumerable<DColor> values)
    {
        ArgumentNullException.ThrowIfNull(values);
        foreach (DColor c in values.Reverse()) AddColor(c);   // last item ends up most recent
    }

    public bool RemoveColor(DColor color)
    {
        int index = IndexOf(Normalize(color));
        if (index < 0) return false;
        colors.RemoveAt(index);
        InvalidateVisual();
        return true;
    }

    public void Clear()
    {
        if (colors.Count == 0) return;
        colors.Clear();
        hoverIndex = -1;
        InvalidateVisual();
    }

    public bool Contains(DColor color) => IndexOf(Normalize(color)) >= 0;

    protected override Size MeasureOverride(Size availableSize)
        => new(Math.Min(240, double.IsInfinity(availableSize.Width) ? 240 : availableSize.Width), 27);

    public override void Render(DrawingContext ctx)
    {
        int columns = Columns;
        int drawable = columns == 0 ? 0 : Math.Min(colors.Count, columns * Rows);
        for (int i = 0; i < drawable; i++)
        {
            Rect bounds = GetSwatchBounds(i, columns);
            ctx.DrawRectangle(Brush(colors[i]), null, bounds);
            // inset stroke: the outline lies fully inside the swatch
            if (outlineWidth > 0)
                ctx.DrawRectangle(null, new Pen(Brush(OutlineColor), outlineWidth), bounds.Deflate(outlineWidth / 2.0));
            if (i == hoverIndex && highlightWidth > 0)
            {
                double inset = outlineWidth + highlightWidth - 1;
                Rect inner = bounds.Deflate(inset);
                if (inner.Width > 0 && inner.Height > 0)
                    ctx.DrawRectangle(null, new Pen(Brush(HighlightColor), highlightWidth), inner.Deflate(highlightWidth / 2.0));
            }
        }
    }

    protected override void OnPointerMoved(PointerEventArgs e)
    {
        base.OnPointerMoved(e);
        int index = HitTest(e.GetPosition(this));
        if (index == hoverIndex) return;
        hoverIndex = index;
        Cursor = index >= 0 ? HandCursor : Cursor.Default;
        InvalidateVisual();
    }

    protected override void OnPointerExited(PointerEventArgs e)
    {
        base.OnPointerExited(e);
        if (hoverIndex < 0) return;
        hoverIndex = -1;
        Cursor = Cursor.Default;
        InvalidateVisual();
    }

    protected override void OnPointerPressed(PointerPressedEventArgs e)
    {
        base.OnPointerPressed(e);
        int index = HitTest(e.GetPosition(this));
        if (index < 0) return;
        PointerUpdateKind kind = e.GetCurrentPoint(this).Properties.PointerUpdateKind;
        ColorMouseButton? button = kind switch
        {
            PointerUpdateKind.LeftButtonPressed => ColorMouseButton.Left,
            PointerUpdateKind.RightButtonPressed => ColorMouseButton.Right,
            PointerUpdateKind.MiddleButtonPressed => ColorMouseButton.Middle,
            _ => null,
        };
        if (button == null) return;
        OnColorClicked(new RecentColorClickedEventArgs(colors[index], index, button.Value));
        e.Handled = true;
    }

    protected virtual void OnColorClicked(RecentColorClickedEventArgs e) => ColorClicked?.Invoke(this, e);

    /// <summary>Index of the swatch at <paramref name="location"/> (control coordinates) or -1.</summary>
    public int HitTest(Point location)
    {
        int columns = Columns;
        int drawable = columns == 0 ? 0 : Math.Min(colors.Count, columns * Rows);
        for (int i = 0; i < drawable; i++)
            if (GetSwatchBounds(i, columns).Contains(location)) return i;
        return -1;
    }

    private Rect GetSwatchBounds(int index, int columns)
    {
        int cell = swatchSize + swatchSpacing;
        return new Rect((index % columns) * cell, (index / columns) * cell, swatchSize, swatchSize);
    }

    private int IndexOf(DColor color)
    {
        for (int i = 0; i < colors.Count; i++)
            if (colors[i].ToArgb() == color.ToArgb()) return i;
        return -1;
    }

    private void TrimToCapacity()
    {
        if (colors.Count > capacity) colors.RemoveRange(capacity, colors.Count - capacity);
    }

    private static DColor Normalize(DColor color) => DColor.FromArgb(255, color.R, color.G, color.B);
}

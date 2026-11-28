using Avalonia;
using Avalonia.Layout;
using Avalonia.Media;
using System;
using DColor = System.Drawing.Color;

namespace mage.Controls;

/// <summary>A 1 pixel separator line (<c>Seperator.cs</c> in the original, spelling kept). Default colour = theme secondary outline.</summary>
public class Seperator : ThemedControl
{
    private DColor? color;
    private Orientation orientation = Orientation.Vertical;

    /// <summary>Line colour. Unset = <c>ThemeColors.SecondaryOutline</c>.</summary>
    public DColor Color
    {
        get => color ?? Palette.SecondaryOutline;
        set { color = value; InvalidateVisual(); }
    }

    public Orientation Orientation
    {
        get => orientation;
        set { orientation = value; InvalidateMeasure(); InvalidateVisual(); }
    }

    protected override Size MeasureOverride(Size availableSize)
        => orientation == Orientation.Vertical ? new Size(1, 50) : new Size(50, 1);

    public override void Render(DrawingContext ctx)
    {
        var pen = new Pen(Brush(Color), 1);
        if (orientation == Orientation.Vertical)
            ctx.DrawLine(pen, new Point(0.5, 0), new Point(0.5, Bounds.Height));
        else
            ctx.DrawLine(pen, new Point(0, 0.5), new Point(Bounds.Width, 0.5));
    }
}

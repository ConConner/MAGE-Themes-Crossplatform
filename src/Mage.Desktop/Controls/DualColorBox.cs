using Avalonia;
using Avalonia.Media;
using System;
using DColor = System.Drawing.Color;

namespace mage.Controls;

/// <summary>18x18 box showing two colours split along the diagonal (left/top triangle and right/bottom triangle).</summary>
public class DualColorBox : ThemedControl
{
    private DColor colorLeft = DColor.Black;
    private DColor colorRight = DColor.White;

    public DColor ColorLeft { get => colorLeft; set => Set(ref colorLeft, value); }
    public DColor ColorRight { get => colorRight; set => Set(ref colorRight, value); }

    protected override Size MeasureOverride(Size availableSize) => new(18, 18);

    public override void Render(DrawingContext ctx)
    {
        // inner square (1,1,16,16) like the original; triangles are drawn in pixel-centre coordinates
        const double l = 1, t = 1, r = 17, b = 17;
        ctx.DrawGeometry(Brush(colorLeft), null, Triangle(l, t, l, b, r, t));
        ctx.DrawGeometry(Brush(colorRight), null, Triangle(r, b, r, t, l, b));
        ctx.DrawLine(new Pen(Brush(DColor.FromArgb(80, 0, 0, 0)), 1), new Point(r, t), new Point(l, b));
        ctx.DrawRectangle(null, new Pen(Brush(DColor.Black), 1), new Rect(l + 0.5, t + 0.5, r - l - 1, b - t - 1));
    }

    private static Geometry Triangle(double x1, double y1, double x2, double y2, double x3, double y3)
    {
        var g = new StreamGeometry();
        using (StreamGeometryContext c = g.Open())
        {
            c.BeginFigure(new Point(x1, y1), true);
            c.LineTo(new Point(x2, y2));
            c.LineTo(new Point(x3, y3));
            c.EndFigure(true);
        }
        return g;
    }
}

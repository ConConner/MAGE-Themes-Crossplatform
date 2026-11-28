using System;
using System.Drawing;

namespace mage.Drawing;

// API CONTRACT - see Imaging.cs header. Public signatures are fixed; the rasteriser internals are in GraphicsRaster.cs.

public abstract class Brush : IDisposable, ICloneable
{
    public abstract object Clone();
    public virtual void Dispose() { }
}

public sealed class SolidBrush : Brush
{
    public SolidBrush(Color color) { Color = color; }
    public Color Color { get; set; }
    public override object Clone() => new SolidBrush(Color);
}

public sealed class Pen : IDisposable, ICloneable
{
    public Pen(Color color) : this(color, 1f) { }
    public Pen(Color color, float width) { Color = color; Width = width; }
    public Pen(Brush brush, float width = 1f) { Color = (brush as SolidBrush)?.Color ?? Color.Black; Width = width; }
    public Color Color { get; set; }
    public float Width { get; set; }
    public DashStyle DashStyle { get; set; } = DashStyle.Solid;
    /// <summary>Dash lengths in multiples of pen width (GDI+ semantics). Setting it sets DashStyle = Custom.</summary>
    public float[] DashPattern { get => _dashPattern; set { _dashPattern = value; DashStyle = DashStyle.Custom; } }
    private float[] _dashPattern = [1f];
    internal float[] RawDashPattern => _dashPattern;
    public float DashOffset { get; set; }
    public LineCap StartCap { get; set; }
    public LineCap EndCap { get; set; }
    public object Clone() => new Pen(Color, Width) { DashStyle = DashStyle, _dashPattern = (float[])_dashPattern.Clone(), DashOffset = DashOffset, StartCap = StartCap, EndCap = EndCap };
    public void Dispose() { }
}

public static class Brushes
{
    public static Brush Black => new SolidBrush(Color.Black);
    public static Brush White => new SolidBrush(Color.White);
    public static Brush Red => new SolidBrush(Color.Red);
    public static Brush Transparent => new SolidBrush(Color.Transparent);
}

public static class Pens
{
    public static Pen Black => new(Color.Black);
    public static Pen White => new(Color.White);
    public static Pen Red => new(Color.Red);
    public static Pen Blue => new(Color.Blue);
    public static Pen Lime => new(Color.Lime);
    public static Pen Cyan => new(Color.Cyan);
    public static Pen Aqua => new(Color.Aqua);
    public static Pen Magenta => new(Color.Magenta);
    public static Pen Yellow => new(Color.Yellow);
    public static Pen Orange => new(Color.Orange);
    public static Pen DarkOrange => new(Color.DarkOrange);
    public static Pen PaleGreen => new(Color.PaleGreen);
}

/// <summary>
/// Software rasteriser drawing onto a <see cref="Bitmap"/> (any non-indexed format; indexed targets throw
/// like GDI+). Pixel-exact GDI+ conventions with integer coordinates:
///  - FillRectangle(x,y,w,h) fills columns x..x+w-1 and rows y..y+h-1.
///  - DrawRectangle(pen,x,y,w,h) with a 1px pen outlines columns x..x+w and rows y..y+h (i.e. (w+1)x(h+1) pixels).
///    For pen width n &gt; 1 the stroke is centred on that outline (extends floor((n-1)/2) outwards... use
///    offsets -(n/2) .. +(n-1)/2 in integer math). Dash patterns follow the outline clockwise from the top-left.
///  - DrawLine: Bresenham, both end points inclusive; wide pens draw a square brush per point.
///  - Ellipse/polygon: reasonable rasterisation is sufficient (no anti-aliasing needed; SmoothingMode is ignored).
///  - DrawImage scaling is always nearest neighbour (MAGE only ever uses NearestNeighbor); a negative destination
///    width/height mirrors the image horizontally/vertically around the given x/y (GDI+ behaviour: the image
///    occupies x+w..x for w &lt; 0).
///  - Compositing: SourceOver (straight alpha blend) by default, SourceCopy when CompositingMode = SourceCopy.
///    Writing into 16bpp formats truncates to 5 bits per channel; Argb1555 alpha bit = (A &gt;= 128).
///  - Transform: only TranslateTransform / ResetTransform (integer translation, applied to all coordinates).
///  - Clip: SetClip(Rectangle) / ResetClip; everything is also clipped to the bitmap bounds.
///  - Dash patterns: lengths are in multiples of the pen width; DashOffset is the distance from the path start to the
///    start of the pattern (pattern position of path pixel i = i - offset), like GDI+: RoomView's white [2,3] pen and
///    black [3,2] pen with offset +2 therefore complement each other exactly. Dashes apply to DrawRectangle and
///    DrawLine (DrawLines/DrawPolygon per segment); ellipses ignore them.
///  - PixelOffsetMode / InterpolationMode / SmoothingMode / CompositingQuality are stored but ignored.
/// </summary>
public sealed unsafe partial class Graphics : IDisposable
{
    public static Graphics FromImage(Image image)
    {
        if (image == null) throw new ArgumentNullException(nameof(image));
        if (image is not Bitmap bmp) throw new ArgumentException("Unsupported image type.", nameof(image));
        if (Image.IsIndexed(bmp.PixelFormat))
            throw new InvalidOperationException("A Graphics object cannot be created from an image that has an indexed pixel format.");
        return new Graphics(bmp);
    }

    public InterpolationMode InterpolationMode { get; set; }
    public PixelOffsetMode PixelOffsetMode { get; set; }
    public SmoothingMode SmoothingMode { get; set; }
    public CompositingMode CompositingMode { get; set; }
    public CompositingQuality CompositingQuality { get; set; }

    /// <summary>Sets every pixel inside the clip region to <paramref name="color"/> (no blending, alpha is
    /// written as is into formats that have alpha).</summary>
    public void Clear(Color color)
    {
        using var scope = Begin();
        FillDev(_cr.Left, _cr.Top, _cr.Right, _cr.Bottom, Argb(color), false);
    }

    // ------------------------------------------------------------------ rectangles

    public void FillRectangle(Brush brush, Rectangle rect) => FillRectangle(brush, rect.X, rect.Y, rect.Width, rect.Height);

    public void FillRectangle(Brush brush, int x, int y, int width, int height)
    {
        uint c = Argb(brush);
        using var scope = Begin();
        if (width < 0) { x += width; width = -width; }
        if (height < 0) { y += height; height = -height; }
        x += Tx; y += Ty;
        FillDev(x, y, x + width, y + height, c, _over);
    }

    public void FillRectangle(Brush brush, RectangleF rect) => FillRectangle(brush, rect.X, rect.Y, rect.Width, rect.Height);

    public void FillRectangle(Brush brush, float x, float y, float width, float height)
    {
        int x0 = Edge(x), y0 = Edge(y), x1 = Edge(x + width), y1 = Edge(y + height);
        FillRectangle(brush, x0, y0, x1 - x0, y1 - y0);
    }

    public void FillRectangles(Brush brush, Rectangle[] rects)
    {
        if (rects == null) throw new ArgumentNullException(nameof(rects));
        foreach (var r in rects) FillRectangle(brush, r);
    }

    public void DrawRectangle(Pen pen, Rectangle rect) => DrawRectangle(pen, rect.X, rect.Y, rect.Width, rect.Height);

    public void DrawRectangle(Pen pen, int x, int y, int width, int height)
    {
        if (pen == null) throw new ArgumentNullException(nameof(pen));
        using var scope = Begin();
        if (width < 0) { x += width; width = -width; }
        if (height < 0) { y += height; height = -height; }
        StrokeRect(pen, x + Tx, y + Ty, width, height);
    }

    public void DrawRectangle(Pen pen, float x, float y, float width, float height)
    {
        int x0 = Round(x), y0 = Round(y), x1 = Round(x + width), y1 = Round(y + height);
        DrawRectangle(pen, x0, y0, x1 - x0, y1 - y0);
    }

    public void DrawRectangles(Pen pen, Rectangle[] rects)
    {
        if (rects == null) throw new ArgumentNullException(nameof(rects));
        foreach (var r in rects) DrawRectangle(pen, r);
    }

    // ------------------------------------------------------------------ lines / polygons / ellipses

    public void DrawLine(Pen pen, int x1, int y1, int x2, int y2)
    {
        if (pen == null) throw new ArgumentNullException(nameof(pen));
        using var scope = Begin();
        StrokeLine(x1 + Tx, y1 + Ty, x2 + Tx, y2 + Ty, pen);
    }
    public void DrawLine(Pen pen, float x1, float y1, float x2, float y2) => DrawLine(pen, Round(x1), Round(y1), Round(x2), Round(y2));
    public void DrawLine(Pen pen, Point p1, Point p2) => DrawLine(pen, p1.X, p1.Y, p2.X, p2.Y);
    public void DrawLine(Pen pen, PointF p1, PointF p2) => DrawLine(pen, p1.X, p1.Y, p2.X, p2.Y);

    public void DrawLines(Pen pen, Point[] points)
    {
        if (points == null) throw new ArgumentNullException(nameof(points));
        if (points.Length < 2) throw new ArgumentException("At least two points are required.", nameof(points));
        using var scope = Begin();
        for (int i = 0; i + 1 < points.Length; i++) DrawLine(pen, points[i], points[i + 1]);
    }

    public void DrawLines(Pen pen, PointF[] points)
    {
        if (points == null) throw new ArgumentNullException(nameof(points));
        if (points.Length < 2) throw new ArgumentException("At least two points are required.", nameof(points));
        using var scope = Begin();
        for (int i = 0; i + 1 < points.Length; i++) DrawLine(pen, points[i], points[i + 1]);
    }

    public void DrawPolygon(Pen pen, Point[] points)
    {
        if (points == null) throw new ArgumentNullException(nameof(points));
        if (points.Length < 2) throw new ArgumentException("At least two points are required.", nameof(points));
        using var scope = Begin();
        for (int i = 0; i < points.Length; i++) DrawLine(pen, points[i], points[(i + 1) % points.Length]);
    }

    public void FillPolygon(Brush brush, Point[] points)
    {
        if (points == null) throw new ArgumentNullException(nameof(points));
        var f = new PointF[points.Length];
        for (int i = 0; i < f.Length; i++) f[i] = new PointF(points[i].X, points[i].Y);
        FillPolygon(brush, f);
    }

    public void FillPolygon(Brush brush, PointF[] points)
    {
        if (points == null) throw new ArgumentNullException(nameof(points));
        uint c = Argb(brush);
        using var scope = Begin();
        FillPoly(points, c);
    }

    public void DrawEllipse(Pen pen, Rectangle rect) => DrawEllipse(pen, rect.X, rect.Y, rect.Width, rect.Height);

    public void DrawEllipse(Pen pen, int x, int y, int width, int height)
    {
        if (pen == null) throw new ArgumentNullException(nameof(pen));
        using var scope = Begin();
        if (width < 0) { x += width; width = -width; }
        if (height < 0) { y += height; height = -height; }
        StrokeEllipse(pen, x + Tx, y + Ty, width, height);
    }

    public void FillEllipse(Brush brush, Rectangle rect) => FillEllipse(brush, rect.X, rect.Y, rect.Width, rect.Height);

    public void FillEllipse(Brush brush, int x, int y, int width, int height)
    {
        uint c = Argb(brush);
        using var scope = Begin();
        if (width < 0) { x += width; width = -width; }
        if (height < 0) { y += height; height = -height; }
        FillEllipseDev(x + Tx, y + Ty, width, height, c);
    }

    // ------------------------------------------------------------------ images

    /// <summary>Unscaled draw at (x, y).</summary>
    public void DrawImage(Image image, int x, int y)
    {
        var b = AsBitmap(image);
        DrawImageCore(b, x, y, b.Width, b.Height, 0, 0, b.Width, b.Height);
    }
    public void DrawImage(Image image, Point point) => DrawImage(image, point.X, point.Y);
    public void DrawImage(Image image, float x, float y) => DrawImage(image, Round(x), Round(y));
    /// <summary>Scaled draw; negative width/height mirror.</summary>
    public void DrawImage(Image image, int x, int y, int width, int height)
    {
        var b = AsBitmap(image);
        DrawImageCore(b, x, y, width, height, 0, 0, b.Width, b.Height);
    }
    public void DrawImage(Image image, float x, float y, float width, float height)
    {
        int x0 = Round(x), y0 = Round(y);
        DrawImage(image, x0, y0, Round(x + width) - x0, Round(y + height) - y0);
    }
    public void DrawImage(Image image, Rectangle destRect) => DrawImage(image, destRect.X, destRect.Y, destRect.Width, destRect.Height);
    public void DrawImage(Image image, RectangleF destRect) => DrawImage(image, destRect.X, destRect.Y, destRect.Width, destRect.Height);
    /// <summary>Draw the srcRect part of the image, unscaled, at (x, y). unit must be Pixel.</summary>
    public void DrawImage(Image image, int x, int y, Rectangle srcRect, GraphicsUnit unit)
    {
        RequirePixel(unit);
        DrawImageCore(AsBitmap(image), x, y, srcRect.Width, srcRect.Height, srcRect.X, srcRect.Y, srcRect.Width, srcRect.Height);
    }
    /// <summary>Draw srcRect scaled into destRect. unit must be Pixel.</summary>
    public void DrawImage(Image image, Rectangle destRect, Rectangle srcRect, GraphicsUnit unit)
    {
        RequirePixel(unit);
        DrawImageCore(AsBitmap(image), destRect.X, destRect.Y, destRect.Width, destRect.Height, srcRect.X, srcRect.Y, srcRect.Width, srcRect.Height);
    }
    public void DrawImage(Image image, RectangleF destRect, RectangleF srcRect, GraphicsUnit unit)
    {
        RequirePixel(unit);
        int dx = Round(destRect.X), dy = Round(destRect.Y);
        int sx = Round(srcRect.X), sy = Round(srcRect.Y);
        DrawImageCore(AsBitmap(image), dx, dy, Round(destRect.X + destRect.Width) - dx, Round(destRect.Y + destRect.Height) - dy,
                      sx, sy, Round(srcRect.X + srcRect.Width) - sx, Round(srcRect.Y + srcRect.Height) - sy);
    }
    public void DrawImage(Image image, Rectangle destRect, int srcX, int srcY, int srcWidth, int srcHeight, GraphicsUnit unit)
    {
        RequirePixel(unit);
        DrawImageCore(AsBitmap(image), destRect.X, destRect.Y, destRect.Width, destRect.Height, srcX, srcY, srcWidth, srcHeight);
    }
    public void DrawImageUnscaled(Image image, int x, int y) => DrawImage(image, x, y);
    public void DrawImageUnscaled(Image image, Point point) => DrawImage(image, point.X, point.Y);

    // ------------------------------------------------------------------ transform / clip

    /// <summary>Only integer translation is supported: the accumulated offset is rounded when applied.
    /// Applies to everything drawn afterwards, and to clip rectangles set afterwards.</summary>
    public void TranslateTransform(float dx, float dy) { _tx += dx; _ty += dy; }
    public void ResetTransform() { _tx = 0; _ty = 0; }
    /// <summary>Replaces the clip region (GDI+ CombineMode.Replace). The rectangle is taken in world
    /// coordinates, i.e. the current translation is applied to it once, here.</summary>
    public void SetClip(Rectangle rect) => _clip = new Rectangle(rect.X + Tx, rect.Y + Ty, rect.Width, rect.Height);
    public void ResetClip() => _clip = null;

    public void Flush() { }

    public void Dispose()
    {
        _bmp = null;
        _buf = null; _tmp = null; _xmap = null;
    }
}

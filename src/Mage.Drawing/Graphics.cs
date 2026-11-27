using System;
using System.Drawing;

namespace mage.Drawing;

// API CONTRACT - see Imaging.cs header. Bodies are to be implemented.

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
///  - PixelOffsetMode / InterpolationMode / SmoothingMode / CompositingQuality are stored but ignored.
/// </summary>
public sealed class Graphics : IDisposable
{
    public static Graphics FromImage(Image image) => throw new NotImplementedException();

    public InterpolationMode InterpolationMode { get; set; }
    public PixelOffsetMode PixelOffsetMode { get; set; }
    public SmoothingMode SmoothingMode { get; set; }
    public CompositingMode CompositingMode { get; set; }
    public CompositingQuality CompositingQuality { get; set; }

    public void Clear(Color color) => throw new NotImplementedException();

    public void FillRectangle(Brush brush, Rectangle rect) => throw new NotImplementedException();
    public void FillRectangle(Brush brush, int x, int y, int width, int height) => throw new NotImplementedException();
    public void FillRectangle(Brush brush, RectangleF rect) => throw new NotImplementedException();
    public void FillRectangle(Brush brush, float x, float y, float width, float height) => throw new NotImplementedException();
    public void FillRectangles(Brush brush, Rectangle[] rects) => throw new NotImplementedException();

    public void DrawRectangle(Pen pen, Rectangle rect) => throw new NotImplementedException();
    public void DrawRectangle(Pen pen, int x, int y, int width, int height) => throw new NotImplementedException();
    public void DrawRectangle(Pen pen, float x, float y, float width, float height) => throw new NotImplementedException();
    public void DrawRectangles(Pen pen, Rectangle[] rects) => throw new NotImplementedException();

    public void DrawLine(Pen pen, int x1, int y1, int x2, int y2) => throw new NotImplementedException();
    public void DrawLine(Pen pen, float x1, float y1, float x2, float y2) => throw new NotImplementedException();
    public void DrawLine(Pen pen, Point p1, Point p2) => throw new NotImplementedException();
    public void DrawLine(Pen pen, PointF p1, PointF p2) => throw new NotImplementedException();
    public void DrawLines(Pen pen, Point[] points) => throw new NotImplementedException();
    public void DrawLines(Pen pen, PointF[] points) => throw new NotImplementedException();
    public void DrawPolygon(Pen pen, Point[] points) => throw new NotImplementedException();
    public void FillPolygon(Brush brush, Point[] points) => throw new NotImplementedException();
    public void FillPolygon(Brush brush, PointF[] points) => throw new NotImplementedException();
    public void DrawEllipse(Pen pen, Rectangle rect) => throw new NotImplementedException();
    public void DrawEllipse(Pen pen, int x, int y, int width, int height) => throw new NotImplementedException();
    public void FillEllipse(Brush brush, Rectangle rect) => throw new NotImplementedException();
    public void FillEllipse(Brush brush, int x, int y, int width, int height) => throw new NotImplementedException();

    /// <summary>Unscaled draw at (x, y).</summary>
    public void DrawImage(Image image, int x, int y) => throw new NotImplementedException();
    public void DrawImage(Image image, Point point) => throw new NotImplementedException();
    public void DrawImage(Image image, float x, float y) => throw new NotImplementedException();
    /// <summary>Scaled draw; negative width/height mirror.</summary>
    public void DrawImage(Image image, int x, int y, int width, int height) => throw new NotImplementedException();
    public void DrawImage(Image image, float x, float y, float width, float height) => throw new NotImplementedException();
    public void DrawImage(Image image, Rectangle destRect) => throw new NotImplementedException();
    public void DrawImage(Image image, RectangleF destRect) => throw new NotImplementedException();
    /// <summary>Draw the srcRect part of the image, unscaled, at (x, y). unit must be Pixel.</summary>
    public void DrawImage(Image image, int x, int y, Rectangle srcRect, GraphicsUnit unit) => throw new NotImplementedException();
    /// <summary>Draw srcRect scaled into destRect. unit must be Pixel.</summary>
    public void DrawImage(Image image, Rectangle destRect, Rectangle srcRect, GraphicsUnit unit) => throw new NotImplementedException();
    public void DrawImage(Image image, RectangleF destRect, RectangleF srcRect, GraphicsUnit unit) => throw new NotImplementedException();
    public void DrawImage(Image image, Rectangle destRect, int srcX, int srcY, int srcWidth, int srcHeight, GraphicsUnit unit) => throw new NotImplementedException();
    public void DrawImageUnscaled(Image image, int x, int y) => throw new NotImplementedException();
    public void DrawImageUnscaled(Image image, Point point) => throw new NotImplementedException();

    public void TranslateTransform(float dx, float dy) => throw new NotImplementedException();
    public void ResetTransform() => throw new NotImplementedException();
    public void SetClip(Rectangle rect) => throw new NotImplementedException();
    public void ResetClip() => throw new NotImplementedException();

    public void Flush() { }
    public void Dispose() => throw new NotImplementedException();
}

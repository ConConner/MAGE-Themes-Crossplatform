using System;
using System.Drawing;

namespace mage.Drawing;

// ---------------------------------------------------------------------------------------
// API CONTRACT (written by the architect). Implementers may add private/internal members
// and extra public overloads, but must NOT change or remove the public signatures below.
// Semantics mirror GDI+ (System.Drawing.Common) unless stated otherwise.
// ---------------------------------------------------------------------------------------

/// <summary>Pixel formats supported by <see cref="Bitmap"/>. Memory layout matches GDI+ exactly
/// (little endian): 32bppArgb = B,G,R,A bytes; 32bppRgb = B,G,R,unused(0xFF); 24bppRgb = B,G,R;
/// 16bppRgb555 = ushort 0RRRRRGGGGGBBBBB; 16bppArgb1555 = ushort ARRRRRGGGGGBBBBB;
/// 8bppIndexed = one palette index per byte; 4bppIndexed = two pixels per byte, HIGH nibble is the left pixel.
/// Rows are padded so that Stride is a multiple of 4 bytes.</summary>
public enum PixelFormat
{
    Undefined = 0,
    Format4bppIndexed,
    Format8bppIndexed,
    Format16bppRgb555,
    Format16bppArgb1555,
    Format24bppRgb,
    Format32bppRgb,
    Format32bppArgb,
}

public enum ImageLockMode { ReadOnly = 1, WriteOnly = 2, ReadWrite = 3 }

/// <summary>Returned by <see cref="Bitmap.LockBits(Rectangle, ImageLockMode, PixelFormat)"/>.</summary>
public sealed class BitmapData
{
    public int Width { get; set; }
    public int Height { get; set; }
    /// <summary>Bytes per row of the locked buffer (multiple of 4).</summary>
    public int Stride { get; set; }
    public PixelFormat PixelFormat { get; set; }
    /// <summary>Pointer to the first byte of the locked rectangle. Stays valid (pinned) until UnlockBits.</summary>
    public IntPtr Scan0 { get; set; }

    // internal lock bookkeeping (Bitmap.LockBits / UnlockBits)
    internal Bitmap Owner;
    internal System.Drawing.Rectangle Rect;
    internal ImageLockMode Mode;
    internal bool Direct;
    internal byte[] Temp;
    internal System.Runtime.InteropServices.GCHandle Handle;
}

/// <summary>Palette of an indexed bitmap. Like GDI+, Bitmap.Palette returns a COPY; modify
/// Entries and assign it back via <c>bmp.Palette = pal</c>.</summary>
public sealed class ColorPalette
{
    public ColorPalette(int count) { Entries = new Color[count]; }
    public Color[] Entries { get; }
    public int Flags => 0;
}

/// <summary>Encoder selector used by <see cref="Image.Save(System.IO.Stream, ImageFormat)"/>.</summary>
public sealed class ImageFormat
{
    private ImageFormat(string name) { Name = name; }
    public string Name { get; }
    public static ImageFormat Png { get; } = new("Png");
    public static ImageFormat Gif { get; } = new("Gif");
    public static ImageFormat Bmp { get; } = new("Bmp");
    public static ImageFormat Jpeg { get; } = new("Jpeg");
    public override string ToString() => Name;
}

public enum GraphicsUnit { World, Display, Pixel, Point, Inch, Document, Millimeter }
public enum InterpolationMode { Default, Low, High, Bilinear, Bicubic, NearestNeighbor, HighQualityBilinear, HighQualityBicubic }
public enum PixelOffsetMode { Default, HighSpeed, HighQuality, None, Half }
public enum SmoothingMode { Default, HighSpeed, HighQuality, None, AntiAlias }
public enum CompositingMode { SourceOver, SourceCopy }
public enum CompositingQuality { Default, HighSpeed, HighQuality, GammaCorrected, AssumeLinear }
public enum DashStyle { Solid, Dash, Dot, DashDot, DashDotDot, Custom }
public enum LineCap { Flat, Square, Round, Triangle, NoAnchor, SquareAnchor, RoundAnchor, DiamondAnchor, ArrowAnchor }
public enum RotateFlipType
{
    RotateNoneFlipNone = 0, Rotate90FlipNone = 1, Rotate180FlipNone = 2, Rotate270FlipNone = 3,
    RotateNoneFlipX = 4, Rotate90FlipX = 5, Rotate180FlipX = 6, Rotate270FlipX = 7,
    RotateNoneFlipY = Rotate180FlipX, RotateNoneFlipXY = Rotate180FlipNone,
}

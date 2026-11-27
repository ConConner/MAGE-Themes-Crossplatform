using System;
using System.Drawing;
using System.IO;

namespace mage.Drawing;

// API CONTRACT - see Imaging.cs header. Bodies are to be implemented.

/// <summary>Abstract base like System.Drawing.Image. The only concrete subclass is <see cref="Bitmap"/>.</summary>
public abstract class Image : IDisposable, ICloneable
{
    public abstract int Width { get; }
    public abstract int Height { get; }
    public Size Size => new(Width, Height);
    public abstract PixelFormat PixelFormat { get; }

    /// <summary>Optional free-form value, like WinForms Image.Tag.</summary>
    public object Tag { get; set; }

    /// <summary>Encode to PNG, GIF (single frame, max 256 colours, quantize if needed, fully transparent
    /// pixels map to a transparent index) or BMP. JPEG may throw NotSupportedException.</summary>
    public abstract void Save(Stream stream, ImageFormat format);
    /// <summary>Format is chosen from the extension (.png .gif .bmp), default PNG.</summary>
    public abstract void Save(string filename);
    public abstract void Save(string filename, ImageFormat format);

    /// <summary>Decode PNG/BMP/GIF(first frame)/JPG/TGA. Result is Format32bppArgb.</summary>
    public static Image FromFile(string filename) => Bitmap.Decode(File.ReadAllBytes(filename));
    public static Image FromStream(Stream stream) { using var ms = new MemoryStream(); stream.CopyTo(ms); return Bitmap.Decode(ms.ToArray()); }

    public static int GetPixelFormatSize(PixelFormat format) => format switch
    {
        PixelFormat.Format4bppIndexed => 4,
        PixelFormat.Format8bppIndexed => 8,
        PixelFormat.Format16bppRgb555 or PixelFormat.Format16bppArgb1555 => 16,
        PixelFormat.Format24bppRgb => 24,
        PixelFormat.Format32bppRgb or PixelFormat.Format32bppArgb => 32,
        _ => 0,
    };
    public static bool IsIndexed(PixelFormat format) => format is PixelFormat.Format4bppIndexed or PixelFormat.Format8bppIndexed;

    public abstract object Clone();
    public abstract void RotateFlip(RotateFlipType type);
    public virtual void Dispose() { GC.SuppressFinalize(this); }
}

/// <summary>
/// Managed bitmap that stores its pixels in its native <see cref="PixelFormat"/> (byte layout identical to GDI+).
/// Thread-safety: none (same as GDI+). Dispose is a no-op apart from releasing the buffer reference.
/// </summary>
public sealed class Bitmap : Image
{
    /// <summary>Creates a Format32bppArgb bitmap, fully transparent.</summary>
    public Bitmap(int width, int height) : this(width, height, PixelFormat.Format32bppArgb) { }

    /// <summary>Creates a zero-initialised bitmap of the given format. Indexed formats get a default palette
    /// (16 / 256 entries, black, alpha 255). Throws ArgumentException for width/height &lt;= 0 or Undefined.</summary>
    public Bitmap(int width, int height, PixelFormat format) => throw new NotImplementedException();

    /// <summary>Copy of <paramref name="original"/> converted to Format32bppArgb (like GDI+ new Bitmap(Image)).</summary>
    public Bitmap(Image original) => throw new NotImplementedException();

    /// <summary>Copy of <paramref name="original"/> scaled (nearest neighbour) to width x height, Format32bppArgb.</summary>
    public Bitmap(Image original, int width, int height) => throw new NotImplementedException();
    public Bitmap(Image original, Size size) : this(original, size.Width, size.Height) { }

    /// <summary>Decode an image file (see <see cref="Image.FromFile"/>).</summary>
    public Bitmap(string filename) => throw new NotImplementedException();
    /// <summary>Decode an image stream (see <see cref="Image.FromStream"/>).</summary>
    public Bitmap(Stream stream) => throw new NotImplementedException();

    /// <summary>Decode encoded image bytes (PNG/BMP/GIF/JPG/TGA) into a new Format32bppArgb bitmap.</summary>
    public static Bitmap Decode(byte[] encoded) => throw new NotImplementedException();

    public override int Width => throw new NotImplementedException();
    public override int Height => throw new NotImplementedException();
    public override PixelFormat PixelFormat => throw new NotImplementedException();

    /// <summary>GDI+ semantics: getter returns a copy; setter copies the entries in. For non-indexed
    /// formats the getter returns an empty palette and the setter is ignored.</summary>
    public ColorPalette Palette { get => throw new NotImplementedException(); set => throw new NotImplementedException(); }

    /// <summary>
    /// Lock a rectangle of the bitmap for raw access. If <paramref name="format"/> equals the native format, Scan0
    /// points directly into the (pinned) native buffer at the rectangle origin and Stride is the native stride.
    /// Otherwise a temporary buffer in the requested format is filled (unless WriteOnly) and, on UnlockBits,
    /// converted back into the native buffer (unless ReadOnly). Converting to an indexed format that differs from
    /// the native one throws NotSupportedException. Only one lock may be active at a time (InvalidOperationException).
    /// </summary>
    public BitmapData LockBits(Rectangle rect, ImageLockMode flags, PixelFormat format) => throw new NotImplementedException();
    public void UnlockBits(BitmapData data) => throw new NotImplementedException();

    /// <summary>Indexed formats return the palette colour.</summary>
    public Color GetPixel(int x, int y) => throw new NotImplementedException();
    /// <summary>Indexed formats: choose the exact palette match, else the nearest palette entry.
    /// 16bpp formats: colours are truncated to 5 bits per channel; Argb1555 alpha bit = (A &gt;= 128).</summary>
    public void SetPixel(int x, int y, Color color) => throw new NotImplementedException();

    /// <summary>Indexed formats only: get/set the raw palette index.</summary>
    public int GetIndex(int x, int y) => throw new NotImplementedException();
    public void SetIndex(int x, int y, int index) => throw new NotImplementedException();

    /// <summary>Deep copy, same format and palette.</summary>
    public override object Clone() => throw new NotImplementedException();
    /// <summary>Deep copy of a sub rectangle converted to <paramref name="format"/>
    /// (indexed target only allowed if equal to source format).</summary>
    public Bitmap Clone(Rectangle rect, PixelFormat format) => throw new NotImplementedException();

    public void MakeTransparent(Color transparentColor) => throw new NotImplementedException();
    public override void RotateFlip(RotateFlipType type) => throw new NotImplementedException();

    /// <summary>No-op, for source compatibility.</summary>
    public void SetResolution(float xDpi, float yDpi) { }

    /// <summary>
    /// Fast export for UI layers: writes the whole image as 32-bit B,G,R,A (straight / un-premultiplied alpha)
    /// into <paramref name="destination"/> using <paramref name="destinationStride"/> bytes per row.
    /// Formats without alpha produce A=255. Argb1555: A = 255 or 0.
    /// 5-bit channels expand as (c &lt;&lt; 3) | (c &gt;&gt; 2).
    /// </summary>
    public void CopyToBgra32(Span<byte> destination, int destinationStride) => throw new NotImplementedException();
    /// <summary>Same as CopyToBgra32 but to an unmanaged pointer (e.g. Avalonia WriteableBitmap.Lock().Address).</summary>
    public void CopyToBgra32(IntPtr destination, int destinationStride) => throw new NotImplementedException();
    /// <summary>Convenience: returns tightly packed (stride = Width*4) BGRA bytes.</summary>
    public byte[] ToBgra32() => throw new NotImplementedException();
    /// <summary>Create a Format32bppArgb bitmap from tightly packed or strided BGRA (straight alpha) bytes.</summary>
    public static Bitmap FromBgra32(ReadOnlySpan<byte> bgra, int width, int height, int stride) => throw new NotImplementedException();

    /// <summary>
    /// Incremented every time pixels may have changed (UnlockBits of a writable lock, SetPixel, SetIndex, Palette set,
    /// any Graphics operation that targets this bitmap, MakeTransparent, RotateFlip). UI layers use this to
    /// decide whether a cached GPU/Avalonia bitmap must be refreshed.
    /// </summary>
    public int Version => throw new NotImplementedException();

    public override void Save(Stream stream, ImageFormat format) => throw new NotImplementedException();
    public override void Save(string filename) => throw new NotImplementedException();
    public override void Save(string filename, ImageFormat format) => throw new NotImplementedException();
    public override void Dispose() => throw new NotImplementedException();
}

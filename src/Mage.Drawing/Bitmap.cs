using System;
using System.Buffers;
using System.Drawing;
using System.IO;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Threading.Tasks;

namespace mage.Drawing;

// API CONTRACT - see Imaging.cs header. Public signatures are fixed; implementation lives in this file,
// PixelOps.cs (pixel plumbing), ImageCodec.cs / GifEncoder.cs (file formats).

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

    /// <summary>Decode PNG/BMP/GIF(first frame)/JPG/TGA. Result is Format32bppArgb, except palette PNGs (4bpp for bit depth <= 4, else 8bpp) and full-frame GIFs (8bpp), which stay indexed like in GDI+.</summary>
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
public sealed unsafe class Bitmap : Image
{
    // Pixel storage: ordinary managed array (so lots of short lived tile bitmaps stay cheap for the GC);
    // it is pinned only while a lock is active or while a native routine runs on it.
    private byte[] _data;
    private int _width, _height;
    private PixelFormat _format;
    private int _strideCur;
    private uint[] _pal;          // indexed formats only: full length (16 / 256) 0xAARRGGBB entries
    private bool _palOpaque = true;
    private int _version;
    private BitmapData _active;   // the single active lock

    /// <summary>Creates a Format32bppArgb bitmap, fully transparent.</summary>
    public Bitmap(int width, int height) : this(width, height, PixelFormat.Format32bppArgb) { }

    /// <summary>Creates a zero-initialised bitmap of the given format. Indexed formats get a default palette
    /// (16 / 256 entries, black, alpha 255). Throws ArgumentException for width/height &lt;= 0 or Undefined.</summary>
    public Bitmap(int width, int height, PixelFormat format)
    {
        if (width <= 0) throw new ArgumentException("Width must be positive.", nameof(width));
        if (height <= 0) throw new ArgumentException("Height must be positive.", nameof(height));
        int bpp = GetPixelFormatSize(format);
        if (bpp == 0) throw new ArgumentException("Unsupported pixel format.", nameof(format));
        long size = (long)PixelRows.StrideFor(width, format) * height;
        if (size > int.MaxValue / 2) throw new ArgumentException("Image dimensions are too large.");
        _width = width;
        _height = height;
        _format = format;
        _strideCur = PixelRows.StrideFor(width, format);
        _data = new byte[size];
        if (IsIndexed(format)) InitPalette();
    }

    /// <summary>Copy of <paramref name="original"/> converted to Format32bppArgb (like GDI+ new Bitmap(Image)).</summary>
    public Bitmap(Image original) : this(original, (original ?? throw new ArgumentNullException(nameof(original))).Width, original.Height) { }

    /// <summary>Copy of <paramref name="original"/> scaled (nearest neighbour) to width x height, Format32bppArgb.</summary>
    public Bitmap(Image original, int width, int height) : this(width, height, PixelFormat.Format32bppArgb)
    {
        if (original is not Bitmap src) throw new ArgumentNullException(nameof(original));
        if (width == src.Width && height == src.Height)
        {
            fixed (byte* d = _data) src.CopyToBgra32Core(d, _strideCur);
            return;
        }
        int sw = src.Width, sh = src.Height;
        uint[] sbuf = new uint[(long)sw * sh];
        fixed (uint* sp = sbuf) src.CopyToBgra32Core((byte*)sp, sw * 4);
        int[] xmap = new int[width];
        for (int x = 0; x < width; x++) xmap[x] = (int)(((long)(2 * x + 1) * sw) / (2L * width));
        fixed (byte* d0 = _data)
        {
            for (int y = 0; y < height; y++)
            {
                int sy = (int)(((long)(2 * y + 1) * sh) / (2L * height));
                uint* srow = (uint*)Unsafe.AsPointer(ref sbuf[(long)sy * sw]);
                uint* drow = (uint*)(d0 + (long)y * _strideCur);
                for (int x = 0; x < width; x++) drow[x] = srow[xmap[x]];
            }
        }
    }
    public Bitmap(Image original, Size size) : this(original, size.Width, size.Height) { }

    /// <summary>Decode an image file (see <see cref="Image.FromFile"/>).</summary>
    public Bitmap(string filename) : this(Decode(File.ReadAllBytes(filename)), true) { }
    /// <summary>Decode an image stream (see <see cref="Image.FromStream"/>).</summary>
    public Bitmap(Stream stream) : this(ReadAll(stream), true) { }

    /// <summary>Takes over the buffers of a freshly decoded bitmap.</summary>
    private Bitmap(Bitmap decoded, bool adopt)
    {
        _data = decoded._data; _width = decoded._width; _height = decoded._height; _format = decoded._format;
        _strideCur = decoded._strideCur; _pal = decoded._pal; _palOpaque = decoded._palOpaque;
    }

    private static Bitmap ReadAll(Stream stream)
    {
        if (stream == null) throw new ArgumentNullException(nameof(stream));
        using var ms = new MemoryStream();
        stream.CopyTo(ms);
        return Decode(ms.ToArray());
    }

    /// <summary>Decode encoded image bytes (PNG/BMP/GIF/JPG/TGA) into a new bitmap (Format32bppArgb, or indexed for palette PNG / GIF).</summary>
    public static Bitmap Decode(byte[] encoded) => ImageCodec.Decode(encoded);

    private void InitPalette()
    {
        _pal = new uint[_format == PixelFormat.Format4bppIndexed ? 16 : 256];
        Array.Fill(_pal, 0xFF000000u);
        _palOpaque = true;
    }

    // ------------------------------------------------------------------ basic properties / internals

    public override int Width => _width;
    public override int Height => _height;
    public override PixelFormat PixelFormat => _format;

    internal int Stride => _strideCur;
    internal byte[] Data => _data ?? throw new ObjectDisposedException(nameof(Bitmap));
    /// <summary>Palette as 0xAARRGGBB (null for non indexed formats).</summary>
    internal uint[] PaletteArgb => _pal;
    /// <summary>True when every palette entry (or the format itself) has alpha 255.</summary>
    internal bool IsOpaqueFormat => _pal == null ? (_format is not (PixelFormat.Format32bppArgb or PixelFormat.Format16bppArgb1555)) : _palOpaque;
    internal void Touch() => _version++;

    /// <summary>
    /// Incremented every time pixels may have changed (UnlockBits of a writable lock, SetPixel, SetIndex, Palette set,
    /// any Graphics operation that targets this bitmap, MakeTransparent, RotateFlip). UI layers use this to
    /// decide whether a cached GPU/Avalonia bitmap must be refreshed.
    /// </summary>
    public int Version => _version;

    /// <summary>GDI+ semantics: getter returns a copy; setter copies the entries in. For non-indexed
    /// formats the getter returns an empty palette and the setter is ignored.</summary>
    public ColorPalette Palette
    {
        get
        {
            if (_pal == null) return new ColorPalette(0);
            var p = new ColorPalette(_pal.Length);
            for (int i = 0; i < _pal.Length; i++) p.Entries[i] = Color.FromArgb(unchecked((int)_pal[i]));
            return p;
        }
        set
        {
            if (value == null) throw new ArgumentNullException(nameof(value));
            if (_pal == null) return;
            int n = Math.Min(value.Entries.Length, _pal.Length);
            bool opaque = true;
            for (int i = 0; i < n; i++) _pal[i] = unchecked((uint)value.Entries[i].ToArgb());
            for (int i = 0; i < _pal.Length; i++) if ((_pal[i] >> 24) != 255) { opaque = false; break; }
            _palOpaque = opaque;
            _version++;
        }
    }

    // ------------------------------------------------------------------ locking

    /// <summary>
    /// Lock a rectangle of the bitmap for raw access. If <paramref name="format"/> equals the native format, Scan0
    /// points directly into the (pinned) native buffer at the rectangle origin and Stride is the native stride.
    /// Otherwise a temporary buffer in the requested format is filled (unless WriteOnly) and, on UnlockBits,
    /// converted back into the native buffer (unless ReadOnly). Converting to an indexed format that differs from
    /// the native one throws NotSupportedException. Only one lock may be active at a time (InvalidOperationException).
    /// </summary>
    public BitmapData LockBits(Rectangle rect, ImageLockMode flags, PixelFormat format)
    {
        byte[] data = Data;
        if (_active != null) throw new InvalidOperationException("The bitmap is already locked.");
        if (rect.Width <= 0 || rect.Height <= 0 || rect.X < 0 || rect.Y < 0 || rect.Right > _width || rect.Bottom > _height)
            throw new ArgumentException("Lock rectangle is empty or outside of the bitmap.", nameof(rect));
        if (GetPixelFormatSize(format) == 0) throw new ArgumentException("Unsupported pixel format.", nameof(format));
        if ((flags & ImageLockMode.ReadWrite) == 0) throw new ArgumentException("Invalid lock mode.", nameof(flags));
        if (format != _format && IsIndexed(format)) throw new NotSupportedException("Cannot convert to indexed pixel format " + format + ".");

        var bd = new BitmapData { Width = rect.Width, Height = rect.Height, PixelFormat = format, Owner = this, Rect = rect, Mode = flags };
        bool direct = format == _format && (_format != PixelFormat.Format4bppIndexed || (rect.X & 1) == 0);
        if (direct)
        {
            bd.Handle = GCHandle.Alloc(data, GCHandleType.Pinned);
            long off = (long)rect.Y * _strideCur + (long)rect.X * GetPixelFormatSize(_format) / 8;
            bd.Stride = _strideCur;
            bd.Scan0 = bd.Handle.AddrOfPinnedObject() + (nint)off;
            bd.Direct = true;
        }
        else
        {
            int stride = PixelRows.StrideFor(rect.Width, format);
            bd.Temp = new byte[(long)stride * rect.Height];
            bd.Handle = GCHandle.Alloc(bd.Temp, GCHandleType.Pinned);
            bd.Stride = stride;
            bd.Scan0 = bd.Handle.AddrOfPinnedObject();
            if ((flags & ImageLockMode.ReadOnly) != 0)
            {
                fixed (byte* s = data)
                fixed (uint* pal = _pal)
                    ConvertPixels(s, _strideCur, _format, rect.X, rect.Y, pal, (byte*)bd.Scan0, stride, format, 0, 0, rect.Width, rect.Height);
            }
        }
        _active = bd;
        return bd;
    }

    public void UnlockBits(BitmapData data)
    {
        if (data == null) throw new ArgumentNullException(nameof(data));
        if (_active == null || !ReferenceEquals(_active, data)) throw new ArgumentException("The BitmapData is not locked on this bitmap.", nameof(data));
        _active = null;
        try
        {
            if (!data.Direct && (data.Mode & ImageLockMode.WriteOnly) != 0 && _data != null)
            {
                fixed (byte* d = _data)
                    ConvertPixels((byte*)data.Scan0, data.Stride, data.PixelFormat, 0, 0, null, d, _strideCur, _format, data.Rect.X, data.Rect.Y, data.Rect.Width, data.Rect.Height);
            }
        }
        finally
        {
            if (data.Handle.IsAllocated) data.Handle.Free();
            data.Scan0 = IntPtr.Zero;
            data.Temp = null;
            if ((data.Mode & ImageLockMode.WriteOnly) != 0) _version++;
        }
    }

    /// <summary>Copy / convert a w x h pixel block between two raw buffers. Equal formats copy raw data (indices for
    /// indexed formats); otherwise pixels are converted through 0xAARRGGBB; indexed destinations other than the
    /// source format are rejected.</summary>
    private static void ConvertPixels(byte* src, int srcStride, PixelFormat sf, int sx, int sy, uint* spal,
                                      byte* dst, int dstStride, PixelFormat df, int dx, int dy, int w, int h)
    {
        if (sf == df)
        {
            if (IsIndexed(sf))
            {
                for (int y = 0; y < h; y++)
                    PixelRows.CopyIndexed(sf, src + (long)(sy + y) * srcStride, sx, dst + (long)(dy + y) * dstStride, dx, w);
            }
            else
            {
                int bytes = w * (GetPixelFormatSize(sf) / 8);
                int bpp = GetPixelFormatSize(sf) / 8;
                for (int y = 0; y < h; y++)
                    Buffer.MemoryCopy(src + (long)(sy + y) * srcStride + (long)sx * bpp, dst + (long)(dy + y) * dstStride + (long)dx * bpp, bytes, bytes);
            }
            return;
        }
        if (IsIndexed(df)) throw new NotSupportedException("Cannot convert to indexed pixel format " + df + ".");
        uint[] rented = w > 512 ? ArrayPool<uint>.Shared.Rent(w) : null;
        try
        {
            uint* tmp = stackalloc uint[rented == null ? w : 1];
            fixed (uint* rp = rented)
            {
                uint* row = rented == null ? tmp : rp;
                for (int y = 0; y < h; y++)
                {
                    PixelRows.ReadRow(sf, src + (long)(sy + y) * srcStride, sx, w, row, spal);
                    PixelRows.WriteRow(df, row, w, dst + (long)(dy + y) * dstStride, dx);
                }
            }
        }
        finally { if (rented != null) ArrayPool<uint>.Shared.Return(rented); }
    }

    // ------------------------------------------------------------------ pixel access

    private void CheckXY(int x, int y)
    {
        if ((uint)x >= (uint)_width) throw new ArgumentOutOfRangeException(nameof(x));
        if ((uint)y >= (uint)_height) throw new ArgumentOutOfRangeException(nameof(y));
    }

    /// <summary>Indexed formats return the palette colour.</summary>
    public Color GetPixel(int x, int y)
    {
        CheckXY(x, y);
        uint c;
        fixed (byte* d = Data)
        fixed (uint* pal = _pal)
            PixelRows.ReadRow(_format, d + (long)y * _strideCur, x, 1, &c, pal);
        return Color.FromArgb(unchecked((int)c));
    }

    /// <summary>Indexed formats: choose the exact palette match, else the nearest palette entry.
    /// 16bpp formats: colours are truncated to 5 bits per channel; Argb1555 alpha bit = (A &gt;= 128).</summary>
    public void SetPixel(int x, int y, Color color)
    {
        CheckXY(x, y);
        uint c = unchecked((uint)color.ToArgb());
        fixed (byte* d = Data)
        {
            byte* row = d + (long)y * _strideCur;
            if (_pal != null) PixelRows.SetIndex(_format, row, x, NearestPaletteIndex(c));
            else PixelRows.WriteRow(_format, &c, 1, row, x);
        }
        _version++;
    }

    private int NearestPaletteIndex(uint c)
    {
        uint[] pal = _pal;
        int best = 0; long bestD = long.MaxValue;
        for (int i = 0; i < pal.Length; i++)
        {
            uint p = pal[i];
            if (p == c) return i;
            long da = (long)(p >> 24) - (c >> 24), dr = (long)((p >> 16) & 0xFF) - ((c >> 16) & 0xFF),
                 dg = (long)((p >> 8) & 0xFF) - ((c >> 8) & 0xFF), db = (long)(p & 0xFF) - (c & 0xFF);
            long dist = da * da + dr * dr + dg * dg + db * db;
            if (dist < bestD) { bestD = dist; best = i; }
        }
        return best;
    }

    /// <summary>Indexed formats only: get/set the raw palette index.</summary>
    public int GetIndex(int x, int y)
    {
        CheckXY(x, y);
        if (_pal == null) throw new InvalidOperationException("GetIndex requires an indexed pixel format.");
        fixed (byte* d = Data) return PixelRows.GetIndex(_format, d + (long)y * _strideCur, x);
    }

    public void SetIndex(int x, int y, int index)
    {
        CheckXY(x, y);
        if (_pal == null) throw new InvalidOperationException("SetIndex requires an indexed pixel format.");
        if ((uint)index >= (uint)_pal.Length) throw new ArgumentOutOfRangeException(nameof(index));
        fixed (byte* d = Data) PixelRows.SetIndex(_format, d + (long)y * _strideCur, x, index);
        _version++;
    }

    // ------------------------------------------------------------------ cloning / transforms

    /// <summary>Deep copy, same format and palette.</summary>
    public override object Clone() => Clone(new Rectangle(0, 0, _width, _height), _format);

    /// <summary>Deep copy of a sub rectangle converted to <paramref name="format"/>
    /// (indexed target only allowed if equal to source format).</summary>
    public Bitmap Clone(Rectangle rect, PixelFormat format)
    {
        byte[] data = Data;
        if (rect.Width <= 0 || rect.Height <= 0 || rect.X < 0 || rect.Y < 0 || rect.Right > _width || rect.Bottom > _height)
            throw new ArgumentException("Clone rectangle is empty or outside of the bitmap.", nameof(rect));
        if (format != _format && IsIndexed(format)) throw new NotSupportedException("Cannot convert to indexed pixel format " + format + ".");
        var copy = new Bitmap(rect.Width, rect.Height, format);
        if (_pal != null && format == _format) { Array.Copy(_pal, copy._pal, _pal.Length); copy._palOpaque = _palOpaque; }
        fixed (byte* s = data)
        fixed (byte* d = copy._data)
        fixed (uint* pal = _pal)
            ConvertPixels(s, _strideCur, _format, rect.X, rect.Y, pal, d, copy._strideCur, format, 0, 0, rect.Width, rect.Height);
        return copy;
    }

    /// <summary>
    /// Like GDI+ (which redraws the image through a colour key into a new 32bppArgb bitmap) the bitmap is converted in
    /// place to Format32bppArgb; every pixel whose RGB equals the RGB of <paramref name="transparentColor"/> (alpha
    /// is ignored) becomes fully transparent (0,0,0,0), all others keep their colour. Throws while the bitmap is locked.
    /// </summary>
    public void MakeTransparent(Color transparentColor)
    {
        byte[] data = Data;
        if (_active != null) throw new InvalidOperationException("The bitmap is locked.");
        uint key = unchecked((uint)transparentColor.ToArgb()) & 0x00FFFFFFu;
        if (_format != PixelFormat.Format32bppArgb)
        {
            int stride = _width * 4;
            var nd = new byte[(long)stride * _height];
            fixed (byte* d = nd) CopyToBgra32Core(d, stride);
            _data = nd;
            _strideCur = stride;
            _format = PixelFormat.Format32bppArgb;
            _pal = null;
            _palOpaque = true;
            data = nd;
        }
        fixed (byte* p = data)
        {
            for (int y = 0; y < _height; y++)
            {
                uint* row = (uint*)(p + (long)y * _strideCur);
                for (int x = 0; x < _width; x++)
                    if ((row[x] & 0x00FFFFFFu) == key) row[x] = 0;
            }
        }
        _version++;
    }

    public override void RotateFlip(RotateFlipType type)
    {
        byte[] data = Data;
        if (_active != null) throw new InvalidOperationException("The bitmap is locked.");
        int t = (int)type;
        if (t < 0 || t > 7) throw new ArgumentException("Invalid RotateFlipType.", nameof(type));
        int rot = t & 3;
        bool flipX = (t & 4) != 0;
        if (rot == 0 && !flipX) { _version++; return; }
        int w = _width, h = _height;
        bool swap = (rot & 1) != 0;
        int nw = swap ? h : w, nh = swap ? w : h;
        int nstride = PixelRows.StrideFor(nw, _format);
        var nd = new byte[(long)nstride * nh];
        int bits = GetPixelFormatSize(_format);
        int bpp = bits / 8;
        fixed (byte* s = data)
        fixed (byte* d = nd)
        {
            for (int y = 0; y < nh; y++)
            {
                byte* drow = d + (long)y * nstride;
                for (int x = 0; x < nw; x++)
                {
                    int fx = flipX ? nw - 1 - x : x;
                    int sx, sy;
                    switch (rot)
                    {
                        case 0: sx = fx; sy = y; break;
                        case 1: sx = y; sy = h - 1 - fx; break;
                        case 2: sx = w - 1 - fx; sy = h - 1 - y; break;
                        default: sx = w - 1 - y; sy = fx; break;
                    }
                    byte* srow = s + (long)sy * _strideCur;
                    switch (bits)
                    {
                        case 4: PixelRows.SetIndex(_format, drow, x, PixelRows.GetIndex(_format, srow, sx)); break;
                        case 8: drow[x] = srow[sx]; break;
                        case 16: ((ushort*)drow)[x] = ((ushort*)srow)[sx]; break;
                        case 24: drow[x * 3] = srow[sx * 3]; drow[x * 3 + 1] = srow[sx * 3 + 1]; drow[x * 3 + 2] = srow[sx * 3 + 2]; break;
                        default: ((uint*)drow)[x] = ((uint*)srow)[sx]; break;
                    }
                }
            }
        }
        _data = nd;
        _width = nw;
        _height = nh;
        _strideCur = nstride;
        _version++;
    }

    /// <summary>No-op, for source compatibility.</summary>
    public void SetResolution(float xDpi, float yDpi) { }

    // ------------------------------------------------------------------ BGRA export / import

    /// <summary>
    /// Fast export for UI layers: writes the whole image as 32-bit B,G,R,A (straight / un-premultiplied alpha)
    /// into <paramref name="destination"/> using <paramref name="destinationStride"/> bytes per row.
    /// Formats without alpha produce A=255. Argb1555: A = 255 or 0.
    /// 5-bit channels expand as (c &lt;&lt; 3) | (c &gt;&gt; 2).
    /// </summary>
    public void CopyToBgra32(Span<byte> destination, int destinationStride)
    {
        if (destinationStride < _width * 4) throw new ArgumentException("Stride too small.", nameof(destinationStride));
        long needed = (long)destinationStride * (_height - 1) + (long)_width * 4;
        if (destination.Length < needed) throw new ArgumentException("Destination buffer too small.", nameof(destination));
        fixed (byte* d = destination) CopyToBgra32Core(d, destinationStride);
    }

    /// <summary>Same as CopyToBgra32 but to an unmanaged pointer (e.g. Avalonia WriteableBitmap.Lock().Address).</summary>
    public void CopyToBgra32(IntPtr destination, int destinationStride)
    {
        if (destination == IntPtr.Zero) throw new ArgumentNullException(nameof(destination));
        if (destinationStride < _width * 4) throw new ArgumentException("Stride too small.", nameof(destinationStride));
        CopyToBgra32Core((byte*)destination, destinationStride);
    }

    /// <summary>Convenience: returns tightly packed (stride = Width*4) BGRA bytes.</summary>
    public byte[] ToBgra32()
    {
        var result = new byte[(long)_width * _height * 4];
        fixed (byte* d = result) CopyToBgra32Core(d, _width * 4);
        return result;
    }

    internal void CopyToBgra32Core(byte* dst, int dstStride)
    {
        int w = _width, h = _height, stride = _strideCur;
        PixelFormat f = _format;
        fixed (byte* src = Data)
        fixed (uint* pal = _pal)
        {
            // Big images: split rows over the thread pool (each row is independent).
            if ((long)w * h >= 1 << 20)
            {
                byte* s0 = src, d0 = dst; uint* p0 = pal;
                nint sp = (nint)s0, dp = (nint)d0, pp = (nint)p0;
                Parallel.For(0, h, y =>
                    PixelRows.ReadRow(f, (byte*)sp + (long)y * stride, 0, w, (uint*)((byte*)dp + (long)y * dstStride), (uint*)pp));
                return;
            }
            for (int y = 0; y < h; y++)
                PixelRows.ReadRow(f, src + (long)y * stride, 0, w, (uint*)(dst + (long)y * dstStride), pal);
        }
    }

    /// <summary>Create a Format32bppArgb bitmap from tightly packed or strided BGRA (straight alpha) bytes.</summary>
    public static Bitmap FromBgra32(ReadOnlySpan<byte> bgra, int width, int height, int stride)
    {
        if (width <= 0 || height <= 0) throw new ArgumentException("Invalid size.");
        if (stride < width * 4) throw new ArgumentException("Stride too small.", nameof(stride));
        if (bgra.Length < (long)stride * (height - 1) + (long)width * 4) throw new ArgumentException("Source buffer too small.", nameof(bgra));
        var bmp = new Bitmap(width, height, PixelFormat.Format32bppArgb);
        for (int y = 0; y < height; y++)
            bgra.Slice(y * stride, width * 4).CopyTo(new Span<byte>(bmp._data, y * bmp._strideCur, width * 4));
        return bmp;
    }

    // ------------------------------------------------------------------ saving

    public override void Save(Stream stream, ImageFormat format)
    {
        if (stream == null) throw new ArgumentNullException(nameof(stream));
        if (format == null) throw new ArgumentNullException(nameof(format));
        ImageCodec.Encode(this, stream, format);
    }

    public override void Save(string filename) => Save(filename, ImageCodec.FormatFromExtension(filename));

    public override void Save(string filename, ImageFormat format)
    {
        if (filename == null) throw new ArgumentNullException(nameof(filename));
        using var ms = new MemoryStream();
        Save(ms, format);
        File.WriteAllBytes(filename, ms.ToArray());
    }

    public override void Dispose()
    {
        if (_active != null) { if (_active.Handle.IsAllocated) _active.Handle.Free(); _active = null; }
        _data = null;
        base.Dispose();
    }
}

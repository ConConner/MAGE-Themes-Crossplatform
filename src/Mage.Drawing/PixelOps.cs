using System;
using System.Runtime.CompilerServices;

namespace mage.Drawing;

// Internal pixel plumbing shared by Bitmap (conversion / export) and Graphics (rasteriser).
// All colour values passed around internally are straight (un-premultiplied) 0xAARRGGBB uints,
// which is byte-identical to the BGRA byte order of Format32bppArgb on little-endian machines.

/// <summary>Per-format single pixel load/store used as a generic argument so the JIT specialises hot loops.</summary>
internal unsafe interface IPixelOps
{
    static abstract int BytesPerPixel { get; }
    static abstract uint Load(byte* p);
    static abstract void Store(byte* p, uint argb);
}

internal unsafe struct OpsArgb32 : IPixelOps
{
    public static int BytesPerPixel => 4;
    [MethodImpl(MethodImplOptions.AggressiveInlining)] public static uint Load(byte* p) => *(uint*)p;
    [MethodImpl(MethodImplOptions.AggressiveInlining)] public static void Store(byte* p, uint argb) => *(uint*)p = argb;
}

internal unsafe struct OpsRgb32 : IPixelOps
{
    public static int BytesPerPixel => 4;
    [MethodImpl(MethodImplOptions.AggressiveInlining)] public static uint Load(byte* p) => *(uint*)p | 0xFF000000u;
    [MethodImpl(MethodImplOptions.AggressiveInlining)] public static void Store(byte* p, uint argb) => *(uint*)p = argb | 0xFF000000u;
}

internal unsafe struct OpsRgb24 : IPixelOps
{
    public static int BytesPerPixel => 3;
    [MethodImpl(MethodImplOptions.AggressiveInlining)] public static uint Load(byte* p) => 0xFF000000u | ((uint)p[2] << 16) | ((uint)p[1] << 8) | p[0];
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static void Store(byte* p, uint argb) { p[0] = (byte)argb; p[1] = (byte)(argb >> 8); p[2] = (byte)(argb >> 16); }
}

internal unsafe struct OpsRgb555 : IPixelOps
{
    public static int BytesPerPixel => 2;
    [MethodImpl(MethodImplOptions.AggressiveInlining)] public static uint Load(byte* p) => PixelRows.Expand555(*(ushort*)p) | 0xFF000000u;
    [MethodImpl(MethodImplOptions.AggressiveInlining)] public static void Store(byte* p, uint argb) => *(ushort*)p = PixelRows.Compress555(argb);
}

internal unsafe struct OpsArgb1555 : IPixelOps
{
    public static int BytesPerPixel => 2;
    [MethodImpl(MethodImplOptions.AggressiveInlining)] public static uint Load(byte* p) { ushort v = *(ushort*)p; return PixelRows.Expand555(v) | (uint)((short)v >> 15) & 0xFF000000u; }
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static void Store(byte* p, uint argb) => *(ushort*)p = (ushort)(PixelRows.Compress555(argb) | ((argb >> 24) >= 128 ? 0x8000 : 0));
}

internal static unsafe class PixelRows
{
    /// <summary>Expand 0RRRRRGGGGGBBBBB (bit 15 ignored) to 0x00RRGGBB with (c &lt;&lt; 3) | (c &gt;&gt; 2) per channel.
    /// Equivalent to a 32 entry lookup table, but branch/memory free and trivially vectorisable by the JIT.</summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static uint Expand555(uint v)
    {
        uint x = ((v & 0x7C00u) << 9) | ((v & 0x03E0u) << 6) | ((v & 0x001Fu) << 3);
        return x | ((x >> 5) & 0x070707u);
    }

    /// <summary>0xAARRGGBB -> 0RRRRRGGGGGBBBBB (truncating to 5 bits per channel).</summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static ushort Compress555(uint argb) => (ushort)(((argb >> 9) & 0x7C00u) | ((argb >> 6) & 0x03E0u) | ((argb >> 3) & 0x001Fu));

    public static int BitsPerPixel(PixelFormat f) => Image.GetPixelFormatSize(f);

    public static int StrideFor(int width, PixelFormat f) => (int)(((long)width * BitsPerPixel(f) + 31) / 32 * 4);

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static uint Div255(uint x) { x += 128; return (x + (x >> 8)) >> 8; }

    /// <summary>Straight alpha "source over" of s onto d (both 0xAARRGGBB).</summary>
    public static uint Blend(uint s, uint d)
    {
        uint sa = s >> 24;
        if (sa == 255) return s;
        if (sa == 0) return d;
        uint da = d >> 24;
        if (da == 255)
        {
            uint ia = 255 - sa;
            uint r = Div255(((s >> 16) & 0xFF) * sa + ((d >> 16) & 0xFF) * ia);
            uint g = Div255(((s >> 8) & 0xFF) * sa + ((d >> 8) & 0xFF) * ia);
            uint b = Div255((s & 0xFF) * sa + (d & 0xFF) * ia);
            return 0xFF000000u | (r << 16) | (g << 8) | b;
        }
        if (da == 0) return s;
        uint ws = sa * 255, wd = da * (255 - sa), sum = ws + wd;
        uint oa = (sum + 127) / 255;
        uint or = (((s >> 16) & 0xFF) * ws + ((d >> 16) & 0xFF) * wd + sum / 2) / sum;
        uint og = (((s >> 8) & 0xFF) * ws + ((d >> 8) & 0xFF) * wd + sum / 2) / sum;
        uint ob = ((s & 0xFF) * ws + (d & 0xFF) * wd + sum / 2) / sum;
        return (oa << 24) | (or << 16) | (og << 8) | ob;
    }

    // ---------------------------------------------------------------- row readers / writers

    /// <summary>Expand <paramref name="count"/> pixels starting at pixel <paramref name="startPx"/> of the row at
    /// <paramref name="src"/> into 0xAARRGGBB values. <paramref name="pal"/> is required for indexed formats.</summary>
    public static void ReadRow(PixelFormat f, byte* src, int startPx, int count, uint* dst, uint* pal)
    {
        switch (f)
        {
            case PixelFormat.Format32bppArgb:
                Buffer.MemoryCopy(src + (long)startPx * 4, dst, (long)count * 4, (long)count * 4);
                break;
            case PixelFormat.Format32bppRgb:
                {
                    uint* s = (uint*)(src + (long)startPx * 4);
                    for (int i = 0; i < count; i++) dst[i] = s[i] | 0xFF000000u;
                    break;
                }
            case PixelFormat.Format24bppRgb:
                {
                    byte* s = src + (long)startPx * 3;
                    for (int i = 0; i < count; i++, s += 3)
                        dst[i] = 0xFF000000u | ((uint)s[2] << 16) | ((uint)s[1] << 8) | s[0];
                    break;
                }
            case PixelFormat.Format16bppRgb555:
                {
                    ushort* s = (ushort*)(src + (long)startPx * 2);
                    for (int i = 0; i < count; i++) dst[i] = Expand555(s[i]) | 0xFF000000u;
                    break;
                }
            case PixelFormat.Format16bppArgb1555:
                {
                    ushort* s = (ushort*)(src + (long)startPx * 2);
                    for (int i = 0; i < count; i++)
                    {
                        uint v = s[i];
                        dst[i] = Expand555(v) | (uint)((int)(v << 16) >> 31) & 0xFF000000u;
                    }
                    break;
                }
            case PixelFormat.Format8bppIndexed:
                {
                    byte* s = src + startPx;
                    for (int i = 0; i < count; i++) dst[i] = pal[s[i]];
                    break;
                }
            case PixelFormat.Format4bppIndexed:
                {
                    byte* s = src + (startPx >> 1);
                    int i = 0;
                    if ((startPx & 1) != 0 && count > 0) { dst[i++] = pal[*s++ & 15]; }
                    for (; i + 1 < count; i += 2)
                    {
                        uint b = *s++;
                        dst[i] = pal[b >> 4];
                        dst[i + 1] = pal[b & 15];
                    }
                    if (i < count) dst[i] = pal[*s >> 4];
                    break;
                }
            default:
                throw new NotSupportedException("Unsupported pixel format " + f);
        }
    }

    /// <summary>Store 0xAARRGGBB values into a non indexed row starting at pixel <paramref name="startPx"/>.</summary>
    public static void WriteRow(PixelFormat f, uint* src, int count, byte* dst, int startPx)
    {
        switch (f)
        {
            case PixelFormat.Format32bppArgb:
                Buffer.MemoryCopy(src, dst + (long)startPx * 4, (long)count * 4, (long)count * 4);
                break;
            case PixelFormat.Format32bppRgb:
                {
                    uint* d = (uint*)(dst + (long)startPx * 4);
                    for (int i = 0; i < count; i++) d[i] = src[i] | 0xFF000000u;
                    break;
                }
            case PixelFormat.Format24bppRgb:
                {
                    byte* d = dst + (long)startPx * 3;
                    for (int i = 0; i < count; i++, d += 3)
                    {
                        uint v = src[i];
                        d[0] = (byte)v; d[1] = (byte)(v >> 8); d[2] = (byte)(v >> 16);
                    }
                    break;
                }
            case PixelFormat.Format16bppRgb555:
                {
                    ushort* d = (ushort*)(dst + (long)startPx * 2);
                    for (int i = 0; i < count; i++) d[i] = Compress555(src[i]);
                    break;
                }
            case PixelFormat.Format16bppArgb1555:
                {
                    ushort* d = (ushort*)(dst + (long)startPx * 2);
                    for (int i = 0; i < count; i++)
                    {
                        uint v = src[i];
                        d[i] = (ushort)(Compress555(v) | ((v >> 24) >= 128 ? 0x8000 : 0));
                    }
                    break;
                }
            default:
                throw new NotSupportedException("Cannot convert to pixel format " + f);
        }
    }

    // ---------------------------------------------------------------- indexed helpers

    public static int GetIndex(PixelFormat f, byte* row, int x)
        => f == PixelFormat.Format8bppIndexed ? row[x] : ((x & 1) == 0 ? row[x >> 1] >> 4 : row[x >> 1] & 15);

    public static void SetIndex(PixelFormat f, byte* row, int x, int idx)
    {
        if (f == PixelFormat.Format8bppIndexed) { row[x] = (byte)idx; return; }
        byte b = row[x >> 1];
        row[x >> 1] = (x & 1) == 0 ? (byte)((b & 0x0F) | (idx << 4)) : (byte)((b & 0xF0) | (idx & 15));
    }

    /// <summary>Copy <paramref name="count"/> raw palette indices (same indexed format on both sides).</summary>
    public static void CopyIndexed(PixelFormat f, byte* srcRow, int srcPx, byte* dstRow, int dstPx, int count)
    {
        if (f == PixelFormat.Format8bppIndexed)
        {
            Buffer.MemoryCopy(srcRow + srcPx, dstRow + dstPx, count, count);
            return;
        }
        if (((srcPx | dstPx) & 1) == 0)
        {
            int bytes = count >> 1;
            Buffer.MemoryCopy(srcRow + (srcPx >> 1), dstRow + (dstPx >> 1), bytes, bytes);
            if ((count & 1) != 0) SetIndex(f, dstRow, dstPx + count - 1, GetIndex(f, srcRow, srcPx + count - 1));
            return;
        }
        for (int i = 0; i < count; i++) SetIndex(f, dstRow, dstPx + i, GetIndex(f, srcRow, srcPx + i));
    }

    // ---------------------------------------------------------------- generic span operations

    /// <summary>Store a row of colours (no blending) into a row of T pixels.</summary>
    public static void StoreRow<T>(byte* dst, uint* src, int count) where T : unmanaged, IPixelOps
    {
        int bpp = T.BytesPerPixel;
        for (int i = 0; i < count; i++, dst += bpp) T.Store(dst, src[i]);
    }

    /// <summary>Source-over blend a row of colours onto a row of T pixels.</summary>
    public static void BlendRow<T>(byte* dst, uint* src, int count) where T : unmanaged, IPixelOps
    {
        int bpp = T.BytesPerPixel;
        for (int i = 0; i < count; i++, dst += bpp)
        {
            uint s = src[i];
            uint a = s >> 24;
            if (a == 255) T.Store(dst, s);
            else if (a != 0) T.Store(dst, Blend(s, T.Load(dst)));
        }
    }

    /// <summary>Fill a row of T pixels with one colour (blend = source-over, otherwise plain store).</summary>
    public static void FillRow<T>(byte* dst, int count, uint argb, bool blend) where T : unmanaged, IPixelOps
    {
        if (count <= 0) return;
        int bpp = T.BytesPerPixel;
        if (blend)
        {
            uint a = argb >> 24;
            if (a == 0) return;
            if (a != 255)
            {
                for (int i = 0; i < count; i++, dst += bpp) T.Store(dst, Blend(argb, T.Load(dst)));
                return;
            }
        }
        switch (bpp)
        {
            case 4:
                {
                    uint v; T.Store((byte*)&v, argb);
                    new Span<uint>(dst, count).Fill(v);
                    break;
                }
            case 2:
                {
                    ushort v; T.Store((byte*)&v, argb);
                    new Span<ushort>(dst, count).Fill(v);
                    break;
                }
            default:
                for (int i = 0; i < count; i++, dst += bpp) T.Store(dst, argb);
                break;
        }
    }

    public static void FillRowAny(PixelFormat f, byte* dst, int count, uint argb, bool blend)
    {
        switch (f)
        {
            case PixelFormat.Format32bppArgb: FillRow<OpsArgb32>(dst, count, argb, blend); break;
            case PixelFormat.Format32bppRgb: FillRow<OpsRgb32>(dst, count, argb, blend); break;
            case PixelFormat.Format24bppRgb: FillRow<OpsRgb24>(dst, count, argb, blend); break;
            case PixelFormat.Format16bppRgb555: FillRow<OpsRgb555>(dst, count, argb, blend); break;
            case PixelFormat.Format16bppArgb1555: FillRow<OpsArgb1555>(dst, count, argb, blend); break;
            default: throw new InvalidOperationException("Indexed target");
        }
    }

    public static void StoreRowAny(PixelFormat f, byte* dst, uint* src, int count, bool blend)
    {
        if (blend)
        {
            switch (f)
            {
                case PixelFormat.Format32bppArgb: BlendRow<OpsArgb32>(dst, src, count); break;
                case PixelFormat.Format32bppRgb: BlendRow<OpsRgb32>(dst, src, count); break;
                case PixelFormat.Format24bppRgb: BlendRow<OpsRgb24>(dst, src, count); break;
                case PixelFormat.Format16bppRgb555: BlendRow<OpsRgb555>(dst, src, count); break;
                case PixelFormat.Format16bppArgb1555: BlendRow<OpsArgb1555>(dst, src, count); break;
                default: throw new InvalidOperationException("Indexed target");
            }
        }
        else
        {
            switch (f)
            {
                case PixelFormat.Format32bppArgb: StoreRow<OpsArgb32>(dst, src, count); break;
                case PixelFormat.Format32bppRgb: StoreRow<OpsRgb32>(dst, src, count); break;
                case PixelFormat.Format24bppRgb: StoreRow<OpsRgb24>(dst, src, count); break;
                case PixelFormat.Format16bppRgb555: StoreRow<OpsRgb555>(dst, src, count); break;
                case PixelFormat.Format16bppArgb1555: StoreRow<OpsArgb1555>(dst, src, count); break;
                default: throw new InvalidOperationException("Indexed target");
            }
        }
    }

    public static void PutPixelAny(PixelFormat f, byte* p, uint argb, bool blend)
    {
        switch (f)
        {
            case PixelFormat.Format32bppArgb: Put<OpsArgb32>(p, argb, blend); break;
            case PixelFormat.Format32bppRgb: Put<OpsRgb32>(p, argb, blend); break;
            case PixelFormat.Format24bppRgb: Put<OpsRgb24>(p, argb, blend); break;
            case PixelFormat.Format16bppRgb555: Put<OpsRgb555>(p, argb, blend); break;
            case PixelFormat.Format16bppArgb1555: Put<OpsArgb1555>(p, argb, blend); break;
            default: throw new InvalidOperationException("Indexed target");
        }
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static void Put<T>(byte* p, uint argb, bool blend) where T : unmanaged, IPixelOps
    {
        if (!blend) { T.Store(p, argb); return; }
        uint a = argb >> 24;
        if (a == 255) T.Store(p, argb);
        else if (a != 0) T.Store(p, Blend(argb, T.Load(p)));
    }
}

using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.IO.Compression;
using mage.Drawing;
using Xunit;

namespace Mage.Drawing.Tests;

/// <summary>GDI+ behaviour: indexed bitmaps are saved as palette PNGs and palette PNG / GIF decode to indexed bitmaps.</summary>
public class IndexedCodecTests
{
    // ---------------------------------------------------------------- independent test PNG writer

    private static uint Crc(byte[] type, byte[] data)
    {
        uint c = 0xFFFFFFFF;
        foreach (var arr in new[] { type, data })
            foreach (byte b in arr)
            {
                c ^= b;
                for (int k = 0; k < 8; k++) c = (c & 1) != 0 ? 0xEDB88320 ^ (c >> 1) : c >> 1;
            }
        return ~c;
    }

    private static void Chunk(Stream s, string type, byte[] data)
    {
        void BE(uint v) { s.WriteByte((byte)(v >> 24)); s.WriteByte((byte)(v >> 16)); s.WriteByte((byte)(v >> 8)); s.WriteByte((byte)v); }
        var t = System.Text.Encoding.ASCII.GetBytes(type);
        BE((uint)data.Length); s.Write(t); s.Write(data); BE(Crc(t, data));
    }

    /// <summary>Palette PNG with the given indices (row major, w*h), bit depth, per-row filter type (cycled) and optional interlace flag.</summary>
    private static byte[] MakePng(int w, int h, int bitDepth, int[] idx, Color[] pal, int[] filters, bool tRns = true, int interlace = 0, int idatSplit = 0)
    {
        int rowBytes = (w * bitDepth + 7) / 8;
        var rows = new byte[h][];
        for (int y = 0; y < h; y++)
        {
            rows[y] = new byte[rowBytes];
            for (int x = 0; x < w; x++)
            {
                int bit = x * bitDepth;
                rows[y][bit >> 3] |= (byte)(idx[y * w + x] << (8 - bitDepth - (bit & 7)));
            }
        }
        var raw = new List<byte>();
        for (int y = 0; y < h; y++)
        {
            int f = filters[y % filters.Length];
            raw.Add((byte)f);
            for (int x = 0; x < rowBytes; x++)
            {
                int a = x > 0 ? rows[y][x - 1] : 0, b = y > 0 ? rows[y - 1][x] : 0, c = x > 0 && y > 0 ? rows[y - 1][x - 1] : 0;
                int pred;
                switch (f)
                {
                    case 0: pred = 0; break;
                    case 1: pred = a; break;
                    case 2: pred = b; break;
                    case 3: pred = (a + b) / 2; break;
                    default:
                        {
                            int p = a + b - c, pa = Math.Abs(p - a), pb = Math.Abs(p - b), pc = Math.Abs(p - c);
                            pred = pa <= pb && pa <= pc ? a : pb <= pc ? b : c;
                            break;
                        }
                }
                raw.Add((byte)(rows[y][x] - pred));
            }
        }
        using var ms = new MemoryStream();
        ms.Write(new byte[] { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A });
        var ihdr = new byte[13];
        ihdr[2] = (byte)(w >> 8); ihdr[3] = (byte)w; ihdr[6] = (byte)(h >> 8); ihdr[7] = (byte)h;
        ihdr[8] = (byte)bitDepth; ihdr[9] = 3; ihdr[12] = (byte)interlace;
        Chunk(ms, "IHDR", ihdr);
        var plte = new byte[pal.Length * 3];
        for (int i = 0; i < pal.Length; i++) { plte[i * 3] = pal[i].R; plte[i * 3 + 1] = pal[i].G; plte[i * 3 + 2] = pal[i].B; }
        Chunk(ms, "PLTE", plte);
        if (tRns)
        {
            var tr = new byte[pal.Length];
            for (int i = 0; i < pal.Length; i++) tr[i] = pal[i].A;
            Chunk(ms, "tRNS", tr);
        }
        using var z = new MemoryStream();
        using (var zs = new ZLibStream(z, CompressionLevel.Fastest, true)) zs.Write(raw.ToArray());
        var zb = z.ToArray();
        if (idatSplit > 0)
        {
            for (int o = 0; o < zb.Length; o += idatSplit) Chunk(ms, "IDAT", zb[o..Math.Min(zb.Length, o + idatSplit)]);
        }
        else Chunk(ms, "IDAT", zb);
        Chunk(ms, "IEND", Array.Empty<byte>());
        return ms.ToArray();
    }

    private static byte[] ChunkTypes(byte[] png, out List<string> types)
    {
        types = new List<string>();
        int pos = 8;
        while (pos < png.Length)
        {
            int len = (png[pos] << 24) | (png[pos + 1] << 16) | (png[pos + 2] << 8) | png[pos + 3];
            types.Add(System.Text.Encoding.ASCII.GetString(png, pos + 4, 4));
            pos += 12 + len;
        }
        return png;
    }

    private static Color[] Palette(int n, bool alpha)
    {
        var p = new Color[n];
        for (int i = 0; i < n; i++) p[i] = Color.FromArgb(alpha && i % 3 == 1 ? 40 + (i % 200) : 255, (i * 37) & 255, (i * 91 + 5) & 255, (i * 13 + 100) & 255);
        return p;
    }

    private static int[] Indices(int w, int h, int count)
    {
        var r = new int[w * h];
        var rnd = new Random(1234);
        for (int i = 0; i < r.Length; i++) r[i] = rnd.Next(count);
        return r;
    }

    // ---------------------------------------------------------------- encoder

    [Theory]
    [InlineData(PixelFormat.Format4bppIndexed, 16, 4)]
    [InlineData(PixelFormat.Format4bppIndexed, 15, 4)] // odd width
    [InlineData(PixelFormat.Format8bppIndexed, 17, 8)]
    public void Indexed_bitmap_is_saved_as_palette_png_and_roundtrips(PixelFormat f, int w, int depth)
    {
        int h = 11, n = depth == 4 ? 16 : 256;
        using var src = new Bitmap(w, h, f);
        var pal = src.Palette;
        var expect = Palette(n, true);
        for (int i = 0; i < n; i++) pal.Entries[i] = expect[i];
        src.Palette = pal;
        var idx = Indices(w, h, n);
        for (int y = 0; y < h; y++) for (int x = 0; x < w; x++) src.SetIndex(x, y, idx[y * w + x]);

        using var ms = new MemoryStream();
        src.Save(ms, ImageFormat.Png);
        var bytes = ms.ToArray();
        ChunkTypes(bytes, out var types);
        Assert.Equal(new[] { "IHDR", "PLTE", "tRNS", "IDAT", "IEND" }, types);
        Assert.Equal(depth, bytes[24]);   // bit depth
        Assert.Equal(3, bytes[25]);       // colour type

        using var back = Bitmap.Decode(bytes);
        Assert.Equal(f, back.PixelFormat);
        Assert.Equal(new Size(w, h), back.Size);
        var bp = back.Palette;
        Assert.Equal(n, bp.Entries.Length);
        for (int i = 0; i < n; i++) Assert.Equal(expect[i].ToArgb(), bp.Entries[i].ToArgb());
        for (int y = 0; y < h; y++) for (int x = 0; x < w; x++) Assert.Equal(idx[y * w + x], back.GetIndex(x, y));
        Assert.Equal(src.ToBgra32(), back.ToBgra32());
    }

    [Fact]
    public void Opaque_palette_has_no_trns_chunk()
    {
        using var src = new Bitmap(4, 4, PixelFormat.Format4bppIndexed);
        using var ms = new MemoryStream();
        src.Save(ms, ImageFormat.Png);
        ChunkTypes(ms.ToArray(), out var types);
        Assert.Equal(new[] { "IHDR", "PLTE", "IDAT", "IEND" }, types);
    }

    [Fact]
    public void Trns_is_trimmed_after_the_last_translucent_entry()
    {
        using var src = new Bitmap(4, 4, PixelFormat.Format8bppIndexed);
        var pal = src.Palette; pal.Entries[0] = Color.FromArgb(0, 1, 2, 3); pal.Entries[2] = Color.FromArgb(128, 9, 9, 9); src.Palette = pal;
        using var ms = new MemoryStream();
        src.Save(ms, ImageFormat.Png);
        var b = ms.ToArray();
        int pos = 8; int trnsLen = -1;
        while (pos < b.Length)
        {
            int len = (b[pos] << 24) | (b[pos + 1] << 16) | (b[pos + 2] << 8) | b[pos + 3];
            if (System.Text.Encoding.ASCII.GetString(b, pos + 4, 4) == "tRNS") trnsLen = len;
            pos += 12 + len;
        }
        Assert.Equal(3, trnsLen);
    }

    [Fact]
    public void Large_indexed_png_roundtrips()
    {
        using var src = new Bitmap(300, 200, PixelFormat.Format8bppIndexed);
        var rnd = new Random(7);
        for (int y = 0; y < 200; y++) for (int x = 0; x < 300; x++) src.SetIndex(x, y, (x / 7 + y / 5 + (rnd.Next(10) == 0 ? 1 : 0)) & 255);
        using var ms = new MemoryStream();
        src.Save(ms, ImageFormat.Png);
        using var back = Bitmap.Decode(ms.ToArray());
        for (int y = 0; y < 200; y++) for (int x = 0; x < 300; x++) Assert.Equal(src.GetIndex(x, y), back.GetIndex(x, y));
    }

    [Fact]
    public void Non_png_formats_of_indexed_bitmaps_still_work()
    {
        using var src = new Bitmap(6, 5, PixelFormat.Format8bppIndexed);
        var pal = src.Palette; pal.Entries[3] = Color.Orange; src.Palette = pal;
        src.SetIndex(2, 2, 3);
        using var ms = new MemoryStream();
        src.Save(ms, ImageFormat.Bmp);
        using var back = Bitmap.Decode(ms.ToArray());
        Assert.Equal(src.ToBgra32(), back.ToBgra32());
    }

    // ---------------------------------------------------------------- decoder

    [Theory]
    [InlineData(1, 0)] [InlineData(1, 1)] [InlineData(1, 2)] [InlineData(1, 3)] [InlineData(1, 4)]
    [InlineData(2, 0)] [InlineData(2, 1)] [InlineData(2, 2)] [InlineData(2, 3)] [InlineData(2, 4)]
    [InlineData(4, 0)] [InlineData(4, 1)] [InlineData(4, 2)] [InlineData(4, 3)] [InlineData(4, 4)]
    [InlineData(8, 0)] [InlineData(8, 1)] [InlineData(8, 2)] [InlineData(8, 3)] [InlineData(8, 4)]
    public void Decodes_every_bit_depth_and_filter(int depth, int filter)
    {
        foreach (int w in new[] { 1, 7, 8, 13 })
        {
            int h = 9, n = 1 << depth;
            var pal = Palette(n, true);
            var idx = Indices(w, h, n);
            var png = MakePng(w, h, depth, idx, pal, new[] { filter });
            using var bmp = Bitmap.Decode(png);
            Assert.Equal(depth == 8 ? PixelFormat.Format8bppIndexed : PixelFormat.Format4bppIndexed, bmp.PixelFormat);
            Assert.Equal(new Size(w, h), bmp.Size);
            for (int y = 0; y < h; y++) for (int x = 0; x < w; x++) Assert.Equal(idx[y * w + x], bmp.GetIndex(x, y));
            var bp = bmp.Palette;
            Assert.Equal(depth == 8 ? 256 : 16, bp.Entries.Length);
            for (int i = 0; i < n; i++) Assert.Equal(pal[i].ToArgb(), bp.Entries[i].ToArgb());
            for (int i = n; i < bp.Entries.Length; i++) Assert.Equal(unchecked((int)0xFF000000), bp.Entries[i].ToArgb()); // padding
        }
    }

    [Fact]
    public void Decodes_mixed_filters_split_idat_and_short_palette_without_trns()
    {
        int w = 21, h = 17;
        var pal = Palette(5, false); // PLTE shorter than 2^depth
        var idx = Indices(w, h, 5);
        var png = MakePng(w, h, 4, idx, pal, new[] { 0, 1, 2, 3, 4 }, tRns: false, idatSplit: 9);
        using var bmp = Bitmap.Decode(png);
        Assert.Equal(PixelFormat.Format4bppIndexed, bmp.PixelFormat);
        for (int y = 0; y < h; y++) for (int x = 0; x < w; x++) Assert.Equal(idx[y * w + x], bmp.GetIndex(x, y));
        Assert.Equal(16, bmp.Palette.Entries.Length);
        for (int i = 0; i < 5; i++) Assert.Equal(pal[i].ToArgb(), bmp.Palette.Entries[i].ToArgb());
    }

    [Fact]
    public void Decoded_indexed_bitmap_converts_to_expected_bgra()
    {
        var pal = new[] { Color.FromArgb(0, 0, 0, 0), Color.FromArgb(255, 200, 100, 50) };
        var png = MakePng(3, 2, 1, new[] { 0, 1, 1, 1, 0, 0 }, pal, new[] { 2 });
        using var bmp = Bitmap.Decode(png);
        Assert.Equal(0, bmp.GetPixel(0, 0).A);
        Assert.Equal(Color.FromArgb(255, 200, 100, 50), bmp.GetPixel(1, 0));
        using var copy = new Bitmap(bmp);
        Assert.Equal(PixelFormat.Format32bppArgb, copy.PixelFormat);
        Assert.Equal(Color.FromArgb(255, 200, 100, 50), copy.GetPixel(2, 0));
    }

    [Fact]
    public void Interlaced_palette_png_falls_back_to_32bpp()
    {
        // header says Adam7 but we do not support it: the generic decoder takes over (it may reject our fake data, which is fine,
        // but it must never return garbage indices)
        var png = MakePng(4, 4, 8, Indices(4, 4, 4), Palette(4, false), new[] { 0 }, interlace: 1);
        try
        {
            using var bmp = Bitmap.Decode(png);
            Assert.Equal(PixelFormat.Format32bppArgb, bmp.PixelFormat);
        }
        catch (ArgumentException) { }
    }

    [Fact]
    public void Rgb_png_still_decodes_to_32bpp_and_garbage_still_throws()
    {
        using var src = new Bitmap(4, 4);
        src.SetPixel(1, 1, Color.Red);
        using var ms = new MemoryStream();
        src.Save(ms, ImageFormat.Png);
        using var back = Bitmap.Decode(ms.ToArray());
        Assert.Equal(PixelFormat.Format32bppArgb, back.PixelFormat);
        Assert.Throws<ArgumentException>(() => Bitmap.Decode(new byte[] { 1, 2, 3, 4, 5, 6, 7, 8, 9 }));
        // truncated palette PNG: falls back, and the generic decoder rejects it
        var good = MakePng(8, 8, 8, Indices(8, 8, 4), Palette(4, false), new[] { 0 });
        var cut = good[..(good.Length - 30)];
        try { using var b = Bitmap.Decode(cut); } catch (ArgumentException) { }
    }

    [Fact]
    public void FromFile_and_FromStream_keep_indices()
    {
        using var src = new Bitmap(5, 5, PixelFormat.Format4bppIndexed);
        var pal = src.Palette; pal.Entries[9] = Color.Lime; src.Palette = pal;
        src.SetIndex(3, 3, 9);
        string path = Path.Combine(Path.GetTempPath(), "mage-idx-" + Guid.NewGuid().ToString("N") + ".png");
        try
        {
            src.Save(path);
            using var a = (Bitmap)Image.FromFile(path);
            using var b = new Bitmap(path);
            using var fs = File.OpenRead(path);
            using var c = (Bitmap)Image.FromStream(fs);
            foreach (var bmp in new[] { a, b, c })
            {
                Assert.Equal(PixelFormat.Format4bppIndexed, bmp.PixelFormat);
                Assert.Equal(9, bmp.GetIndex(3, 3));
                Assert.Equal(Color.Lime.ToArgb(), bmp.Palette.Entries[9].ToArgb());
            }
        }
        finally { File.Delete(path); }
    }

    // ---------------------------------------------------------------- GIF

    /// <summary>Minimal GIF writer (no compression tricks: a clear code every 10 pixels so the code size never grows).</summary>
    private static byte[] MakeGif(int w, int h, byte[] idx, Color[] globalPal, Color[] localPal, bool interlaced, int transparent, int minCode = 8)
    {
        using var ms = new MemoryStream();
        void W16(int v) { ms.WriteByte((byte)v); ms.WriteByte((byte)(v >> 8)); }
        ms.Write(System.Text.Encoding.ASCII.GetBytes("GIF89a"));
        W16(w); W16(h);
        int GSize(Color[] p) { int bits = 1; while ((2 << bits) < p.Length) bits++; return bits; }
        ms.WriteByte((byte)((globalPal != null ? 0x80 | GSize(globalPal) : 0) | 0x70));
        ms.WriteByte(0); ms.WriteByte(0);
        void Table(Color[] p) { int n = 2 << GSize(p); for (int i = 0; i < n; i++) { var c = i < p.Length ? p[i] : Color.Black; ms.WriteByte(c.R); ms.WriteByte(c.G); ms.WriteByte(c.B); } }
        if (globalPal != null) Table(globalPal);
        if (transparent >= 0) { ms.Write(new byte[] { 0x21, 0xF9, 4, 1, 0, 0, (byte)transparent, 0 }); }
        ms.WriteByte(0x2C); W16(0); W16(0); W16(w); W16(h);
        ms.WriteByte((byte)((localPal != null ? 0x80 | GSize(localPal) : 0) | (interlaced ? 0x40 : 0)));
        if (localPal != null) Table(localPal);
        ms.WriteByte((byte)minCode);

        // stored row order
        var order = new List<int>();
        if (interlaced)
        {
            foreach (var (s, st) in new[] { (0, 8), (4, 8), (2, 4), (1, 2) })
                for (int y = s; y < h; y += st) order.Add(y);
        }
        else for (int y = 0; y < h; y++) order.Add(y);
        var pix = new List<byte>();
        foreach (int y in order) for (int x = 0; x < w; x++) pix.Add(idx[y * w + x]);

        int clear = 1 << minCode, end = clear + 1, codeSize = minCode + 1;
        var bytes = new List<byte>();
        uint acc = 0; int nb = 0;
        void Put(int code) { acc |= (uint)code << nb; nb += codeSize; while (nb >= 8) { bytes.Add((byte)acc); acc >>= 8; nb -= 8; } }
        int n = 0;
        foreach (byte p in pix)
        {
            if (n % 10 == 0) Put(clear);
            Put(p); n++;
        }
        Put(end);
        if (nb > 0) bytes.Add((byte)acc);
        for (int o = 0; o < bytes.Count; o += 255)
        {
            int len = Math.Min(255, bytes.Count - o);
            ms.WriteByte((byte)len);
            for (int i = 0; i < len; i++) ms.WriteByte(bytes[o + i]);
        }
        ms.WriteByte(0);
        ms.WriteByte(0x3B);
        return ms.ToArray();
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(true, false)]
    [InlineData(false, true)]
    [InlineData(true, true)]
    public void Gif_decodes_to_8bpp_indexed(bool interlaced, bool local)
    {
        int w = 23, h = 19; // not a multiple of 8, exercises every interlace pass
        var pal = Palette(16, false);
        var idx = new byte[w * h];
        var rnd = new Random(5);
        for (int i = 0; i < idx.Length; i++) idx[i] = (byte)rnd.Next(16);
        var gif = MakeGif(w, h, idx, local ? null : pal, local ? pal : null, interlaced, transparent: 3, minCode: 4);
        using var bmp = Bitmap.Decode(gif);
        Assert.Equal(PixelFormat.Format8bppIndexed, bmp.PixelFormat);
        Assert.Equal(new Size(w, h), bmp.Size);
        for (int y = 0; y < h; y++) for (int x = 0; x < w; x++) Assert.Equal(idx[y * w + x], bmp.GetIndex(x, y));
        var bp = bmp.Palette;
        Assert.Equal(256, bp.Entries.Length);
        for (int i = 0; i < 16; i++)
        {
            Assert.Equal(pal[i].R, bp.Entries[i].R);
            Assert.Equal(pal[i].B, bp.Entries[i].B);
            Assert.Equal(i == 3 ? 0 : 255, bp.Entries[i].A);
        }
    }

    [Fact]
    public void Gif_with_256_colours_and_large_images()
    {
        int w = 64, h = 40;
        var pal = Palette(256, false);
        var idx = new byte[w * h];
        for (int i = 0; i < idx.Length; i++) idx[i] = (byte)(i * 7);
        var gif = MakeGif(w, h, idx, pal, null, false, -1);
        using var bmp = Bitmap.Decode(gif);
        Assert.Equal(PixelFormat.Format8bppIndexed, bmp.PixelFormat);
        for (int y = 0; y < h; y++) for (int x = 0; x < w; x++) Assert.Equal(idx[y * w + x], bmp.GetIndex(x, y));
    }

    [Fact]
    public void Our_own_gif_encoder_output_decodes_as_indexed()
    {
        using var src = new Bitmap(10, 6);
        using (var g = Graphics.FromImage(src)) g.Clear(Color.FromArgb(255, 10, 20, 30));
        src.SetPixel(2, 2, Color.FromArgb(255, 250, 0, 0));
        src.SetPixel(3, 2, Color.FromArgb(0, 0, 0, 0));
        using var ms = new MemoryStream();
        src.Save(ms, ImageFormat.Gif);
        using var back = Bitmap.Decode(ms.ToArray());
        Assert.Equal(PixelFormat.Format8bppIndexed, back.PixelFormat);
        Assert.Equal(Color.FromArgb(255, 250, 0, 0), back.GetPixel(2, 2));
        Assert.Equal(Color.FromArgb(255, 10, 20, 30), back.GetPixel(0, 0));
        Assert.Equal(0, back.GetPixel(3, 2).A);
    }

    [Fact]
    public void Our_own_gif_encoder_larger_image_with_code_size_growth_roundtrips()
    {
        int w = 150, h = 120;
        using var src = new Bitmap(w, h);
        var rnd = new Random(99);
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
                src.SetPixel(x, y, rnd.Next(4) == 0 ? Color.FromArgb(255, rnd.Next(4) * 40, rnd.Next(4) * 40, rnd.Next(4) * 40 + 1) : Color.FromArgb(255, (x / 30) * 20, (y / 30) * 20, 7));
        using var ms = new MemoryStream();
        src.Save(ms, ImageFormat.Gif);
        using var back = Bitmap.Decode(ms.ToArray());
        Assert.Equal(PixelFormat.Format8bppIndexed, back.PixelFormat);
        Assert.Equal(src.ToBgra32(), back.ToBgra32());
    }

    [Fact]
    public void Gif_partial_frame_falls_back_to_32bpp()
    {
        var gif = MakeGif(4, 4, new byte[16], Palette(4, false), null, false, -1, 2);
        gif[6] = 8; // logical screen wider than the frame
        try
        {
            using var bmp = Bitmap.Decode(gif);
            Assert.Equal(PixelFormat.Format32bppArgb, bmp.PixelFormat);
        }
        catch (ArgumentException) { }
    }
}

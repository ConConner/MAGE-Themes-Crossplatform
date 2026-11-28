using System;
using System.Drawing;
using System.IO;
using System.Linq;
using mage.Drawing;
using Xunit;
using static Mage.Drawing.Tests.TestUtil;

namespace Mage.Drawing.Tests;

public class CodecTests
{
    private static Bitmap Sample(int w = 13, int h = 9)
    {
        var b = new Bitmap(w, h);
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
                b.SetPixel(x, y, Color.FromArgb(255, (x * 19) & 255, (y * 29) & 255, ((x + y) * 7) & 255));
        return b;
    }

    private static byte[] Encode(Image img, ImageFormat f) { using var ms = new MemoryStream(); img.Save(ms, f); return ms.ToArray(); }

    [Fact]
    public void Png_roundtrip_keeps_alpha_and_pixels()
    {
        using var src = Sample();
        src.SetPixel(3, 3, Color.FromArgb(77, 1, 2, 3));
        src.SetPixel(4, 3, Color.FromArgb(0, 0, 0, 0));
        var bytes = Encode(src, ImageFormat.Png);
        Assert.Equal(new byte[] { 0x89, 0x50, 0x4E, 0x47 }, bytes[..4]);
        using var back = Bitmap.Decode(bytes);
        Assert.Equal(PixelFormat.Format32bppArgb, back.PixelFormat);
        Assert.Equal(src.Size, back.Size);
        Assert.Equal(src.ToBgra32(), back.ToBgra32());
    }

    [Theory]
    [InlineData(PixelFormat.Format24bppRgb)]
    [InlineData(PixelFormat.Format16bppRgb555)]
    [InlineData(PixelFormat.Format16bppArgb1555)]
    [InlineData(PixelFormat.Format8bppIndexed)]
    [InlineData(PixelFormat.Format4bppIndexed)]
    public void Png_roundtrip_from_other_formats(PixelFormat f)
    {
        using var src = new Bitmap(5, 4, f);
        if (Image.IsIndexed(f))
        {
            var pal = src.Palette; pal.Entries[1] = Color.Red; pal.Entries[2] = Color.FromArgb(255, 10, 200, 30); src.Palette = pal;
            src.SetIndex(1, 1, 1); src.SetIndex(2, 3, 2);
        }
        else { src.SetPixel(1, 1, C5(31, 0, 0)); src.SetPixel(2, 3, C5(1, 25, 3)); }
        using var back = Bitmap.Decode(Encode(src, ImageFormat.Png));
        Assert.Equal(src.ToBgra32(), back.ToBgra32());
    }

    [Fact]
    public void Bmp_roundtrip()
    {
        using var src = Sample(7, 5);
        var bytes = Encode(src, ImageFormat.Bmp);
        Assert.Equal((byte)'B', bytes[0]);
        using var back = Bitmap.Decode(bytes);
        Assert.Equal(src.Size, back.Size);
        Assert.Equal(src.ToBgra32(), back.ToBgra32());
    }

    [Fact]
    public void Jpeg_roundtrip_is_close()
    {
        using var src = new Bitmap(16, 16);
        using (var g = Graphics.FromImage(src)) g.Clear(Color.FromArgb(255, 200, 100, 50));
        using var back = Bitmap.Decode(Encode(src, ImageFormat.Jpeg));
        var c = back.GetPixel(8, 8);
        Assert.InRange(c.R, 190, 210);
        Assert.InRange(c.G, 90, 110);
        Assert.InRange(c.B, 40, 60);
    }

    [Fact]
    public void FromFile_FromStream_and_ctor_decode()
    {
        using var src = Sample(4, 4);
        var path = Path.Combine(Path.GetTempPath(), "mage-drawing-" + Guid.NewGuid().ToString("N") + ".png");
        try
        {
            src.Save(path);                 // extension picks PNG
            using var a = (Bitmap)Image.FromFile(path);
            using var b = new Bitmap(path);
            using var c = new Bitmap(new MemoryStream(File.ReadAllBytes(path)));
            using var d = (Bitmap)Image.FromStream(new MemoryStream(File.ReadAllBytes(path)));
            foreach (var x in new[] { a, b, c, d }) Assert.Equal(src.ToBgra32(), x.ToBgra32());
            File.Delete(path);
            src.Save(path + ".gif");
            using var gif = new Bitmap(path + ".gif");
            Assert.Equal(src.Size, gif.Size);
            File.Delete(path + ".bmp");
            src.Save(path + ".bmp");
            using var bmp = new Bitmap(path + ".bmp");
            Assert.Equal(src.ToBgra32(), bmp.ToBgra32());
        }
        finally
        {
            foreach (var p in new[] { path, path + ".gif", path + ".bmp" }) if (File.Exists(p)) File.Delete(p);
        }
    }

    [Fact]
    public void Decode_garbage_throws_ArgumentException()
    {
        Assert.Throws<ArgumentException>(() => Bitmap.Decode(new byte[] { 1, 2, 3, 4, 5, 6, 7, 8 }));
        Assert.Throws<ArgumentException>(() => Bitmap.Decode(Array.Empty<byte>()));
    }

    // ------------------------------------------------------------------ GIF

    [Fact]
    public void Gif_few_colours_roundtrip_exactly()
    {
        using var src = new Bitmap(10, 6);
        var cols = new[] { Color.Red, Color.Lime, Color.Blue, Color.FromArgb(255, 17, 99, 201) };
        for (int y = 0; y < 6; y++) for (int x = 0; x < 10; x++) src.SetPixel(x, y, cols[(x + y * 3) % 4]);
        var bytes = Encode(src, ImageFormat.Gif);
        using var back = Bitmap.Decode(bytes);
        Assert.Equal(src.Size, back.Size);
        Assert.Equal(src.ToBgra32(), back.ToBgra32());
    }

    [Fact]
    public void Gif_transparency_roundtrip()
    {
        using var src = new Bitmap(8, 8);
        for (int y = 0; y < 8; y++) for (int x = 0; x < 8; x++)
                src.SetPixel(x, y, (x + y) % 3 == 0 ? Color.Transparent : (x < 4 ? Color.Red : Color.FromArgb(255, 1, 2, 3)));
        var bytes = Encode(src, ImageFormat.Gif);
        using var back = Bitmap.Decode(bytes);
        for (int y = 0; y < 8; y++) for (int x = 0; x < 8; x++)
            {
                var e = src.GetPixel(x, y); var a = back.GetPixel(x, y);
                if (e.A == 0) Assert.Equal(0, a.A);
                else AssertColor(e, a);
            }
        // the GCE announces the transparent index
        Assert.Equal(0x01, bytes[784] & 0x01);
    }

    [Fact]
    public void Gif_many_colours_are_quantised_to_256_and_stay_close()
    {
        using var src = new Bitmap(64, 64);
        for (int y = 0; y < 64; y++) for (int x = 0; x < 64; x++)
                src.SetPixel(x, y, Color.FromArgb(255, x * 4, y * 4, (x + y) * 2));
        var bytes = Encode(src, ImageFormat.Gif);
        using var back = Bitmap.Decode(bytes);
        var distinct = Enumerable.Range(0, 64 * 64).Select(i => back.GetPixel(i % 64, i / 64).ToArgb()).Distinct().Count();
        Assert.InRange(distinct, 2, 256);
        long err = 0;
        for (int y = 0; y < 64; y++) for (int x = 0; x < 64; x++)
            {
                var e = src.GetPixel(x, y); var a = back.GetPixel(x, y);
                err += Math.Abs(e.R - a.R) + Math.Abs(e.G - a.G) + Math.Abs(e.B - a.B);
            }
        Assert.True(err / (64.0 * 64 * 3) < 12, "mean error " + err / (64.0 * 64 * 3));
    }

    [Fact]
    public void Gif_256_opaque_plus_transparent_needs_quantisation_but_works()
    {
        using var src = new Bitmap(16, 17);
        for (int i = 0; i < 256; i++) src.SetPixel(i % 16, i / 16, Color.FromArgb(255, i, 255 - i, (i * 7) & 255));
        for (int x = 0; x < 16; x++) src.SetPixel(x, 16, Color.Transparent);
        using var back = Bitmap.Decode(Encode(src, ImageFormat.Gif));
        Assert.Equal(0, back.GetPixel(3, 16).A);
        Assert.Equal(255, back.GetPixel(3, 3).A);
    }

    [Fact]
    public void Gif_structure_is_compatible_with_GifWriter_fixed_offsets()
    {
        using var src = Sample(20, 11);
        var gif = Encode(src, ImageFormat.Gif);
        Assert.Equal("GIF89a", System.Text.Encoding.ASCII.GetString(gif, 0, 6));
        Assert.Equal(20, gif[6] | gif[7] << 8);
        Assert.Equal(11, gif[8] | gif[9] << 8);
        Assert.Equal(0xF7, gif[10]);                       // global table, 256 entries (GifWriter reads byte 10)
        // 13 + 768 = 781: graphic control extension (GifWriter reads 8 bytes there)
        Assert.Equal(new byte[] { 0x21, 0xF9, 0x04 }, gif[781..784]);
        Assert.Equal(0x00, gif[788]);
        // 789: image descriptor (0x2C, x, y, w, h, packed = bytes 789..798), 799 = LZW min code size
        Assert.Equal(0x2C, gif[789]);
        Assert.Equal(20, gif[794] | gif[795] << 8);
        Assert.Equal(11, gif[796] | gif[797] << 8);
        Assert.Equal(0x00, gif[798] & 0x80);               // no local colour table
        Assert.Equal(8, gif[799]);                         // LZW minimum code size
        // sub blocks end with a terminator and the trailer
        int p = 800;
        while (gif[p] != 0) p += gif[p] + 1;
        Assert.Equal(gif.Length - 2, p);
        Assert.Equal(0x3B, gif[^1]);
    }

    [Fact]
    public void Gif_survives_a_gifwriter_style_splice()
    {
        // Re-implementation of what mage.Utility.GifWriter does with a single frame GIF: copy header +
        // colour table, a rewritten GCE and the raw image block. The result must still be a valid GIF.
        using var src = Sample(12, 12);
        var gif = Encode(src, ImageFormat.Gif);
        using var outMs = new MemoryStream();
        using (var w = new BinaryWriter(outMs, System.Text.Encoding.ASCII, true))
        {
            w.Write("GIF89a".ToCharArray());
            w.Write((short)12); w.Write((short)12);
            w.Write(gif[10]); w.Write((byte)0); w.Write((byte)0);
            w.Write(gif, 13, 768);
            w.Write(unchecked((short)0xff21)); w.Write((byte)0x0b); w.Write("NETSCAPE2.0".ToCharArray()); w.Write((byte)3); w.Write((byte)1); w.Write((short)0); w.Write((byte)0);
            w.Write(unchecked((short)0xf921)); w.Write((byte)4); w.Write((byte)(gif[784] & 0xf7 | 0x08)); w.Write((short)50); w.Write(gif[787]); w.Write((byte)0);
            w.Write(gif[789]); w.Write((short)0); w.Write((short)0); w.Write((short)12); w.Write((short)12); w.Write((byte)(gif[798] & 0x07 | 0x07));
            w.Write(gif[799]);
            int p = 800; int len = gif[p++];
            while (len > 0) { w.Write((byte)len); w.Write(gif, p, len); p += len; len = gif[p++]; }
            w.Write((byte)0);
            w.Write((byte)0x3b);
        }
        using var back = Bitmap.Decode(outMs.ToArray());
        Assert.Equal(new Size(12, 12), back.Size);
    }

    [Fact]
    public void Gif_large_image_fills_the_lzw_table_and_roundtrips()
    {
        // pseudo random indices over few colours force many table resets
        var rnd = new Random(7);
        using var src = new Bitmap(200, 150);
        var cols = Enumerable.Range(0, 200).Select(i => Color.FromArgb(255, i, (i * 3) & 255, (i * 5) & 255)).ToArray();
        for (int y = 0; y < 150; y++) for (int x = 0; x < 200; x++) src.SetPixel(x, y, cols[rnd.Next(cols.Length)]);
        using var back = Bitmap.Decode(Encode(src, ImageFormat.Gif));
        Assert.Equal(src.ToBgra32(), back.ToBgra32());
    }

    [Fact]
    public void Gif_single_pixel_and_flat_image()
    {
        using var one = new Bitmap(1, 1);
        one.SetPixel(0, 0, Color.FromArgb(255, 9, 8, 7));
        using var b1 = Bitmap.Decode(Encode(one, ImageFormat.Gif));
        AssertColor(Color.FromArgb(255, 9, 8, 7), b1.GetPixel(0, 0));
        using var flat = new Bitmap(100, 100);
        using (var g = Graphics.FromImage(flat)) g.Clear(Color.Teal);
        using var b2 = Bitmap.Decode(Encode(flat, ImageFormat.Gif));
        Assert.Equal(flat.ToBgra32(), b2.ToBgra32());
    }

    [Fact]
    public void Gif_from_indexed_bitmap()
    {
        using var src = new Bitmap(4, 4, PixelFormat.Format4bppIndexed);
        var pal = src.Palette; pal.Entries[3] = Color.Orange; src.Palette = pal;
        src.SetIndex(2, 2, 3);
        using var back = Bitmap.Decode(Encode(src, ImageFormat.Gif));
        AssertColor(Color.Orange, back.GetPixel(2, 2));
        AssertColor(Color.Black, back.GetPixel(0, 0));
    }

    [Fact]
    public void Save_to_unsupported_format_throws()
    {
        using var b = new Bitmap(1, 1);
        var tiff = (ImageFormat)Activator.CreateInstance(typeof(ImageFormat), System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance, null, new object[] { "Tiff" }, null);
        Assert.Throws<NotSupportedException>(() => b.Save(new MemoryStream(), tiff));
    }
}

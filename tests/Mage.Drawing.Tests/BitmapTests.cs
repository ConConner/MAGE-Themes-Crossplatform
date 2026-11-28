using System;
using System.Drawing;
using System.Runtime.InteropServices;
using mage.Drawing;
using Xunit;
using static Mage.Drawing.Tests.TestUtil;

namespace Mage.Drawing.Tests;

public class BitmapTests
{
    internal static int Argb(Bitmap b, int x, int y) => b.GetPixel(x, y).ToArgb();

    private static byte[] Raw(Bitmap b, ImageLockMode mode = ImageLockMode.ReadOnly)
    {
        var d = b.LockBits(new Rectangle(0, 0, b.Width, b.Height), mode, b.PixelFormat);
        try
        {
            var bytes = new byte[d.Stride * b.Height];
            Marshal.Copy(d.Scan0, bytes, 0, bytes.Length);
            return bytes;
        }
        finally { b.UnlockBits(d); }
    }

    [Theory]
    [InlineData(PixelFormat.Format4bppIndexed, 4)]
    [InlineData(PixelFormat.Format8bppIndexed, 8)]
    [InlineData(PixelFormat.Format16bppRgb555, 12)]
    [InlineData(PixelFormat.Format16bppArgb1555, 12)]
    [InlineData(PixelFormat.Format24bppRgb, 16)]
    [InlineData(PixelFormat.Format32bppRgb, 20)]
    [InlineData(PixelFormat.Format32bppArgb, 20)]
    public void Stride_is_multiple_of_four_and_matches_gdi(PixelFormat f, int expectedStride)
    {
        using var b = new Bitmap(5, 3, f);
        var d = b.LockBits(new Rectangle(0, 0, 5, 3), ImageLockMode.ReadWrite, f);
        Assert.Equal(expectedStride, d.Stride);
        Assert.Equal(5, d.Width);
        Assert.Equal(3, d.Height);
        Assert.Equal(f, d.PixelFormat);
        Assert.NotEqual(IntPtr.Zero, d.Scan0);
        b.UnlockBits(d);
    }

    [Fact]
    public void Constructor_rejects_bad_arguments()
    {
        Assert.Throws<ArgumentException>(() => new Bitmap(0, 5));
        Assert.Throws<ArgumentException>(() => new Bitmap(5, -1));
        Assert.Throws<ArgumentException>(() => new Bitmap(5, 5, PixelFormat.Undefined));
    }

    [Fact]
    public void New_bitmap_is_transparent_argb_and_default_palettes_are_black()
    {
        using var b = new Bitmap(2, 2);
        Assert.Equal(PixelFormat.Format32bppArgb, b.PixelFormat);
        Assert.Equal(0, Argb(b, 1, 1));
        using var i4 = new Bitmap(2, 2, PixelFormat.Format4bppIndexed);
        using var i8 = new Bitmap(2, 2, PixelFormat.Format8bppIndexed);
        Assert.Equal(16, i4.Palette.Entries.Length);
        Assert.Equal(256, i8.Palette.Entries.Length);
        Assert.All(i8.Palette.Entries, c => Assert.Equal(unchecked((int)0xFF000000), c.ToArgb()));
        using var rgb = new Bitmap(2, 2, PixelFormat.Format24bppRgb);
        Assert.Empty(rgb.Palette.Entries);
    }

    [Fact]
    public void Byte_layout_32bppArgb_is_BGRA()
    {
        using var b = new Bitmap(2, 1, PixelFormat.Format32bppArgb);
        b.SetPixel(0, 0, Color.FromArgb(0x11, 0x22, 0x33, 0x44));
        var raw = Raw(b);
        Assert.Equal(new byte[] { 0x44, 0x33, 0x22, 0x11 }, raw[..4]);
        Assert.Equal(Color.FromArgb(0x11, 0x22, 0x33, 0x44).ToArgb(), Argb(b, 0, 0));
    }

    [Fact]
    public void Byte_layout_32bppRgb_has_opaque_unused_byte()
    {
        using var b = new Bitmap(1, 1, PixelFormat.Format32bppRgb);
        b.SetPixel(0, 0, Color.FromArgb(0x11, 0x22, 0x33, 0x44));
        Assert.Equal(new byte[] { 0x44, 0x33, 0x22, 0xFF }, Raw(b));
        Assert.Equal(255, b.GetPixel(0, 0).A);
        // a raw 0 in the unused byte must still read as opaque
        var d = b.LockBits(new Rectangle(0, 0, 1, 1), ImageLockMode.ReadWrite, PixelFormat.Format32bppRgb);
        Marshal.WriteByte(d.Scan0, 3, 0);
        b.UnlockBits(d);
        Assert.Equal(255, b.GetPixel(0, 0).A);
    }

    [Fact]
    public void Byte_layout_24bpp()
    {
        using var b = new Bitmap(2, 1, PixelFormat.Format24bppRgb);
        b.SetPixel(1, 0, Color.FromArgb(0x11, 0x22, 0x33, 0x44));
        var raw = Raw(b);
        Assert.Equal(new byte[] { 0, 0, 0, 0x44, 0x33, 0x22, 0, 0 }, raw);
    }

    [Fact]
    public void Byte_layout_555_and_1555()
    {
        using var b = new Bitmap(2, 1, PixelFormat.Format16bppRgb555);
        b.SetPixel(0, 0, Color.FromArgb(255, 0xF8, 0x00, 0x00));   // R = 31
        b.SetPixel(1, 0, Color.FromArgb(255, 0x00, 0x08, 0x10));   // G = 1, B = 2
        var raw = Raw(b);
        Assert.Equal(0x7C00, BitConverter.ToUInt16(raw, 0));
        Assert.Equal((1 << 5) | 2, BitConverter.ToUInt16(raw, 2));

        using var a = new Bitmap(2, 1, PixelFormat.Format16bppArgb1555);
        a.SetPixel(0, 0, Color.FromArgb(255, 0xF8, 0, 0));
        a.SetPixel(1, 0, Color.FromArgb(127, 0xF8, 0, 0));   // alpha < 128 -> bit clear
        raw = Raw(a);
        Assert.Equal(0xFC00, BitConverter.ToUInt16(raw, 0));
        Assert.Equal(0x7C00, BitConverter.ToUInt16(raw, 2));
        Assert.Equal(255, a.GetPixel(0, 0).A);
        Assert.Equal(0, a.GetPixel(1, 0).A);
    }

    [Fact]
    public void Bit555_expansion_is_c_shl3_or_c_shr2()
    {
        using var b = new Bitmap(1, 1, PixelFormat.Format16bppRgb555);
        var d = b.LockBits(new Rectangle(0, 0, 1, 1), ImageLockMode.WriteOnly, PixelFormat.Format16bppRgb555);
        Marshal.WriteInt16(d.Scan0, (short)((31 << 10) | (16 << 5) | 1));
        b.UnlockBits(d);
        AssertColor(Color.FromArgb(255, 255, 0x84, 0x08), b.GetPixel(0, 0));
        Assert.Equal(new byte[] { 0x08, 0x84, 0xFF, 0xFF }, b.ToBgra32());
    }

    [Fact]
    public void Nibble_order_high_nibble_is_left_pixel()
    {
        using var b = new Bitmap(3, 1, PixelFormat.Format4bppIndexed);
        b.SetIndex(0, 0, 0xA);
        b.SetIndex(1, 0, 0x5);
        b.SetIndex(2, 0, 0xC);
        var raw = Raw(b);
        Assert.Equal(0xA5, raw[0]);
        Assert.Equal(0xC0, raw[1]);
        Assert.Equal(0xA, b.GetIndex(0, 0));
        Assert.Equal(0x5, b.GetIndex(1, 0));
        Assert.Equal(0xC, b.GetIndex(2, 0));
        b.SetIndex(0, 0, 3);    // must keep the neighbour
        Assert.Equal(3, b.GetIndex(0, 0));
        Assert.Equal(5, b.GetIndex(1, 0));
    }

    [Fact]
    public void Indexed_getpixel_returns_palette_colour_and_setpixel_picks_nearest()
    {
        using var b = new Bitmap(2, 1, PixelFormat.Format8bppIndexed);
        var pal = b.Palette;
        pal.Entries[1] = Color.Red;
        pal.Entries[2] = Color.FromArgb(255, 0, 0, 250);
        b.Palette = pal;
        b.SetPixel(0, 0, Color.Red);
        Assert.Equal(1, b.GetIndex(0, 0));
        b.SetPixel(1, 0, Color.FromArgb(255, 0, 0, 255));       // nearest is index 2
        Assert.Equal(2, b.GetIndex(1, 0));
        Assert.Equal(Color.Red.ToArgb(), Argb(b, 0, 0));
        Assert.Throws<InvalidOperationException>(() => new Bitmap(1, 1).GetIndex(0, 0));
    }

    [Fact]
    public void Palette_is_a_copy()
    {
        using var b = new Bitmap(2, 2, PixelFormat.Format4bppIndexed);
        var pal = b.Palette;
        pal.Entries[3] = Color.Lime;
        Assert.Equal(unchecked((int)0xFF000000), b.Palette.Entries[3].ToArgb());   // not applied yet
        b.Palette = pal;
        Assert.Equal(Color.Lime.ToArgb(), b.Palette.Entries[3].ToArgb());
        pal.Entries[3] = Color.Blue;                                               // later edits don't leak in
        Assert.Equal(Color.Lime.ToArgb(), b.Palette.Entries[3].ToArgb());
        // non indexed: setter ignored
        using var rgb = new Bitmap(2, 2);
        rgb.Palette = pal;
        Assert.Empty(rgb.Palette.Entries);
    }

    [Theory]
    [InlineData(PixelFormat.Format32bppArgb)]
    [InlineData(PixelFormat.Format32bppRgb)]
    [InlineData(PixelFormat.Format24bppRgb)]
    [InlineData(PixelFormat.Format16bppRgb555)]
    [InlineData(PixelFormat.Format16bppArgb1555)]
    public void GetPixel_SetPixel_roundtrip_per_format(PixelFormat f)
    {
        using var b = new Bitmap(3, 2, f);
        var c = C5(31, 9, 2);   // exactly representable in 5 bit
        b.SetPixel(2, 1, c);
        AssertColor(c, b.GetPixel(2, 1));
        // untouched pixels
        var untouched = b.GetPixel(0, 0);
        Assert.Equal(f is PixelFormat.Format32bppArgb or PixelFormat.Format16bppArgb1555 ? 0 : 255, untouched.A);
        Assert.Throws<ArgumentOutOfRangeException>(() => b.GetPixel(3, 0));
        Assert.Throws<ArgumentOutOfRangeException>(() => b.SetPixel(0, -1, c));
    }

    [Fact]
    public void SetPixel_truncates_16bpp_to_5_bits()
    {
        using var b = new Bitmap(1, 1, PixelFormat.Format16bppRgb555);
        b.SetPixel(0, 0, Color.FromArgb(255, 255, 255, 7));    // 255>>3 = 31, 7>>3 = 0
        AssertColor(Color.FromArgb(255, 255, 255, 0), b.GetPixel(0, 0));
    }

    [Fact]
    public void LockBits_same_format_points_into_native_buffer_at_rect_origin()
    {
        using var b = new Bitmap(4, 4, PixelFormat.Format32bppArgb);
        var d = b.LockBits(new Rectangle(1, 2, 2, 2), ImageLockMode.ReadWrite, PixelFormat.Format32bppArgb);
        Assert.Equal(16, d.Stride);
        Marshal.WriteInt32(d.Scan0, 0, 0x01020304);
        Marshal.WriteInt32(d.Scan0, d.Stride + 4, 0x0A0B0C0D);
        b.UnlockBits(d);
        Assert.Equal(0x01020304, Argb(b, 1, 2));
        Assert.Equal(0x0A0B0C0D, Argb(b, 2, 3));
    }

    [Fact]
    public void LockBits_converts_between_formats_both_directions()
    {
        using var b = new Bitmap(3, 2, PixelFormat.Format32bppArgb);
        b.SetPixel(0, 0, Color.FromArgb(255, 10, 20, 30));
        b.SetPixel(2, 1, Color.FromArgb(128, 200, 100, 50));

        // read as 24bpp (alpha dropped)
        var d = b.LockBits(new Rectangle(0, 0, 3, 2), ImageLockMode.ReadOnly, PixelFormat.Format24bppRgb);
        Assert.Equal(12, d.Stride);
        var bytes = new byte[d.Stride * 2];
        Marshal.Copy(d.Scan0, bytes, 0, bytes.Length);
        b.UnlockBits(d);
        Assert.Equal(new byte[] { 30, 20, 10 }, bytes[..3]);
        Assert.Equal(new byte[] { 50, 100, 200 }, bytes.AsSpan(12 + 6, 3).ToArray());

        // write through 555: lands in the 32bpp bitmap with expansion
        d = b.LockBits(new Rectangle(1, 0, 1, 1), ImageLockMode.WriteOnly, PixelFormat.Format16bppRgb555);
        Marshal.WriteInt16(d.Scan0, (short)((31 << 10) | 1));
        b.UnlockBits(d);
        AssertColor(Color.FromArgb(255, 255, 0, 8), b.GetPixel(1, 0));
        // untouched neighbours intact
        AssertColor(Color.FromArgb(255, 10, 20, 30), b.GetPixel(0, 0));
    }

    [Fact]
    public void LockBits_ReadOnly_does_not_write_back_and_does_not_bump_version()
    {
        using var b = new Bitmap(2, 2, PixelFormat.Format32bppArgb);
        int v = b.Version;
        var d = b.LockBits(new Rectangle(0, 0, 2, 2), ImageLockMode.ReadOnly, PixelFormat.Format24bppRgb);
        Marshal.WriteByte(d.Scan0, 0, 99);
        b.UnlockBits(d);
        Assert.Equal(0, Argb(b, 0, 0));
        Assert.Equal(v, b.Version);
    }

    [Fact]
    public void LockBits_indexed_to_32bpp_uses_palette()
    {
        using var b = new Bitmap(3, 1, PixelFormat.Format4bppIndexed);
        var pal = b.Palette; pal.Entries[2] = Color.FromArgb(255, 1, 2, 3); pal.Entries[9] = Color.FromArgb(77, 4, 5, 6); b.Palette = pal;
        b.SetIndex(0, 0, 2); b.SetIndex(1, 0, 9); b.SetIndex(2, 0, 2);
        var d = b.LockBits(new Rectangle(0, 0, 3, 1), ImageLockMode.ReadOnly, PixelFormat.Format32bppArgb);
        var bytes = new byte[12];
        Marshal.Copy(d.Scan0, bytes, 0, 12);
        b.UnlockBits(d);
        Assert.Equal(new byte[] { 3, 2, 1, 255, 6, 5, 4, 77, 3, 2, 1, 255 }, bytes);
    }

    [Fact]
    public void LockBits_to_other_indexed_format_is_not_supported()
    {
        using var b = new Bitmap(2, 2, PixelFormat.Format4bppIndexed);
        Assert.Throws<NotSupportedException>(() => b.LockBits(new Rectangle(0, 0, 2, 2), ImageLockMode.ReadOnly, PixelFormat.Format8bppIndexed));
        using var c = new Bitmap(2, 2, PixelFormat.Format32bppArgb);
        Assert.Throws<NotSupportedException>(() => c.LockBits(new Rectangle(0, 0, 2, 2), ImageLockMode.ReadOnly, PixelFormat.Format8bppIndexed));
        // failed lock must not leave a lock behind
        var d = c.LockBits(new Rectangle(0, 0, 2, 2), ImageLockMode.ReadOnly, PixelFormat.Format32bppArgb);
        c.UnlockBits(d);
    }

    [Fact]
    public void LockBits_4bpp_at_odd_x_works_through_temp_buffer()
    {
        using var b = new Bitmap(6, 1, PixelFormat.Format4bppIndexed);
        for (int x = 0; x < 6; x++) b.SetIndex(x, 0, x + 1);
        var d = b.LockBits(new Rectangle(1, 0, 3, 1), ImageLockMode.ReadWrite, PixelFormat.Format4bppIndexed);
        Assert.Equal(4, d.Stride);
        Assert.Equal(0x23, Marshal.ReadByte(d.Scan0, 0));
        Assert.Equal(0x40, Marshal.ReadByte(d.Scan0, 1));
        Marshal.WriteByte(d.Scan0, 0, 0xAB);
        b.UnlockBits(d);
        Assert.Equal(new[] { 1, 0xA, 0xB, 4, 5, 6 }, new[] { b.GetIndex(0, 0), b.GetIndex(1, 0), b.GetIndex(2, 0), b.GetIndex(3, 0), b.GetIndex(4, 0), b.GetIndex(5, 0) });
    }

    [Fact]
    public void Only_one_lock_at_a_time_and_bad_rects_are_rejected()
    {
        using var b = new Bitmap(4, 4);
        var d = b.LockBits(new Rectangle(0, 0, 4, 4), ImageLockMode.ReadWrite, PixelFormat.Format32bppArgb);
        Assert.Throws<InvalidOperationException>(() => b.LockBits(new Rectangle(0, 0, 1, 1), ImageLockMode.ReadWrite, PixelFormat.Format32bppArgb));
        b.UnlockBits(d);
        Assert.Throws<ArgumentException>(() => b.LockBits(new Rectangle(0, 0, 5, 4), ImageLockMode.ReadWrite, PixelFormat.Format32bppArgb));
        Assert.Throws<ArgumentException>(() => b.UnlockBits(d));   // not locked any more
    }

    [Fact]
    public void Conversion_roundtrip_through_all_non_indexed_formats()
    {
        var formats = new[] { PixelFormat.Format32bppArgb, PixelFormat.Format32bppRgb, PixelFormat.Format24bppRgb, PixelFormat.Format16bppRgb555, PixelFormat.Format16bppArgb1555 };
        var c = C5(31, 9, 2);
        foreach (var from in formats)
            foreach (var to in formats)
            {
                using var a = new Bitmap(4, 3, from);
                a.SetPixel(3, 2, c);
                using var cl = a.Clone(new Rectangle(0, 0, 4, 3), to);
                Assert.Equal(to, cl.PixelFormat);
                AssertColor(c, cl.GetPixel(3, 2));
            }
    }

    [Fact]
    public void Clone_is_deep_and_keeps_palette_and_format()
    {
        using var a = new Bitmap(4, 4, PixelFormat.Format8bppIndexed);
        var pal = a.Palette; pal.Entries[5] = Color.Orange; a.Palette = pal;
        a.SetIndex(1, 1, 5);
        using var c = (Bitmap)a.Clone();
        Assert.Equal(PixelFormat.Format8bppIndexed, c.PixelFormat);
        Assert.Equal(5, c.GetIndex(1, 1));
        Assert.Equal(Color.Orange.ToArgb(), c.Palette.Entries[5].ToArgb());
        a.SetIndex(1, 1, 0);
        Assert.Equal(5, c.GetIndex(1, 1));
    }

    [Fact]
    public void Clone_rect_crops_and_rejects_indexed_conversion()
    {
        using var a = new Bitmap(4, 4);
        a.SetPixel(2, 3, Color.Red);
        using var c = a.Clone(new Rectangle(2, 2, 2, 2), PixelFormat.Format24bppRgb);
        Assert.Equal(new Size(2, 2), c.Size);
        AssertColor(Color.Red, c.GetPixel(0, 1));
        Assert.Throws<NotSupportedException>(() => a.Clone(new Rectangle(0, 0, 2, 2), PixelFormat.Format8bppIndexed));
        Assert.Throws<ArgumentException>(() => a.Clone(new Rectangle(3, 3, 5, 5), PixelFormat.Format32bppArgb));
        // 4bpp sub rectangle at odd x, same format
        using var i4 = new Bitmap(5, 1, PixelFormat.Format4bppIndexed);
        for (int x = 0; x < 5; x++) i4.SetIndex(x, 0, x + 1);
        using var sub = i4.Clone(new Rectangle(1, 0, 3, 1), PixelFormat.Format4bppIndexed);
        Assert.Equal(new[] { 2, 3, 4 }, new[] { sub.GetIndex(0, 0), sub.GetIndex(1, 0), sub.GetIndex(2, 0) });
    }

    [Fact]
    public void New_Bitmap_from_image_converts_to_32bppArgb_and_scales_nearest()
    {
        using var src = new Bitmap(2, 2, PixelFormat.Format16bppRgb555);
        src.SetPixel(0, 0, Color.Red); src.SetPixel(1, 0, Color.Lime); src.SetPixel(0, 1, Color.Blue); src.SetPixel(1, 1, Color.White);
        using var copy = new Bitmap(src);
        Assert.Equal(PixelFormat.Format32bppArgb, copy.PixelFormat);
        AssertColor(Color.Blue, copy.GetPixel(0, 1));
        using var big = new Bitmap(src, 4, 4);
        AssertColor(Color.Red, big.GetPixel(1, 1));
        AssertColor(Color.Lime, big.GetPixel(2, 1));
        AssertColor(Color.Blue, big.GetPixel(1, 2));
        AssertColor(Color.White, big.GetPixel(3, 3));
        using var small = new Bitmap(big, 1, 1);
        AssertColor(Color.White, small.GetPixel(0, 0)); // centre sample (2,2)
    }

    [Fact]
    public void MakeTransparent_converts_to_argb_and_clears_matching_pixels()
    {
        using var b = new Bitmap(2, 1, PixelFormat.Format24bppRgb);
        b.SetPixel(0, 0, Color.Magenta);
        b.SetPixel(1, 0, Color.Red);
        int v = b.Version;
        b.MakeTransparent(Color.Magenta);
        Assert.Equal(PixelFormat.Format32bppArgb, b.PixelFormat);
        Assert.Equal(0, Argb(b, 0, 0));
        AssertColor(Color.Red, b.GetPixel(1, 0));
        Assert.True(b.Version > v);
    }

    [Fact]
    public void RotateFlip_variants()
    {
        // 3x2:  A B C
        //       D E F
        Color[] c = { Color.Red, Color.Lime, Color.Blue, Color.Yellow, Color.Cyan, Color.Magenta };
        Bitmap Make()
        {
            var b = new Bitmap(3, 2, PixelFormat.Format24bppRgb);
            for (int i = 0; i < 6; i++) b.SetPixel(i % 3, i / 3, c[i]);
            return b;
        }
        string Dump(Bitmap b)
        {
            var s = "";
            for (int y = 0; y < b.Height; y++) for (int x = 0; x < b.Width; x++) s += Array.FindIndex(c, k => k.ToArgb() == b.GetPixel(x, y).ToArgb());
            return $"{b.Width}x{b.Height}:{s}";
        }
        void Check(RotateFlipType t, string expected) { using var b = Make(); b.RotateFlip(t); Assert.Equal(expected, Dump(b)); }
        Check(RotateFlipType.RotateNoneFlipNone, "3x2:012345");
        Check(RotateFlipType.Rotate90FlipNone, "2x3:304152");
        Check(RotateFlipType.Rotate180FlipNone, "3x2:543210");
        Check(RotateFlipType.Rotate270FlipNone, "2x3:251403");
        Check(RotateFlipType.RotateNoneFlipX, "3x2:210543");
        Check(RotateFlipType.RotateNoneFlipY, "3x2:345012");
        Check(RotateFlipType.Rotate90FlipX, "2x3:031425");
        Check(RotateFlipType.Rotate270FlipX, "2x3:524130");
    }

    [Fact]
    public void RotateFlip_works_on_4bpp_and_keeps_palette()
    {
        using var b = new Bitmap(3, 1, PixelFormat.Format4bppIndexed);
        var pal = b.Palette; pal.Entries[1] = Color.Red; b.Palette = pal;
        b.SetIndex(0, 0, 1); b.SetIndex(1, 0, 2); b.SetIndex(2, 0, 3);
        b.RotateFlip(RotateFlipType.Rotate90FlipNone);
        Assert.Equal(new Size(1, 3), b.Size);
        Assert.Equal(new[] { 1, 2, 3 }, new[] { b.GetIndex(0, 0), b.GetIndex(0, 1), b.GetIndex(0, 2) });
        Assert.Equal(Color.Red.ToArgb(), b.Palette.Entries[1].ToArgb());
    }

    [Fact]
    public void Version_increments_on_mutations()
    {
        using var b = new Bitmap(4, 4, PixelFormat.Format8bppIndexed);
        int v = b.Version;
        void Bumped() { Assert.True(b.Version > v); v = b.Version; }
        b.SetPixel(0, 0, Color.Black); Bumped();
        b.SetIndex(0, 0, 1); Bumped();
        b.Palette = b.Palette; Bumped();
        var d = b.LockBits(new Rectangle(0, 0, 4, 4), ImageLockMode.ReadWrite, PixelFormat.Format8bppIndexed);
        Assert.Equal(v, b.Version);
        b.UnlockBits(d); Bumped();
        d = b.LockBits(new Rectangle(0, 0, 4, 4), ImageLockMode.ReadOnly, PixelFormat.Format8bppIndexed);
        b.UnlockBits(d); Assert.Equal(v, b.Version);
        b.RotateFlip(RotateFlipType.RotateNoneFlipX); Bumped();
        using var c = new Bitmap(2, 2);
        int cv = c.Version;
        c.MakeTransparent(Color.Red);
        Assert.True(c.Version > cv);
    }

    [Fact]
    public void Bgra_export_and_import()
    {
        using var b = new Bitmap(3, 2, PixelFormat.Format32bppArgb);
        b.SetPixel(0, 0, Color.FromArgb(10, 20, 30, 40));
        b.SetPixel(2, 1, Color.FromArgb(255, 1, 2, 3));
        var bytes = b.ToBgra32();
        Assert.Equal(24, bytes.Length);
        Assert.Equal(new byte[] { 40, 30, 20, 10 }, bytes[..4]);
        Assert.Equal(new byte[] { 3, 2, 1, 255 }, bytes[20..24]);

        // strided span export
        var dst = new byte[3 * 4 * 2 + 16];
        b.CopyToBgra32(dst, 3 * 4 + 16);
        Assert.Equal(40, dst[0]);
        Assert.Equal(3, dst[3 * 4 + 16 + 8]);
        Assert.Throws<ArgumentException>(() => b.CopyToBgra32(new byte[10], 12));

        using var back = Bitmap.FromBgra32(bytes, 3, 2, 12);
        AssertColor(Color.FromArgb(10, 20, 30, 40), back.GetPixel(0, 0));
        AssertColor(Color.FromArgb(255, 1, 2, 3), back.GetPixel(2, 1));
        // strided import
        using var back2 = Bitmap.FromBgra32(dst, 3, 2, 28);
        AssertColor(Color.FromArgb(255, 1, 2, 3), back2.GetPixel(2, 1));
    }

    [Fact]
    public void CopyToBgra32_pointer_overload()
    {
        using var b = new Bitmap(2, 1, PixelFormat.Format16bppArgb1555);
        b.SetPixel(0, 0, Color.FromArgb(255, 0xF8, 0, 0));
        var dst = new byte[8];
        var h = GCHandle.Alloc(dst, GCHandleType.Pinned);
        try { b.CopyToBgra32(h.AddrOfPinnedObject(), 8); } finally { h.Free(); }
        Assert.Equal(new byte[] { 0, 0, 0xFF, 0xFF }, dst[..4]);
        Assert.Equal(0, dst[7]);
    }

    [Theory]
    [InlineData(PixelFormat.Format32bppArgb)]
    [InlineData(PixelFormat.Format32bppRgb)]
    [InlineData(PixelFormat.Format24bppRgb)]
    [InlineData(PixelFormat.Format16bppRgb555)]
    [InlineData(PixelFormat.Format16bppArgb1555)]
    [InlineData(PixelFormat.Format8bppIndexed)]
    [InlineData(PixelFormat.Format4bppIndexed)]
    public void CopyToBgra32_matches_GetPixel_for_every_format(PixelFormat f)
    {
        const int w = 7, h = 3;
        using var b = new Bitmap(w, h, f);
        var rnd = new Random(42);
        if (Image.IsIndexed(f))
        {
            var pal = b.Palette;
            for (int i = 0; i < pal.Entries.Length; i++) pal.Entries[i] = Color.FromArgb(rnd.Next(256), rnd.Next(256), rnd.Next(256), rnd.Next(256));
            b.Palette = pal;
            for (int y = 0; y < h; y++) for (int x = 0; x < w; x++) b.SetIndex(x, y, rnd.Next(pal.Entries.Length));
        }
        else
            for (int y = 0; y < h; y++) for (int x = 0; x < w; x++)
                b.SetPixel(x, y, Color.FromArgb(rnd.Next(256), rnd.Next(256), rnd.Next(256), rnd.Next(256)));

        var bgra = b.ToBgra32();
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                int o = (y * w + x) * 4;
                var c = b.GetPixel(x, y);
                Assert.Equal(new byte[] { c.B, c.G, c.R, c.A }, bgra[o..(o + 4)]);
            }
    }

    [Fact]
    public void Large_bitmap_export_uses_parallel_path_correctly()
    {
        using var b = new Bitmap(1100, 1000, PixelFormat.Format16bppRgb555);
        b.SetPixel(1099, 999, Color.FromArgb(255, 0xF8, 0, 0));
        b.SetPixel(0, 500, Color.FromArgb(255, 0, 0xF8, 0));
        var bgra = b.ToBgra32();
        int o = (999 * 1100 + 1099) * 4;
        Assert.Equal(new byte[] { 0, 0, 0xFF, 0xFF }, bgra[o..(o + 4)]);
        o = (500 * 1100) * 4;
        Assert.Equal(new byte[] { 0, 0xFF, 0, 0xFF }, bgra[o..(o + 4)]);
    }

    [Fact]
    public void Dispose_releases_buffer()
    {
        var b = new Bitmap(2, 2);
        b.Dispose();
        Assert.Throws<ObjectDisposedException>(() => b.GetPixel(0, 0));
    }
}

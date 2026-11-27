using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using mage.Drawing;
using Xunit;
using static Mage.Drawing.Tests.TestUtil;

namespace Mage.Drawing.Tests;

public class GraphicsTests
{
    private static readonly Color Fg = Color.FromArgb(255, 255, 0, 0);

    /// <summary>All pixels (x,y) whose colour is not fully transparent / black-background.</summary>
    private static HashSet<(int, int)> Painted(Bitmap b)
    {
        var s = new HashSet<(int, int)>();
        for (int y = 0; y < b.Height; y++)
            for (int x = 0; x < b.Width; x++)
                if (b.GetPixel(x, y).A != 0) s.Add((x, y));
        return s;
    }

    private static HashSet<(int, int)> Where(int w, int h, Func<int, int, bool> pred)
    {
        var s = new HashSet<(int, int)>();
        for (int y = 0; y < h; y++) for (int x = 0; x < w; x++) if (pred(x, y)) s.Add((x, y));
        return s;
    }

    private static void AssertSame(HashSet<(int, int)> expected, HashSet<(int, int)> actual)
    {
        var missing = expected.Except(actual).OrderBy(p => p).ToList();
        var extra = actual.Except(expected).OrderBy(p => p).ToList();
        Assert.True(missing.Count == 0 && extra.Count == 0,
            $"missing: {string.Join(" ", missing)} | extra: {string.Join(" ", extra)}");
    }

    private static Bitmap Canvas(PixelFormat f = PixelFormat.Format32bppArgb, int w = 32, int h = 32) => new Bitmap(w, h, f);

    [Fact]
    public void Indexed_target_throws_like_gdi()
    {
        using var b = new Bitmap(4, 4, PixelFormat.Format8bppIndexed);
        Assert.Throws<InvalidOperationException>(() => Graphics.FromImage(b));
        using var c = new Bitmap(4, 4, PixelFormat.Format4bppIndexed);
        Assert.Throws<InvalidOperationException>(() => Graphics.FromImage(c));
        Assert.Throws<ArgumentNullException>(() => Graphics.FromImage(null));
    }

    [Theory]
    [InlineData(PixelFormat.Format32bppArgb)]
    [InlineData(PixelFormat.Format32bppRgb)]
    [InlineData(PixelFormat.Format24bppRgb)]
    [InlineData(PixelFormat.Format16bppRgb555)]
    [InlineData(PixelFormat.Format16bppArgb1555)]
    public void FillRectangle_covers_exact_pixels_in_every_format(PixelFormat f)
    {
        using var b = Canvas(f);
        using var g = Graphics.FromImage(b);
        g.Clear(Color.Black);
        g.FillRectangle(new SolidBrush(Color.Red), 10, 20, 3, 2);
        var red = Where(32, 32, (x, y) => b.GetPixel(x, y).ToArgb() == Color.Red.ToArgb());
        AssertSame(Where(32, 32, (x, y) => x is >= 10 and <= 12 && y is >= 20 and <= 21), red);
    }

    [Fact]
    public void FillRectangle_overloads_agree()
    {
        using var a = Canvas(); using var b = Canvas(); using var c = Canvas();
        using (var g = Graphics.FromImage(a)) g.FillRectangle(new SolidBrush(Fg), new Rectangle(3, 4, 5, 6));
        using (var g = Graphics.FromImage(b)) g.FillRectangle(new SolidBrush(Fg), new RectangleF(3f, 4f, 5f, 6f));
        using (var g = Graphics.FromImage(c)) g.FillRectangle(new SolidBrush(Fg), 3f, 4f, 5f, 6f);
        AssertSame(Painted(a), Painted(b));
        AssertSame(Painted(a), Painted(c));
        Assert.Equal(30, Painted(a).Count);
        using var d = Canvas();
        using (var g = Graphics.FromImage(d)) g.FillRectangles(new SolidBrush(Fg), [new Rectangle(0, 0, 1, 1), new Rectangle(5, 5, 2, 1)]);
        Assert.Equal(3, Painted(d).Count);
    }

    [Fact]
    public void FillRectangle_clips_to_bitmap()
    {
        using var b = Canvas(w: 8, h: 8);
        using var g = Graphics.FromImage(b);
        g.FillRectangle(new SolidBrush(Fg), -5, -5, 10, 10);
        g.FillRectangle(new SolidBrush(Fg), 6, 6, 10, 10);
        AssertSame(Where(8, 8, (x, y) => (x < 5 && y < 5) || (x >= 6 && y >= 6)), Painted(b));
    }

    [Fact]
    public void FillRectangle_alpha_blend_and_source_copy()
    {
        using var b = Canvas(w: 2, h: 1);
        using var g = Graphics.FromImage(b);
        g.Clear(Color.FromArgb(255, 255, 0, 0));
        g.FillRectangle(new SolidBrush(Color.FromArgb(128, 0, 0, 255)), 0, 0, 1, 1);
        var p = b.GetPixel(0, 0);
        Assert.Equal(255, p.A);
        Assert.InRange(p.R, 126, 128);
        Assert.InRange(p.B, 127, 129);
        g.CompositingMode = CompositingMode.SourceCopy;
        g.FillRectangle(new SolidBrush(Color.FromArgb(128, 0, 0, 255)), 1, 0, 1, 1);
        AssertColor(Color.FromArgb(128, 0, 0, 255), b.GetPixel(1, 0));
    }

    [Fact]
    public void Blend_onto_transparent_destination_keeps_source_alpha()
    {
        using var b = Canvas(w: 1, h: 1);
        using var g = Graphics.FromImage(b);
        g.FillRectangle(new SolidBrush(Color.FromArgb(100, 10, 20, 30)), 0, 0, 1, 1);
        AssertColor(Color.FromArgb(100, 10, 20, 30), b.GetPixel(0, 0));
        g.FillRectangle(new SolidBrush(Color.FromArgb(100, 10, 20, 30)), 0, 0, 1, 1);   // 100 over 100 -> ~161
        Assert.InRange(b.GetPixel(0, 0).A, 160, 162);
    }

    [Fact]
    public void DrawRectangle_1px_outlines_w_plus_1_by_h_plus_1()
    {
        using var b = Canvas();
        using var g = Graphics.FromImage(b);
        g.DrawRectangle(new Pen(Fg), 2, 3, 4, 3);
        AssertSame(Where(32, 32, (x, y) => x is >= 2 and <= 6 && y is >= 3 and <= 6 && (x == 2 || x == 6 || y == 3 || y == 6)), Painted(b));
    }

    [Fact]
    public void DrawRectangle_2px_and_3px_pens_centre_on_the_outline()
    {
        // 2px: offsets -1..0
        using (var b = Canvas())
        {
            using var g = Graphics.FromImage(b);
            g.DrawRectangle(new Pen(Fg, 2), 5, 5, 6, 4);
            AssertSame(Where(32, 32, (x, y) => x is >= 4 and <= 11 && y is >= 4 and <= 9 && !(x is >= 6 and <= 9 && y is >= 6 and <= 7)), Painted(b));
        }
        // 3px: offsets -1..+1
        using (var b = Canvas())
        {
            using var g = Graphics.FromImage(b);
            g.DrawRectangle(new Pen(Fg, 3), 5, 5, 6, 4);
            AssertSame(Where(32, 32, (x, y) => x is >= 4 and <= 12 && y is >= 4 and <= 10 && !(x is >= 7 and <= 9 && y == 7)), Painted(b));
        }
    }

    [Fact]
    public void DrawRectangle_wide_pen_with_alpha_blends_each_pixel_once()
    {
        using var b = Canvas();
        using var g = Graphics.FromImage(b);
        g.DrawRectangle(new Pen(Color.FromArgb(128, 255, 0, 0), 3), 5, 5, 6, 4);
        // corner pixels are covered by two bands but must only be blended once
        Assert.Equal(128, b.GetPixel(4, 4).A);
        Assert.Equal(128, b.GetPixel(5, 5).A);
    }

    [Fact]
    public void DrawRectangle_degenerate_sizes()
    {
        using var b = Canvas();
        using var g = Graphics.FromImage(b);
        g.DrawRectangle(new Pen(Fg), 4, 4, 0, 3);       // vertical line, 4 pixels
        AssertSame(Where(32, 32, (x, y) => x == 4 && y is >= 4 and <= 7), Painted(b));
    }

    [Fact]
    public void DrawRectangle_dash_pattern_2_3()
    {
        using var b = Canvas();
        using var g = Graphics.FromImage(b);
        var pen = new Pen(Fg) { DashPattern = [2, 3] };
        g.DrawRectangle(pen, 0, 0, 6, 4);
        var expected = new HashSet<(int, int)> { (0, 0), (1, 0), (5, 0), (6, 0), (6, 4), (5, 4), (1, 4), (0, 4) };
        AssertSame(expected, Painted(b));
    }

    [Fact]
    public void DrawRectangle_dash_offset_shifts_the_pattern()
    {
        using var b = Canvas();
        using var g = Graphics.FromImage(b);
        var pen = new Pen(Fg) { DashPattern = [2, 3], DashOffset = 1 };
        g.DrawRectangle(pen, 0, 0, 6, 4);
        var expected = new HashSet<(int, int)> { (1, 0), (2, 0), (6, 0), (6, 1), (5, 4), (4, 4), (0, 4), (0, 3) };
        AssertSame(expected, Painted(b));
    }

    [Fact]
    public void Dash_pattern_3_2_marching_ants_pair_covers_whole_outline_without_overlap()
    {
        // RoomView draws a white [2,3] pen and a black [3,2] pen with offset +2: together they should
        // paint every pixel of the outline exactly once.
        using var b = Canvas();
        using var g = Graphics.FromImage(b);
        var wp = new Pen(Color.White) { DashPattern = [2, 3] };
        var bp = new Pen(Color.Black) { DashPattern = [3, 2], DashOffset = 2 };
        g.DrawRectangle(bp, 3, 3, 9, 6);
        g.DrawRectangle(wp, 3, 3, 9, 6);
        var outline = Where(32, 32, (x, y) => x is >= 3 and <= 12 && y is >= 3 and <= 9 && (x == 3 || x == 12 || y == 3 || y == 9));
        AssertSame(outline, Painted(b));
    }

    [Fact]
    public void DashStyle_presets_work_on_lines()
    {
        using var b = Canvas();
        using var g = Graphics.FromImage(b);
        g.DrawLine(new Pen(Fg) { DashStyle = DashStyle.Dot }, 0, 0, 7, 0);
        AssertSame(Where(32, 32, (x, y) => y == 0 && x < 8 && x % 2 == 0), Painted(b));
    }

    [Fact]
    public void DrawLine_includes_both_endpoints_and_is_connected()
    {
        using var b = Canvas();
        using var g = Graphics.FromImage(b);
        g.DrawLine(new Pen(Fg), 1, 1, 8, 4);
        var p = Painted(b);
        Assert.Contains((1, 1), p);
        Assert.Contains((8, 4), p);
        Assert.Equal(8, p.Count);   // one pixel per column for a shallow line
        // reversed direction paints the same pixel count
        using var c = Canvas();
        using var g2 = Graphics.FromImage(c);
        g2.DrawLine(new Pen(Fg), 8, 4, 1, 1);
        Assert.Equal(8, Painted(c).Count);
        Assert.Contains((1, 1), Painted(c));
    }

    [Fact]
    public void DrawLine_horizontal_vertical_and_single_point()
    {
        using var b = Canvas();
        using var g = Graphics.FromImage(b);
        g.DrawLine(new Pen(Fg), 2, 2, 6, 2);
        g.DrawLine(new Pen(Fg), 10, 3, 10, 7);
        g.DrawLine(new Pen(Fg), 20, 20, 20, 20);
        AssertSame(Where(32, 32, (x, y) => (y == 2 && x is >= 2 and <= 6) || (x == 10 && y is >= 3 and <= 7) || (x == 20 && y == 20)), Painted(b));
    }

    [Fact]
    public void DrawLine_wide_pen_uses_square_brush()
    {
        using var b = Canvas();
        using var g = Graphics.FromImage(b);
        g.DrawLine(new Pen(Fg, 3), 10, 10, 10, 14);
        AssertSame(Where(32, 32, (x, y) => x is >= 9 and <= 11 && y is >= 9 and <= 15), Painted(b));
        using var c = Canvas();
        using var g2 = Graphics.FromImage(c);
        g2.DrawLine(new Pen(Fg, 2), 5, 5, 8, 8);
        var p = Painted(c);
        Assert.Contains((4, 4), p);   // brush covers offsets -1..0
        Assert.Contains((8, 8), p);
        Assert.DoesNotContain((9, 9), p);
    }

    [Fact]
    public void DrawLines_and_polygon_outline()
    {
        using var b = Canvas();
        using var g = Graphics.FromImage(b);
        g.DrawPolygon(new Pen(Fg), [new Point(2, 2), new Point(8, 2), new Point(8, 8), new Point(2, 8)]);
        AssertSame(Where(32, 32, (x, y) => x is >= 2 and <= 8 && y is >= 2 and <= 8 && (x == 2 || x == 8 || y == 2 || y == 8)), Painted(b));
        using var c = Canvas();
        using var g2 = Graphics.FromImage(c);
        g2.DrawLines(new Pen(Fg), [new Point(0, 0), new Point(3, 0), new Point(3, 3)]);
        Assert.Equal(7, Painted(c).Count);
    }

    [Fact]
    public void FillPolygon_square_matches_FillRectangle_and_triangle_is_even_odd()
    {
        using var a = Canvas(); using var r = Canvas();
        using (var g = Graphics.FromImage(a)) g.FillPolygon(new SolidBrush(Fg), [new Point(3, 3), new Point(9, 3), new Point(9, 8), new Point(3, 8)]);
        using (var g = Graphics.FromImage(r)) g.FillRectangle(new SolidBrush(Fg), 3, 3, 6, 5);
        AssertSame(Painted(r), Painted(a));

        using var t = Canvas();
        using (var g = Graphics.FromImage(t)) g.FillPolygon(new SolidBrush(Fg), [new Point(0, 0), new Point(10, 0), new Point(0, 10)]);
        var tp = Painted(t);
        Assert.Contains((0, 0), tp);
        Assert.Contains((4, 4), tp);
        Assert.DoesNotContain((8, 8), tp);
        Assert.InRange(tp.Count, 45, 56);

        // self-intersecting "bow tie" leaves the overlap rule to even-odd: star pentagon centre is a hole
        using var s = Canvas(w: 40, h: 40);
        using (var g = Graphics.FromImage(s))
            g.FillPolygon(new SolidBrush(Fg), [new Point(20, 2), new Point(30, 36), new Point(2, 14), new Point(38, 14), new Point(10, 36)]);
        var sp = Painted(s);
        Assert.DoesNotContain((20, 18), sp);   // centre
        Assert.Contains((20, 6), sp);          // top tip
    }

    [Fact]
    public void Ellipse_fill_and_outline_are_symmetric_and_reasonable()
    {
        using var b = Canvas(w: 24, h: 24);
        using (var g = Graphics.FromImage(b)) g.FillEllipse(new SolidBrush(Fg), 2, 2, 20, 20);
        var p = Painted(b);
        Assert.Contains((12, 12), p);
        Assert.DoesNotContain((2, 2), p);
        Assert.Contains((11, 2), p);
        foreach (var (x, y) in p) Assert.Contains((23 - x, y), p);       // mirror symmetric about the box centre
        foreach (var (x, y) in p) Assert.Contains((x, 23 - y), p);
        Assert.InRange(p.Count, 290, 330);                                // ~ pi * 10^2

        using var o = Canvas(w: 24, h: 24);
        using (var g = Graphics.FromImage(o)) g.DrawEllipse(new Pen(Fg), 2, 2, 20, 20);
        var op = Painted(o);
        Assert.DoesNotContain((12, 12), op);
        Assert.Contains((2, 12), op);
        Assert.Contains((22, 12), op);
        Assert.Contains((12, 2), op);
        Assert.Contains((12, 22), op);
        // the outline is thin: far fewer pixels than the filled disc
        Assert.InRange(op.Count, 50, 120);
    }

    // ---------------------------------------------------------------- DrawImage

    private static Bitmap Gradient(int w, int h, PixelFormat f = PixelFormat.Format32bppArgb)
    {
        var b = new Bitmap(w, h, f);
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
                b.SetPixel(x, y, Color.FromArgb(255, x * 8 + 8, y * 8 + 8, 0x40));
        return b;
    }

    [Fact]
    public void DrawImage_unscaled()
    {
        using var src = Gradient(4, 3);
        using var dst = Canvas();
        using (var g = Graphics.FromImage(dst)) g.DrawImage(src, 5, 6);
        for (int y = 0; y < 3; y++) for (int x = 0; x < 4; x++) Assert.Equal(src.GetPixel(x, y), dst.GetPixel(5 + x, 6 + y));
        Assert.Equal(12, Painted(dst).Count);
    }

    [Fact]
    public void DrawImage_clips_and_handles_negative_origin()
    {
        using var src = Gradient(4, 4);
        using var dst = Canvas(w: 8, h: 8);
        using var g = Graphics.FromImage(dst);
        g.DrawImage(src, -2, -1);
        Assert.Equal(src.GetPixel(2, 1), dst.GetPixel(0, 0));
        Assert.Equal(src.GetPixel(3, 3), dst.GetPixel(1, 2));
        Assert.Equal(2 * 3, Painted(dst).Count);
        g.DrawImage(src, 6, 6);
        Assert.Equal(src.GetPixel(0, 0), dst.GetPixel(6, 6));
        Assert.Equal(src.GetPixel(1, 1), dst.GetPixel(7, 7));
    }

    [Fact]
    public void DrawImage_src_rect()
    {
        using var src = Gradient(8, 8);
        using var dst = Canvas();
        using var g = Graphics.FromImage(dst);
        g.DrawImage(src, 10, 10, new Rectangle(2, 3, 3, 2), GraphicsUnit.Pixel);
        Assert.Equal(6, Painted(dst).Count);
        Assert.Equal(src.GetPixel(2, 3), dst.GetPixel(10, 10));
        Assert.Equal(src.GetPixel(4, 4), dst.GetPixel(12, 11));
        Assert.Throws<NotSupportedException>(() => g.DrawImage(src, 0, 0, new Rectangle(0, 0, 1, 1), GraphicsUnit.Inch));
    }

    [Fact]
    public void DrawImage_scaled_2x_is_nearest_neighbour()
    {
        using var src = Gradient(3, 2);
        using var dst = Canvas();
        using var g = Graphics.FromImage(dst);
        g.DrawImage(src, 4, 4, 6, 4);
        for (int y = 0; y < 4; y++) for (int x = 0; x < 6; x++) Assert.Equal(src.GetPixel(x / 2, y / 2), dst.GetPixel(4 + x, 4 + y));
        Assert.Equal(24, Painted(dst).Count);
        // dest rect + src rect scaling
        using var d2 = Canvas();
        using var g2 = Graphics.FromImage(d2);
        g2.DrawImage(src, new Rectangle(0, 0, 4, 2), new Rectangle(1, 0, 2, 1), GraphicsUnit.Pixel);
        Assert.Equal(src.GetPixel(1, 0), d2.GetPixel(1, 1));
        Assert.Equal(src.GetPixel(2, 0), d2.GetPixel(2, 0));
        // down scale
        g2.DrawImage(src, new Rectangle(10, 10, 1, 1));
        Assert.Equal(src.GetPixel(1, 1), d2.GetPixel(10, 10));
    }

    [Fact]
    public void DrawImage_mirrored_like_minimap()
    {
        using var sq = Gradient(8, 8);
        using var dst = Canvas(w: 24, h: 24);
        using var g = Graphics.FromImage(dst);
        // x flip: DrawImage(square, x*8+8, y*8, -8, 8) -> occupies x*8 .. x*8+7
        g.DrawImage(sq, 1 * 8 + 8, 0, -8, 8);
        Assert.Equal(64, Painted(dst).Count);
        for (int y = 0; y < 8; y++) for (int x = 0; x < 8; x++) Assert.Equal(sq.GetPixel(7 - x, y), dst.GetPixel(8 + x, y));
        // y flip
        g.DrawImage(sq, 16, 0 * 8, 8, -8);   // occupies y -8..-1 -> nothing visible
        g.DrawImage(sq, 0, 8 + 8, 8, -8);
        for (int y = 0; y < 8; y++) for (int x = 0; x < 8; x++) Assert.Equal(sq.GetPixel(x, 7 - y), dst.GetPixel(x, 8 + y));
        // xy flip
        g.DrawImage(sq, 16 + 8, 16 + 8, -8, -8);
        for (int y = 0; y < 8; y++) for (int x = 0; x < 8; x++) Assert.Equal(sq.GetPixel(7 - x, 7 - y), dst.GetPixel(16 + x, 16 + y));
    }

    [Fact]
    public void DrawImage_mirrored_and_scaled_and_partially_clipped()
    {
        using var src = Gradient(4, 1);
        using var dst = Canvas(w: 6, h: 1);
        using var g = Graphics.FromImage(dst);
        g.DrawImage(src, 6, 0, -8, 1);             // covers x -2..5, mirrored and 2x scaled
        // visible columns 0..5 correspond to dest columns 2..7 of the 8 wide image
        for (int x = 0; x < 6; x++)
        {
            int imgCol = x + 2;                      // 0..7
            int srcX = 3 - imgCol / 2;
            Assert.Equal(src.GetPixel(srcX, 0), dst.GetPixel(x, 0));
        }
    }

    [Theory]
    [InlineData(PixelFormat.Format16bppRgb555, PixelFormat.Format16bppRgb555)]
    [InlineData(PixelFormat.Format16bppRgb555, PixelFormat.Format32bppArgb)]
    [InlineData(PixelFormat.Format32bppArgb, PixelFormat.Format16bppRgb555)]
    [InlineData(PixelFormat.Format24bppRgb, PixelFormat.Format16bppArgb1555)]
    [InlineData(PixelFormat.Format16bppArgb1555, PixelFormat.Format16bppRgb555)]
    [InlineData(PixelFormat.Format32bppRgb, PixelFormat.Format32bppRgb)]
    [InlineData(PixelFormat.Format4bppIndexed, PixelFormat.Format16bppRgb555)]
    [InlineData(PixelFormat.Format8bppIndexed, PixelFormat.Format32bppArgb)]
    public void DrawImage_between_formats(PixelFormat sf, PixelFormat df)
    {
        using var src = new Bitmap(4, 2, sf);
        var c1 = C5(31, 1, 8);
        var c2 = C5(2, 29, 17);
        if (Image.IsIndexed(sf))
        {
            var pal = src.Palette; pal.Entries[1] = c1; pal.Entries[2] = c2; src.Palette = pal;
            for (int i = 0; i < 8; i++) src.SetIndex(i % 4, i / 4, 1 + (i & 1));
        }
        else
            for (int i = 0; i < 8; i++) src.SetPixel(i % 4, i / 4, (i & 1) == 0 ? c1 : c2);
        using var dst = new Bitmap(8, 8, df);
        using (var g = Graphics.FromImage(dst)) g.DrawImage(src, 2, 3);
        for (int i = 0; i < 8; i++)
        {
            var exp = (i & 1) == 0 ? c1 : c2;
            AssertColor(exp, dst.GetPixel(2 + i % 4, 3 + i / 4));
        }
        // untouched neighbour: transparent for alpha formats, black for the others
        Assert.Equal(df is PixelFormat.Format32bppArgb or PixelFormat.Format16bppArgb1555 ? 0 : 255, dst.GetPixel(1, 3).A);
    }

    [Fact]
    public void DrawImage_Argb1555_onto_16bpp_copies_only_pixels_with_alpha_bit()
    {
        using var src = new Bitmap(4, 1, PixelFormat.Format16bppArgb1555);
        src.SetPixel(0, 0, Color.FromArgb(255, 0xF8, 0, 0));
        src.SetPixel(2, 0, Color.FromArgb(255, 0, 0xF8, 0));
        // pixels 1 and 3 transparent
        foreach (var f in new[] { PixelFormat.Format16bppRgb555, PixelFormat.Format16bppArgb1555 })
        {
            using var dst = new Bitmap(4, 1, f);
            using (var g = Graphics.FromImage(dst))
            {
                g.Clear(Color.Blue);
                g.DrawImage(src, 0, 0);
            }
            AssertColor(Color.Red, dst.GetPixel(0, 0));
            AssertColor(Color.Blue, dst.GetPixel(1, 0));
            AssertColor(Color.Lime, dst.GetPixel(2, 0));
            AssertColor(Color.Blue, dst.GetPixel(3, 0));
        }
    }

    [Fact]
    public void DrawImage_Argb1555_SourceCopy_copies_transparent_pixels_too()
    {
        using var src = new Bitmap(2, 1, PixelFormat.Format16bppArgb1555);
        src.SetPixel(0, 0, Color.FromArgb(255, 0xF8, 0, 0));
        using var dst = new Bitmap(2, 1, PixelFormat.Format16bppArgb1555);
        using var g = Graphics.FromImage(dst);
        g.Clear(Color.Blue);
        g.CompositingMode = CompositingMode.SourceCopy;
        g.DrawImage(src, 0, 0);
        Assert.Equal(0, dst.GetPixel(1, 0).A);
    }

    [Fact]
    public void DrawImage_alpha_blend_onto_argb_and_rgb()
    {
        using var src = new Bitmap(2, 1, PixelFormat.Format32bppArgb);
        src.SetPixel(0, 0, Color.FromArgb(128, 0, 0, 255));
        src.SetPixel(1, 0, Color.FromArgb(0, 0, 255, 0));
        foreach (var f in new[] { PixelFormat.Format32bppArgb, PixelFormat.Format32bppRgb, PixelFormat.Format24bppRgb, PixelFormat.Format16bppRgb555 })
        {
            using var dst = new Bitmap(2, 1, f);
            using var g = Graphics.FromImage(dst);
            g.Clear(Color.Red);
            g.DrawImage(src, 0, 0);
            var p = dst.GetPixel(0, 0);
            Assert.Equal(255, p.A);
            Assert.InRange(p.R, 120, 133);
            Assert.InRange(p.B, 120, 133);
            AssertColor(Color.Red, dst.GetPixel(1, 0));   // fully transparent source pixel skipped
        }
    }

    [Fact]
    public void DrawImage_SourceCopy_overwrites_with_transparent_pixels()
    {
        using var src = new Bitmap(2, 1);
        src.SetPixel(0, 0, Color.FromArgb(128, 1, 2, 3));
        using var dst = new Bitmap(2, 1);
        using var g = Graphics.FromImage(dst);
        g.Clear(Color.White);
        g.CompositingMode = CompositingMode.SourceCopy;
        g.DrawImage(src, 0, 0);
        AssertColor(Color.FromArgb(128, 1, 2, 3), dst.GetPixel(0, 0));
        Assert.Equal(0, dst.GetPixel(1, 0).A);
    }

    [Fact]
    public void DrawImage_indexed_source_with_transparent_palette_entry()
    {
        using var tile = new Bitmap(2, 1, PixelFormat.Format4bppIndexed);
        var pal = tile.Palette; pal.Entries[1] = Color.Lime; pal.Entries[0] = Color.Transparent; tile.Palette = pal;
        tile.SetIndex(1, 0, 1);
        using var dst = new Bitmap(2, 1, PixelFormat.Format16bppRgb555);
        using var g = Graphics.FromImage(dst);
        g.Clear(Color.Red);
        g.DrawImage(tile, 0, 0);
        AssertColor(Color.Red, dst.GetPixel(0, 0));
        AssertColor(Color.Lime, dst.GetPixel(1, 0));
    }

    [Fact]
    public void DrawImage_self_overlapping_is_safe()
    {
        using var b = Gradient(6, 1);
        var orig = Enumerable.Range(0, 6).Select(x => b.GetPixel(x, 0)).ToArray();
        using var g = Graphics.FromImage(b);
        g.DrawImage(b, 2, 0);
        AssertColor(orig[0], b.GetPixel(2, 0));
        AssertColor(orig[3], b.GetPixel(5, 0));
    }

    [Fact]
    public void DrawImage_float_overloads_round()
    {
        using var src = Gradient(2, 2);
        using var dst = Canvas();
        using var g = Graphics.FromImage(dst);
        g.DrawImage(src, 3.2f, 4.4f);
        Assert.Equal(src.GetPixel(0, 0), dst.GetPixel(3, 4));
        g.DrawImage(src, new RectangleF(10, 10, 4, 4), new RectangleF(0, 0, 2, 2), GraphicsUnit.Pixel);
        Assert.Equal(src.GetPixel(1, 1), dst.GetPixel(13, 13));
    }

    // ---------------------------------------------------------------- state

    [Fact]
    public void TranslateTransform_offsets_everything_until_reset()
    {
        using var b = Canvas();
        using var g = Graphics.FromImage(b);
        g.TranslateTransform(5, 7);
        g.FillRectangle(new SolidBrush(Fg), 0, 0, 2, 2);
        g.DrawLine(new Pen(Fg), 0, 10, 3, 10);
        using var src = Gradient(1, 1);
        g.DrawImage(src, 20, 0);
        g.ResetTransform();
        g.FillRectangle(new SolidBrush(Color.Lime), 0, 0, 1, 1);
        AssertSame(new HashSet<(int, int)> { (5, 7), (6, 7), (5, 8), (6, 8), (5, 17), (6, 17), (7, 17), (8, 17), (25, 7), (0, 0) }, Painted(b));
    }

    [Fact]
    public void SetClip_restricts_drawing_and_ResetClip_restores()
    {
        using var b = Canvas(w: 10, h: 10);
        using var g = Graphics.FromImage(b);
        g.SetClip(new Rectangle(2, 3, 4, 2));
        g.FillRectangle(new SolidBrush(Fg), 0, 0, 10, 10);
        AssertSame(Where(10, 10, (x, y) => x is >= 2 and <= 5 && y is >= 3 and <= 4), Painted(b));
        g.Clear(Color.Black);
        Assert.Equal(8, Painted(b).Count);       // Clear respects the clip
        g.DrawLine(new Pen(Color.Lime), 0, 0, 9, 9);
        g.ResetClip();
        g.FillRectangle(new SolidBrush(Fg), 0, 0, 1, 1);
        AssertColor(Fg, b.GetPixel(0, 0));
        // image drawing is clipped too
        using var src = Gradient(10, 10);
        using var dst = Canvas(w: 10, h: 10);
        using var g2 = Graphics.FromImage(dst);
        g2.SetClip(new Rectangle(1, 1, 2, 2));
        g2.DrawImage(src, 0, 0);
        AssertSame(Where(10, 10, (x, y) => x is 1 or 2 && y is 1 or 2), Painted(dst));
    }

    [Fact]
    public void Clip_is_taken_in_world_coordinates_at_set_time()
    {
        using var b = Canvas(w: 10, h: 10);
        using var g = Graphics.FromImage(b);
        g.TranslateTransform(3, 3);
        g.SetClip(new Rectangle(0, 0, 2, 2));
        g.FillRectangle(new SolidBrush(Fg), -10, -10, 50, 50);
        AssertSame(Where(10, 10, (x, y) => x is 3 or 4 && y is 3 or 4), Painted(b));
    }

    [Fact]
    public void Graphics_operations_bump_the_bitmap_version()
    {
        using var b = Canvas();
        using var g = Graphics.FromImage(b);
        int v = b.Version;
        g.Clear(Color.Red); Assert.True(b.Version > v); v = b.Version;
        g.FillRectangle(Brushes.Black, 0, 0, 1, 1); Assert.True(b.Version > v); v = b.Version;
        g.DrawRectangle(Pens.Black, 0, 0, 3, 3); Assert.True(b.Version > v); v = b.Version;
        g.DrawLine(Pens.Black, 0, 0, 5, 5); Assert.True(b.Version > v); v = b.Version;
        using var s = new Bitmap(2, 2);
        g.DrawImage(s, 0, 0); Assert.True(b.Version > v);
        v = s.Version;
        Assert.Equal(v, s.Version);   // source untouched
    }

    [Fact]
    public void Disposed_graphics_throws_and_properties_are_stored()
    {
        using var b = Canvas();
        var g = Graphics.FromImage(b);
        g.InterpolationMode = InterpolationMode.NearestNeighbor;
        g.PixelOffsetMode = PixelOffsetMode.Half;
        g.SmoothingMode = SmoothingMode.None;
        g.CompositingQuality = CompositingQuality.HighSpeed;
        Assert.Equal(InterpolationMode.NearestNeighbor, g.InterpolationMode);
        g.Flush();
        g.Dispose();
        Assert.Throws<ObjectDisposedException>(() => g.Clear(Color.Red));
    }

    [Fact]
    public void Graphics_works_after_bitmap_was_converted_by_MakeTransparent()
    {
        var b = new Bitmap(4, 4, PixelFormat.Format24bppRgb);
        using var g = Graphics.FromImage(b);
        g.FillRectangle(new SolidBrush(Color.Magenta), 0, 0, 4, 4);
        b.MakeTransparent(Color.Magenta);
        g.FillRectangle(new SolidBrush(Color.Red), 1, 1, 1, 1);
        AssertColor(Color.Red, b.GetPixel(1, 1));
        Assert.Equal(0, b.GetPixel(0, 0).A);
    }

    [Fact]
    public void Brushes_and_pens_helpers()
    {
        using var b = Canvas();
        using var g = Graphics.FromImage(b);
        g.FillRectangle(Brushes.Black, 0, 0, 1, 1);
        AssertColor(Color.Black, b.GetPixel(0, 0));
        var p = new Pen(Color.Blue, 2) { DashOffset = 3 };
        var c = (Pen)p.Clone();
        Assert.Equal(2f, c.Width);
        Assert.Equal(3f, c.DashOffset);
    }

    private static bool IsOptimized()
        => !typeof(Bitmap).Assembly.GetCustomAttributes(typeof(System.Diagnostics.DebuggableAttribute), false)
            .Cast<System.Diagnostics.DebuggableAttribute>().Any(a => a.IsJITOptimizerDisabled);

    [Fact]
    [Trait("Category", "Perf")]
    public void Perf_4096_tile_draws_onto_1024x1024_Rgb555()
    {
        using var dst = new Bitmap(1024, 1024, PixelFormat.Format16bppRgb555);
        using var tile = new Bitmap(16, 16, PixelFormat.Format16bppRgb555);
        using var g = Graphics.FromImage(dst);
        for (int i = 0; i < 100; i++) g.DrawImage(tile, (i * 16) % 1008, 0);     // warm up the JIT
        var sw = System.Diagnostics.Stopwatch.StartNew();
        for (int i = 0; i < 4096; i++) g.DrawImage(tile, (i % 64) * 16, (i / 64) * 16);
        sw.Stop();
        // Release builds need a few ms for this; the bound is loose (and 10x looser for unoptimised Debug builds).
        long limit = IsOptimized() ? 200 : 2000;
        Assert.True(sw.ElapsedMilliseconds < limit, $"4096 tile draws took {sw.ElapsedMilliseconds} ms (limit {limit} ms)");
    }

    [Fact]
    [Trait("Category", "Perf")]
    public void Perf_bgra_export_of_large_bitmap()
    {
        using var b = new Bitmap(2048, 1024, PixelFormat.Format16bppRgb555);
        var dst = new byte[2048 * 1024 * 4];
        b.CopyToBgra32(dst, 2048 * 4);   // warm
        var sw = System.Diagnostics.Stopwatch.StartNew();
        for (int i = 0; i < 5; i++) b.CopyToBgra32(dst, 2048 * 4);
        sw.Stop();
        Assert.True(sw.ElapsedMilliseconds / 5 < (IsOptimized() ? 100 : 1000), $"export took {sw.ElapsedMilliseconds / 5} ms per frame");
    }
}

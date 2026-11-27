using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Layout;
using mage.Controls;
using System;
using System.Collections.Generic;
using System.Linq;
using Xunit;
using DColor = System.Drawing.Color;

namespace mage.Desktop.Tests;

public class ColorControlTests
{
    private static Window Host(Control c, double width = 300, double height = 120)
    {
        c.HorizontalAlignment = HorizontalAlignment.Left;
        c.VerticalAlignment = VerticalAlignment.Top;
        var w = new Window { Width = width, Height = height, Content = c };
        w.Show();
        HeadlessTestHelper.Pump();
        return w;
    }

    // ---- ColorBar -----------------------------------------------------------------------------------

    [AvaloniaFact]
    public void ColorBarValuesAndEvents()
    {
        var bar = new ColorBar { Channel = ColorChannel.Green };
        int changed = 0;
        bar.ValueChanged += (_, _) => changed++;
        bar.Green = 10;
        Assert.Equal(10, bar.Value);
        Assert.Equal(1, changed);
        bar.Red = 5;              // other channel: no event (like the original)
        Assert.Equal(1, changed);
        bar.Value = 99;           // clamped to 31
        Assert.Equal(31, bar.Value);
        bar.SetColor(1, 2, 3);    // SetColor raises no events
        Assert.Equal(1, bar.Red); Assert.Equal(2, bar.Green); Assert.Equal(3, bar.Blue);
        Assert.Equal(2, changed);
        Assert.Equal(DColor.FromArgb((1 << 3) | (1 >> 2), (2 << 3) | (2 >> 2), (3 << 3) | (3 >> 2)), bar.SelectedColor);
        bar.Value = -4;
        Assert.Equal(0, bar.Value);
    }

    [AvaloniaFact]
    public void ColorBarMouseMapsXToValueAndCommits()
    {
        var bar = new ColorBar { Channel = ColorChannel.Red, MarkerWidth = 4, Width = 100, Height = 20 };
        var w = Host(bar);
        int changed = 0, committed = 0;
        bar.ValueChanged += (_, _) => changed++;
        bar.ValueCommitted += (_, _) => committed++;

        w.MouseDown(new Point(50, 10), MouseButton.Left);
        int travel = 96;
        int expected = ((50 - 2) * 31 + travel / 2) / travel;
        Assert.Equal(expected, bar.Value);
        Assert.Equal(0, committed);
        w.MouseMove(new Point(500, 10), RawInputModifiers.LeftMouseButton);   // dragging beyond the end clamps
        Assert.Equal(31, bar.Value);
        w.MouseUp(new Point(500, 10), MouseButton.Left);
        Assert.Equal(1, committed);
        Assert.True(changed >= 2);

        w.MouseDown(new Point(0, 10), MouseButton.Left);
        Assert.Equal(0, bar.Value);
        w.MouseUp(new Point(0, 10), MouseButton.Left);
        w.Close();
    }

    [AvaloniaFact]
    public void ColorBarKeyboard()
    {
        var bar = new ColorBar { Channel = ColorChannel.Blue, Width = 100, Height = 20 };
        var w = Host(bar);
        bar.Focus();
        int committed = 0;
        bar.ValueCommitted += (_, _) => committed++;
        w.KeyPress(Key.Right, RawInputModifiers.None, PhysicalKey.ArrowRight, null);
        Assert.Equal(1, bar.Value);
        w.KeyPress(Key.Right, RawInputModifiers.Control, PhysicalKey.ArrowRight, null);
        Assert.Equal(5, bar.Value);
        w.KeyPress(Key.End, RawInputModifiers.None, PhysicalKey.End, null);
        Assert.Equal(31, bar.Value);
        w.KeyPress(Key.Home, RawInputModifiers.None, PhysicalKey.Home, null);
        Assert.Equal(0, bar.Value);
        w.KeyPress(Key.Left, RawInputModifiers.None, PhysicalKey.ArrowLeft, null);
        Assert.Equal(0, bar.Value);
        Assert.Equal(5, committed);
        w.Close();
    }

    [AvaloniaFact]
    public void ColorBarRendersARampAndMarker()
    {
        var bar = new ColorBar { Channel = ColorChannel.Red, Width = 256, Height = 20, MarkerColor = DColor.White, BorderColor = DColor.Black };
        bar.SetColor(0, 16, 8);
        var w = Host(bar, 300, 60);
        byte[] shot = RenderUtil.Capture(w, out int sw, out _);
        DColor left = RenderUtil.PixelAt(shot, sw, 8, 10);
        DColor right = RenderUtil.PixelAt(shot, sw, 250, 10);
        Assert.True(left.R < 16 && right.R > 235, $"red ramp left {left} right {right}");
        Assert.True(Math.Abs(left.G - 132) <= 4 && Math.Abs(left.B - 66) <= 4, "G/B stay constant " + left);   // 128 -> 5bit 16 -> 132
        // marker at value 0 is flush left: border column at x = 0
        Assert.Equal(DColor.FromArgb(255, 0, 0, 0), RenderUtil.PixelAt(shot, sw, 0, 10));
        Assert.Equal(DColor.FromArgb(255, 255, 255, 255), RenderUtil.PixelAt(shot, sw, 1, 10));
        w.Close();
    }

    // ---- HsvColorPicker -------------------------------------------------------------------------------

    [Fact]
    public void HsvConversionsRoundTrip()
    {
        foreach ((int r, int g, int b) in new[] { (255, 0, 0), (0, 255, 0), (0, 0, 255), (255, 255, 255), (0, 0, 0), (128, 64, 32), (250, 250, 10) })
        {
            HsvColorPicker.RgbToHsv(r, g, b, out int h, out int s, out int v);
            HsvColorPicker.HsvToRgb(h, s, v, out int r2, out int g2, out int b2);
            Assert.True(Math.Abs(r - r2) <= 6 && Math.Abs(g - g2) <= 6 && Math.Abs(b - b2) <= 6, $"{(r, g, b)} -> {(h, s, v)} -> {(r2, g2, b2)}");
        }
        HsvColorPicker.HsvToRgb(0, 255, 255, out int rr, out int gg, out int bb);
        Assert.Equal((255, 0, 0), (rr, gg, bb));
    }

    [AvaloniaFact]
    public void HsvPickerSetsAndReportsColors()
    {
        var p = new HsvColorPicker();
        int changed = 0;
        p.ColorChanged += (_, _) => changed++;
        p.SetRgb5(0, 31, 0);
        p.GetRgb5(out int r, out int g, out int b);
        Assert.Equal((0, 31, 0), (r, g, b));
        Assert.Equal(1, changed);
        p.SetRgb5(0, 31, 0);       // same colour: no event
        Assert.Equal(1, changed);
        Assert.Equal(DColor.FromArgb(0, 255, 0), p.SelectedColor);
        p.SetColor(DColor.FromArgb(0, 0, 255));
        Assert.Equal(DColor.FromArgb(0, 0, 255), p.SelectedColor);
        p.Hue = 300;               // wraps around 0..255
        Assert.Equal(44, p.Hue);
        p.Saturation = 999; p.Value = -5;
        Assert.Equal(255, p.Saturation);
        Assert.Equal(0, p.Value);
        // black keeps hue/saturation like the original (SetRgb8 with v == 0)
        p.SetHsv(100, 200, 255);
        p.SetRgb8(0, 0, 0);
        Assert.Equal(100, p.Hue);
        Assert.Equal(200, p.Saturation);
    }

    [AvaloniaFact]
    public void HsvPickerMouseSelectsHueSaturationAndValue()
    {
        var p = new HsvColorPicker { Width = 200, Height = 100 };
        var w = Host(p, 260, 140);
        int committed = 0;
        p.ColorCommitted += (_, _) => committed++;
        // matrix is 0..175 wide (200 - bar 20 - gap 4), full height
        w.MouseDown(new Point(0, 0), MouseButton.Left);
        Assert.Equal((0, 255), (p.Hue, p.Saturation));
        w.MouseMove(new Point(175, 99), RawInputModifiers.LeftMouseButton);
        Assert.Equal((255, 0), (p.Hue, p.Saturation));
        w.MouseUp(new Point(175, 99), MouseButton.Left);
        Assert.Equal(1, committed);

        w.MouseDown(new Point(190, 0), MouseButton.Left);   // value bar: top = full value
        Assert.Equal(255, p.Value);
        w.MouseMove(new Point(190, 99), RawInputModifiers.LeftMouseButton);
        Assert.Equal(0, p.Value);
        w.MouseUp(new Point(190, 99), MouseButton.Left);
        Assert.Equal(2, committed);
        w.Close();
    }

    [AvaloniaFact]
    public void HsvPickerRendersHueAndValueGradients()
    {
        var p = new HsvColorPicker { Width = 200, Height = 100 };
        p.SetHsv(0, 255, 255);
        var w = Host(p, 260, 140);
        byte[] shot = RenderUtil.Capture(w, out int sw, out _);
        DColor topLeft = RenderUtil.PixelAt(shot, sw, 6, 3);          // hue 8 = red-orange, saturated (the ring marker covers the corner)
        Assert.True(topLeft.R > 240 && topLeft.G < 70 && topLeft.B < 20, "top-left " + topLeft);
        DColor bottom = RenderUtil.PixelAt(shot, sw, 60, 97);         // saturation 0 = white
        Assert.True(bottom.R > 235 && bottom.G > 235 && bottom.B > 235, "bottom " + bottom);
        DColor barTop = RenderUtil.PixelAt(shot, sw, 197, 2);         // value bar top: marker border / white
        DColor barBottom = RenderUtil.PixelAt(shot, sw, 190, 97);     // bottom: black
        Assert.True(barBottom.R < 15 && barBottom.G < 15, "bar bottom " + barBottom);
        w.Close();
    }

    // ---- DualColorSwatch / DualColorBox / ColorSwatch ----------------------------------------------------

    [AvaloniaFact]
    public void DualSwatchSwapAndSetColorsRaiseEvents()
    {
        var s = new DualColorSwatch { PrimaryColor = DColor.Red, SecondaryColor = DColor.Blue };
        var log = new List<string>();
        s.PrimaryColorChanged += (_, _) => log.Add("P");
        s.SecondaryColorChanged += (_, _) => log.Add("S");
        s.ColorsChanged += (_, _) => log.Add("C");
        s.ColorsSwapped += (_, _) => log.Add("X");
        s.SwapColors();
        Assert.Equal(DColor.Blue, s.PrimaryColor);
        Assert.Equal(DColor.Red, s.SecondaryColor);
        Assert.Equal(new[] { "P", "S", "X", "C" }, log);

        log.Clear();
        s.SetColors(DColor.Blue, DColor.Green);       // only secondary differs
        Assert.Equal(new[] { "S", "C" }, log);
        log.Clear();
        s.SetColors(DColor.Blue, DColor.Green);       // nothing differs
        Assert.Empty(log);
        s.PrimaryColor = DColor.Blue;                 // unchanged: silent
        Assert.Empty(log);
    }

    [AvaloniaFact]
    public void DualSwatchClickOnSecondarySwaps()
    {
        var s = new DualColorSwatch { PrimaryColor = DColor.Red, SecondaryColor = DColor.Blue };
        var w = Host(s, 100, 100);
        int swaps = 0;
        s.ColorsSwapped += (_, _) => swaps++;
        // 60x60: pad 2, box = 55, swatch = 40 -> primary (2,2,40,40), secondary (17,17,40,40)
        w.MouseDown(new Point(10, 10), MouseButton.Left);   // primary only: nothing
        w.MouseUp(new Point(10, 10), MouseButton.Left);
        Assert.Equal(0, swaps);
        w.MouseDown(new Point(50, 50), MouseButton.Left);   // secondary only: swap
        w.MouseUp(new Point(50, 50), MouseButton.Left);
        Assert.Equal(1, swaps);
        Assert.Equal(DColor.Blue, s.PrimaryColor);
        // swap glyph: (primary.Right + 2, secondary.Top - 14, 12, 12) = (44, 3, 12, 12)
        w.MouseDown(new Point(50, 9), MouseButton.Left);
        w.MouseUp(new Point(50, 9), MouseButton.Left);
        Assert.Equal(2, swaps);
        w.Close();
    }

    [AvaloniaFact]
    public void DualSwatchRendersBothColors()
    {
        var s = new DualColorSwatch { PrimaryColor = DColor.FromArgb(200, 20, 20), SecondaryColor = DColor.FromArgb(20, 160, 60) };
        var w = Host(s, 100, 100);
        byte[] shot = RenderUtil.Capture(w, out int sw, out _);
        Assert.Equal(DColor.FromArgb(255, 200, 20, 20), RenderUtil.PixelAt(shot, sw, 10, 10));
        Assert.Equal(DColor.FromArgb(255, 20, 160, 60), RenderUtil.PixelAt(shot, sw, 50, 50));
        w.Close();
    }

    [AvaloniaFact]
    public void DualColorBoxRendersTriangles()
    {
        var b = new DualColorBox { ColorLeft = DColor.FromArgb(255, 0, 0), ColorRight = DColor.FromArgb(0, 0, 255) };
        var w = Host(b, 60, 60);
        byte[] shot = RenderUtil.Capture(w, out int sw, out _);
        DColor topLeft = RenderUtil.PixelAt(shot, sw, 5, 5);
        DColor bottomRight = RenderUtil.PixelAt(shot, sw, 13, 13);
        Assert.True(topLeft.R > 200 && topLeft.B < 60, "top-left " + topLeft);
        Assert.True(bottomRight.B > 200 && bottomRight.R < 60, "bottom-right " + bottomRight);
        Assert.Equal(new Size(18, 18), b.DesiredSize);
        w.Close();
    }

    [AvaloniaFact]
    public void ColorSwatchRaisesClick()
    {
        var s = new ColorSwatch { Color = DColor.Orange };
        var w = Host(s, 60, 60);
        int clicks = 0;
        s.Click += (_, _) => clicks++;
        w.MouseDown(new Point(5, 5), MouseButton.Left);
        w.MouseUp(new Point(5, 5), MouseButton.Left);
        Assert.Equal(1, clicks);
        byte[] shot = RenderUtil.Capture(w, out int sw, out _);
        Assert.Equal(DColor.FromArgb(255, 255, 165, 0), RenderUtil.PixelAt(shot, sw, 12, 12));
        w.Close();
    }

    // ---- RecentColorDisplay ----------------------------------------------------------------------------------

    [AvaloniaFact]
    public void RecentColorsKeepMostRecentFirstWithoutDuplicates()
    {
        var r = new RecentColorDisplay { Capacity = 3 };
        r.AddColor(DColor.Red);
        r.AddColor(DColor.Green);
        r.AddColor(DColor.Blue);
        Assert.Equal(new[] { DColor.Blue, DColor.Green, DColor.Red }.Select(c => c.ToArgb()), r.Colors.Select(c => c.ToArgb()));
        r.AddColor(DColor.Red);                        // moved to the front, not duplicated
        Assert.Equal(DColor.Red.ToArgb(), r.Colors[0].ToArgb());
        Assert.Equal(3, r.Colors.Count);
        r.AddColor(DColor.FromArgb(10, 255, 0, 0));    // alpha is normalised: equals Red
        Assert.Equal(3, r.Colors.Count);
        r.AddColor(DColor.Yellow);                     // capacity 3: oldest (Green) dropped
        Assert.Equal(3, r.Colors.Count);
        Assert.False(r.Contains(DColor.Green));
        Assert.True(r.Contains(DColor.Yellow));
        Assert.True(r.RemoveColor(DColor.Yellow));
        Assert.False(r.RemoveColor(DColor.Yellow));
        r.Capacity = 1;
        Assert.Single(r.Colors);
        r.Clear();
        Assert.Empty(r.Colors);
        r.AddColors(new[] { DColor.Red, DColor.Green });   // PORT-NOTE: the original comment claims "last item most recent" but its Reverse() makes the FIRST one the most recent
        Assert.Equal(DColor.Red.ToArgb(), r.Colors[0].ToArgb());
    }

    [AvaloniaFact]
    public void RecentColorsReportClicksWithButton()
    {
        var r = new RecentColorDisplay { Width = 120, Height = 60 };
        r.AddColors(new[] { DColor.Blue, DColor.Green, DColor.Red });   // first item is the most recent: Blue at index 0 (see PORT-NOTE below)
        var w = Host(r, 200, 100);
        var clicks = new List<RecentColorClickedEventArgs>();
        r.ColorClicked += (_, e) => clicks.Add(e);
        Assert.Equal(8, r.VisibleCapacity);   // (120+2)/25 = 4 columns, (60+2)/25 = 2 rows
        w.MouseDown(new Point(10, 10), MouseButton.Left);
        w.MouseUp(new Point(10, 10), MouseButton.Left);
        w.MouseDown(new Point(35, 10), MouseButton.Right);
        w.MouseUp(new Point(35, 10), MouseButton.Right);
        w.MouseDown(new Point(115, 55), MouseButton.Left);   // empty cell: nothing
        w.MouseUp(new Point(115, 55), MouseButton.Left);
        Assert.Equal(2, clicks.Count);
        Assert.Equal(0, clicks[0].Index);
        Assert.True(clicks[0].IsLeftClick);
        Assert.Equal(DColor.Blue.ToArgb(), clicks[0].Color.ToArgb());
        Assert.Equal(1, clicks[1].Index);
        Assert.True(clicks[1].IsRightClick);
        w.Close();
    }

    // ---- Seperator / ExtendedPanel ----------------------------------------------------------------------------

    [AvaloniaFact]
    public void SeperatorDefaultsFollowOrientation()
    {
        var s = new Seperator();
        s.Measure(Size.Infinity);
        Assert.Equal(new Size(1, 50), s.DesiredSize);
        s.Orientation = Orientation.Horizontal;
        s.Measure(Size.Infinity);
        Assert.Equal(new Size(50, 1), s.DesiredSize);
    }

    [AvaloniaFact]
    public void ExtendedPanelScrollsWithWheelButNotWithCtrlWheelOverACanvas()
    {
        var canvas = new PixelCanvas { Source = mage.UI.Icons.Get("toolbar_save"), Zoom = 40, HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Top };   // 640x640
        var panel = new ExtendedPanel { Content = canvas };
        var w = new Window { Width = 200, Height = 200, Content = panel };
        w.Show();
        HeadlessTestHelper.Pump();
        w.MouseWheel(new Point(50, 50), new Vector(0, -1), RawInputModifiers.Control);
        HeadlessTestHelper.Pump();
        Assert.Equal(0, panel.Offset.Y);
        w.MouseWheel(new Point(50, 50), new Vector(0, -1));
        HeadlessTestHelper.Pump();
        Assert.True(panel.Offset.Y > 0, "plain wheel scrolls");
        w.Close();
    }
}

using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Threading;
using mage.Controls;
using mage.Editors.NewEditors;
using mage.Platform;
using mage.UI;
using System;
using System.Collections.Generic;
using System.Linq;
using Xunit;
using DrawingPoint = System.Drawing.Point;
using DrawingRectangle = System.Drawing.Rectangle;

namespace mage.Desktop.Tests.GfxPal;

public class GraphicsEditorTests
{
    private const int Tiles = 4; // 4x4 tiles = 32x32 pixels, read as raw (uncompressed) graphics

    private static T Find<T>(Window w, string name) where T : Control => w.FindControl<T>(name);

    /// <summary>Opens the editor on 4x4 uncompressed tiles of the Brinstar tileset graphics block with the Brinstar tileset palette.</summary>
    private static FormGraphicsNew Open(out int gfxOffset, out Tileset ts)
    {
        ts = GfxPalSupport.BrinstarTileset();
        gfxOffset = ts.LZ77gfx.Offset;
        var w = new FormGraphicsNew(null, gfxOffset, Tiles, Tiles, ts.palette.Offset);
        w.Show();
        HeadlessTestHelper.Pump();
        return w;
    }

    private static GFX Reload(int gfxOffset) => new GFX(ROM.Stream, gfxOffset, Tiles, Tiles);

    private static void PickLeft(Window w, int index) => GfxPalSupport.Down(Find<PixelCanvas>(w, "tileDisplay_palette"), w, 17 * index + 8, 8);
    private static void PickRight(Window w, int index)
    {
        var pal = Find<PixelCanvas>(w, "tileDisplay_palette");
        GfxPalSupport.Down(pal, w, 17 * index + 8, 8, MouseButton.Right);
        GfxPalSupport.Up(pal, w, 17 * index + 8, 8, MouseButton.Right);
    }

    [AvaloniaFact]
    public void PenDrawsPixelsWithBothButtonsAndApplyWritesTheGfx()
    {
        HeadlessTestHelper.WithRom(() =>
        {
            FormGraphicsNew w = Open(out int off, out _);
            var gfx = Find<PixelCanvas>(w, "tileDisplay_gfx");
            var apply = Find<Button>(w, "button_apply");
            Assert.Equal(32, gfx.Image.Width);
            Assert.Equal(32, gfx.Image.Height);
            GFX before = Reload(off);

            // colours: left = palette index 5, right = palette index 9
            PickLeft(w, 5);
            GfxPalSupport.Up(Find<PixelCanvas>(w, "tileDisplay_palette"), w, 17 * 5 + 8, 8);
            PickRight(w, 9);
            Assert.False(apply.IsEnabled);

            // left stroke over 3 pixels
            GfxPalSupport.Down(gfx, w, 3, 3);
            GfxPalSupport.Move(gfx, w, 4, 3);
            GfxPalSupport.Move(gfx, w, 5, 3);
            GfxPalSupport.Up(gfx, w, 5, 3);
            // right stroke
            GfxPalSupport.Down(gfx, w, 10, 12, MouseButton.Right);
            GfxPalSupport.Move(gfx, w, 11, 12, RawInputModifiers.RightMouseButton);
            GfxPalSupport.Up(gfx, w, 11, 12, MouseButton.Right);
            Assert.True(apply.IsEnabled);

            // not written yet
            Assert.Equal(before.GetPixel(3, 3), Reload(off).GetPixel(3, 3));

            GfxPalSupport.Click(apply);
            GFX after = Reload(off);
            Assert.Equal(5, after.GetPixel(3, 3));
            Assert.Equal(5, after.GetPixel(4, 3));
            Assert.Equal(5, after.GetPixel(5, 3));
            Assert.Equal(9, after.GetPixel(10, 12));
            Assert.Equal(9, after.GetPixel(11, 12));
            Assert.Equal(before.GetPixel(6, 3), after.GetPixel(6, 3));
            Assert.Equal(before.GetPixel(20, 20), after.GetPixel(20, 20));
            Assert.False(apply.IsEnabled);

            // undo steps: the right stroke, then the left stroke, one action each
            GfxPalSupport.Key(w, Key.Z, TestUtil.Primary);
            GfxPalSupport.Key(w, Key.Z, TestUtil.Primary);
            GfxPalSupport.Click(apply);
            GFX undone = Reload(off);
            for (int y = 0; y < 32; y++)
                for (int x = 0; x < 32; x++)
                    Assert.Equal(before.GetPixel(x, y), undone.GetPixel(x, y));
            w.Close();
        });
    }

    [AvaloniaFact]
    public void FillAndShapeToolsChangeTheExpectedPixels()
    {
        HeadlessTestHelper.WithRom(() =>
        {
            FormGraphicsNew w = Open(out int off, out _);
            var gfx = Find<PixelCanvas>(w, "tileDisplay_gfx");
            GFX before = Reload(off);
            PickLeft(w, 6);
            GfxPalSupport.Up(Find<PixelCanvas>(w, "tileDisplay_palette"), w, 17 * 6 + 8, 8);
            PickRight(w, 7);

            // --- fill: neighbouring pixels of the same index become index 6
            int old = before.GetPixel(0, 0);
            Assert.NotEqual(6, old);
            var expectedFill = new HashSet<DrawingPoint>();
            var queue = new Queue<DrawingPoint>();
            queue.Enqueue(new DrawingPoint(0, 0));
            while (queue.Count > 0)
            {
                DrawingPoint p = queue.Dequeue();
                if (p.X < 0 || p.Y < 0 || p.X >= 32 || p.Y >= 32 || expectedFill.Contains(p) || before.GetPixel(p) != old) continue;
                expectedFill.Add(p);
                queue.Enqueue(new DrawingPoint(p.X + 1, p.Y)); queue.Enqueue(new DrawingPoint(p.X - 1, p.Y));
                queue.Enqueue(new DrawingPoint(p.X, p.Y + 1)); queue.Enqueue(new DrawingPoint(p.X, p.Y - 1));
            }
            GfxPalSupport.Key(w, Key.F);
            Assert.True(Find<Control>(w, "panel_fillSettings").IsVisible);
            GfxPalSupport.Down(gfx, w, 0, 0);
            GfxPalSupport.Up(gfx, w, 0, 0);
            GfxPalSupport.Click(Find<Button>(w, "button_apply"));
            GFX filled = Reload(off);
            for (int y = 0; y < 32; y++)
                for (int x = 0; x < 32; x++)
                    Assert.Equal(expectedFill.Contains(new DrawingPoint(x, y)) ? 6 : before.GetPixel(x, y), filled.GetPixel(x, y));

            // --- rectangle: outline = left colour (6), fill = right colour (7)
            GfxPalSupport.Key(w, Key.S);
            Assert.True(Find<Control>(w, "panel_shapeSettings").IsVisible);
            GfxPalSupport.Down(gfx, w, 8, 8);
            GfxPalSupport.Move(gfx, w, 12, 11);
            GfxPalSupport.Move(gfx, w, 16, 14);
            GfxPalSupport.Up(gfx, w, 16, 14);
            GfxPalSupport.Click(Find<Button>(w, "button_apply"));
            GFX shaped = Reload(off);
            for (int y = 8; y <= 14; y++)
                for (int x = 8; x <= 16; x++)
                {
                    bool border = x == 8 || x == 16 || y == 8 || y == 14;
                    Assert.Equal(border ? 6 : 7, shaped.GetPixel(x, y));
                }
            Assert.Equal(filled.GetPixel(17, 8), shaped.GetPixel(17, 8));
            w.Close();
        });
    }

    [AvaloniaFact]
    public void SelectionFlipCutAndPaste()
    {
        HeadlessTestHelper.WithRom(() =>
        {
            FormGraphicsNew w = Open(out int off, out _);
            var gfx = Find<PixelCanvas>(w, "tileDisplay_gfx");
            GFX before = Reload(off);

            // select the 8x8 rectangle (4,4)-(11,11)
            GfxPalSupport.Key(w, Key.M);
            GfxPalSupport.Down(gfx, w, 4, 4);
            GfxPalSupport.Move(gfx, w, 8, 8);
            GfxPalSupport.Move(gfx, w, 11, 11);
            GfxPalSupport.Up(gfx, w, 11, 11);
            Assert.Equal(new DrawingRectangle(4, 4, 8, 8), gfx.SelectionRect);
            Assert.True(Find<Button>(w, "button_flipH").IsEnabled);

            // flip horizontally
            GfxPalSupport.Click(Find<Button>(w, "button_flipH"));
            GfxPalSupport.Click(Find<Button>(w, "button_apply"));
            GFX flipped = Reload(off);
            for (int y = 4; y < 12; y++)
                for (int x = 4; x < 12; x++)
                    Assert.Equal(before.GetPixel(15 - x, y), flipped.GetPixel(x, y));

            // cut: the area becomes palette index 0
            GfxPalSupport.Key(w, Key.X, TestUtil.Primary);
            GfxPalSupport.Click(Find<Button>(w, "button_apply"));
            GFX cut = Reload(off);
            for (int y = 4; y < 12; y++)
                for (int x = 4; x < 12; x++)
                    Assert.Equal(0, cut.GetPixel(x, y));

            // paste (button): selection appears with the clipboard pixels, drag the selection and drop it
            GfxPalSupport.Click(Find<Button>(w, "button_paste"));
            DrawingRectangle sel = gfx.SelectionRect;
            Assert.Equal(new DrawingRectangle(sel.X, sel.Y, 8, 8), sel);
            // switch tool (applies the pasted pixels)
            GfxPalSupport.Key(w, Key.B);
            GfxPalSupport.Click(Find<Button>(w, "button_apply"));
            GFX pasted = Reload(off);
            for (int y = 0; y < 8; y++)
                for (int x = 0; x < 8; x++)
                    Assert.Equal(flipped.GetPixel(4 + x, 4 + y), pasted.GetPixel(sel.X + x, sel.Y + y));
            w.Close();
        });
    }

    [AvaloniaFact]
    public void CompressedGraphicsLoadAndScreenshots()
    {
        HeadlessTestHelper.WithRom(() =>
        {
            Tileset ts = GfxPalSupport.BrinstarTileset();
            try
            {
                foreach (bool dark in new[] { false, true })
                {
                    if (dark) GfxPalSupport.Dark(); else GfxPalSupport.Light();
                    var w = new FormGraphicsNew(null, ts.LZ77gfx.Offset, 32, 0, ts.palette.Offset);
                    w.Show();
                    var gfx = Find<PixelCanvas>(w, "tileDisplay_gfx");
                    Assert.True(Find<CheckBox>(w, "checkBox_compressed").IsChecked);
                    Assert.Equal(ts.LZ77gfx.width * 8, gfx.Image.Width);
                    Assert.Equal(ts.LZ77gfx.height * 8, gfx.Image.Height);
                    // show the grid + a selection for the screenshot
                    GfxPalSupport.Click(Find<SplitButton>(w, "button_grid"));
                    GfxPalSupport.Key(w, Key.M);
                    GfxPalSupport.Down(gfx, w, 20, 20);
                    GfxPalSupport.Move(gfx, w, 60, 50);
                    GfxPalSupport.Up(gfx, w, 60, 50);
                    HeadlessTestHelper.Screenshot(w, System.IO.Path.Combine(GfxPalSupport.ScreenDir, dark ? "FormGraphicsNew-dark.png" : "FormGraphicsNew-light.png"));
                    w.Close();
                }
            }
            finally { GfxPalSupport.Light(); }
        });
    }

    [AvaloniaFact]
    public void CompressedGraphicsCanBeResizedAndTheResizeUndone()
    {
        HeadlessTestHelper.WithRom(() =>
        {
            using var ui = new mage.Desktop.Tests.WPMain.RecordingUi { Answer = DialogResult.No };   // discard the resize when loading again
            Tileset ts = GfxPalSupport.BrinstarTileset();
            var w = new FormGraphicsNew(null, ts.LZ77gfx.Offset, 32, 0, ts.palette.Offset);
            w.Show();
            HeadlessTestHelper.Pump();
            var gfx = Find<PixelCanvas>(w, "tileDisplay_gfx");
            var resize = Find<Button>(w, "button_resize");
            Assert.True(resize.IsVisible);
            int rows = gfx.Image.Height / 8;

            // two more rows through the height box (the tile count follows)
            int tiles = -1;
            TestUtil.WhenShown<mage.Dialogs.GraphicsResizeDialog>(d =>
            {
                Find<NumericUpDown>(d, "numericUpDown_height").Value = rows + 2;
                tiles = d.TileCount;
                Assert.Contains($"0x{tiles * 0x20:X}", Find<TextBlock>(d, "label_info").Text);
                MageDialog.Click(Find<Button>(d, "button_ok"));
            });
            GfxPalSupport.Click(resize);
            HeadlessTestHelper.Pump();
            Assert.Equal((rows + 2) * 32, tiles);
            Assert.Equal((rows + 2) * 8, gfx.Image.Height);
            Assert.True(Find<Button>(w, "button_apply").IsEnabled);

            GfxPalSupport.Key(w, Key.Z, TestUtil.Primary);
            HeadlessTestHelper.Pump();
            Assert.Equal(rows * 8, gfx.Image.Height);

            // uncompressed graphics have a fixed size
            Find<CheckBox>(w, "checkBox_compressed").IsChecked = false;
            GfxPalSupport.Click(Find<Button>(w, "button_load"));
            Assert.False(resize.IsVisible);
            w.Close();
        });
    }

    [AvaloniaFact]
    public void TypingAnOffsetDetectsCompression()
    {
        HeadlessTestHelper.WithRom(() =>
        {
            Tileset ts = GfxPalSupport.BrinstarTileset();
            Assert.NotNull(GFX.TryLoadCompressed(ROM.Stream, ts.LZ77gfx.Offset));
            Assert.Null(GFX.TryLoadCompressed(ROM.Stream, ts.palette.Offset));
            Assert.Null(GFX.TryLoadCompressed(ROM.Stream, ROM.Stream.Length - 2));

            // opened as uncompressed: the caller's choice is kept, only the tooltip tells what detection thinks
            FormGraphicsNew w = Open(out int off, out _);
            var compressed = Find<CheckBox>(w, "checkBox_compressed");
            var offset = Find<TextBox>(w, "textBox_imageOffset");
            Assert.False(compressed.IsChecked);
            Assert.Equal("Detected as LZ77 compressed graphics", ToolTip.GetTip(compressed));

            offset.Text = Hex.ToString(ts.palette.Offset);
            Assert.False(compressed.IsChecked);
            Assert.Equal("Not detected as compressed graphics", ToolTip.GetTip(compressed));
            offset.Text = Hex.ToString(off);
            Assert.True(compressed.IsChecked);
            offset.Text = "zz";     // still typing: nothing changes
            Assert.True(compressed.IsChecked);
            Assert.Null(ToolTip.GetTip(compressed));
            w.Close();
        });
    }
}

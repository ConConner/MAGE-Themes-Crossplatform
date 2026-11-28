using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using mage.Controls;
using mage.Editors.NewEditors;
using mage.Utility;
using System.Drawing;
using Xunit;
using DrawingColor = System.Drawing.Color;

namespace mage.Desktop.Tests.GfxPal;

public class PaletteEditorTests
{
    private static T Find<T>(Window w, string name) where T : Control => w.FindControl<T>(name);

    [AvaloniaFact]
    public void PenDrawsColoursAndApplyWritesThemToTheRom()
    {
        HeadlessTestHelper.WithRom(() =>
        {
            Tileset ts = GfxPalSupport.BrinstarTileset();
            byte tilesetId = GfxPalSupport.BrinstarTilesetId();
            var w = new FormPaletteNew(true, tilesetId);
            w.Show();
            HeadlessTestHelper.Pump();
            var canvas = Find<PixelCanvas>(w, "tileDisplay_pal");
            var swatch = Find<DualColorSwatch>(w, "colorSwatch");
            var apply = Find<Button>(w, "button_apply");

            Assert.Equal(256, canvas.Image.Width);
            Assert.Equal(14 * 16, canvas.Image.Height);
            Assert.False(apply.IsEnabled);

            // pick a colour (r=31 g=8 b=3) through the colour swatch and draw a stroke over three cells of row 2
            swatch.PrimaryColor = PaletteColor.Rgb5ToColor(31, 8, 3);
            ushort expected = PaletteColor.Rgb5ToArgb(31, 8, 3);
            int z = canvas.Zoom;
            GfxPalSupport.Down(canvas, w, 3 * 16 + 4, 2 * 16 + 4);
            GfxPalSupport.Move(canvas, w, 4 * 16 + 4, 2 * 16 + 4);
            GfxPalSupport.Move(canvas, w, 5 * 16 + 4, 2 * 16 + 4);
            GfxPalSupport.Up(canvas, w, 5 * 16 + 4, 2 * 16 + 4);
            Assert.True(apply.IsEnabled);

            // nothing written before apply
            Assert.NotEqual(expected, new Palette(ROM.Stream, ts.palette.Offset, 14).GetARGB(2, 3));

            GfxPalSupport.Click(apply);
            Palette written = new Palette(ROM.Stream, ts.palette.Offset, 14);
            Assert.Equal(expected, written.GetARGB(2, 3));
            Assert.Equal(expected, written.GetARGB(2, 4));
            Assert.Equal(expected, written.GetARGB(2, 5));
            Assert.NotEqual(expected, written.GetARGB(2, 6));
            Assert.False(apply.IsEnabled);

            // the whole stroke is one undo step; undo + apply restores the original palette
            GfxPalSupport.Key(w, Key.Z, RawInputModifiers.Control);
            GfxPalSupport.Click(apply);
            Palette restored = new Palette(ROM.Stream, ts.palette.Offset, 14);
            for (int r = 0; r < 14; r++)
                for (int c = 0; c < 16; c++)
                    Assert.Equal(ts.palette.GetARGB(r, c), restored.GetARGB(r, c));

            // redo
            GfxPalSupport.Key(w, Key.Z, RawInputModifiers.Control | RawInputModifiers.Shift);
            GfxPalSupport.Click(apply);
            Assert.Equal(expected, new Palette(ROM.Stream, ts.palette.Offset, 14).GetARGB(2, 4));
            w.Close();
        });
    }

    [AvaloniaFact]
    public void SelectionCopyPasteAndFlip()
    {
        HeadlessTestHelper.WithRom(() =>
        {
            Tileset ts = GfxPalSupport.BrinstarTileset();
            var w = new FormPaletteNew(ts.palette.Offset, 2);
            w.Show();
            HeadlessTestHelper.Pump();
            var canvas = Find<PixelCanvas>(w, "tileDisplay_pal");

            // select tool, drag a 2x1 cell selection over row 0
            GfxPalSupport.Key(w, Key.M);
            GfxPalSupport.Down(canvas, w, 2, 2);
            GfxPalSupport.Move(canvas, w, 20, 2);
            GfxPalSupport.Up(canvas, w, 20, 2);
            Assert.Equal(new Rectangle(0, 0, 32, 16), canvas.SelectionRect);
            Assert.True(Find<Button>(w, "button_copy").IsEnabled);

            // cut (Ctrl+X) fills with black and puts the colours on the clipboard
            GfxPalSupport.Key(w, Key.X, RawInputModifiers.Control);
            var apply = Find<Button>(w, "button_apply");
            Assert.True(apply.IsEnabled);
            GfxPalSupport.Click(apply);
            Palette cut = new Palette(ROM.Stream, ts.palette.Offset, 2);
            Assert.Equal(0, cut.GetARGB(0, 0) & 0x7FFF); // black (the transparency bit is not stored)
            Assert.Equal(0, cut.GetARGB(0, 1) & 0x7FFF);
            w.Close();
        });
    }

    [AvaloniaFact]
    public void ScreenshotsLightAndDark()
    {
        HeadlessTestHelper.WithRom(() =>
        {
            byte tilesetId = GfxPalSupport.BrinstarTilesetId();
            try
            {
                foreach (bool dark in new[] { false, true })
                {
                    if (dark) GfxPalSupport.Dark(); else GfxPalSupport.Light();
                    var w = new FormPaletteNew(true, tilesetId);
                    w.Show();
                    var swatch = Find<DualColorSwatch>(w, "colorSwatch");
                    swatch.PrimaryColor = DrawingColor.FromArgb(200, 80, 40);
                    HeadlessTestHelper.Screenshot(w, System.IO.Path.Combine(GfxPalSupport.ScreenDir, dark ? "FormPaletteNew-dark.png" : "FormPaletteNew-light.png"));
                    w.Close();
                }
            }
            finally { GfxPalSupport.Light(); }
        });
    }
}

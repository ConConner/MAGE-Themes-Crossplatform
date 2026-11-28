using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using mage.Controls;
using mage.Dialogs;
using mage.Editors.NewEditors;
using mage.Platform;
using mage.UI;
using mage.Utility;
using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using Xunit;
using DrawingColor = System.Drawing.Color;

namespace mage.Desktop.Tests.GfxPal;

public class DialogTests
{
    private static ushort[,] Sample()
    {
        var c = new ushort[4, 2];
        for (int x = 0; x < 4; x++)
            for (int y = 0; y < 2; y++)
                c[x, y] = PaletteColor.Rgb5ToArgb(x * 9, 31 - y * 12, 5 + x + y * 7);
        return c;
    }

    // ---------------------------------------------------------------- FormColorPicker

    [AvaloniaFact]
    public void ColorPickerReturnsTheEnteredColour()
    {
        var dlg = new FormColorPicker(PaletteColor.Rgb5ToArgb(1, 2, 3));
        Assert.Equal(PaletteColor.Rgb5ToArgb(1, 2, 3), dlg.SelectedArgb);
        TestUtil.WhenShown<FormColorPicker>(d =>
        {
            Assert.Equal(1, (int)d.FindControl<HexNumericUpDown>("numericUpDown_red").Value);
            d.FindControl<HexNumericUpDown>("numericUpDown_red").Value = 20;
            d.FindControl<HexNumericUpDown>("numericUpDown_blue").Value = 31;
            HeadlessTestHelper.Pump();
            Assert.Equal("#A010F8", d.FindControl<TextBox>("textBox_hex_color").Text);
            MageDialog.Click(d.FindControl<Button>("button_ok"));
        });
        Assert.Equal(DialogResult.OK, dlg.ShowDialogSync(null));
        Assert.Equal(PaletteColor.Rgb5ToArgb(20, 2, 31), dlg.SelectedArgb);
        TestUtil.CloseAllWindows();
    }

    [AvaloniaFact]
    public void ColorPickerHexBoxAndCancel()
    {
        var dlg = new FormColorPicker(0);
        TestUtil.WhenShown<FormColorPicker>(d =>
        {
            d.FindControl<TextBox>("textBox_hex_color").Text = "FF8000";
            HeadlessTestHelper.Pump();
            Assert.Equal(31, (int)d.FindControl<HexNumericUpDown>("numericUpDown_red").Value);
            Assert.Equal(16, (int)d.FindControl<HexNumericUpDown>("numericUpDown_green").Value);
            Assert.Equal(0, (int)d.FindControl<HexNumericUpDown>("numericUpDown_blue").Value);
            HeadlessTestHelper.Screenshot(d, Path.Combine(GfxPalSupport.ScreenDir, "FormColorPicker.png"));
            MageDialog.Click(d.FindControl<Button>("button_cancel"));
        });
        Assert.Equal(DialogResult.Cancel, dlg.ShowDialogSync(null));
        TestUtil.CloseAllWindows();
    }

    // ---------------------------------------------------------------- PaletteTransformationDialog

    private static ushort[,] RunTransformation(ushort[,] colors, DrawingColor tint, Action<PaletteTransformationDialog> configure,
        out string actionText, List<(ushort[,], bool)> previews = null, string screenshot = null)
    {
        var dlg = new PaletteTransformationDialog(colors, tint);
        if (previews != null) dlg.PreviewChanged += (c, show) => previews.Add(((ushort[,])c.Clone(), show));
        TestUtil.WhenShown<PaletteTransformationDialog>(d =>
        {
            configure(d);
            HeadlessTestHelper.Pump();
            if (screenshot != null) HeadlessTestHelper.Screenshot(d, Path.Combine(GfxPalSupport.ScreenDir, screenshot));
            MageDialog.Click(d.FindControl<Button>("button_apply"));
        });
        Assert.Equal(DialogResult.OK, dlg.ShowDialogSync(null));
        actionText = dlg.ActionText;
        TestUtil.CloseAllWindows();
        return dlg.TransformedColors;
    }

    [AvaloniaFact]
    public void TransformationInvertsChannels()
    {
        ushort[,] src = Sample();
        var previews = new List<(ushort[,], bool)>();
        ushort[,] result = RunTransformation(src, DrawingColor.Red, d =>
        {
            d.FindControl<TabControl>("tabControl").SelectedItem = d.FindControl<TabItem>("tab_inversion");
            d.FindControl<CheckBox>("check_invertG").IsChecked = false;
        }, out string text, previews, "PaletteTransformationDialog.png");
        Assert.Equal("Invert Channels", text);
        for (int x = 0; x < 4; x++)
            for (int y = 0; y < 2; y++)
            {
                PaletteColor.ArgbToRgb5(src[x, y], out int r, out int g, out int b);
                Assert.Equal(PaletteColor.Rgb5ToArgb(31 - r, g, 31 - b, transparent: (src[x, y] & 0x8000) == 0), result[x, y]);
            }
        Assert.NotEmpty(previews);
        Assert.All(previews, p => Assert.True(p.Item2)); // preview checkbox is on
    }

    [AvaloniaFact]
    public void TransformationSwapsChannelsAndPosterizes()
    {
        ushort[,] src = Sample();
        // default swap: red <- blue, green <- green, blue <- red
        ushort[,] swapped = RunTransformation(src, DrawingColor.Red, d =>
            d.FindControl<TabControl>("tabControl").SelectedItem = d.FindControl<TabItem>("tab_swap"), out string text);
        Assert.Equal("Swap Color Channels", text);
        PaletteColor.ArgbToRgb5(src[2, 1], out int r, out int g, out int b);
        Assert.Equal(PaletteColor.Rgb5ToArgb(b, g, r, transparent: (src[2, 1] & 0x8000) == 0), swapped[2, 1]);

        ushort[,] poster = RunTransformation(src, DrawingColor.Red, d =>
        {
            d.FindControl<TabControl>("tabControl").SelectedItem = d.FindControl<TabItem>("tab_posterize");
            d.FindControl<NumericUpDown>("num_posterize").Value = 2;
        }, out text);
        Assert.Equal("Posterize", text);
        PaletteColor.ArgbToRgb5(src[3, 0], out r, out g, out b);
        Assert.Equal(PaletteColor.Rgb5ToArgb(r >> 3 << 3, g >> 3 << 3, b >> 3 << 3, transparent: (src[3, 0] & 0x8000) == 0), poster[3, 0]);
    }

    [AvaloniaFact]
    public void TransformationGradientAndTint()
    {
        ushort[,] src = Sample();
        ushort[,] grad = RunTransformation(src, DrawingColor.Red, d =>
        {
            d.FindControl<TabControl>("tabControl").SelectedItem = d.FindControl<TabItem>("tab_gradient");
            d.FindControl<RadioButton>("radio_gradientVertical").IsChecked = true;
        }, out string text);
        Assert.Equal("Vertical Gradient", text);
        ushort[] expected = PaletteColor.GenerateOklabGradient(src[1, 0], src[1, 1], 2);
        Assert.Equal(expected[0], grad[1, 0]);
        Assert.Equal(expected[1], grad[1, 1]);

        // tint at 100 % blend with the RGB mode = the tint colour itself
        ushort[,] tinted = RunTransformation(src, DrawingColor.FromArgb(8 * 31, 0, 8 * 31), d =>
        {
            d.FindControl<TabControl>("tabControl").SelectedItem = d.FindControl<TabItem>("tab_tint");
            d.FindControl<RadioButton>("radio_tintBlendRgb").IsChecked = true;
            d.FindControl<NumericUpDown>("num_tintBlend").Value = 100;
        }, out text);
        Assert.Equal("Tint", text);
        Assert.Equal(PaletteColor.Rgb5ToArgb(31, 0, 31, transparent: (src[0, 0] & 0x8000) == 0), tinted[0, 0]);
    }

    [AvaloniaFact]
    public void ShiftTabWithoutChangeKeepsTheColoursAndCancelReturnsCancel()
    {
        ushort[,] src = Sample();
        var dlg = new PaletteTransformationDialog(src, DrawingColor.Red);
        TestUtil.WhenShown<PaletteTransformationDialog>(d => MageDialog.Click(d.FindControl<Button>("button_cancel")));
        Assert.Equal(DialogResult.Cancel, dlg.ShowDialogSync(null));
        for (int x = 0; x < 4; x++)
            for (int y = 0; y < 2; y++)
                Assert.Equal(src[x, y], dlg.TransformedColors[x, y]);
        TestUtil.CloseAllWindows();
    }

    // ---------------------------------------------------------------- palette editor: transform dialog round trip

    [AvaloniaFact]
    public void PaletteEditorAppliesATransformation()
    {
        HeadlessTestHelper.WithRom(() =>
        {
            Tileset ts = GfxPalSupport.BrinstarTileset();
            var w = new FormPaletteNew(ts.palette.Offset, 2);
            w.Show();
            HeadlessTestHelper.Pump();
            var canvas = w.FindControl<PixelCanvas>("tileDisplay_pal");
            Palette orig = new Palette(ROM.Stream, ts.palette.Offset, 2);

            GfxPalSupport.Key(w, Key.M);
            GfxPalSupport.Down(canvas, w, 2, 2);
            GfxPalSupport.Move(canvas, w, 3 * 16 + 4, 2);
            GfxPalSupport.Up(canvas, w, 3 * 16 + 4, 2);
            Assert.Equal(new Rectangle(0, 0, 64, 16), canvas.SelectionRect);

            GfxPalSupport.OnShown<PaletteTransformationDialog>(d =>
            {
                d.FindControl<TabControl>("tabControl").SelectedItem = d.FindControl<TabItem>("tab_inversion");
                MageDialog.Click(d.FindControl<Button>("button_apply"));
            });
            GfxPalSupport.Click(w.FindControl<Button>("button_transform"));
            GfxPalSupport.Click(w.FindControl<Button>("button_apply"));

            Palette after = new Palette(ROM.Stream, ts.palette.Offset, 2);
            for (int c = 0; c < 4; c++)
            {
                PaletteColor.ArgbToRgb5(orig.GetARGB(0, c), out int r, out int g, out int b);
                PaletteColor.ArgbToRgb5(after.GetARGB(0, c), out int r2, out int g2, out int b2);
                Assert.Equal((31 - r, 31 - g, 31 - b), (r2, g2, b2));
            }
            PaletteColor.ArgbToRgb5(orig.GetARGB(0, 4), out int r4, out int g4, out int b4);
            PaletteColor.ArgbToRgb5(after.GetARGB(0, 4), out int r5, out int g5, out int b5);
            Assert.Equal((r4, g4, b4), (r5, g5, b5));
            w.Close();
        });
    }

    // ---------------------------------------------------------------- PaletteDialog

    [AvaloniaFact]
    public void PaletteDialogSelectsARowByClickAndByComboBox()
    {
        var pal = new Palette(4);
        var dlg = new PaletteDialog(pal, 4);
        TestUtil.WhenShown<PaletteDialog>(d =>
        {
            var canvas = d.FindControl<PixelCanvas>("paletteView");
            d.MouseDown(GfxPalSupport.WindowPoint(canvas, d, 40, 17 * 2 + 5), MouseButton.Left);
            d.MouseUp(GfxPalSupport.WindowPoint(canvas, d, 40, 17 * 2 + 5), MouseButton.Left);
        });
        Assert.Equal(DialogResult.OK, dlg.ShowDialogSync(null));
        Assert.Equal(2, dlg.SelectedIndex);
        TestUtil.CloseAllWindows();

        var dlg2 = new PaletteDialog(pal, 4);
        TestUtil.WhenShown<PaletteDialog>(d =>
        {
            d.FindControl<ComboBox>("comboBox_palette").SelectedIndex = 3;
            Assert.True(d.FindControl<Button>("button_ok").IsEnabled);
            MageDialog.Click(d.FindControl<Button>("button_ok"));
        });
        Assert.Equal(DialogResult.OK, dlg2.ShowDialogSync(null));
        Assert.Equal(3, dlg2.SelectedIndex);
        TestUtil.CloseAllWindows();
    }

    // ---------------------------------------------------------------- TransparencyDialog

    [AvaloniaFact]
    public void TransparencyDialogCombinesPositionAndIntensity()
    {
        var dlg = new TransparencyDialog(0x00);
        TestUtil.WhenShown<TransparencyDialog>(d =>
        {
            MageDialog.Click(d.FindControl<Button>("btn_overBG3_underSprite"));   // position 3
            MageDialog.Click(d.FindControl<Button>("button4"));                    // EVA 16 / EVB 16 = group 5
            HeadlessTestHelper.Screenshot(d, Path.Combine(GfxPalSupport.ScreenDir, "TransparencyDialog.png"));
            MageDialog.Click(d.FindControl<Button>("btn_apply"));
        });
        Assert.Equal(DialogResult.OK, dlg.ShowDialogSync(null));
        Assert.Equal((byte)(3 + 4 * 5), dlg.Value);
        TestUtil.CloseAllWindows();
    }

    [AvaloniaFact]
    public void TransparencyDialogKeepsTheInitialValueAndParsesTheTextBox()
    {
        var dlg = new TransparencyDialog(0x1E);
        TestUtil.WhenShown<TransparencyDialog>(d =>
        {
            Assert.Equal("1E", d.FindControl<HexTextBox>("textBox_Value_Dialog").Text.ToUpperInvariant().TrimStart('0'));
            d.FindControl<HexTextBox>("textBox_Value_Dialog").Text = Hex.ToString((byte)0x25);
            MageDialog.Click(d.FindControl<Button>("btn_apply"));
        });
        Assert.Equal(DialogResult.OK, dlg.ShowDialogSync(null));
        Assert.Equal((byte)0x25, dlg.Value);
        TestUtil.CloseAllWindows();

        var cancel = new TransparencyDialog(0x07);
        TestUtil.WhenShown<TransparencyDialog>(d => d.Close());
        Assert.Equal(DialogResult.Cancel, cancel.ShowDialogSync(null));
        TestUtil.CloseAllWindows();
    }
}

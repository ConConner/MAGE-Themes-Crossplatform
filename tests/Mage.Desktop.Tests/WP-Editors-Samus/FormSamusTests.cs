using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Threading;
using mage.Actions.OamEditor;
using mage.Controls;
using System;
using System.IO;
using System.Linq;
using Xunit;

namespace mage.Desktop.Tests.WpEditorsSamus;

public class FormSamusTests
{
    [AvaloniaFact]
    public void OpensAndRendersTheFirstAnimation()
    {
        HeadlessTestHelper.WithRom(() =>
        {
            TestUtil.CloseAllWindows();
            SamusTestUtil.Light();
            var form = new FormSamus(new FormMain());
            form.Show();
            HeadlessTestHelper.Pump();

            Assert.True(form.FindControl<ComboBox>("comboBox_group").ItemCount > 0);
            Assert.True(form.FindControl<ComboBox>("comboBox_animation").ItemCount > 0);
            Assert.True(form.FindControl<ComboBox>("comboBox_Frame").ItemCount > 0);
            var gfx = form.FindControl<PixelCanvas>("gfxView_gfx");
            var oam = form.FindControl<PixelCanvas>("tileDisplay_oam");
            Assert.NotNull(gfx.Image);
            Assert.NotNull(oam.Image);
            Assert.Equal(256, gfx.Image.Width);

            form.FindControl<Button>("button_editPalette").RaiseClick();    // FormPaletteNew.OpenPaletteEditor
            SamusTestUtil.Shot(form, "FormSamus-light");
            SamusTestUtil.Dark();
            SamusTestUtil.Shot(form, "FormSamus-dark");
            SamusTestUtil.Light();
            form.Close();
        });
    }

    // ---------------------------------------------------------------------------------------------------------------------------

    private static FormSamus Open()
    {
        TestUtil.CloseAllWindows();
        SamusTestUtil.Light();
        var form = new FormSamus(new FormMain());
        form.Show();
        HeadlessTestHelper.Pump();
        return form;
    }

    private static int AnimOffset(FormSamus form) => Hex.ToInt(form.FindControl<TextBox>("textBox_animOffset").Text);

    /// <summary>Window coordinates of the middle of image pixel (x, y) of a canvas.</summary>
    private static Point WindowPoint(Window w, PixelCanvas canvas, int x, int y)
    {
        Point? p = canvas.TranslatePoint(new Point((x + 0.5) * canvas.Zoom, (y + 0.5) * canvas.Zoom), w);
        Assert.NotNull(p);
        return p.Value;
    }

    private static void Click(Window w, PixelCanvas canvas, int x, int y, MouseButton button = MouseButton.Left)
    {
        Point p = WindowPoint(w, canvas, x, y);
        w.MouseMove(p);
        w.MouseDown(p, button);
        w.MouseUp(p, button);
        HeadlessTestHelper.Pump();
    }

    [AvaloniaFact]
    public void FrameDurationEditWritesTheSameBytesAsTheCoreEdit()
    {
        if (HeadlessTestHelper.RomPath == null) return;   // no test ROM: nothing to check
        byte[] ui = null, core = null;
        int offset = 0;

        Assert.True(HeadlessTestHelper.WithRom(() =>
        {
            var form = Open();
            offset = AnimOffset(form);
            var duration = form.FindControl<TextBox>("textBox_duration");
            var save = form.FindControl<Button>("button_save");
            Assert.False(save.IsEnabled);

            duration.Text = "5";
            HeadlessTestHelper.Pump();
            Assert.True(save.IsEnabled);          // "unsaved changes"
            save.RaiseClick();
            HeadlessTestHelper.Pump();
            Assert.False(save.IsEnabled);
            ui = SamusTestUtil.RomImage();
            form.Close();
        }));

        Assert.True(HeadlessTestHelper.WithRom(() =>
        {
            var anim = new SamusAnimation(offset);
            var frame = anim.Oam.Frames[0];
            frame.duration = 5;
            anim.Oam.Frames[0] = frame;
            anim.Save(ROM.Stream);
            core = SamusTestUtil.RomImage();
        }));

        Assert.Equal(core.Length, ui.Length);
        Assert.True(core.SequenceEqual(ui), "ROM differs from the Core edit");

        // and the duration really is stored in the ROM
        Assert.True(HeadlessTestHelper.WithRom(() => Assert.False(ui.SequenceEqual(SamusTestUtil.RomImage()))));
    }

    [AvaloniaFact]
    public void PencilPixelOnTheGraphicsWritesTheSameBytesAsTheCoreEdit()
    {
        if (HeadlessTestHelper.RomPath == null) return;   // no test ROM: nothing to check
        byte[] ui = null, core = null;
        int offset = 0;
        const int color = 5;

        Assert.True(HeadlessTestHelper.WithRom(() =>
        {
            var form = Open();
            offset = AnimOffset(form);
            var gfx = form.FindControl<PixelCanvas>("gfxView_gfx");
            var palette = form.FindControl<PixelCanvas>("paletteView");
            var save = form.FindControl<Button>("button_save");

            form.FindControl<ToggleButton>("button_toolPencil").RaiseClick();
            Click(form, palette, color * 17 + 3, 3);                // pick the colour in the palette view
            Click(form, gfx, 2, 3);                                  // pixel (2,3) of the first top tile
            Assert.True(save.IsEnabled);
            form.FindControl<Button>("button_save").RaiseClick();
            HeadlessTestHelper.Pump();
            ui = SamusTestUtil.RomImage();
            form.Close();
        }));

        Assert.True(HeadlessTestHelper.WithRom(() =>
        {
            var anim = new SamusAnimation(offset);
            anim.Frames[0].Top.SetPixel(0, 2, 3, color);
            anim.Save(ROM.Stream);
            core = SamusTestUtil.RomImage();
        }));

        Assert.True(core.SequenceEqual(ui), "ROM differs from the Core edit");
    }

    [AvaloniaFact]
    public void PencilStrokeCanBeUndone()
    {
        if (HeadlessTestHelper.RomPath == null) return;   // no test ROM: nothing to check
        Assert.True(HeadlessTestHelper.WithRom(() =>
        {
            var form = Open();
            var gfx = form.FindControl<PixelCanvas>("gfxView_gfx");
            var palette = form.FindControl<PixelCanvas>("paletteView");
            var undo = form.FindControl<SplitButton>("button_undo");
            var redo = form.FindControl<SplitButton>("button_redo");
            Assert.False(undo.IsEnabled);

            int before = gfx.Image.GetIndex(2, 3);
            form.FindControl<ToggleButton>("button_toolPencil").RaiseClick();
            Click(form, palette, 7 * 17 + 3, 3);
            Click(form, gfx, 2, 3);
            Assert.Equal(7, gfx.Image.GetIndex(2, 3));
            Assert.True(undo.IsEnabled);

            undo.RaiseClick();
            HeadlessTestHelper.Pump();
            Assert.Equal(before, gfx.Image.GetIndex(2, 3));
            Assert.True(redo.IsEnabled);
            redo.RaiseClick();
            HeadlessTestHelper.Pump();
            Assert.Equal(7, gfx.Image.GetIndex(2, 3));
            form.FindControl<Button>("button_save").RaiseClick();   // Close() would ask about the unsaved change
            form.Close();
        }));
    }

    [AvaloniaFact]
    public void PartPositionEditAndOrderingWriteTheSameBytesAsTheCoreEdit()
    {
        if (HeadlessTestHelper.RomPath == null) return;   // no test ROM: nothing to check
        byte[] ui = null, core = null;
        int offset = 0;

        Assert.True(HeadlessTestHelper.WithRom(() =>
        {
            var form = Open();
            offset = AnimOffset(form);
            var part = form.FindControl<ComboBox>("comboBox_part");
            Assert.True(part.ItemCount >= 2);
            part.SelectedIndex = 0;
            HeadlessTestHelper.Pump();
            var x = form.FindControl<TextBox>("textBox_x");
            Assert.True(form.FindControl<Grid>("panel_partEditing").IsEnabled);
            x.Text = "10";
            HeadlessTestHelper.Pump();
            form.FindControl<MenuItem>("button_toBack").RaiseClick();   // send the part to the back (what the context menu item does)
            HeadlessTestHelper.Pump();
            form.FindControl<Button>("button_save").RaiseClick();
            HeadlessTestHelper.Pump();
            ui = SamusTestUtil.RomImage();
            form.Close();
        }));

        Assert.True(HeadlessTestHelper.WithRom(() =>
        {
            var anim = new SamusAnimation(offset);
            var parts = anim.Oam.Frames[0].parts;
            var p = parts[0];
            p.xPos = 0x10;
            parts[0] = p;
            // reorder like ReorderPart: swap part 0 with the last one
            int last = parts.Count - 1;
            (parts[0], parts[last]) = (parts[last], parts[0]);
            anim.Save(ROM.Stream);
            core = SamusTestUtil.RomImage();
        }));

        Assert.True(core.SequenceEqual(ui), "ROM differs from the Core edit");
    }

    [AvaloniaFact]
    public void AddingAndRemovingAPartAndFramesWorks()
    {
        if (HeadlessTestHelper.RomPath == null) return;   // no test ROM: nothing to check
        Assert.True(HeadlessTestHelper.WithRom(() =>
        {
            var form = Open();
            var frames = form.FindControl<ComboBox>("comboBox_Frame");
            var parts = form.FindControl<ComboBox>("comboBox_part");
            int partCount = parts.ItemCount, frameCount = frames.ItemCount;

            form.FindControl<Button>("button_addPart").RaiseClick();
            HeadlessTestHelper.Pump();
            Assert.Equal(partCount + 1, parts.ItemCount);
            form.FindControl<Button>("button_removePart").RaiseClick();
            HeadlessTestHelper.Pump();
            Assert.Equal(partCount, parts.ItemCount);

            form.FindControl<Button>("button_duplicate").RaiseClick();
            HeadlessTestHelper.Pump();
            Assert.Equal(frameCount + 1, frames.ItemCount);
            Assert.Equal(frameCount, frames.SelectedIndex);
            form.FindControl<Button>("button_removeFrame").RaiseClick();
            HeadlessTestHelper.Pump();
            Assert.Equal(frameCount, frames.ItemCount);
            form.FindControl<Button>("button_save").RaiseClick();   // Close() would ask about the unsaved changes
            HeadlessTestHelper.Pump();
            form.Close();
        }));
    }

    [AvaloniaFact]
    public void TheAnimationPreviewAdvancesTheFrames()
    {
        if (HeadlessTestHelper.RomPath == null) return;   // no test ROM: nothing to check
        Assert.True(HeadlessTestHelper.WithRom(() =>
        {
            var form = Open();
            var frames = form.FindControl<ComboBox>("comboBox_Frame");
            Assert.True(frames.ItemCount > 1);
            Assert.Equal(0, frames.SelectedIndex);
            var play = form.FindControl<Button>("button_playAnimation");
            play.RaiseClick();

            // part editing is disabled while playing
            Assert.False(form.FindControl<HeaderedContentControl>("groupBox_part").IsEnabled);

            // run the dispatcher loop so that the DispatcherTimer ticks (frame durations are 2..N game frames = 33..ms)
            var seen = new System.Collections.Generic.HashSet<int> { 0 };
            var sw = System.Diagnostics.Stopwatch.StartNew();
            while (sw.ElapsedMilliseconds < 4000 && seen.Count < 3)
            {
                SamusTestUtil.RunLoop(100);
                seen.Add(frames.SelectedIndex);
            }
            Assert.True(seen.Count >= 3, "the preview did not advance (frames seen: " + string.Join(",", seen) + ")");

            play.RaiseClick();                // pause
            int stopped = frames.SelectedIndex;
            SamusTestUtil.RunLoop(300);
            Assert.Equal(stopped, frames.SelectedIndex);
            Assert.True(form.FindControl<HeaderedContentControl>("groupBox_part").IsEnabled);
            form.Close();
        }));
    }

    [AvaloniaFact]
    public void FrameDataPanelEditsTheTileCountAndMakesDataUnique()
    {
        if (HeadlessTestHelper.RomPath == null) return;   // no test ROM: nothing to check
        byte[] ui = null, core = null;
        int offset = 0;

        Assert.True(HeadlessTestHelper.WithRom(() =>
        {
            var form = Open();
            offset = AnimOffset(form);
            var top0 = form.FindControl<NumericUpDown>("numericUpDown_topRow0");
            Assert.Equal(4, (int)top0.Value.Value);
            Assert.Equal("Unique", form.FindControl<TextBlock>("label_topShared").Text);
            Assert.StartsWith("Used", form.FindControl<TextBlock>("label_bottomShared").Text);

            top0.Value = 6;                    // 4 -> 6 tiles in the first row of the top graphics
            HeadlessTestHelper.Pump();
            Assert.True(form.FindControl<Button>("button_save").IsEnabled);
            form.FindControl<Button>("button_save").RaiseClick();
            HeadlessTestHelper.Pump();
            ui = SamusTestUtil.RomImage();
            form.Close();
        }));

        Assert.True(HeadlessTestHelper.WithRom(() =>
        {
            var anim = new SamusAnimation(offset);
            var gfx = anim.Frames[0].Top;
            gfx.SetRow(0, 6, SamusGfx.ResizeRowData(gfx.Rows[0], 6));
            anim.Save(ROM.Stream);
            core = SamusTestUtil.RomImage();
        }));

        Assert.True(core.SequenceEqual(ui), "ROM differs from the Core edit");
    }

    [AvaloniaFact]
    public void ExportGifAndImportFrameGraphicsRoundTrip()
    {
        if (HeadlessTestHelper.RomPath == null) return;   // no test ROM: nothing to check
        Assert.True(HeadlessTestHelper.WithRom(() =>
        {
            var form = Open();
            int offset = AnimOffset(form);
            string dir = Path.Combine(Path.GetTempPath(), "mage-samus-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(dir);
            try
            {
                string gif = Path.Combine(dir, "anim.gif");
                form.ExportAnimation(gif);
                Assert.Equal("GIF89a", System.Text.Encoding.ASCII.GetString(File.ReadAllBytes(gif).Take(6).ToArray()));

                // export the frame graphics and import them again: the picture must not change
                var gfx = form.FindControl<PixelCanvas>("gfxView_gfx");
                var save = form.FindControl<Button>("button_save");
                string png = Path.Combine(dir, "gfx.png");
                gfx.Image.Save(png, mage.Drawing.ImageFormat.Png);
                var before = Colors(gfx.Image);
                var indicesBefore = Indices(gfx.Image);
                form.ImportFrameGfx(png);
                HeadlessTestHelper.Pump();
                Assert.True(before.SequenceEqual(Colors(gfx.Image)));
                Assert.True(indicesBefore.SequenceEqual(Indices(gfx.Image)));

                // the PNG is a palette PNG (like GDI+) so the indices survive, also those of duplicate palette colours
                Assert.Equal(mage.Drawing.PixelFormat.Format4bppIndexed, gfx.Image.PixelFormat);
                using (var img = new mage.Drawing.Bitmap(png))
                {
                    Assert.Equal(mage.Drawing.PixelFormat.Format4bppIndexed, img.PixelFormat);
                    Assert.True(indicesBefore.SequenceEqual(Indices(img)));
                }
                int color = Enumerable.Range(1, 15).First(c => c != gfx.Image.GetIndex(1, 1));
                using (var img = new mage.Drawing.Bitmap(png))
                {
                    img.SetIndex(1, 1, color);
                    img.Save(png, mage.Drawing.ImageFormat.Png);
                }
                form.ImportFrameGfx(png);
                HeadlessTestHelper.Pump();
                Assert.Equal(color, gfx.Image.GetIndex(1, 1));
                Assert.True(save.IsEnabled);
                save.RaiseClick();
                HeadlessTestHelper.Pump();
                Assert.Equal(color, new SamusAnimation(offset).Frames[0].Top.GetPixel(0, 1, 1));
            }
            finally { Directory.Delete(dir, true); }
            form.Close();
        }));
    }

    private static int[] Indices(mage.Drawing.Bitmap bmp)
    {
        var idx = new int[bmp.Width * bmp.Height];
        for (int y = 0; y < bmp.Height; y++)
            for (int x = 0; x < bmp.Width; x++)
                idx[y * bmp.Width + x] = bmp.GetIndex(x, y);
        return idx;
    }

    private static uint[] Colors(mage.Drawing.Bitmap bmp)
    {
        var colors = new uint[bmp.Width * bmp.Height];
        for (int y = 0; y < bmp.Height; y++)
            for (int x = 0; x < bmp.Width; x++)
                colors[y * bmp.Width + x] = (uint)bmp.GetPixel(x, y).ToArgb();
        return colors;
    }

    [AvaloniaFact]
    public void ClosingWithUnsavedChangesAsksAndCanBeCancelledOrSaved()
    {
        if (HeadlessTestHelper.RomPath == null) return;   // no test ROM: nothing to check
        Assert.True(HeadlessTestHelper.WithRom(() =>
        {
            var form = Open();
            int offset = AnimOffset(form);
            form.FindControl<TextBox>("textBox_duration").Text = "7";
            HeadlessTestHelper.Pump();
            byte before = ROM.Stream.Read8(offset);

            // Cancel keeps the window open
            TestUtil.WhenShown<mage.UI.MessageBoxWindow>(w => mage.UI.MageDialog.Click(w.Buttons[2]));
            form.Close();
            HeadlessTestHelper.Pump();
            Assert.True(form.IsVisible);
            Assert.True(form.FindControl<Button>("button_save").IsEnabled);

            // Yes saves and closes
            TestUtil.WhenShown<mage.UI.MessageBoxWindow>(w => mage.UI.MageDialog.Click(w.Buttons[0]));
            form.Close();
            HeadlessTestHelper.Pump();
            Assert.False(form.IsVisible);
            var reloaded = new SamusAnimation(offset);
            Assert.Equal(7, reloaded.Oam.Frames[0].duration);
        }));
    }

    /// <summary>Opens the canvas context menu like a right click does (ContextMenu.Open itself skips the Opening event).</summary>
    private static void OpenContextMenu(Control target)
    {
        target.RaiseEvent(new ContextRequestedEventArgs { RoutedEvent = Control.ContextRequestedEvent });
        HeadlessTestHelper.Pump();
    }

    private static void Key(Control target, Key key, KeyModifiers modifiers = KeyModifiers.None)
    {
        target.RaiseEvent(new KeyEventArgs { RoutedEvent = InputElement.KeyDownEvent, Key = key, KeyModifiers = modifiers });
        HeadlessTestHelper.Pump();
    }

    [AvaloniaFact]
    public void DraggingAPartWithTheMouseMovesItLikeTheCoreEdit()
    {
        if (HeadlessTestHelper.RomPath == null) return;   // no test ROM: nothing to check
        byte[] ui = null, core = null;
        int offset = 0;
        bool snap = Program.Config.SamusEditorSnapParts;
        Program.Config.SamusEditorSnapParts = false;          // the snapping to other parts would shift the target position
        try
        {
            Assert.True(HeadlessTestHelper.WithRom(() =>
            {
                var form = Open();
                offset = AnimOffset(form);
                var oam = form.FindControl<PixelCanvas>("tileDisplay_oam");
                var anim = new SamusAnimation(offset);
                var part = anim.Oam.Frames[0].parts[0];

                // the part's middle in canvas pixels
                int cx = part.xPos + OAM.FrameOriginX + part.Dimensions.Width / 2;
                int cy = part.yPos + OAM.FrameOriginY + part.Dimensions.Height / 2;
                Point from = WindowPoint(form, oam, cx, cy);
                form.MouseMove(from);
                form.MouseDown(from, MouseButton.Left);
                Assert.Equal(0, form.FindControl<ComboBox>("comboBox_part").SelectedIndex);   // the part under the mouse is selected
                Point to = WindowPoint(form, oam, cx + 6, cy - 3);
                form.MouseMove(to, RawInputModifiers.LeftMouseButton);
                form.MouseUp(to, MouseButton.Left);
                HeadlessTestHelper.Pump();

                int selected = form.FindControl<ComboBox>("comboBox_part").SelectedIndex;
                Assert.True(selected >= 0);
                Assert.True(form.FindControl<Button>("button_save").IsEnabled);
                form.FindControl<Button>("button_save").RaiseClick();
                HeadlessTestHelper.Pump();
                ui = SamusTestUtil.RomImage();
                moved = selected;
                form.Close();
            }));

            Assert.True(HeadlessTestHelper.WithRom(() =>
            {
                var anim = new SamusAnimation(offset);
                var p = anim.Oam.Frames[0].parts[moved];
                p.xPos += 6;
                p.yPos -= 3;
                anim.Oam.Frames[0].parts[moved] = p;
                anim.Save(ROM.Stream);
                core = SamusTestUtil.RomImage();
            }));
            Assert.True(core.SequenceEqual(ui), "ROM differs from the Core edit");
        }
        finally { Program.Config.SamusEditorSnapParts = snap; }
    }
    private static int moved;

    [AvaloniaFact]
    public void CopyAndPasteAddsThePartsAndUndoRemovesThem()
    {
        if (HeadlessTestHelper.RomPath == null) return;   // no test ROM: nothing to check
        Assert.True(HeadlessTestHelper.WithRom(() =>
        {
            var form = Open();
            var parts = form.FindControl<ComboBox>("comboBox_part");
            var oam = form.FindControl<PixelCanvas>("tileDisplay_oam");
            int count = parts.ItemCount;
            parts.SelectedIndex = 1;
            HeadlessTestHelper.Pump();
            Assert.True(form.FindControl<Button>("button_copy").IsEnabled);

            Key(oam, Avalonia.Input.Key.C, KeyModifiers.Control);
            Key(oam, Avalonia.Input.Key.V, KeyModifiers.Control);
            Assert.Equal(count + 1, parts.ItemCount);

            Key(oam, Avalonia.Input.Key.Z, KeyModifiers.Control);
            Assert.Equal(count, parts.ItemCount);
            Key(oam, Avalonia.Input.Key.Z, KeyModifiers.Control | KeyModifiers.Shift);
            Assert.Equal(count + 1, parts.ItemCount);

            // cut (Ctrl+X) removes the selected part (redo does not select anything)
            parts.SelectedIndex = count;
            HeadlessTestHelper.Pump();
            Key(oam, Avalonia.Input.Key.X, KeyModifiers.Control);
            Assert.Equal(count, parts.ItemCount);

            // H / Y flip the selected part
            parts.SelectedIndex = 0;
            HeadlessTestHelper.Pump();
            var flipX = form.FindControl<CheckBox>("checkBox_xFlip");
            bool was = flipX.IsChecked == true;
            Key(oam, Avalonia.Input.Key.H);
            Assert.Equal(!was, flipX.IsChecked == true);
            Key(oam, Avalonia.Input.Key.Delete);
            Assert.Equal(count - 1, parts.ItemCount);

            // arrow keys move a part by one pixel: one undo step per key burst
            parts.SelectedIndex = 0;
            HeadlessTestHelper.Pump();
            var x = form.FindControl<TextBox>("textBox_x");
            int x0 = Hex.ToInt(x.Text);
            Key(oam, Avalonia.Input.Key.Right);
            Key(oam, Avalonia.Input.Key.Right);
            Assert.Equal((x0 + 2) & 0x1FF, Hex.ToInt(x.Text));

            form.FindControl<Button>("button_save").RaiseClick();     // Close() would ask about the unsaved changes
            HeadlessTestHelper.Pump();
            form.Close();
        }));
    }

    [AvaloniaFact]
    public void ScreenshotWithASelectedPartAndOutlines()
    {
        if (HeadlessTestHelper.RomPath == null) return;   // no test ROM: nothing to check
        Assert.True(HeadlessTestHelper.WithRom(() =>
        {
            bool outlines = Program.Config.SamusEditorViewPartOutlines;
            Program.Config.SamusEditorViewPartOutlines = true;
            try
            {
                var form = Open();
                form.FindControl<ComboBox>("comboBox_part").SelectedIndex = 1;
                HeadlessTestHelper.Pump();
                SamusTestUtil.Shot(form, "FormSamus-part-light");
                SamusTestUtil.Dark();
                SamusTestUtil.Shot(form, "FormSamus-part-dark");
                SamusTestUtil.Light();
                form.Close();
            }
            finally { Program.Config.SamusEditorViewPartOutlines = outlines; }
        }));
    }

    [AvaloniaFact]
    public void ContextMenuShowsTheItemsOfTheSelectionState()
    {
        if (HeadlessTestHelper.RomPath == null) return;   // no test ROM: nothing to check
        Assert.True(HeadlessTestHelper.WithRom(() =>
        {
            var form = Open();
            var oam = form.FindControl<PixelCanvas>("tileDisplay_oam");
            var menu = form.FindControl<ContextMenu>("contextMenu_oam");
            Assert.Same(menu, oam.ContextMenu);
            var parts = form.FindControl<ComboBox>("comboBox_part");

            // nothing selected: add / paste here
            OpenContextMenu(oam);
            HeadlessTestHelper.Pump();
            Assert.True(form.FindControl<MenuItem>("button_addPartHere").IsVisible);
            Assert.True(form.FindControl<MenuItem>("button_pasteHere").IsVisible);
            Assert.False(form.FindControl<MenuItem>("button_cutCtx").IsVisible);
            menu.Close();

            // a part in the middle selected: layer items enabled, "bring to front" disabled for the front part
            parts.SelectedIndex = 1;
            HeadlessTestHelper.Pump();
            OpenContextMenu(oam);
            HeadlessTestHelper.Pump();
            Assert.False(form.FindControl<MenuItem>("button_addPartHere").IsVisible);
            Assert.True(form.FindControl<MenuItem>("button_cutCtx").IsVisible);
            Assert.True(form.FindControl<MenuItem>("button_toFront").IsEnabled);
            Assert.True(form.FindControl<MenuItem>("button_layerDown").IsEnabled);
            menu.Close();
            parts.SelectedIndex = 0;
            HeadlessTestHelper.Pump();
            OpenContextMenu(oam);
            HeadlessTestHelper.Pump();
            Assert.False(form.FindControl<MenuItem>("button_toFront").IsEnabled);
            Assert.False(form.FindControl<MenuItem>("button_layerUp").IsEnabled);
            menu.Close();

            // the pencil tool has no context menu
            form.FindControl<ToggleButton>("button_toolPencil").RaiseClick();
            OpenContextMenu(oam);
            HeadlessTestHelper.Pump();
            Assert.False(menu.IsOpen);
            form.Close();
        }));
    }

    [AvaloniaFact]
    public void RightClickOpensTheContextMenuAndAddsAPartAtThatPosition()
    {
        if (HeadlessTestHelper.RomPath == null) return;   // no test ROM: nothing to check
        Assert.True(HeadlessTestHelper.WithRom(() =>
        {
            var form = Open();
            var oam = form.FindControl<PixelCanvas>("tileDisplay_oam");
            var menu = form.FindControl<ContextMenu>("contextMenu_oam");
            var parts = form.FindControl<ComboBox>("comboBox_part");
            int count = parts.ItemCount;

            // right click on an empty spot (far from every part)
            Point p = WindowPoint(form, oam, OAM.FrameOriginX + 40, OAM.FrameOriginY - 20);
            form.MouseMove(p);
            form.MouseDown(p, MouseButton.Right);
            form.MouseUp(p, MouseButton.Right);
            HeadlessTestHelper.Pump();
            Assert.True(menu.IsOpen);
            Assert.True(form.FindControl<MenuItem>("button_addPartHere").IsVisible);

            form.FindControl<MenuItem>("button_addPartHere").RaiseClick();
            HeadlessTestHelper.Pump();
            menu.Close();
            Assert.Equal(count + 1, parts.ItemCount);
            Assert.Equal("28", form.FindControl<TextBox>("textBox_x").Text);    // 0x28 = 40: the click position relative to the origin
            Assert.Equal("EC", form.FindControl<TextBox>("textBox_y").Text);          // -20

            form.FindControl<Button>("button_save").RaiseClick();
            HeadlessTestHelper.Pump();
            form.Close();
        }));
    }
}

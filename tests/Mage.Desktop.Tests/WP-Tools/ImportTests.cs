using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using mage.Drawing;
using mage.Platform;
using mage.UI;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Xunit;

namespace mage.Desktop.Tests.WpTools;

public class ImportTests
{
    private const int Area = 0, RoomNum = 1;

    private static void SelectRows(ListBox list, params int[] rows)
    {
        foreach (int r in rows) list.Selection.Select(r);
    }

    [AvaloniaFact]
    public void ImportLZ77BackgroundFromPngMatchesCore()
    {
        HeadlessTestHelper.WithRom(() =>
        {
            TestUtil.CloseAllWindows();
            ToolsTestUtil.Light();
            string dir = ToolsTestUtil.TempDir();
            try
            {
                string png = ToolsTestUtil.MakePng(dir, "bg3.png", 256, 256);
                byte[] original = ToolsTestUtil.Snapshot();

                var main = ToolsTestUtil.MainWithRoom(Area, RoomNum);
                var dlg = new FormImportLZ77BG(main) { OpenFileOverride = () => png };
                dlg.Show();
                HeadlessTestHelper.Pump();
                ToolsTestUtil.Shot(dlg, "FormImportLZ77BG-empty-light");
                Assert.False(dlg.FindControl<Button>("button_ok").IsEnabled);
                Assert.False(dlg.FindControl<Control>("groupBox_options").IsEnabled);

                dlg.RaiseClick(dlg.FindControl<Button>("button_open"));
                HeadlessTestHelper.Pump();
                Assert.True(dlg.FindControl<Button>("button_ok").IsEnabled);
                Assert.True(dlg.FindControl<Control>("groupBox_options").IsEnabled);
                Assert.True(dlg.FindControl<Control>("groupBox_palette").IsEnabled);

                // rows: automatic selection off, rows 1 and 2
                var auto = dlg.FindControl<CheckBox>("checkBox_autoRows");
                var list = dlg.FindControl<ListBox>("listBox_rows");
                Assert.False(list.IsEnabled);
                auto.IsChecked = false;
                Assert.True(list.IsEnabled);
                SelectRows(list, 0, 1);
                HeadlessTestHelper.Pump();
                ToolsTestUtil.Shot(dlg, "FormImportLZ77BG-loaded-light");
                ToolsTestUtil.Dark();
                ToolsTestUtil.Shot(dlg, "FormImportLZ77BG-loaded-dark");
                ToolsTestUtil.Light();

                dlg.RaiseClick(dlg.FindControl<Button>("button_ok"));
                HeadlessTestHelper.Pump();
                Assert.Equal(DialogResult.OK, dlg.DialogResult);
                byte[] viaUi = ToolsTestUtil.Snapshot();
                Assert.True(ToolsTestUtil.CountDifferences(original, viaUi) > 0, "ROM changed");

                // same through Core
                ToolsTestUtil.ReloadRom();
                Room room = new Room(Area, RoomNum);
                PortImage pi = new PortImage(Draw.BitmapFromFile(png));
                pi.GetData(room.vram, new List<int> { 1, 2 }, false, false);
                Tileset ts = room.tileset;
                int bgPtr = Header.GetBgPointer(room.AreaID, room.RoomID, 3);
                int ttbLen = room.BG3.origLen;
                pi.WritePalette(ts.addr + 4, true);
                pi.WriteGfx(ts.addr + 8, ts.LZ77gfx.origLen, true);
                pi.WriteTileTable(bgPtr, ttbLen, true);
                Assert.Equal(ToolsTestUtil.Snapshot(), viaUi);
            }
            finally { try { Directory.Delete(dir, true); } catch { } }
        });
    }

    [AvaloniaFact]
    public void ImportLZ77RejectsWrongDimensions()
    {
        HeadlessTestHelper.WithRom(() =>
        {
            TestUtil.CloseAllWindows();
            string dir = ToolsTestUtil.TempDir();
            try
            {
                string png = ToolsTestUtil.MakePng(dir, "bad.png", 100, 100);
                var dlg = new FormImportLZ77BG(ToolsTestUtil.MainWithRoom(Area, RoomNum)) { OpenFileOverride = () => png };
                dlg.Show();
                HeadlessTestHelper.Pump();
                string text = null;
                TestUtil.WhenShown<MessageBoxWindow>(w => { text = string.Join("|", Avalonia.VisualTree.VisualExtensions.GetVisualDescendants(w).OfType<TextBlock>().Select(t => t.Text)); MageDialog.Click(w.Buttons[0]); });
                dlg.RaiseClick(dlg.FindControl<Button>("button_open"));
                HeadlessTestHelper.Pump();
                Assert.Contains("256 x 256", text);
                Assert.False(dlg.FindControl<Button>("button_ok").IsEnabled);
                dlg.Close();
            }
            finally { try { Directory.Delete(dir, true); } catch { } }
        });
    }

    [AvaloniaFact]
    public void ImportTilesetImageFromPngMatchesCore()
    {
        HeadlessTestHelper.WithRom(() =>
        {
            TestUtil.CloseAllWindows();
            ToolsTestUtil.Light();
            string dir = ToolsTestUtil.TempDir();
            try
            {
                string png = ToolsTestUtil.MakePng(dir, "tileset.png", 256, 64);
                byte[] original = ToolsTestUtil.Snapshot();
                const int tsNum = 2;

                var main = ToolsTestUtil.MainWithRoom(Area, RoomNum);
                var dlg = new FormImportRLEBG(main) { OpenFileOverride = () => png };
                dlg.Show();
                HeadlessTestHelper.Pump();
                ToolsTestUtil.Shot(dlg, "FormImportRLEBG-empty-light");
                Assert.False(dlg.FindControl<Button>("button_ok").IsEnabled);

                dlg.RaiseClick(dlg.FindControl<Button>("button_open"));
                HeadlessTestHelper.Pump();
                Assert.True(dlg.FindControl<Button>("button_ok").IsEnabled);
                Assert.True(dlg.FindControl<CheckBox>("checkBox_preserveData").IsEnabled);

                dlg.FindControl<RadioButton>("radioButton_choose").IsChecked = true;
                dlg.FindControl<ComboBox>("comboBox_tileset").SelectedIndex = tsNum;
                dlg.FindControl<CheckBox>("checkBox_autoRows").IsChecked = false;
                SelectRows(dlg.FindControl<ListBox>("listBox_rows"), 3, 4);
                HeadlessTestHelper.Pump();
                ToolsTestUtil.Shot(dlg, "FormImportRLEBG-loaded-light");
                ToolsTestUtil.Dark();
                ToolsTestUtil.Shot(dlg, "FormImportRLEBG-loaded-dark");
                ToolsTestUtil.Light();

                dlg.RaiseClick(dlg.FindControl<Button>("button_ok"));
                HeadlessTestHelper.Pump();
                Assert.Equal(DialogResult.OK, dlg.DialogResult);
                byte[] viaUi = ToolsTestUtil.Snapshot();
                Assert.True(ToolsTestUtil.CountDifferences(original, viaUi) > 0);

                ToolsTestUtil.ReloadRom();
                Tileset ts = new Tileset(ROM.Stream, tsNum);
                VramBG vram = new VramBG(ts, false);
                PortImage pi = new PortImage(Draw.BitmapFromFile(png));
                pi.GetData(vram, new List<int> { 4, 5 }, true, false);
                pi.WritePalette(ts.addr + 4, true);
                pi.WriteGfx(ts.addr, ts.RLEgfx.origLen, true);
                pi.WriteTileTable(ts.addr + 0xC, ts.tileTable.Length * 2 + 2, true);
                Assert.Equal(ToolsTestUtil.Snapshot(), viaUi);

                // the constructor can open the image directly (drag & drop / command line)
                ToolsTestUtil.ReloadRom();
                var dlg2 = new FormImportRLEBG(main, png);
                dlg2.Show();
                HeadlessTestHelper.Pump();
                Assert.True(dlg2.FindControl<Button>("button_ok").IsEnabled);
                dlg2.Close();
            }
            finally { try { Directory.Delete(dir, true); } catch { } }
        });
    }

    [AvaloniaFact]
    public void PortBackgroundExportAndImportMatchCore()
    {
        HeadlessTestHelper.WithRom(() =>
        {
            TestUtil.CloseAllWindows();
            ToolsTestUtil.Light();
            string dir = ToolsTestUtil.TempDir();
            try
            {
                byte[] original = ToolsTestUtil.Snapshot();
                var main = ToolsTestUtil.MainWithRoom(Area, RoomNum);
                Room room = main.Room;

                // ---- export (action 2): first available background
                string file = Path.Combine(dir, "bg.out");
                var export = new FormPortBG(main, 2) { SaveFileOverride = () => file };
                export.Show();
                HeadlessTestHelper.Pump();
                ToolsTestUtil.Shot(export, "FormPortBG-export-light");
                var combo = export.FindControl<ComboBox>("comboBox_bg");
                bool[] exists = room.backgrounds.GetExists();
                Assert.Equal(exists.Count(e => e) + 1, combo.ItemCount);   // + clipdata
                Assert.Equal("Export Background", export.Title);
                Assert.False(export.FindControl<CheckBox>("checkBox_preserveData").IsVisible);
                string first = (string)combo.SelectedItem;
                BG bg = first == "BG 0" ? room.BG0 : first == "BG 1" ? room.BG1 : first == "BG 2" ? room.BG2 : first == "BG 3" ? room.BG3 : room.Clip;
                export.RaiseClick(export.FindControl<Button>("button_ok"));
                HeadlessTestHelper.Pump();
                Assert.True(File.Exists(file));
                ByteStream expected = new ByteStream();
                if (bg.IsRLE) bg.WriteRLE(expected, false, true); else bg.WriteLZ77(expected, false, false, true);
                string expectedFile = Path.Combine(dir, "bg.core");
                expected.Export(expectedFile);
                Assert.Equal(File.ReadAllBytes(expectedFile), File.ReadAllBytes(file));
                Assert.Equal(original, ToolsTestUtil.Snapshot());   // exporting does not change the ROM

                // ---- import (action 0 = RLE) of the exported file into BG 2 (when it is an RLE background)
                Assert.True(bg.IsRLE, "room " + Area + "/" + RoomNum + " " + first + " is expected to be an RLE background");
                {
                    var imp = new FormPortBG(main, 0, file);
                    imp.Show();
                    HeadlessTestHelper.Pump();
                    ToolsTestUtil.Shot(imp, "FormPortBG-import-light");
                    Assert.Equal("Import Background", imp.Title);
                    Assert.False(imp.FindControl<CheckBox>("checkBox_preserveData").IsVisible);
                    var c2 = imp.FindControl<ComboBox>("comboBox_bg");
                    Assert.Equal(4, c2.ItemCount);
                    c2.SelectedIndex = 2;   // BG 2
                    imp.RaiseClick(imp.FindControl<Button>("button_ok"));
                    HeadlessTestHelper.Pump();
                    Assert.Equal(DialogResult.OK, imp.DialogResult);
                    // BG imports are kept in the room until it is saved
                    string savedUi = Path.Combine(dir, "ui.gba");
                    main.Room.SaveObjects();   // what FormMain does before saving
                    ROM.SaveROM(savedUi, false);
                    byte[] viaUi = File.ReadAllBytes(savedUi);
                    Assert.True(ToolsTestUtil.CountDifferences(original, viaUi) > 0);

                    ToolsTestUtil.ReloadRom();
                    Room r2 = new Room(Area, RoomNum);
                    r2.BG2.Import(new ByteStream(File.ReadAllBytes(file)), true, r2.Width, r2.Height, true);
                    string savedCore = Path.Combine(dir, "core.gba");
                    r2.SaveObjects();
                    ROM.SaveROM(savedCore, false);
                    Assert.Equal(File.ReadAllBytes(savedCore), viaUi);
                }
            }
            finally { try { Directory.Delete(dir, true); } catch { } }
        });
    }

    [AvaloniaFact]
    public void PortBackgroundCancelledFileDialogAbortsTheDialog()
    {
        HeadlessTestHelper.WithRom(() =>
        {
            TestUtil.CloseAllWindows();
            var old = FormPortBG.OpenFileOverride;
            try
            {
                FormPortBG.OpenFileOverride = () => null;
                var dlg = new FormPortBG(ToolsTestUtil.MainWithRoom(Area, RoomNum), 1);
                Assert.True(dlg.IsDisposed);   // the callers check IsDisposed before showing it
            }
            finally { FormPortBG.OpenFileOverride = old; }
        });
    }

    [AvaloniaFact]
    public void ImportRoomMatchesCore()
    {
        HeadlessTestHelper.WithRom(() =>
        {
            TestUtil.CloseAllWindows();
            ToolsTestUtil.Light();
            string dir = ToolsTestUtil.TempDir();
            try
            {
                byte[] original = ToolsTestUtil.Snapshot();
                string file = Path.Combine(dir, "room.mgr");
                new Room(Area, RoomNum).Export(file);

                var main = ToolsTestUtil.MainWithRoom(Area, RoomNum + 1);
                Room before = main.Room;
                var dlg = new FormImportRoom(main, file);
                Assert.False(dlg.IsDisposed);
                dlg.Show();
                HeadlessTestHelper.Pump();
                ToolsTestUtil.Shot(dlg, "FormImportRoom-light");
                ToolsTestUtil.Dark();
                ToolsTestUtil.Shot(dlg, "FormImportRoom-dark");
                ToolsTestUtil.Light();

                Assert.True(dlg.FindControl<RadioButton>("radioButton_current").IsChecked);
                Assert.True(dlg.FindControl<CheckBox>("checkBox_BGs").IsChecked);
                Assert.True(dlg.FindControl<CheckBox>("checkBox_sprites").IsChecked);
                Assert.True(dlg.FindControl<CheckBox>("checkBox_doors").IsChecked);
                Assert.True(dlg.FindControl<CheckBox>("checkBox_scrolls").IsChecked);
                Assert.False(dlg.FindControl<CheckBox>("checkBox_convertClip").IsEnabled);

                dlg.RaiseClick(dlg.FindControl<Button>("button_ok"));
                HeadlessTestHelper.Pump();
                Assert.Equal(DialogResult.OK, dlg.DialogResult);
                byte[] viaUi = ToolsTestUtil.Snapshot();
                Assert.True(ToolsTestUtil.CountDifferences(original, viaUi) > 0);
                Assert.NotSame(before, main.Room);   // the current room was replaced by the imported one
                Assert.Equal(Area, main.Room.AreaID);
                Assert.Equal(RoomNum + 1, main.Room.RoomID);

                ToolsTestUtil.ReloadRom();
                Room rm = new Room(Area, RoomNum + 1);
                rm.Import(new ByteStream(File.ReadAllBytes(file)), new[] { true, true, true, true }, false, false, true);
                Assert.Equal(ToolsTestUtil.Snapshot(), viaUi);
            }
            finally { try { Directory.Delete(dir, true); } catch { } }
        });
    }

    [AvaloniaFact]
    public void ImportRoomRejectsOtherFiles()
    {
        HeadlessTestHelper.WithRom(() =>
        {
            TestUtil.CloseAllWindows();
            string dir = ToolsTestUtil.TempDir();
            try
            {
                string file = Path.Combine(dir, "notaroom.mgr");
                File.WriteAllBytes(file, new byte[0x40]);
                bool shown = false;
                TestUtil.WhenShown<MessageBoxWindow>(w => { shown = true; MageDialog.Click(w.Buttons[0]); });
                var dlg = new FormImportRoom(ToolsTestUtil.MainWithRoom(Area, RoomNum), file);
                HeadlessTestHelper.Pump();
                Assert.True(shown);
                Assert.True(dlg.IsDisposed);
            }
            finally { try { Directory.Delete(dir, true); } catch { } }
        });
    }

    [AvaloniaFact]
    public void ImportEndingFromPngWritesTheImageToTheRom()
    {
        HeadlessTestHelper.WithRom(() =>
        {
            TestUtil.CloseAllWindows();
            ToolsTestUtil.Light();
            string dir = ToolsTestUtil.TempDir();
            try
            {
                string png = ToolsTestUtil.MakePng(dir, "ending.png", 240, 416, 5);
                byte[] original = ToolsTestUtil.Snapshot();

                var form = new FormImportEnding { OpenFileOverride = () => png };
                form.Show();
                HeadlessTestHelper.Pump();
                ToolsTestUtil.Shot(form, "FormImportEnding-light");
                ToolsTestUtil.Dark();
                ToolsTestUtil.Shot(form, "FormImportEnding-dark");
                ToolsTestUtil.Light();

                var number = form.FindControl<ComboBox>("comboBox_number");
                Assert.Equal(8, number.ItemCount);
                Assert.Equal(new Ending(ROM.Stream, 0).Requirements, form.FindControl<TextBlock>("label_stats").Text);
                var canvas = form.FindControl<mage.Controls.PixelCanvas>("pictureBox_ending");
                Assert.NotNull(canvas.Image);
                Assert.Equal(240, canvas.Image.Width);

                number.SelectedIndex = 2;
                HeadlessTestHelper.Pump();
                Assert.Equal(new Ending(ROM.Stream, 2).Requirements, form.FindControl<TextBlock>("label_stats").Text);

                var status = form.FindControl<TextBlock>("statusLabel");
                Assert.Equal("No image opened", status.Text);
                Assert.False(form.FindControl<Control>("groupBox_convert").IsEnabled);
                form.RaiseClick(form.FindControl<Button>("button_open"));
                HeadlessTestHelper.Pump();
                Assert.True(form.FindControl<Control>("groupBox_convert").IsEnabled);
                Assert.Equal("Image opened (awaiting conversion)", status.Text);

                form.RaiseClick(form.FindControl<Button>("button_go"));
                HeadlessTestHelper.Pump();
                Assert.Equal("Image converted (unsaved)", status.Text);
                Assert.True(form.FindControl<Button>("button_apply").IsEnabled);
                var converted = canvas.Image;
                ToolsTestUtil.Shot(form, "FormImportEnding-converted");

                form.RaiseClick(form.FindControl<Button>("button_apply"));
                HeadlessTestHelper.Pump();
                Assert.Equal("Image saved", status.Text);
                Assert.True(ToolsTestUtil.CountDifferences(original, ToolsTestUtil.Snapshot()) > 0);

                // what is stored in the ROM now is the converted image
                Bitmap stored = new Ending(ROM.Stream, 2).img;
                Assert.Equal(converted.Width, stored.Width);
                Assert.Equal(converted.Height, stored.Height);
                for (int y = 0; y < converted.Height; y++)
                    for (int x = 0; x < converted.Width; x++)
                        Assert.Equal(converted.GetPixel(x, y).ToArgb(), stored.GetPixel(x, y).ToArgb());
                form.Close();
            }
            finally { try { Directory.Delete(dir, true); } catch { } }
        });
    }
}

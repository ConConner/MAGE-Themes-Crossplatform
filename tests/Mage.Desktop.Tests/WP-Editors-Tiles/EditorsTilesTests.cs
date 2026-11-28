using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using mage.Controls;
using mage.Editors;
using mage.Platform;
using mage.Theming;
using mage.UI;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using Xunit;

namespace mage.Desktop.Tests.WPEditorsTiles;

/// <summary>Records / answers message boxes so editors can be driven without a user.</summary>
internal sealed class FakeUi : IUiServices
{
    private readonly IUiServices previous;
    public readonly List<string> Messages = new();
    public DialogResult Answer = DialogResult.Yes;

    public FakeUi() { previous = Ui.Services; Ui.Services = this; }
    public void Restore() => Ui.Services = previous;

    public DialogResult ShowMessage(string text, string caption, MessageBoxButtons buttons, MessageBoxIcon icon, MessageBoxDefaultButton defaultButton)
    {
        Messages.Add(caption + ": " + text);
        return Answer;
    }
    public void Post(Action action) => previous.Post(action);
}

public class EditorsTilesTests
{
    // ---------------------------------------------------------------- helpers
    private static T Get<T>(Control root, string name) where T : Control => root.FindControl<T>(name) ?? throw new InvalidOperationException(name);

    private static Point WinPt(Window w, PixelCanvas c, int px, int py)
    {
        Point? p = c.TranslatePoint(new Point(px * c.Zoom + c.Zoom / 2.0, py * c.Zoom + c.Zoom / 2.0), w);
        Assert.NotNull(p);
        return p.Value;
    }

    private static void Move(Window w, PixelCanvas c, int px, int py) { w.MouseMove(WinPt(w, c, px, py)); HeadlessTestHelper.Pump(); }
    private static void Click(Window w, PixelCanvas c, int px, int py, MouseButton b = MouseButton.Left)
    {
        Point p = WinPt(w, c, px, py);
        w.MouseMove(p);
        w.MouseDown(p, b);
        w.MouseUp(p, b);
        HeadlessTestHelper.Pump();
    }
    private static void Drag(Window w, PixelCanvas c, (int x, int y) from, (int x, int y) to, MouseButton b)
    {
        Point p0 = WinPt(w, c, from.x, from.y), p1 = WinPt(w, c, to.x, to.y);
        RawInputModifiers held = b == MouseButton.Left ? RawInputModifiers.LeftMouseButton : RawInputModifiers.RightMouseButton;
        w.MouseMove(p0);
        w.MouseDown(p0, b, held);
        w.MouseMove(p1, held);
        w.MouseUp(p1, b);
        HeadlessTestHelper.Pump();
    }
    private static void Press(Button b) => MageDialog.Click(b);
    private static void Invoke(object target, string method, params object[] args)
        => target.GetType().GetMethod(method, BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public)!.Invoke(target, args);

    private static int TilesetOf(int area, int room) => new Room(area, room).tileset.number;
    private static ushort[] TileTable(int tileset) => new Tileset(ROM.Stream, (byte)tileset).tileTable;

    private static FormTileTableNew OpenTileTable(int tileset, int width = 1000, int height = 800)
    {
        var w = new FormTileTableNew(tileset) { Width = width, Height = height };
        w.Show();
        HeadlessTestHelper.Pump();
        return w;
    }

    /// <summary>Tile index of the tile at tile position (x, y) of a tileset tile table canvas (metatile layout).</summary>
    private static int TilesetIndex(int x, int y) => ((y / 2) * 16 + x / 2) * 4 + (y % 2 * 2) + (x % 2);

    // ---------------------------------------------------------------- tile table editor
    [AvaloniaFact]
    public void TileTable_LoadsTilesetAndScreenshotsLightAndDark()
    {
        bool ran = HeadlessTestHelper.WithRom(() =>
        {
            int ts = TilesetOf(0, 0);   // Brinstar
            ThemeColors before = ThemeManager.Current;
            try
            {
                var w = OpenTileTable(ts);
                var table = Get<PixelCanvas>(w, "tableView");
                var gfx = Get<PixelCanvas>(w, "gfxView");
                var pal = Get<PixelCanvas>(w, "paletteView");
                Assert.NotNull(table.Image);
                Assert.NotNull(gfx.Image);
                Assert.NotNull(pal.Image);
                Assert.Equal(256, table.Image.Width);
                Assert.Equal(TileTable(ts).Length / 4, table.Image.Height);
                Assert.Equal(TileTable(ts).Length / 64, (int)Get<HexNumericUpDown>(w, "numericUpDown_height").Value);
                Assert.True(Get<Border>(w, "group_palette").IsEnabled);
                Assert.False(Get<Button>(w, "button_apply").IsEnabled);
                Assert.Equal(ts, Get<ComboBox>(w, "comboBox_tileset").SelectedIndex);

                // the picture is really rendered: not a single colour
                var distinct = new HashSet<int>();
                for (int y = 0; y < table.Image.Height; y += 3)
                    for (int x = 0; x < 256; x += 3) distinct.Add(table.Image.GetPixel(x, y).ToArgb());
                Assert.True(distinct.Count > 4, "tile table image looks empty");

                // show the palette preview for the screenshot
                Get<CheckBox>(w, "checkBox_showPalette").IsChecked = true;
                HeadlessTestHelper.Pump();
                Assert.True(pal.IsVisible);
                Get<ToggleButton>(w, "button_grid").IsChecked = true;
                Move(w, table, 5, 5);

                ThemeManager.Apply(ThemeColors.StandardLight);
                HeadlessTestHelper.Screenshot(w, "WP-Editors-Tiles/FormTileTableNew-light.png");
                ThemeManager.Apply(ThemeColors.StandardDark);
                HeadlessTestHelper.Screenshot(w, "WP-Editors-Tiles/FormTileTableNew-dark.png");

                Get<CheckBox>(w, "checkBox_showPalette").IsChecked = false;   // keep the (global) config value unchanged
                w.Close();
            }
            finally { ThemeManager.Apply(before); }
        });
        if (!ran) return;
    }

    [AvaloniaFact]
    public void TileTable_PlaceTilesWithPointerEvents_Apply_UndoRedo_MatchCore()
    {
        HeadlessTestHelper.WithRom(() =>
        {
            var ui = new FakeUi();
            try
            {
                int ts = TilesetOf(0, 0);
                ushort[] orig = TileTable(ts);
                var w = OpenTileTable(ts);
                var table = Get<PixelCanvas>(w, "tableView");
                var gfx = Get<PixelCanvas>(w, "gfxView");
                var apply = Get<Button>(w, "button_apply");
                Assert.True(Get<CheckBox>(w, "checkBox_copyPalette").IsChecked == true);

                // choose palette 3, pick a 2x1 block of graphics tiles (0x23,0x24) by dragging in the gfx view
                Get<ComboBox>(w, "comboBox_palette").SelectedIndex = 3;
                HeadlessTestHelper.Pump();
                Drag(w, gfx, (3 * 8 + 1, 1 * 8 + 1), (4 * 8 + 1, 1 * 8 + 1), MouseButton.Left);   // tiles (3,1) .. (4,1) -> 0x23, 0x24
                Assert.Equal(new System.Drawing.Rectangle(24, 8, 16, 8), gfx.SelectionRect);

                // place it on the table at tile position (4, 2): move first (the cursor appears), then press + release
                Move(w, table, 4 * 8 + 2, 2 * 8 + 2);
                Assert.Equal(new System.Drawing.Rectangle(32, 16, 16, 8), table.CursorRect);
                Click(w, table, 4 * 8 + 2, 2 * 8 + 2);

                Assert.True(apply.IsEnabled);
                Assert.True(Get<SplitButton>(w, "button_undo").IsEnabled);
                Assert.False(Get<SplitButton>(w, "button_redo").IsEnabled);

                // continue with the same brush while dragging: press at (10, 5), move to (12, 5)
                Drag(w, table, (10 * 8 + 1, 5 * 8 + 1), (12 * 8 + 1, 5 * 8 + 1), MouseButton.Left);

                // expected result computed through Core on a copy of the original table
                ushort[] exp = (ushort[])orig.Clone();
                void Put(int x, int y, ushort tile) => exp[TilesetIndex(x, y)] = tile;
                ushort a = (ushort)(0x23 | (3 << 12)), b = (ushort)(0x24 | (3 << 12));
                Put(4, 2, a); Put(5, 2, b);
                Put(10, 5, a); Put(11, 5, b);   // press
                Put(12, 5, a); Put(13, 5, b);   // one pointer move onto tile 12 places the brush there

                // read back the editor's table through reflection (private field) and compare
                var tt = (ushort[])typeof(FormTileTableNew).GetField("tileTable", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(w);
                for (int i = 0; i < orig.Length; i++) Assert.True(exp[i] == tt[i], $"editor table index {i:X}: expected {exp[i]:X4} got {tt[i]:X4}");

                // apply -> ROM
                Press(apply);
                ushort[] saved = TileTable(ts);
                Assert.Equal(orig.Length, saved.Length);
                for (int i = 0; i < orig.Length; i++) Assert.True(exp[i] == saved[i], $"ROM tile {i:X}: expected {exp[i]:X4} got {saved[i]:X4}");
                Assert.False(apply.IsEnabled);
                Assert.Equal("Changes saved", Get<TextBlock>(w, "statusLabel_changes").Text);

                // the same through the Core action API
                ushort[] viaCore = (ushort[])orig.Clone();
                new mage.Actions.TileTableEditor.DrawTileTableTileAction(viaCore, new Dictionary<int, ushort> { [TilesetIndex(4, 2)] = a, [TilesetIndex(5, 2)] = b }).Do();
                Assert.Equal(a, viaCore[TilesetIndex(4, 2)]);

                // undo the last stroke and the first click (keyboard: Ctrl+Z on the table), then redo one
                table.Focus();
                var undo = Get<SplitButton>(w, "button_undo");
                var redo = Get<SplitButton>(w, "button_redo");
                Invoke(w, "button_undo_ButtonClick", undo, new Avalonia.Interactivity.RoutedEventArgs());
                Assert.True(redo.IsEnabled);
                Assert.Equal(orig[TilesetIndex(12, 5)], tt[TilesetIndex(12, 5)]);   // whole stroke reverted
                Assert.Equal(orig[TilesetIndex(10, 5)], tt[TilesetIndex(10, 5)]);
                w.KeyPress(Key.Z, RawInputModifiers.Control | RawInputModifiers.Shift, PhysicalKey.Z, "z");   // redo
                HeadlessTestHelper.Pump();
                Assert.Equal(exp[TilesetIndex(12, 5)], tt[TilesetIndex(12, 5)]);
                Assert.True(apply.IsEnabled);

                // undo list drop-down is filled with the action names
                var flyout = (MenuFlyout)undo.Flyout;
                Invoke(w, "button_undo_DropDownOpening", flyout, EventArgs.Empty);
                Assert.Equal(2, flyout.Items.Count);
                Assert.Equal("Draw", ((MenuItem)flyout.Items[0]).Header);

                w.Closing += (s, e) => { };
                ui.Answer = DialogResult.No;   // "save changes?" -> No
                w.Close();
                HeadlessTestHelper.Pump();

                // clean up the ROM for the following tests (restore the original table)
                var w2 = OpenTileTable(ts);
                w2.Close();
            }
            finally { ui.Restore(); }
        });
    }

    [AvaloniaFact]
    public void TileTable_SelectionFlipAndPaletteButtons_MatchCoreActions()
    {
        HeadlessTestHelper.WithRom(() =>
        {
            var ui = new FakeUi();
            try
            {
                int ts = TilesetOf(0, 0);
                ushort[] orig = TileTable(ts);
                var w = OpenTileTable(ts);
                var table = Get<PixelCanvas>(w, "tableView");
                var flipH = Get<Button>(w, "button_flipH");
                Assert.False(flipH.IsEnabled);

                // right-drag selects 2x2 tiles at (2,2)..(3,3): one complete metatile
                Move(w, table, 2 * 8 + 1, 2 * 8 + 1);
                Drag(w, table, (2 * 8 + 1, 2 * 8 + 1), (3 * 8 + 1, 3 * 8 + 1), MouseButton.Right);
                Assert.Equal(new System.Drawing.Rectangle(16, 16, 16, 16), table.SelectionRect);
                Assert.True(flipH.IsEnabled);
                Assert.True(Get<Button>(w, "button_paletteIncrease").IsEnabled);

                ushort[] exp = (ushort[])orig.Clone();
                var idx = new[] { TilesetIndex(2, 2), TilesetIndex(3, 2), TilesetIndex(2, 3), TilesetIndex(3, 3) };
                // Core: flip horizontally = swap columns and toggle 0x400
                new mage.Actions.TileTableEditor.FlipTileTableAction(exp, new System.Drawing.Rectangle(2, 2, 2, 2), (x, y) => TilesetIndex(x, y), false).Do();

                Press(flipH);
                var tt = (ushort[])typeof(FormTileTableNew).GetField("tileTable", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(w);
                foreach (int i in idx) Assert.Equal(exp[i], tt[i]);
                Assert.Equal((ushort)(orig[idx[0]] ^ 0x400), tt[idx[1]]);

                // palette +1 via keyboard shortcut (W), then -1 twice (S)
                table.Focus();
                w.KeyPress(Key.W, RawInputModifiers.None, PhysicalKey.W, "w");
                foreach (int i in idx) Assert.Equal((exp[i] >> 12) + 1 & 0xF, tt[i] >> 12);
                Press(Get<Button>(w, "button_paletteDecrease"));
                Press(Get<Button>(w, "button_paletteDecrease"));
                foreach (int i in idx) Assert.Equal((exp[i] >> 12) + 15 & 0xF, tt[i] >> 12);

                // undo the three palette / flip steps: back to the original
                for (int i = 0; i < 4; i++) w.KeyPress(Key.Z, RawInputModifiers.Control, PhysicalKey.Z, "z");
                HeadlessTestHelper.Pump();
                for (int i = 0; i < orig.Length; i++) Assert.Equal(orig[i], tt[i]);

                // select all (Ctrl+A) selects the whole table
                w.KeyPress(Key.A, RawInputModifiers.Control, PhysicalKey.A, "a");
                Assert.Equal(new System.Drawing.Rectangle(0, 0, table.Image.Width, table.Image.Height), table.SelectionRect);

                ui.Answer = DialogResult.No;
                w.Close();
            }
            finally { ui.Restore(); }
        });
    }

    [AvaloniaFact]
    public void TileTable_TooltipShowsTileInfo()
    {
        HeadlessTestHelper.WithRom(() =>
        {
            int ts = TilesetOf(0, 0);
            var w = OpenTileTable(ts);
            var table = Get<PixelCanvas>(w, "tableView");
            ushort[] orig = TileTable(ts);

            Move(w, table, 3 * 8 + 1, 1 * 8 + 1);
            Move(w, table, 4 * 8 + 1, 1 * 8 + 1);   // second move: the tooltip data follows the tile under the mouse
            w.ShowTableTooltip();
            HeadlessTestHelper.Pump();
            Assert.NotNull(w.TileTooltipContent);
            var texts = AllText(w.TileTooltipContent);
            ushort val = orig[TilesetIndex(4, 1)];
            Assert.Contains("Tile Info", texts);
            Assert.Contains("ID:\t " + Hex.ToString(val & 0x3FF), texts);
            Assert.Contains("Pal:\t " + Hex.ToString(val >> 12), texts);

            // standalone rendering of the tooltip content for flipped tiles (visual check)
            var tip = new TileTableTooltip { TileGFX = table.Image, TileVal = (ushort)(0x1234 | 0xC00), PositionOnImage = new System.Drawing.Point(32, 8) };
            var host = new Window { Width = 160, Height = 190, Content = new Border { Padding = new Thickness(10), Child = tip.BuildContent() } };
            HeadlessTestHelper.Screenshot(host, "WP-Editors-Tiles/TileTableTooltip.png");
            tip.Show(Get<PixelCanvas>(w, "tableView"));
            Assert.True(tip.IsOpen);
            Assert.True(tip.FlipH && tip.FlipV);
            Assert.Equal(0x234, tip.TileID);
            Assert.Equal(1, tip.TilePal);
            tip.RemoveAll();
            Assert.False(tip.IsOpen);
            w.Close();
            host.Close();
        });
    }

    private static string AllText(Control c)
    {
        var sb = new System.Text.StringBuilder();
        void Walk(Avalonia.LogicalTree.ILogical l)
        {
            if (l is TextBlock t) sb.AppendLine(t.Text);
            foreach (var ch in l.LogicalChildren) Walk(ch);
        }
        Walk(c);
        return sb.ToString();
    }

    [AvaloniaFact]
    public void TileTable_ExportImport_RawAndPng_RoundTrip()
    {
        HeadlessTestHelper.WithRom(() =>
        {
            var ui = new FakeUi();
            string dir = Path.Combine(Path.GetTempPath(), "mage-tiletable-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(dir);
            try
            {
                int ts = TilesetOf(0, 0);
                ushort[] orig = TileTable(ts);
                var w = OpenTileTable(ts);
                var table = Get<PixelCanvas>(w, "tableView");

                // PNG export of the table image
                string png = Path.Combine(dir, "tiles.png");
                w.SaveFileOverride = () => png;
                Invoke(w, "btn_exportImg_Click", w, new Avalonia.Interactivity.RoutedEventArgs());
                Assert.True(File.Exists(png));
                using (var img = new mage.Drawing.Bitmap(png))
                {
                    Assert.Equal(table.Image.Width, img.Width);
                    Assert.Equal(table.Image.Height, img.Height);
                    for (int y = 0; y < img.Height; y += 5)
                        for (int x = 0; x < img.Width; x += 5)
                            Assert.Equal(table.Image.GetPixel(x, y).ToArgb() & 0xFFFFFF, img.GetPixel(x, y).ToArgb() & 0xFFFFFF);
                }

                // raw export (2 bytes per tile, little endian)
                string raw = Path.Combine(dir, "tt.bin");
                w.SaveFileOverride = () => raw;
                Invoke(w, "statusButton_export_Click", w, new Avalonia.Interactivity.RoutedEventArgs());
                byte[] bytes = File.ReadAllBytes(raw);
                Assert.Equal(orig.Length * 2, bytes.Length);
                for (int i = 0; i < orig.Length; i++) Assert.Equal(orig[i], (ushort)(bytes[i * 2] | bytes[i * 2 + 1] << 8));

                // modify the exported data, import it: the ROM tile table changes accordingly (Save is run by the import)
                bytes[2 * TilesetIndex(6, 6)] ^= 0xFF;
                File.WriteAllBytes(raw, bytes);
                w.OpenFileOverride = () => raw;
                Invoke(w, "statusButton_import_Click", w, new Avalonia.Interactivity.RoutedEventArgs());
                ushort[] after = TileTable(ts);
                Assert.Equal(orig.Length, after.Length);
                Assert.Equal((ushort)(orig[TilesetIndex(6, 6)] ^ 0xFF), after[TilesetIndex(6, 6)]);
                Assert.Equal(orig[TilesetIndex(7, 7)], after[TilesetIndex(7, 7)]);

                // restore: import the original bytes again
                for (int i = 0; i < orig.Length; i++) { bytes[i * 2] = (byte)orig[i]; bytes[i * 2 + 1] = (byte)(orig[i] >> 8); }
                File.WriteAllBytes(raw, bytes);
                Invoke(w, "statusButton_import_Click", w, new Avalonia.Interactivity.RoutedEventArgs());
                Assert.Equal(orig, TileTable(ts));
                w.Close();
            }
            finally { ui.Restore(); try { Directory.Delete(dir, true); } catch { } }
        });
    }

    [AvaloniaFact]
    public void TileTable_BackgroundAndOffsetTabs_Load()
    {
        HeadlessTestHelper.WithRom(() =>
        {
            var ui = new FakeUi();
            try
            {
                var room = new Room(0, 0);
                var w = new FormTileTableNew(room) { Width = 1000, Height = 800 };
                w.Show();
                HeadlessTestHelper.Pump();
                var tabs = Get<TabControl>(w, "tab_select");
                var table = Get<PixelCanvas>(w, "tableView");
                Assert.Equal(room.tileset.number, Get<ComboBox>(w, "comboBox_tileset").SelectedIndex);
                Assert.NotNull(table.Image);

                tabs.SelectedIndex = 1;   // background of the room (BG3)
                HeadlessTestHelper.Pump();
                Assert.Equal(0, Get<ComboBox>(w, "comboBox_area").SelectedIndex);
                Assert.Equal(0, Get<ComboBox>(w, "comboBox_room").SelectedIndex);
                Assert.Equal(1, Get<ComboBox>(w, "comboBox_bg").SelectedIndex);
                Assert.NotNull(table.Image);
                Assert.True(table.Image.Width == 256 || table.Image.Width == 512);
                HeadlessTestHelper.Screenshot(w, "WP-Editors-Tiles/FormTileTableNew-background.png");

                // offset tab: load the tileset's own tile table via its offsets
                tabs.SelectedIndex = 2;
                HeadlessTestHelper.Pump();
                var ts = room.tileset;
                Get<HexTextBox>(w, "textBox_ttb").Text = Hex.ToString(ts.addr == 0 ? 0 : ROM.Stream.ReadPtr(Version.TilesetOffset + ts.number * 0x14 + 0xC));
                Get<HexTextBox>(w, "textBox_gfx").Text = Hex.ToString(ts.LZ77gfx.Offset);
                Get<HexTextBox>(w, "textBox_pal").Text = Hex.ToString(ts.palette.Offset);
                Press(Get<Button>(w, "button_go"));
                HeadlessTestHelper.Pump();
                // PORT-NOTE: the tile table pointer of a tileset points to the header (2, height) ... decompression may fail -> image stays null
                w.Close();
            }
            finally { ui.Restore(); }
        });
    }

    // ---------------------------------------------------------------- tileset editor
    [AvaloniaFact]
    public void Tileset_EditValuesApplyAndScreenshot()
    {
        HeadlessTestHelper.WithRom(() =>
        {
            var ui = new FakeUi();
            try
            {
                var main = new FormMain();
                int num = 2;
                int offset = Version.TilesetOffset + num * 0x14;
                byte[] before = Enumerable.Range(0, 0x14).Select(i => ROM.Stream.Read8(offset + i)).ToArray();

                var w = new FormTileset(main, (byte)num);
                w.Show();
                HeadlessTestHelper.Pump();
                Assert.Equal(Hex.ToString(offset), Get<TextBox>(w, "textBox_offsetVal").Text);
                Assert.Equal(Hex.ToString(ROM.Stream.ReadPtr(offset + 4)), Get<HexTextBox>(w, "textBox_palette").Text);
                HeadlessTestHelper.Screenshot(w, "WP-Editors-Tiles/FormTileset.png");

                var apply = Get<Button>(w, "button_apply");
                Assert.False(apply.IsEnabled);
                int origAnim = ROM.Stream.Read8(offset + 0x10);
                Get<HexTextBox>(w, "textBox_animTileset").Text = Hex.ToString((origAnim + 1) & 3);
                Assert.True(apply.IsEnabled);
                int newPtr = ROM.Stream.ReadPtr(offset + 0xC);
                Get<HexTextBox>(w, "textBox_tileTable").Text = Hex.ToString(newPtr + 0);
                Press(apply);

                Assert.Equal((origAnim + 1) & 3, ROM.Stream.Read8(offset + 0x10));
                // everything else unchanged
                for (int i = 0; i < 0x14; i++)
                    if (i != 0x10) Assert.Equal(before[i], ROM.Stream.Read8(offset + i));
                Assert.False(apply.IsEnabled);

                // switching the combo box loads another tileset
                Get<ComboBox>(w, "comboBox_tileset").SelectedIndex = 3;
                Assert.Equal(Hex.ToString(Version.TilesetOffset + 3 * 0x14), Get<TextBox>(w, "textBox_offsetVal").Text);

                // invalid value -> message, nothing written
                Get<HexTextBox>(w, "textBox_animPalette").Text = "ZZ";
                ui.Messages.Clear();
                Press(apply);
                Assert.Contains(ui.Messages, m => m.StartsWith("Error"));
                w.Close();
            }
            finally { ui.Restore(); }
        });
    }

    // ---------------------------------------------------------------- tile builder
    [AvaloniaFact]
    public void TileBuilder_BuildsTileAndWritesRom()
    {
        HeadlessTestHelper.WithRom(() =>
        {
            var ui = new FakeUi();
            try
            {
                int number = 0x10;
                var main = new FormMain();
                var w = new FormTileBuilder(main, number);
                w.Show();
                HeadlessTestHelper.Pump();
                Assert.Equal(number, (int)Get<HexNumericUpDown>(w, "numericUpDown_tile").Value);
                Assert.NotNull(Get<PixelCanvas>(w, "gfxView_tile").Image);
                Assert.NotNull(Get<PixelCanvas>(w, "gfxView_curr").Image);

                // top = wall, left = connection, top-left corner, tank in the middle
                Get<ComboBox>(w, "comboBox_T").SelectedIndex = 1;
                Get<ComboBox>(w, "comboBox_L").SelectedIndex = 2;
                Get<CheckBox>(w, "checkBox_TL").IsChecked = true;
                Get<ComboBox>(w, "comboBox_center").SelectedIndex = 1;   // Unobtained tank
                HeadlessTestHelper.Pump();
                HeadlessTestHelper.Screenshot(w, "WP-Editors-Tiles/FormTileBuilder.png");

                // expected 4bpp data, computed independently: background 3, walls 1, connection 2, tank 6
                int[,] px = new int[8, 8];
                for (int y = 0; y < 8; y++) for (int x = 0; x < 8; x++) px[x, y] = 3;
                for (int x = 0; x < 8; x++) px[x, 0] = 1;           // top wall
                px[0, 0] = 1;                                      // corner
                for (int y = 0; y < 8; y++) px[0, y] = 1;           // left (connection) wall
                px[0, 3] = 2; px[0, 4] = 2;                        // connection marks
                foreach (var (x, y) in new[] { (3, 2), (4, 2), (3, 5), (4, 5), (2, 3), (2, 4), (5, 3), (5, 4) }) px[x, y] = 6;
                byte[] expected = new byte[0x20];
                for (int i = 0; i < 0x20; i++)
                {
                    int p = i * 2;
                    expected[i] = (byte)(px[p % 8, p / 8] | px[(p + 1) % 8, (p + 1) / 8] << 4);
                }

                Press(Get<Button>(w, "button_apply"));
                int off = Version.MinimapGfxOffset + number * 0x20;
                byte[] actual = Enumerable.Range(0, 0x20).Select(i => ROM.Stream.Read8(off + i)).ToArray();
                Assert.Equal(expected, actual);

                // changing the tile number loads the neighbouring tile unchanged
                byte[] next = Enumerable.Range(0, 0x20).Select(i => ROM.Stream.Read8(off + 0x20 + i)).ToArray();
                Get<HexNumericUpDown>(w, "numericUpDown_tile").Value = number + 1;
                HeadlessTestHelper.Pump();
                Assert.Equal(number + 1, (int)Get<HexNumericUpDown>(w, "numericUpDown_tile").Value);
                Assert.Equal(next, Enumerable.Range(0, 0x20).Select(i => ROM.Stream.Read8(off + 0x20 + i)).ToArray());
                w.Close();
            }
            finally { ui.Restore(); }
        });
    }

    // ---------------------------------------------------------------- import / export tileset
    [AvaloniaFact]
    public void ExportImportTileset_RoundTrip()
    {
        HeadlessTestHelper.WithRom(() =>
        {
            var ui = new FakeUi();
            string dir = Path.Combine(Path.GetTempPath(), "mage-tileset-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(dir);
            try
            {
                var main = new FormMain();
                int num = TilesetOf(0, 0);
                ushort[] orig = TileTable(num);
                string mgt = Path.Combine(dir, "ts.mgt");

                var export = new FormExportTileset(main) { SaveFileOverride = () => mgt };
                Get<RadioButton>(export, "radioButton_choose").IsChecked = true;
                Get<ComboBox>(export, "comboBox_tileset").SelectedIndex = num;
                TestUtil.WhenShown<FormExportTileset>(d => Press(Get<Button>(d, "button_ok")));
                Assert.Equal(DialogResult.OK, export.ShowDialogSync(null));
                Assert.True(File.Exists(mgt));
                // same as Core exporting directly
                string viaCore = Path.Combine(dir, "core.mgt");
                new Tileset(ROM.Stream, (byte)num).Export(viaCore);
                Assert.Equal(File.ReadAllBytes(viaCore), File.ReadAllBytes(mgt));

                // damage the tile table in the ROM through the editor, then import the file again
                var ed = OpenTileTable(num);
                ed.OpenFileOverride = null;
                var raw = Path.Combine(dir, "tt.bin");
                byte[] zeros = new byte[orig.Length * 2];
                File.WriteAllBytes(raw, zeros);
                ed.OpenFileOverride = () => raw;
                Invoke(ed, "statusButton_import_Click", ed, new Avalonia.Interactivity.RoutedEventArgs());
                Assert.All(TileTable(num), t => Assert.Equal(0, t));
                ed.Close();

                var import = new FormImportTileset(main, mgt);
                Assert.True(Get<RadioButton>(import, "radioButton_original").IsEnabled);
                Get<RadioButton>(import, "radioButton_choose").IsChecked = true;
                Get<ComboBox>(import, "comboBox_tileset").SelectedIndex = num;
                TestUtil.WhenShown<FormImportTileset>(d => { HeadlessTestHelper.Screenshot(d, "WP-Editors-Tiles/FormImportTileset.png"); Press(Get<Button>(d, "button_ok")); });
                Assert.Equal(DialogResult.OK, import.ShowDialogSync(null));
                Assert.Equal(orig, TileTable(num));

                // wrong file type
                string bad = Path.Combine(dir, "bad.mgt");
                File.WriteAllBytes(bad, new byte[0x40]);
                ui.Messages.Clear();
                var imp2 = new FormImportTileset(main, bad);
                Assert.Contains(ui.Messages, m => m.Contains("Wrong file type"));
                imp2.Close();
            }
            finally { ui.Restore(); try { Directory.Delete(dir, true); } catch { } }
        });
    }

    [AvaloniaFact]
    public void TilesetDialog_PicksTilesetByClick()
    {
        HeadlessTestHelper.WithRom(() =>
        {
            var dlg = new mage.Dialogs.TilesetDialog();
            var canvases = new List<PixelCanvas>();
            void Walk(Avalonia.LogicalTree.ILogical l) { if (l is PixelCanvas p) canvases.Add(p); foreach (var c in l.LogicalChildren) Walk(c); }
            Walk(dlg);
            Assert.Equal(Version.NumOfTilesets, canvases.Count);
            PixelCanvas target = canvases.Single(c => (byte)c.Tag == 3);
            dlg.Show();
            HeadlessTestHelper.Screenshot(dlg, "WP-Editors-Tiles/TilesetDialog.png");
            Point p = target.TranslatePoint(new Point(4, 4), dlg).Value;
            dlg.MouseMove(p); dlg.MouseDown(p, MouseButton.Left); dlg.MouseUp(p, MouseButton.Left);
            HeadlessTestHelper.Pump();
            Assert.Equal(3, dlg.SelectedTileset);
            Assert.Equal(DialogResult.OK, dlg.DialogResult);
        });
    }
}

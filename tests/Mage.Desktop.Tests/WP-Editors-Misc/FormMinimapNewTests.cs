using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using mage.Controls;
using mage.Data;
using mage.Editors.NewEditors;
using System.Collections.Generic;
using Xunit;

namespace mage.Desktop.Tests.WpEditorsMisc;

public class FormMinimapNewTests
{
    // screen point (window coordinates) of an image pixel of a canvas
    private static Point At(Window w, PixelCanvas c, double imgX, double imgY)
        => c.TranslatePoint(new Point(imgX * c.Zoom, imgY * c.Zoom), w).Value;

    private static ushort[,] Squares(Minimap m)
    {
        var a = new ushort[32, 32];
        for (int y = 0; y < 32; y++) for (int x = 0; x < 32; x++) a[x, y] = m.GetSquare(new System.Drawing.Point(x, y));
        return a;
    }

    [AvaloniaFact]
    public void OpensAndRendersTilesAndMapInLightAndDark()
    {
        HeadlessTestHelper.WithRom(() =>
        {
            TestUtil.CloseAllWindows();
            MiscTestUtil.Light();
            var main = FormHeaderTests.MainWithRoom(0, 0);
            var form = new FormMinimapNew(main);
            form.Show();
            HeadlessTestHelper.Pump();

            var tiles = form.FindControl<PixelCanvas>("tileDisplay_tiles");
            var map = form.FindControl<PixelCanvas>("tileDisplay_map");
            Assert.NotNull(tiles.Image);
            Assert.NotNull(map.Image);
            Assert.Equal(32 * 10 + 2, tiles.Image.Width);
            Assert.Equal(256, map.Image.Width);
            Assert.Equal(0, form.FindControl<ComboBox>("comboBox_area").SelectedIndex);
            Assert.Equal(0, form.FindControl<ComboBox>("comboBox_state").SelectedIndex);
            // the map shows something
            bool drawn = false;
            for (int y = 0; y < 256 && !drawn; y++) for (int x = 0; x < 256; x++) if (map.Image.GetPixel(x, y).A != 0) { drawn = true; break; }
            Assert.True(drawn);

            // room outlines on
            form.RaiseClick(form.FindControl<ToggleButton>("button_viewRooms"));
            form.FindControl<ToggleButton>("button_grid").IsChecked = true;
            HeadlessTestHelper.Pump();
            Assert.True(map.ShowGrid);

            MiscTestUtil.Shot(form, "FormMinimapNew-light");
            MiscTestUtil.Dark();
            MiscTestUtil.Shot(form, "FormMinimapNew-dark");
            MiscTestUtil.Light();
            form.Close();
            main.Close();
        });
    }

    [AvaloniaFact]
    public void DrawingATileWritesTheSameMapAsTheCoreEdit()
    {
        HeadlessTestHelper.WithRom(() =>
        {
            TestUtil.CloseAllWindows();
            byte[] backup = ROM.BackupData();

            // ---- Core edit: tile 69 (5, 2 in the picker) with palette 1 at map square (3, 4)
            Minimap core = ROM.LoadMinimap(0).Copy();
            ushort original = core.GetSquare(new System.Drawing.Point(3, 4));
            core.SetSquare(new System.Drawing.Point(3, 4), new MapTile { TileID = 5 + 2 * 32, Palette = Version.IsMF ? 0 : 1 });
            ROM.SaveMinimap(core);
            ushort[,] expected = Squares(ROM.LoadMinimap(0));
            ROM.RestoreData(backup);
            ROM.ResetEditedLists();
            Assert.NotEqual(expected[3, 4], original);

            // ---- the same edit through the UI
            var main = FormHeaderTests.MainWithRoom(0, 0);
            var form = new FormMinimapNew(main);
            form.Show();
            HeadlessTestHelper.Pump();
            var tiles = form.FindControl<PixelCanvas>("tileDisplay_tiles");
            var map = form.FindControl<PixelCanvas>("tileDisplay_map");
            var apply = form.FindControl<Button>("button_apply");
            var undo = form.FindControl<SplitButton>("button_undo");
            Assert.False(apply.IsEnabled);
            Assert.False(undo.IsEnabled);

            // pick tile 69 in the tile picker (cells are 10 px, with a 1 px border)
            Point p = At(form, tiles, 5 * 10 + 5, 2 * 10 + 5);
            form.MouseMove(p);
            form.MouseDown(p, MouseButton.Left);
            form.MouseUp(p, MouseButton.Left);
            HeadlessTestHelper.Pump();
            Assert.Equal("ID: " + Hex.ToString(69), form.FindControl<TextBlock>("statusLabel_coor").Text);

            // draw it at map square (3, 4)
            Point m = At(form, map, 3 * 8 + 4, 4 * 8 + 4);
            form.MouseMove(m);
            form.MouseDown(m, MouseButton.Left);
            form.MouseUp(m, MouseButton.Left);
            HeadlessTestHelper.Pump();
            Assert.True(apply.IsEnabled);
            Assert.True(undo.IsEnabled);

            // undo / redo work on the action
            form.RaiseClick(undo);
            HeadlessTestHelper.Pump();
            Assert.False(undo.IsEnabled);
            Assert.True(form.FindControl<SplitButton>("button_redo").IsEnabled);
            form.RaiseClick(form.FindControl<SplitButton>("button_redo"));
            HeadlessTestHelper.Pump();
            Assert.True(undo.IsEnabled);

            form.RaiseClick(apply);
            HeadlessTestHelper.Pump();
            Assert.False(apply.IsEnabled);
            Assert.Equal(expected, Squares(ROM.LoadMinimap(0)));
            form.Close();
            main.Close();
        });
    }

    [AvaloniaFact]
    public void SelectingAndFlippingMapTilesMatchesTheCoreEdit()
    {
        HeadlessTestHelper.WithRom(() =>
        {
            TestUtil.CloseAllWindows();
            byte[] backup = ROM.BackupData();

            // ---- Core: flip squares (2,2) and (3,2) horizontally (swap + xFlip toggled)
            Minimap core = ROM.LoadMinimap(0).Copy();
            MapTile t1 = core.GetSquare(new System.Drawing.Point(2, 2));
            MapTile t2 = core.GetSquare(new System.Drawing.Point(3, 2));
            t1.xFlip = !t1.xFlip; t2.xFlip = !t2.xFlip;
            core.SetSquare(new System.Drawing.Point(2, 2), t2);
            core.SetSquare(new System.Drawing.Point(3, 2), t1);
            ROM.SaveMinimap(core);
            ushort[,] expected = Squares(ROM.LoadMinimap(0));
            ROM.RestoreData(backup);
            ROM.ResetEditedLists();
            Assert.NotEqual(expected, Squares(ROM.LoadMinimap(0)));

            var main = FormHeaderTests.MainWithRoom(0, 0);
            var form = new FormMinimapNew(main);
            form.Show();
            HeadlessTestHelper.Pump();
            var map = form.FindControl<PixelCanvas>("tileDisplay_map");
            var flip = form.FindControl<Button>("button_flipMapH");
            Assert.False(flip.IsEnabled);

            // right drag selects two squares
            Point a = At(form, map, 2 * 8 + 4, 2 * 8 + 4), b = At(form, map, 3 * 8 + 4, 2 * 8 + 4);
            form.MouseMove(a);
            form.MouseDown(a, MouseButton.Right);
            form.MouseMove(b, RawInputModifiers.RightMouseButton);
            form.MouseUp(b, MouseButton.Right);
            HeadlessTestHelper.Pump();
            Assert.Equal(new System.Drawing.Rectangle(2 * 8, 2 * 8, 16, 8), map.SelectionRect);
            Assert.True(flip.IsEnabled);

            form.RaiseClick(flip);
            HeadlessTestHelper.Pump();
            form.RaiseClick(form.FindControl<Button>("button_apply"));
            HeadlessTestHelper.Pump();
            Assert.Equal(expected, Squares(ROM.LoadMinimap(0)));
            form.Close();
            main.Close();
        });
    }

    [AvaloniaFact]
    public void ZoomButtonsAndKeysWork()
    {
        HeadlessTestHelper.WithRom(() =>
        {
            TestUtil.CloseAllWindows();
            var main = FormHeaderTests.MainWithRoom(0, 0);
            var form = new FormMinimapNew(main);
            form.Show();
            HeadlessTestHelper.Pump();
            var map = form.FindControl<PixelCanvas>("tileDisplay_map");
            var tiles = form.FindControl<PixelCanvas>("tileDisplay_tiles");
            Assert.Equal(2, map.Zoom);
            Assert.Equal("200%", form.FindControl<TextBlock>("label_mapZoom").Text);
            form.RaiseClick(form.FindControl<Button>("button_mapZoomIn"));
            Assert.Equal(4, map.Zoom);
            Assert.Equal("400%", form.FindControl<TextBlock>("label_mapZoom").Text);
            for (int i = 0; i < 5; i++) form.RaiseClick(form.FindControl<Button>("button_mapZoomOut"));
            Assert.Equal(1, map.Zoom);
            Assert.False(form.FindControl<Button>("button_mapZoomOut").IsEnabled);

            // 'H' flips the tile picker when nothing is selected on the map
            var flipH = form.FindControl<ToggleButton>("button_flipTilesH");
            Assert.NotEqual(true, flipH.IsChecked);
            tiles.RaiseEvent(new KeyEventArgs { RoutedEvent = InputElement.KeyDownEvent, Key = Key.H });
            HeadlessTestHelper.Pump();
            Assert.Equal(true, flipH.IsChecked);
            form.Close();
            main.Close();
        });
    }
}

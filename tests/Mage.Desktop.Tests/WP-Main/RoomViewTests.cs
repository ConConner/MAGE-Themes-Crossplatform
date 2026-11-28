using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using mage.Actions.RoomEditor;
using System;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using Xunit;
using Xunit.Abstractions;

namespace mage.Desktop.Tests.WPMain;

public class RoomViewTests
{
    private readonly ITestOutputHelper o;
    public RoomViewTests(ITestOutputHelper o) { this.o = o; }

    private static (int a, int r, int w, int h) BiggestRoom()
    {
        (int a, int r, int w, int h) best = default;
        for (int a = 0; a < Version.AreaNames.Length; a++)
            for (int r = 0; r < Version.RoomsPerArea[a]; r++)
            {
                try
                {
                    var room = new Room(a, r);
                    if (room.Width * room.Height > best.w * best.h) best = (a, r, room.Width, room.Height);
                }
                catch { }
            }
        return best;
    }

    [AvaloniaFact]
    public void EditRenderUploadOfABigRoomIsFast()
    {
        if (HeadlessTestHelper.RomPath == null) return;
        string rom = MainTestHelper.CopyRom(out string dir);
        try
        {
            using var ui = new RecordingUi();
            var main = MainTestHelper.OpenMain(rom, 1400, 900);
            var big = BiggestRoom();
            o.WriteLine($"biggest room: area {big.a} room {big.r}: {big.w}x{big.h} blocks = {big.w * 16}x{big.h * 16} px");
            main.JumpToRoom(big.a, big.r);
            HeadlessTestHelper.Pump();

            var roomView = main.Find<RoomView>("roomView");
            // all view options on (worst case)
            foreach (string n in new[] { "menuItem_viewSprites", "menuItem_outlineSprites", "menuItem_outlineDoors", "menuItem_outlineScrolls", "menuItem_outlineScreens", "menuItem_viewClipCollision" })
            {
                var item = main.Find<CheckMenuItem>(n);
                if (item.IsEnabled && !item.Checked) item.Fire();
            }
            HeadlessTestHelper.Pump();

            Block[,] blocks = new Block[1, 1];
            Block b; b.BG0 = b.BG1 = b.BG2 = 0x12; b.CLP = 0xFFFF; blocks[0, 0] = b;

            var sw = Stopwatch.StartNew();
            roomView.RedrawAll();
            sw.Stop();
            o.WriteLine($"full redraw + upload: {sw.Elapsed.TotalMilliseconds:F1} ms");

            // a block edit: action + partial render + upload
            var times = new double[10];
            for (int i = 0; i < times.Length; i++)
            {
                sw.Restart();
                main.PerformAction(new EditBlocks(main.Room.backgrounds, blocks, new Point(10 + i, 10), 2, 0xFFFF, false));
                sw.Stop();
                times[i] = sw.Elapsed.TotalMilliseconds;
            }
            o.WriteLine("edit + render + upload (ms): " + string.Join(" ", times.Select(t => t.ToString("F1"))));
            double median = times.OrderBy(t => t).ElementAt(times.Length / 2);
            Assert.True(median < 50, $"median edit+render+upload took {median:F1} ms");
            HeadlessTestHelper.Pump();
            main.Close();
        }
        finally { Directory.Delete(dir, true); }
    }

    private static byte[] Snapshot(RoomView view)
    {
        var img = view.BackgroundImage;
        byte[] bytes = new byte[img.Width * img.Height * 4];
        img.CopyToBgra32(bytes, img.Width * 4);
        return bytes;
    }

    [AvaloniaTheory]
    [InlineData("")]
    [InlineData("menuItem_viewSprites")]
    [InlineData("menuItem_outlineSprites")]
    [InlineData("menuItem_outlineDoors")]
    [InlineData("menuItem_outlineScrolls")]
    [InlineData("menuItem_outlineScreens")]
    [InlineData("menuItem_viewClipValues")]   // falls back to a full redraw (DrawValues blends beyond the region)
    [InlineData("menuItem_viewClipBreakable")]
    [InlineData("menuItem_viewClipCollision")]
    [InlineData("menuItem_outlineEffect")]
    public void PartialRedrawAfterEditsEqualsAFullRedraw(string option)
    {
        if (HeadlessTestHelper.RomPath == null) return;
        string rom = MainTestHelper.CopyRom(out string dir);
        try
        {
            using var ui = new RecordingUi();
            var main = MainTestHelper.OpenMain(rom, 1400, 900);
            // a room with sprites, doors and scrolls
            main.JumpToRoom(0, 0);
            foreach (string n in new[] { "menuItem_viewSprites", "menuItem_outlineSprites", "menuItem_outlineDoors", "menuItem_outlineScrolls", "menuItem_outlineScreens", "menuItem_viewClipValues", "menuItem_viewClipBreakable", "menuItem_viewClipCollision", "menuItem_outlineEffect" })
            {
                var item = main.Find<CheckMenuItem>(n);
                bool want = n == option;
                if (item.IsEnabled && item.Checked != want) item.Fire();
            }
            if (option == "") foreach (var n in new[] { "menuItem_viewSprites", "menuItem_outlineSprites" }) { var it = main.Find<CheckMenuItem>(n); if (it.Checked) it.Fire(); }
            var roomView = main.Find<RoomView>("roomView");
            var rnd = new Random(7);
            for (int i = 0; i < 25; i++)
            {
                int w = rnd.Next(1, 4), h = rnd.Next(1, 4);
                Block[,] blocks = new Block[w, h];
                for (int y = 0; y < h; y++)
                    for (int x = 0; x < w; x++)
                    {
                        Block b; b.BG0 = b.BG1 = b.BG2 = (ushort)rnd.Next(0, 0x200); b.CLP = (ushort)rnd.Next(0, 0x20);
                        blocks[x, y] = b;
                    }
                var pt = new Point(rnd.Next(2, main.Room.Width - 6), rnd.Next(2, main.Room.Height - 6));
                main.PerformAction(new EditBlocks(main.Room.backgrounds, blocks, pt, rnd.Next(0, 3), (ushort)(i % 2 == 0 ? 0xFFFF : 0xFFFE), false));
                if (i % 5 == 4) main.Find<IconMenuItem>("menuItem_undo").Fire();
            }
            byte[] partial = Snapshot(roomView);
            roomView.RedrawAll();
            byte[] full = Snapshot(roomView);
            int diffs = 0, first = -1;
            for (int i = 0; i < full.Length; i++) if (full[i] != partial[i]) { diffs++; if (first < 0) first = i / 4; }
            Assert.True(diffs == 0, $"{diffs} bytes differ, first at pixel ({first % roomView.BackgroundImage.Width}, {first / roomView.BackgroundImage.Width})");
            main.Close();
        }
        finally { Directory.Delete(dir, true); }
    }

    [AvaloniaFact]
    public void HugeRoomEditStaysFast()
    {
        if (HeadlessTestHelper.RomPath == null) return;
        string rom = MainTestHelper.CopyRom(out string dir);
        try
        {
            using var ui = new RecordingUi();
            var main = MainTestHelper.OpenMain(rom, 1400, 900);
            // blow a room up to ~ 4096 x 2048 pixels (256 x 128 blocks)
            byte w = 255, h = 128;
            while (true)
            {
                try { Room.CheckValidSize(w, h); break; }
                catch (ArgumentOutOfRangeException) { if (h > 20) h -= 4; else w -= 5; }
            }
            main.Room.backgrounds.ResizeRoom(w, h);
            main.ReloadRoom(true);
            HeadlessTestHelper.Pump();
            o.WriteLine($"room is now {main.Room.Width}x{main.Room.Height} blocks = {main.Room.Width * 16}x{main.Room.Height * 16} px");
            var roomView = main.Find<RoomView>("roomView");
            foreach (string n in new[] { "menuItem_outlineDoors", "menuItem_outlineScreens", "menuItem_viewClipCollision" })
            {
                var item = main.Find<CheckMenuItem>(n);
                if (item.IsEnabled && !item.Checked) item.Fire();
            }
            var sw = Stopwatch.StartNew();
            roomView.RedrawAll();
            o.WriteLine($"full redraw + upload: {sw.Elapsed.TotalMilliseconds:F1} ms");

            Block[,] blocks = new Block[1, 1];
            Block b; b.BG0 = b.BG1 = b.BG2 = 0x12; b.CLP = 0xFFFF; blocks[0, 0] = b;
            var times = new double[10];
            for (int i = 0; i < times.Length; i++)
            {
                sw.Restart();
                main.PerformAction(new EditBlocks(main.Room.backgrounds, blocks, new Point(100 + i, 60), 2, 0xFFFF, false));
                times[i] = sw.Elapsed.TotalMilliseconds;
            }
            o.WriteLine("edit + render + upload (ms): " + string.Join(" ", times.Select(t => t.ToString("F1"))));
            Assert.True(times.OrderBy(t => t).ElementAt(5) < 50);
            HeadlessTestHelper.Pump();
            HeadlessTestHelper.Screenshot(main, "WP-Main/FormMain-hugeroom.png");
            main.Close();
        }
        finally { Directory.Delete(dir, true); }
    }
}

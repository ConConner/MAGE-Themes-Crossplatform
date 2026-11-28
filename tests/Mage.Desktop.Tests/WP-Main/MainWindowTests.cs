using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using mage.Actions.RoomEditor;
using mage.Platform;
using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using Xunit;
using Xunit.Abstractions;

namespace mage.Desktop.Tests.WPMain;

public class MainWindowTests
{
    private readonly ITestOutputHelper o;
    public MainWindowTests(ITestOutputHelper o) { this.o = o; }

    private static bool HasRom => HeadlessTestHelper.RomPath != null;

    [AvaloniaFact]
    public void OpensRomAndLoadsFirstRoom()
    {
        if (!HasRom) return;
        string rom = MainTestHelper.CopyRom(out string dir);
        try
        {
            using var ui = new RecordingUi();
            var main = MainTestHelper.OpenMain(rom);
            Assert.NotNull(main.Room);
            Assert.Equal(0, main.Room.AreaID);
            Assert.Equal(0, main.Room.RoomID);
            Assert.Equal("test.gba - MAGE X Themes", main.Title);
            Assert.True(main.Find<MenuItem>("menuItem_saveROM").IsEnabled);
            Assert.True(main.Find<Button>("toolStrip_header").IsEnabled);
            Assert.Equal(Version.AreaNames.Length, main.Find<ComboBox>("comboBox_area").Items.Count);
            Assert.Equal(Version.RoomsPerArea[0], main.Find<ComboBox>("comboBox_room").Items.Count);
            Assert.True(main.Find<MenuItem>("menuItem_editBGs").IsEnabled);
            Assert.Same(main, FormMain.Instance);
            Assert.Same(main.Room, ((IRoomTestHost)main).Room);
            main.Close();
        }
        finally { Directory.Delete(dir, true); }
    }

    [AvaloniaFact]
    public void SwitchesAreasAndRooms()
    {
        if (!HasRom) return;
        string rom = MainTestHelper.CopyRom(out string dir);
        try
        {
            using var ui = new RecordingUi();
            var main = MainTestHelper.OpenMain(rom);
            var area = main.Find<ComboBox>("comboBox_area");
            var roomBox = main.Find<ComboBox>("comboBox_room");
            for (int a = 0; a < Version.AreaNames.Length; a++)
            {
                area.SelectedIndex = a;
                HeadlessTestHelper.Pump();
                Assert.Equal(a, main.Room.AreaID);
                Assert.Equal(0, main.Room.RoomID);
                Assert.Equal(Version.RoomsPerArea[a], roomBox.Items.Count);
                int last = Version.RoomsPerArea[a] - 1;
                roomBox.SelectedIndex = last;
                HeadlessTestHelper.Pump();
                Assert.Equal(last, main.Room.RoomID);
                Assert.Equal(a, main.Room.AreaID);
            }
            main.JumpToRoom(0, 3);
            Assert.Equal((0, 3), (main.Room.AreaID, main.Room.RoomID));
            Assert.Equal(0, area.SelectedIndex);
            Assert.Equal(3, roomBox.SelectedIndex);
            main.Close();
        }
        finally { Directory.Delete(dir, true); }
    }

    [AvaloniaFact]
    public void EveryViewOptionToggles()
    {
        if (!HasRom) return;
        string rom = MainTestHelper.CopyRom(out string dir);
        try
        {
            using var ui = new RecordingUi();
            var main = MainTestHelper.OpenMain(rom);
            IRoomViewOptions opt = main;

            void Toggle(string menuName, Func<bool> state, string toolName = null)
            {
                var item = main.Find<CheckMenuItem>(menuName);
                Assert.True(item.IsEnabled, menuName + " enabled");
                bool before = state();
                item.Fire();
                Assert.Equal(!before, state());
                Assert.Equal(!before, item.Checked);
                if (toolName != null) Assert.Equal(!before, main.Find<ToolToggle>(toolName).Checked);
                item.Fire();
                Assert.Equal(before, state());
                HeadlessTestHelper.Pump();
            }

            Toggle("menuItem_viewSprites", () => opt.ViewSprites, "toolStrip_viewSprites");
            Toggle("menuItem_outlineSprites", () => opt.OutlineSprites, "toolStrip_outlineSprites");
            Toggle("menuItem_outlineDoors", () => opt.OutlineDoors, "toolStrip_outlineDoors");
            Toggle("menuItem_outlineScrolls", () => opt.OutlineScrolls, "toolStrip_outlineScrolls");
            Toggle("menuItem_outlineEffect", () => main.OutlineEffect, "toolStrip_outlineEffect");
            Toggle("menuItem_outlineScreens", () => opt.OutlineScreens);
            Toggle("menuItem_viewClipCollision", () => opt.ViewCollision);
            Toggle("menuItem_viewClipBreakable", () => opt.ViewBreakable);
            Toggle("menuItem_viewClipValues", () => opt.ViewValues);
            Toggle("menuItem_viewAnimPal", () => ROM.useAnimPalette);
            Toggle("menuItem_motherShipHatches", () => ROM.useMotherShipHatches);

            // background layers: menu item <-> check box
            foreach (int i in new[] { 1, 2, 3 })
            {
                var cb = main.Find<OptionCheckBox>("checkBox_viewBG" + i);
                var mi = main.Find<CheckMenuItem>("menuItem_viewBG" + i);
                if (!cb.IsEnabled) continue;
                bool before = cb.Checked;
                mi.Fire();
                Assert.Equal(!before, cb.Checked);
                Assert.Equal(!before, main.Room.backgrounds.View[i]);
                cb.Checked = before;
                Assert.Equal(before, mi.Checked);
            }

            // breakable / values exclude each other
            main.Find<CheckMenuItem>("menuItem_viewClipBreakable").Fire();
            main.Find<CheckMenuItem>("menuItem_viewClipValues").Fire();
            Assert.False(opt.ViewBreakable);
            Assert.True(opt.ViewValues);

            // zoom
            var roomView = main.Find<RoomView>("roomView");
            foreach (string z in new[] { "menuItem_zoom200", "menuItem_zoom400", "menuItem_zoom800", "menuItem_zoom100" })
            {
                main.Find<CheckMenuItem>(z).Fire();
                HeadlessTestHelper.Pump();
            }
            Assert.Equal(0, roomView.Zoom);
            main.Find<MenuItem>("menuItem_zoomIn").Fire();
            Assert.Equal(1, roomView.Zoom);
            Assert.Equal("200%", main.Find<TextBlock>("label_roomZoom").Text);
            main.Find<MenuItem>("menuItem_zoomOut").Fire();
            Assert.Equal(0, roomView.Zoom);

            // edit modes
            var editObj = main.Find<CheckMenuItem>("menuItem_editObjects");
            main.Find<ToolToggle>("toolStrip_editObjects").Fire();
            Assert.True(editObj.Checked);
            Assert.False(main.Find<CheckMenuItem>("menuItem_editBGs").Checked);
            Assert.False(main.Find<GroupPanel>("groupBox_editBG").IsEnabled);
            main.Find<ToolToggle>("toolStrip_editBGs").Fire();
            Assert.True(main.Find<CheckMenuItem>("menuItem_editBGs").Checked);
            main.Close();
        }
        finally { Directory.Delete(dir, true); }
    }

    private static int FindTileIndexOfBg(Room room, int bg, int x, int y) => room.backgrounds.GetBlock(x, y)[bg];

    [AvaloniaFact]
    public void BlockEditUndoRedoSaveMatchesCore()
    {
        if (!HasRom) return;
        string romUi = MainTestHelper.CopyRom(out string dirUi);
        string romCore = MainTestHelper.CopyRom(out string dirCore);
        try
        {
            using var ui = new RecordingUi();
            var main = MainTestHelper.OpenMain(romUi);

            // wander around first (rooms that were only looked at must not change the file)
            main.JumpToRoom(1, 2);
            main.JumpToRoom(0, 1);
            main.JumpToRoom(0, 0);
            Assert.Equal((0, 0), (main.Room.AreaID, main.Room.RoomID));

            var roomView = main.Find<RoomView>("roomView");
            var tileView = main.Find<mage.Controls.PixelCanvas>("tileView");
            int bg = main.Find<OptionCheckBox>("checkBox_editBG1").IsEnabled ? 1 : 2;
            main.Find<OptionCheckBox>("checkBox_editBG" + bg).Checked = true;

            // select tile (2, 1) of the tileset with the mouse
            int tx = 2, ty = 1;
            main.Click(tileView, tx * 16 + 8, ty * 16 + 8);
            Assert.StartsWith("1 x 1", main.Find<TextBlock>("statusLabel_sel").Text);

            // click block (6, 6) of the room
            int bx = 6, by = 6;
            Block original = main.Room.backgrounds.GetBlock(bx, by);
            var surface = roomView.Surface;
            main.Move(surface, bx * 16 + 8, by * 16 + 8);
            main.Press(surface, bx * 16 + 8, by * 16 + 8);
            main.Release(surface, bx * 16 + 8, by * 16 + 8);

            ushort expectedTile = (ushort)(ty * 16 + tx);
            Assert.Equal(expectedTile, main.Room.backgrounds.GetBlock(bx, by)[bg]);
            Assert.True(main.Find<IconMenuItem>("menuItem_undo").IsEnabled);

            // undo / redo through the menu
            main.Find<IconMenuItem>("menuItem_undo").Fire();
            Assert.Equal(original[bg], main.Room.backgrounds.GetBlock(bx, by)[bg]);
            Assert.True(main.Find<IconMenuItem>("menuItem_redo").IsEnabled);
            main.Find<IconMenuItem>("menuItem_redo").Fire();
            Assert.Equal(expectedTile, main.Room.backgrounds.GetBlock(bx, by)[bg]);

            // save through the menu
            main.Find<IconMenuItem>("menuItem_saveROM").Fire();
            byte[] savedUi = File.ReadAllBytes(romUi);
            main.Close();

            // the same edit through Core
            byte[] file = File.ReadAllBytes(romCore);
            Assert.True(ROM.CheckROM(file, out _));
            ROM.Initialize(file);
            Version.LoadProject(romCore);
            ROM.ResetEditedLists();
            ROM.useAnimPalette = true;
            ROM.useMotherShipHatches = false;
            var room = new Room(0, 0);
            Block[,] blocks = new Block[1, 1];
            Block b;
            b.BG0 = b.BG1 = b.BG2 = expectedTile;
            b.CLP = 0xFFFF;
            blocks[0, 0] = b;
            room.undoRedo.Do(new EditBlocks(room.backgrounds, blocks, new Point(bx, by), bg, 0xFFFF, false), room);
            room.SaveObjects();
            ROM.SaveROM(romCore, true);
            byte[] savedCore = File.ReadAllBytes(romCore);

            Assert.Equal(savedCore.Length, savedUi.Length);
            int firstDiff = Array.FindIndex(savedCore.Zip(savedUi, (a, c) => a != c).ToArray(), d => d);
            Assert.True(firstDiff < 0, "saved ROMs differ at 0x" + firstDiff.ToString("X"));
            byte[] orig = File.ReadAllBytes(HeadlessTestHelper.RomPath);
            Assert.False(orig.SequenceEqual(savedUi), "the edit changed nothing");
        }
        finally { Directory.Delete(dirUi, true); Directory.Delete(dirCore, true); }
    }
}

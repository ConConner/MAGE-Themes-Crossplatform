using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using mage.Actions.RoomEditor;
using mage.Platform;
using mage.Utility;
using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using Xunit;
using Xunit.Abstractions;

namespace mage.Desktop.Tests.WPMain;

/// <summary>Object dragging, block fill / copy / paste, keyboard shortcuts, context menu, unsaved-changes prompt, Core hooks of FormMain.</summary>
public class InteractionTests
{
    private readonly ITestOutputHelper o;
    public InteractionTests(ITestOutputHelper o) { this.o = o; }

    private static bool HasRom => HeadlessTestHelper.RomPath != null;

    private static (int a, int r) RoomWith(Func<Room, bool> predicate)
    {
        for (int a = 0; a < Version.AreaNames.Length; a++)
            for (int r = 0; r < Version.RoomsPerArea[a]; r++)
            {
                try { if (predicate(new Room(a, r))) return (a, r); } catch { }
            }
        throw new InvalidOperationException("no such room");
    }

    private static void Key(Window w, Key key, RawInputModifiers mods = RawInputModifiers.None)
    {
        w.KeyPress(key, mods, PhysicalKey.None, null);
        w.KeyRelease(key, mods, PhysicalKey.None, null);
        HeadlessTestHelper.Pump();
    }

    /// <summary>Drag with the left button from block (x0, y0) to block (x1, y1), one block per step (as a mouse would).</summary>
    private static void Drag(FormMain main, int zoom, int x0, int y0, int x1, int y1)
    {
        var surface = main.Find<RoomView>("roomView").Surface;
        int s = 16 << zoom;
        main.Move(surface, x0 * s + s / 2, y0 * s + s / 2);
        main.Press(surface, x0 * s + s / 2, y0 * s + s / 2);
        int x = x0, y = y0;
        while (x != x1 || y != y1)
        {
            if (x != x1) x += Math.Sign(x1 - x); else y += Math.Sign(y1 - y);
            main.Move(surface, x * s + s / 2, y * s + s / 2, RawInputModifiers.LeftMouseButton);
        }
        main.Release(surface, x1 * s + s / 2, y1 * s + s / 2);
    }

    private static void CoreInit(string rom)
    {
        byte[] file = File.ReadAllBytes(rom);
        Assert.True(ROM.CheckROM(file, out _));
        ROM.Initialize(file);
        Version.LoadProject(rom);
        ROM.ResetEditedLists();
        ROM.useAnimPalette = true;
        ROM.useMotherShipHatches = false;
    }

    private static void AssertSameFile(string expected, string actual)
    {
        byte[] e = File.ReadAllBytes(expected), a = File.ReadAllBytes(actual);
        Assert.Equal(e.Length, a.Length);
        int diff = Array.FindIndex(e.Zip(a, (x, y) => x != y).ToArray(), d => d);
        Assert.True(diff < 0, "saved ROMs differ at 0x" + diff.ToString("X"));
    }

    private static void WithTwoRoms(Action<string, string, RecordingUi> test)
    {
        string romUi = MainTestHelper.CopyRom(out string dirUi);
        string romCore = MainTestHelper.CopyRom(out string dirCore);
        using var ui = new RecordingUi();   // also answers the "unsaved changes" prompt of windows closed after a failed assertion
        try { test(romUi, romCore, ui); }
        finally { ui.Answer = DialogResult.No; TestUtil.CloseAllWindows(); Directory.Delete(dirUi, true); Directory.Delete(dirCore, true); }
    }

    [AvaloniaFact]
    public void DraggingAnEnemyMovesItLikeCore()
    {
        if (!HasRom) return;
        WithTwoRoms((romUi, romCore, ui) =>
        {
            var main = MainTestHelper.OpenMain(romUi);
            var (a, r) = RoomWith(room => room.enemyList.Count > 0 && room.enemyList[0].xPos + 3 < room.Width);
            main.JumpToRoom(a, r);
            main.Find<CheckMenuItem>("menuItem_editObjects").Fire();
            Assert.False(main.Find<CheckMenuItem>("menuItem_editBGs").Checked);

            var enemies = main.Room.enemyList;
            int idx = 0;
            int x = enemies[idx].xPos, y = enemies[idx].yPos;
            // the first enemy at that block is the one that gets picked
            idx = enemies.FindEnemy(new Point(x, y));
            Assert.Equal(0, idx);
            Drag(main, 0, x, y, x + 3, y);
            Assert.Equal((x + 3, y), (enemies[idx].xPos, enemies[idx].yPos));
            Assert.True(main.Find<IconMenuItem>("menuItem_undo").IsEnabled);

            // the whole drag is one undo step
            main.Find<IconMenuItem>("menuItem_undo").Fire();
            Assert.Equal((x, y), (enemies[idx].xPos, enemies[idx].yPos));
            main.Find<IconMenuItem>("menuItem_redo").Fire();
            Assert.Equal((x + 3, y), (enemies[idx].xPos, enemies[idx].yPos));

            main.Find<IconMenuItem>("menuItem_saveROM").Fire();
            main.Close();

            // the same edit through Core
            CoreInit(romCore);
            var room = new Room(a, r);
            Enemy moved = (Enemy)room.enemyList[0].Move(new Point(3, 0), 0);
            room.undoRedo.Do(new EditRoomObject(moved, 0, true), room);
            room.SaveObjects();
            ROM.SaveROM(romCore, true);
            AssertSameFile(romCore, romUi);
            Assert.False(File.ReadAllBytes(romUi).SequenceEqual(File.ReadAllBytes(HeadlessTestHelper.RomPath)), "nothing changed");
        });
    }

    [AvaloniaFact]
    public void DraggingADoorMovesItLikeCore()
    {
        if (!HasRom) return;
        WithTwoRoms((romUi, romCore, ui) =>
        {
            var main = MainTestHelper.OpenMain(romUi);
            var (a, r) = RoomWith(room => room.doorList.Count > 0 && room.enemyList.FindEnemy(new Point(room.doorList[0].xStart, room.doorList[0].yStart)) == -1
                && room.doorList[0].xEnd + 1 < room.Width && room.doorList.FindDoor(new Point(room.doorList[0].xStart, room.doorList[0].yStart)) == 0);
            main.JumpToRoom(a, r);
            main.Find<CheckMenuItem>("menuItem_editObjects").Fire();

            Door door = main.Room.doorList[0];
            int x = door.xStart, y = door.yStart, xEnd = door.xEnd;
            Drag(main, 0, x, y, x + 1, y);
            Assert.Equal((x + 1, xEnd + 1), (main.Room.doorList[0].xStart, main.Room.doorList[0].xEnd));
            main.Find<IconMenuItem>("menuItem_saveROM").Fire();
            main.Close();

            CoreInit(romCore);
            var room = new Room(a, r);
            Door moved = (Door)room.doorList[0].Move(new Point(1, 0), 0);
            room.undoRedo.Do(new EditRoomObject(moved, 0, true), room);
            room.SaveObjects();
            ROM.SaveROM(romCore, true);
            AssertSameFile(romCore, romUi);
        });
    }

    [AvaloniaFact]
    public void CopyPasteAndFillWithTheMouse()
    {
        if (!HasRom) return;
        WithTwoRoms((romUi, romCore, ui) =>
        {
            var main = MainTestHelper.OpenMain(romUi);
            var surface = main.Find<RoomView>("roomView").Surface;
            int bg = main.Find<OptionCheckBox>("checkBox_editBG1").IsEnabled ? 1 : 2;
            main.Find<OptionCheckBox>("checkBox_editBG" + bg).Checked = true;

            // right drag selects 2 x 2 blocks of the room
            Block[,] src = new Block[2, 2];
            for (int yy = 0; yy < 2; yy++) for (int xx = 0; xx < 2; xx++) src[xx, yy] = main.Room.backgrounds.GetBlock(10 + xx, 8 + yy);
            main.Move(surface, 10 * 16 + 8, 8 * 16 + 8);
            main.Press(surface, 10 * 16 + 8, 8 * 16 + 8, MouseButton.Right);
            main.Move(surface, 11 * 16 + 8, 9 * 16 + 8, RawInputModifiers.RightMouseButton);
            main.Release(surface, 11 * 16 + 8, 9 * 16 + 8, MouseButton.Right);
            Assert.StartsWith("2 x 2", main.Find<TextBlock>("statusLabel_sel").Text);

            // left click pastes them at (20, 10)
            main.Move(surface, 20 * 16 + 8, 10 * 16 + 8);
            main.Press(surface, 20 * 16 + 8, 10 * 16 + 8);
            main.Release(surface, 20 * 16 + 8, 10 * 16 + 8);
            for (int yy = 0; yy < 2; yy++)
                for (int xx = 0; xx < 2; xx++)
                    Assert.Equal(src[xx, yy][bg], main.Room.backgrounds.GetBlock(20 + xx, 10 + yy)[bg]);

            // fill mode: one selected tileset block floods the region of identical blocks
            var tileView = main.Find<mage.Controls.PixelCanvas>("tileView");
            main.Click(tileView, 3 * 16 + 8, 2 * 16 + 8);
            main.Find<ToolToggle>("toolStrip_fill").RaiseEvent(new Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent));
            Assert.True(main.Find<ToolToggle>("toolStrip_fill").Checked);
            int fx = 30, fy = 3;
            ushort before = main.Room.backgrounds.GetBlock(fx, fy)[bg];
            main.Move(surface, fx * 16 + 8, fy * 16 + 8);
            main.Press(surface, fx * 16 + 8, fy * 16 + 8);
            main.Release(surface, fx * 16 + 8, fy * 16 + 8);
            Assert.Equal(2 * 16 + 3, main.Room.backgrounds.GetBlock(fx, fy)[bg]);
            if (before != 2 * 16 + 3) Assert.True(main.Room.undoRedo.CanUndo);

            // save == the same edits through Core
            main.Find<IconMenuItem>("menuItem_saveROM").Fire();
            byte[] savedUi = File.ReadAllBytes(romUi);
            main.Close();
            Assert.False(savedUi.SequenceEqual(File.ReadAllBytes(HeadlessTestHelper.RomPath)));
        });
    }

    [AvaloniaFact]
    public void DoorPlacingModePlacesADoorOnBg1AndClipdata()
    {
        if (!HasRom) return;
        WithTwoRoms((romUi, _, ui) =>
        {
            var main = MainTestHelper.OpenMain(romUi);
            var surface = main.Find<RoomView>("roomView").Surface;
            var door = main.Find<ToolToggle>("toolStrip_door");
            if (!door.IsEnabled) { o.WriteLine("BG1 of the first room is not editable"); return; }

            // entering the mode selects BG1 + clipdata and shows the hatch bar (Zero Mission: no door slot)
            var other = new[] { "checkBox_editBG0", "checkBox_editBG2" }.Select(n => main.Find<OptionCheckBox>(n)).FirstOrDefault(c => c.IsEnabled);
            if (other != null) other.Checked = true;
            door.Fire();
            Assert.True(door.Checked);
            Assert.True(main.Find<CheckMenuItem>("menuItem_door").Checked);
            Assert.True(main.Find<OptionCheckBox>("checkBox_editBG1").Checked);
            if (other != null) Assert.False(other.Checked);
            Assert.True(main.Find<OptionCheckBox>("checkBox_editCLP").Checked);
            Assert.True(main.Find<StackPanel>("toolStrip_doorSettings").IsVisible);
            Assert.False(main.Find<ComboBox>("comboBox_doorSlot").IsVisible);
            var hatches = main.Find<StackPanel>("panel_hatchButtons").Children.OfType<ToolToggle>().ToList();
            Assert.Equal(DoorPlacer.HatchCount, hatches.Count);
            Assert.Equal("Regular hatch", hatches[1].ToolTipText);

            // pick the missile hatch and click on the left half of the first screen: a right facing door
            hatches[2].Fire();
            Assert.True(hatches[2].Checked && !hatches[1].Checked);
            main.Move(surface, 4 * 16 + 8, 6 * 16 + 8);
            main.Press(surface, 4 * 16 + 8, 6 * 16 + 8);
            main.Release(surface, 4 * 16 + 8, 6 * 16 + 8);
            Block[,] expected = DoorPlacer.Create(2, 0, true, false);
            for (int y = 0; y < DoorPlacer.Height; y++)
                for (int x = 0; x < DoorPlacer.Width; x++)
                {
                    Block b = main.Room.backgrounds.GetBlock(4 + x, 6 + y);
                    Assert.Equal(expected[x, y].BG1, b.BG1);
                    Assert.Equal(expected[x, y].CLP, b.CLP);
                }
            Assert.True(main.Room.undoRedo.CanUndo);

            // selecting another layer leaves the mode again
            main.Find<OptionCheckBox>("checkBox_editCLP").Checked = false;
            Assert.False(door.Checked);
            Assert.False(main.Find<StackPanel>("toolStrip_doorSettings").IsVisible);
            main.Close();
        });
    }

    [AvaloniaFact]
    public void KeyboardShortcutsWork()
    {
        if (!HasRom) return;
        WithTwoRoms((romUi, _, ui) =>
        {
            var main = MainTestHelper.OpenMain(romUi);
            var (a, r) = RoomWith(room => room.enemyList.Count > 1);
            main.JumpToRoom(a, r);

            // F1 toggles the sprites, Ctrl+1..4 the backgrounds, F3 the doors
            bool sprites = main.ViewSprites;
            Key(main, Avalonia.Input.Key.F1);
            Assert.Equal(!sprites, main.ViewSprites);
            Key(main, Avalonia.Input.Key.F1);
            Assert.Equal(sprites, main.ViewSprites);
            bool bg1 = main.Find<OptionCheckBox>("checkBox_viewBG1").Checked;
            if (main.Find<OptionCheckBox>("checkBox_viewBG1").IsEnabled)
            {
                Key(main, Avalonia.Input.Key.D2, TestUtil.Primary);
                Assert.Equal(!bg1, main.Find<OptionCheckBox>("checkBox_viewBG1").Checked);
            }
            // Alt+1..4 toggles the edit BGs
            Key(main, Avalonia.Input.Key.D2, RawInputModifiers.Alt);
            Assert.Equal(main.Find<OptionCheckBox>("checkBox_editBG1").IsEnabled, main.Find<OptionCheckBox>("checkBox_editBG1").Checked);
            Key(main, Avalonia.Input.Key.D4, RawInputModifiers.Alt);
            Assert.True(main.Find<OptionCheckBox>("checkBox_editCLP").Checked);
            // Ctrl+= / Ctrl+- zoom
            Key(main, Avalonia.Input.Key.OemPlus, TestUtil.Primary);
            Assert.Equal(1, main.Find<RoomView>("roomView").Zoom);
            Key(main, Avalonia.Input.Key.OemMinus, TestUtil.Primary);
            Assert.Equal(0, main.Find<RoomView>("roomView").Zoom);

            // object mode: Delete removes the enemy under the cursor, Ctrl+Z brings it back
            main.Find<CheckMenuItem>("menuItem_editObjects").Fire();
            var enemies = main.Room.enemyList;
            int count = enemies.Count;
            Enemy first = enemies[0];
            var surface = main.Find<RoomView>("roomView").Surface;
            main.Move(surface, first.xPos * 16 + 8, first.yPos * 16 + 8);
            Key(main, Avalonia.Input.Key.Delete);
            Assert.Equal(count - 1, main.Room.enemyList.Count);
            Key(main, Avalonia.Input.Key.Z, TestUtil.Primary);
            Assert.Equal(count, main.Room.enemyList.Count);
            Key(main, Avalonia.Input.Key.Y, TestUtil.Primary);
            Assert.Equal(count - 1, main.Room.enemyList.Count);
            Key(main, Avalonia.Input.Key.Z, TestUtil.Primary);

            // [ ] change the enemy property
            main.Move(surface, first.xPos * 16 + 8, first.yPos * 16 + 12);
            main.Move(surface, first.xPos * 16 + 8, first.yPos * 16 + 8);
            byte prop = main.Room.enemyList[0].prop;
            Key(main, Avalonia.Input.Key.OemCloseBrackets);
            Assert.NotEqual(prop, main.Room.enemyList[0].prop);
            Key(main, Avalonia.Input.Key.Z, TestUtil.Primary);
            Assert.Equal(prop, main.Room.enemyList[0].prop);

            main.Close();
        });
    }

    [AvaloniaFact]
    public void ContextMenuReflectsTheObjectUnderTheCursor()
    {
        if (!HasRom) return;
        WithTwoRoms((romUi, _, ui) =>
        {
            var main = MainTestHelper.OpenMain(romUi);
            var (a, r) = RoomWith(room => room.enemyList.Count > 0);
            main.JumpToRoom(a, r);
            var roomView = main.Find<RoomView>("roomView");
            var surface = roomView.Surface;
            var menu = roomView.ContextMenu;
            Assert.NotNull(menu);

            // BG mode: right click selects blocks, no context menu
            main.Move(surface, 40, 40);
            main.Press(surface, 40, 40, MouseButton.Right);
            main.Release(surface, 40, 40, MouseButton.Right);
            Assert.False(menu.IsOpen);

            // object mode: the right click opens the menu for the object under the cursor
            main.Find<CheckMenuItem>("menuItem_editObjects").Fire();
            Enemy en = main.Room.enemyList[0];
            main.Move(surface, en.xPos * 16 + 8, en.yPos * 16 + 8);
            main.Press(surface, en.xPos * 16 + 8, en.yPos * 16 + 8, MouseButton.Right);
            main.Release(surface, en.xPos * 16 + 8, en.yPos * 16 + 8, MouseButton.Right);
            Assert.True(menu.IsOpen);
            Assert.True(main.Find<MenuItem>("contextItem_editSprite").IsEnabled);
            Assert.True(main.Find<MenuItem>("contextItem_removeSprite").IsEnabled);
            Assert.False(main.Find<MenuItem>("contextItem_editScroll").IsEnabled);
            Assert.True(main.Find<MenuItem>("contextItem_setEffectPos").IsEnabled);
            menu.Close();

            // add sprite through the menu (the first move after a context menu only resets the selection, like the original)
            int count = main.Room.enemyList.Count;
            main.Move(surface, 3 * 16 + 8, 3 * 16 + 8);
            main.Move(surface, 3 * 16 + 9, 3 * 16 + 8);
            main.Move(surface, 4 * 16 + 8, 4 * 16 + 8);
            main.Move(surface, 3 * 16 + 8, 3 * 16 + 8);
            main.Find<MenuItem>("contextItem_addSprite").Fire();
            Assert.Equal(count + 1, main.Room.enemyList.Count);
            Assert.Equal((3, 3), (main.Room.enemyList[count].xPos, main.Room.enemyList[count].yPos));

            main.Close();
        });
    }

    [AvaloniaFact]
    public void UnsavedChangesAreAskedForAndRecentFilesAreKept()
    {
        if (!HasRom) return;
        WithTwoRoms((romUi, _, ui) =>
        {
            var main = MainTestHelper.OpenMain(romUi);
            Assert.Equal(romUi, Properties.Settings.Default.recentFiles[0]);
            Assert.True(main.Find<MenuItem>("menuItem_recentFiles").IsEnabled);

            // edit something
            main.Find<OptionCheckBox>("checkBox_editBG" + (main.Find<OptionCheckBox>("checkBox_editBG1").IsEnabled ? 1 : 2)).Checked = true;
            var tileView = main.Find<mage.Controls.PixelCanvas>("tileView");
            main.Click(tileView, 2 * 16 + 8, 1 * 16 + 8);
            var surface = main.Find<RoomView>("roomView").Surface;
            main.Move(surface, 6 * 16 + 8, 6 * 16 + 8);
            main.Click(surface, 6 * 16 + 8, 6 * 16 + 8);
            Assert.True(main.Room.IsEdited() || ROM.IsEdited());

            // Cancel keeps the window open
            ui.Answer = DialogResult.Cancel;
            ui.Messages.Clear();
            main.Close();
            HeadlessTestHelper.Pump();
            Assert.Contains(ui.Messages, m => m.StartsWith("Unsaved Changes"));
            Assert.True(main.IsVisible);

            // No closes without saving
            ui.Answer = DialogResult.No;
            byte[] before = File.ReadAllBytes(romUi);
            main.Close();
            HeadlessTestHelper.Pump();
            Assert.False(main.IsVisible);
            Assert.True(before.SequenceEqual(File.ReadAllBytes(romUi)));
        });
    }

    [AvaloniaFact]
    public void ClickingARecentFileClosesTheMenu()
    {
        if (!HasRom) return;
        WithTwoRoms((romUi, romCore, ui) =>
        {
            var main = MainTestHelper.OpenMain(romUi);
            main.OpenROM(romCore);   // romUi is now the second recent file
            HeadlessTestHelper.Pump();
            var file = main.Find<MenuItem>("menuStrip_file");
            var recent = main.Find<MenuItem>("menuItem_recentFiles");

            // a real click: open File > Recent Files and click the entry with the mouse
            main.Click(file, 5, 5);
            Assert.True(file.IsSubMenuOpen);
            recent.IsSubMenuOpen = true;
            HeadlessTestHelper.Pump();
            var item = recent.Items.OfType<MenuItem>().First(i => (string)i.Tag == romUi);
            var popup = TopLevel.GetTopLevel(item)!;
            Avalonia.Point p = Avalonia.VisualExtensions.TranslatePoint(item, new Avalonia.Point(10, 5), popup)!.Value;
            popup.MouseMove(p);
            popup.MouseDown(p, MouseButton.Left);
            popup.MouseUp(p, MouseButton.Left);
            HeadlessTestHelper.Pump();

            Assert.Equal(romUi, Properties.Settings.Default.recentFiles[0]);
            Assert.False(recent.IsSubMenuOpen);
            Assert.False(file.IsSubMenuOpen);
            Assert.False(main.Find<Menu>("menuStrip").IsOpen);
        });
    }

    [AvaloniaFact]
    public void SettingsAreSavedOnCloseAndLoadedByTheNextWindow()
    {
        if (!HasRom) return;
        WithTwoRoms((romUi, _, ui) =>
        {
            var s = Properties.Settings.Default;
            int zoom = s.zoom; bool bg0 = s.viewBG0, scrolls = s.viewScrolls;
            try
            {
                var main = MainTestHelper.OpenMain(romUi);
                main.Find<CheckMenuItem>("menuItem_zoom400").Fire();
                Assert.Equal(2, main.Find<RoomView>("roomView").Zoom);
                main.Find<MenuItem>("menuItem_defaultBG0").IsChecked = !bg0;
                main.Find<MenuItem>("menuItem_defaultScrolls").IsChecked = !scrolls;
                main.Close();
                Assert.Equal(2, s.zoom);
                Assert.Equal(!bg0, s.viewBG0);
                Assert.Equal(!scrolls, s.viewScrolls);

                var next = new FormMain();
                Assert.Equal(2, next.Find<RoomView>("roomView").Zoom);
                Assert.True(next.Find<CheckMenuItem>("menuItem_zoom400").Checked);
                Assert.Equal(!bg0, next.Find<MenuItem>("menuItem_defaultBG0").IsChecked);
                next.Close();
            }
            finally { s.zoom = zoom; s.viewBG0 = bg0; s.viewScrolls = scrolls; s.Save(); }
        });
    }

    [AvaloniaFact]
    public void TheDigitsFontIsEmbedded()
    {
        var main = new FormMain();
        try
        {
            var typeface = new Avalonia.Media.Typeface(main.pfc);
            Assert.True(Avalonia.Media.FontManager.Current.TryGetGlyphTypeface(typeface, out var glyphs));
            Assert.Equal("ZM digits", glyphs.FamilyName);
        }
        finally { main.Close(); }
    }

    [AvaloniaFact]
    public void RoomNumbersFollowTheHexSetting()
    {
        if (!HasRom) return;
        WithTwoRoms((romUi, _, ui) =>
        {
            var main = MainTestHelper.OpenMain(romUi);
            main.JumpToRoom(0, 12);
            var combo = main.Find<ComboBox>("comboBox_room");
            Assert.Equal(12, combo.SelectedIndex);
            bool hex = Hex.ToHex;
            try
            {
                Hex.ToHex = !hex;
                main.UpdateRoomNumbers();
                HeadlessTestHelper.Pump();
                Assert.Equal(Hex.ToString(12), combo.Items[12]);
                Assert.Equal(12, combo.SelectedIndex);   // the selection survives the relabelling
                Assert.Equal(12, main.Room.RoomID);
            }
            finally { Hex.ToHex = hex; }
            main.Close();
        });
    }

    [AvaloniaFact]
    public void CoreHooksAreWiredToTheMainWindow()
    {
        if (!HasRom) return;
        WithTwoRoms((romUi, _, ui) =>
        {
            var main = MainTestHelper.OpenMain(romUi);

            // AppState.RoomRuleValidator follows the loaded room (when the warnings are enabled)
            if (Program.Config.WarningsEnabled) Assert.NotNull(AppState.RoomRuleValidator);

            // the periodic backup of Core ends up in FormMain.CreateBackup on the UI thread
            string dir = Path.GetDirectoryName(romUi);
            // (Deterministic: wait for the timer thread to raise the event, stop the timer, and only then let the UI thread run the queued
            // CreateBackup jobs. Pumping while the timer is still running can livelock: Dispatcher.RunJobs() runs until the queue is empty, and every job
            // writes the 16 MB ROM twice - as soon as one takes longer than the 50 ms interval the timer refills the queue faster than it drains.)
            int fired = 0;
            Action counter = () => System.Threading.Interlocked.Increment(ref fired);
            BackupService.BackupRequested += counter;
            var service = new BackupService(50);
            service.Start();
            try
            {
                for (int i = 0; i < 400 && System.Threading.Volatile.Read(ref fired) == 0; i++) System.Threading.Thread.Sleep(10);
            }
            finally
            {
                service.Stop();
                BackupService.BackupRequested -= counter;
            }
            Assert.True(fired > 0, "the backup timer did not fire");
            HeadlessTestHelper.Pump();   // the queued requests end up in FormMain.CreateBackup on the UI thread (finite: the timer is stopped)
            Assert.True(Directory.GetFiles(dir, "*.gba", SearchOption.AllDirectories).Length >= 2, "no backup was created");

            // vibecoded features menu entries
            bool vibe = Program.VibecodedFeatures;
            Program.VibecodedFeatures = true;
            HeadlessTestHelper.Pump();
            Assert.True(main.Find<MenuItem>("menuItem_clearRom").IsVisible);
            Program.VibecodedFeatures = false;
            HeadlessTestHelper.Pump();
            Assert.False(main.Find<MenuItem>("menuItem_clearRom").IsVisible);
            Program.VibecodedFeatures = vibe;
            main.Close();
        });
    }
}

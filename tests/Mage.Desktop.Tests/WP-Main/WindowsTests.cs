using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using mage.Dialogs;
using mage.Platform;
using mage.UI;
using mage.Tools;
using mage.Warnings;
using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using Xunit;
using Xunit.Abstractions;

namespace mage.Desktop.Tests.WPMain;

/// <summary>The object edit windows, shortcut window, clipboard, room options and the dialogs of WP-Main.</summary>
public class WindowsTests
{
    private readonly ITestOutputHelper o;
    public WindowsTests(ITestOutputHelper o) { this.o = o; }

    private static void WithMain(Action<FormMain, RecordingUi> test)
    {
        if (HeadlessTestHelper.RomPath == null) return;
        string rom = MainTestHelper.CopyRom(out string dir);
        try
        {
            using var ui = new RecordingUi();
            var main = MainTestHelper.OpenMain(rom);
            try { test(main, ui); }
            finally { TestUtil.CloseAllWindows(); }
        }
        finally { Directory.Delete(dir, true); }
    }

    private static (int a, int r) RoomWith(Func<Room, bool> predicate)
    {
        for (int a = 0; a < Version.AreaNames.Length; a++)
            for (int r = 0; r < Version.RoomsPerArea[a]; r++)
            {
                try { if (predicate(new Room(a, r))) return (a, r); } catch { }
            }
        throw new InvalidOperationException("no such room");
    }

    private static string Shot(Window w, string name) => HeadlessTestHelper.Screenshot(w, "WP-Main/" + name + ".png");

    [AvaloniaFact]
    public void EditScrollWindowChangesTheScroll()
    {
        WithMain((main, ui) =>
        {
            var (a, r) = RoomWith(room => room.scrollList.Count > 0);
            main.JumpToRoom(a, r);
            var win = new FormEditScroll(main, 0);
            win.Show();
            HeadlessTestHelper.Pump();
            Shot(win, "FormEditScroll");
            var combo = win.Find<ComboBox>("comboBox_direction");
            var apply = win.Find<Button>("button_apply");
            Assert.False(apply.IsEnabled);   // nothing changed yet
            combo.SelectedIndex = 3;           // Top
            Assert.True(apply.IsEnabled);
            win.Find<CheckBox>("checkBox_breakable").IsChecked = true;
            apply.Fire();
            Scroll s = main.Room.scrollList[0];
            Assert.Equal(2, s.replace);
            Assert.Equal((byte)(s.yStart - 1), s.newBound);
            Assert.NotEqual(0xFF, s.xBreak);
            Assert.True(main.Room.undoRedo.CanUndo);
            Assert.False(apply.IsEnabled);
            win.Find<Button>("button_close").Fire();
            HeadlessTestHelper.Pump();
            Assert.False(win.IsVisible);
        });
    }

    [AvaloniaFact]
    public void EditEnemyWindowChangesSlotAndProperty()
    {
        WithMain((main, ui) =>
        {
            var (a, r) = RoomWith(room => room.enemyList.Count > 0);
            main.JumpToRoom(a, r);
            var win = new FormEditEnemy(main, 0);
            win.Show();
            HeadlessTestHelper.Pump();
            Shot(win, "FormEditEnemy");
            Enemy before = main.Room.enemyList[0];
            Assert.Equal(before.SlotNum.ToString("X"), ((ComboBoxItem)win.Find<ComboBox>("comboBox_slot").SelectedItem).Content.ToString().TrimStart('0') is { Length: > 0 } t ? t : "0");
            win.Find<ComboBox>("comboBox_slot").SelectedIndex = 2;
            win.Find<ComboBox>("comboBox_prop").SelectedIndex = 1;
            Assert.True(win.Find<Button>("button_apply").IsEnabled);
            win.Find<Button>("button_apply").Fire();
            Enemy after = main.Room.enemyList[0];
            Assert.Equal((byte)((1 << 4) | 3), after.prop);
            main.Find<IconMenuItem>("menuItem_undo").Fire();
            Assert.Equal(before.prop, main.Room.enemyList[0].prop);
        });
    }

    [AvaloniaFact]
    public void EditDoorWindowChangesTheDoor()
    {
        WithMain((main, ui) =>
        {
            var (a, r) = RoomWith(room => room.doorList.Count > 0);
            main.JumpToRoom(a, r);
            var win = new FormEditDoor(main, 0);
            win.Show();
            HeadlessTestHelper.Pump();
            Shot(win, "FormEditDoor");
            Door before = (Door)main.Room.doorList[0].Copy();
            // all door types are listed (designer items + game specific ones) and the door's type is selected
            var type = win.Find<ComboBox>("comboBox_type");
            Assert.Equal(Version.IsMF ? 4 : 6, type.ItemCount);
            Assert.Equal("Area connection", type.Items[0]);
            Assert.Equal((before.type & 0xF) - 1, type.SelectedIndex);
            win.Find<TextBox>("textBox_xExitDistance").Text = "10";
            win.Find<TextBox>("textBox_yExitDistance").Text = "F0";
            win.Find<TextBox>("textBox_height").Text = Hex.ToString(before.yEnd - before.yStart + 2);
            Assert.True(win.Find<Button>("button_apply").IsEnabled);
            ui.Messages.Clear();
            win.Find<Button>("button_apply").Fire();
            Door after = main.Room.doorList[0];
            Assert.Equal(0x10, after.xExitDistance);
            Assert.Equal(0xF0, after.yExitDistance);
            Assert.Equal(before.yEnd + 1, after.yEnd);
            Assert.Equal(before.type & 0xF, after.type & 0xF);
            Assert.True(main.Room.undoRedo.CanUndo);

            // invalid values are reported, not thrown
            win.Find<TextBox>("textBox_width").Text = "0";
            win.Find<Button>("button_apply").Fire();
            Assert.Contains(ui.Messages, m => m.Contains("not valid"));
        });
    }

    [AvaloniaFact]
    public void DoorPresetsDialogReturnsTheDistance()
    {
        WithMain((main, ui) =>
        {
            var dlg = new FormEditDoorPresets(true);
            TestUtil.WhenShown<FormEditDoorPresets>(w => { Shot(w, "FormEditDoorPresets"); Assert.False(w.Find<Button>("button_y1").IsEnabled); w.Find<Button>("button_x_n2").Fire(); });
            Assert.Equal(DialogResult.OK, dlg.ShowDialogSync(main));
            Assert.Equal(0xE0, dlg.Result);
        });
    }

    [AvaloniaFact]
    public void ShortcutsSelectTheClipdata()
    {
        WithMain((main, ui) =>
        {
            var win = new FormShortcuts(main);
            win.Show();
            HeadlessTestHelper.Pump();
            Shot(win, "FormShortcuts-light");
            Theming.ThemeManager.Apply(Theming.ThemeColors.StandardDark);
            Shot(win, "FormShortcuts-dark");
            Theming.ThemeManager.Apply(Theming.ThemeColors.StandardLight);
            win.Find<Button>("button_solid").Fire();
            Assert.Equal(0x10, main.Clipdata);
            Assert.Equal(0x10, main.Find<ComboBox>("comboBox_clipdata").SelectedIndex);
            win.Find<Button>("button_energy").Fire();
            Assert.Equal(0x5C, main.Clipdata);
            win.Find<Button>("button_slope27_Uneg").Fire();
            Assert.Equal(0x15, main.Clipdata);
            win.Find<Button>("button_red_hatch").Fire();
            Assert.Equal(0x40, main.Clipdata);
            Assert.True(win.Find<GroupPanel>("groupBox_super").IsEnabled);
        });
    }

    [AvaloniaFact]
    public void ClipboardWindowShowsTheCopiedBlocks()
    {
        WithMain((main, ui) =>
        {
            main.Find<MenuItem>("menuItem_clipboard").Fire();
            HeadlessTestHelper.Pump();
            var clip = WindowManagerGet<FormClipboard>();
            Assert.NotNull(clip);
            // select 3 x 2 tiles of the tile view
            var tileView = main.Find<mage.Controls.PixelCanvas>("tileView");
            main.Press(tileView, 2 * 16 + 4, 3 * 16 + 4);
            main.Move(tileView, 4 * 16 + 4, 4 * 16 + 4, RawInputModifiers.LeftMouseButton);
            main.Release(tileView, 4 * 16 + 4, 4 * 16 + 4);
            Assert.NotNull(clip.Image);
            Assert.Equal((3 * 16, 2 * 16), (clip.Image.Width, clip.Image.Height));
            // the pixels are those of the tileset
            var src = main.Room.vram.Image;
            Assert.Equal(src.GetPixel(2 * 16 + 5, 3 * 16 + 5), clip.Image.GetPixel(5, 5));
            Shot(clip, "FormClipboard");
            clip.Clear();
            Assert.Null(clip.Image);
        });
    }

    private static T WindowManagerGet<T>() where T : Window => mage.UI.WindowManager.GetOpen<T>().FirstOrDefault();

    [AvaloniaFact]
    public void RoomOptionsResizeAndClear()
    {
        WithMain((main, ui) =>
        {
            var dlg = new FormRoomOptions(main);
            dlg.Show();
            HeadlessTestHelper.Pump();
            Shot(dlg, "FormRoomOptions");
            int w = main.Room.Width, h = main.Room.Height;
            Assert.Equal(Hex.ToString(w), dlg.Find<TextBox>("textBox_width").Text);
            // screens boxes follow the blocks boxes: (width - 4) / 15
            Assert.Equal(Hex.ToString((w - 4) / 15), dlg.Find<TextBox>("textbox_screenX").Text);
            dlg.Find<TextBox>("textbox_screenX").Text = Hex.ToString(1);
            HeadlessTestHelper.Pump();   // TextChanged is raised asynchronously by Avalonia
            Assert.Equal(Hex.ToString(19), dlg.Find<TextBox>("textBox_width").Text);   // 1 * 15 + 4
            dlg.Find<TextBox>("textBox_height").Text = Hex.ToString(14);
            HeadlessTestHelper.Pump();
            dlg.Find<Button>("button_resize").Fire();
            Assert.Equal(19, main.Room.Width);
            Assert.Equal(14, main.Room.Height);
            Assert.Equal(19 * 16, main.Find<RoomView>("roomView").BackgroundImage.Width);

            // too large
            dlg.Find<TextBox>("textBox_width").Text = "FF";
            dlg.Find<TextBox>("textBox_height").Text = "FF";
            HeadlessTestHelper.Pump();
            ui.Messages.Clear();
            dlg.Find<Button>("button_resize").Fire();
            Assert.Contains(ui.Messages, m => m.Contains("too large"));

            // clear everything
            dlg.Find<OptionCheckBox>("chb_all").Checked = true;
            Assert.True(dlg.Find<OptionCheckBox>("checkBox_doors").Checked);
            dlg.Find<Button>("button_clearBG").Fire();
            Assert.Equal(0, main.Room.doorList.Count);
            Assert.Equal(0, main.Room.scrollList.Count);
            Assert.False(dlg.Find<OptionCheckBox>("chb_all").Checked);
            Assert.False(main.Find<ToolToggle>("toolStrip_outlineDoors").IsEnabled);
        });
    }

    [AvaloniaFact]
    public void RoomViewSettingsAndSmallDialogsOpen()
    {
        WithMain((main, ui) =>
        {
            var rvs = new RoomViewSettings(main);
            rvs.Show();
            Shot(rvs, "RoomViewSettings");
            rvs.Close();

            var pixel = new RoomPixelImageExportDialog();
            pixel.Show();
            Shot(pixel, "RoomPixelImageExportDialog");
            Assert.Equal(Program.Config.PixelImageColors.ColorBackground.ToArgb(), pixel.Colors.ColorBackground.ToArgb());
            pixel.Close();

            var area = new AreaImageExportDialog(main, Version.RoomsPerArea, 0);
            area.Show();
            Shot(area, "AreaImageExportDialog");
            area.Close();

            var bg3 = new BG3ScrollDialog();
            bg3.Show();
            Shot(bg3, "BG3ScrollDialog");
            bg3.Close();

            var bgp = new BackgroundPropertyDialog();
            bgp.Show();
            Shot(bgp, "BackgroundPropertyDialog");
            bgp.Close();

            var about = new FormAbout();
            about.Show();
            Shot(about, "FormAbout");
            about.Close();

            var picker = new ColorPickDialog(Color.Orange);
            picker.Show();
            Shot(picker, "ColorPickDialog");
            picker.Close();
        });
    }

    [AvaloniaFact]
    public void BgDialogsReturnTheButtonTag()
    {
        WithMain((main, ui) =>
        {
            var d = new BG3ScrollDialog();
            TestUtil.WhenShown<BG3ScrollDialog>(w => w.Find<Button>("btn_7").Fire());
            Assert.Equal(DialogResult.OK, d.ShowDialogSync(main));
            Assert.Equal(7, d.Value);

            var p = new BackgroundPropertyDialog();
            TestUtil.WhenShown<BackgroundPropertyDialog>(w => { Assert.True(w.Find<GroupPanel>("grp_zm").IsEnabled); w.Find<Button>("btn_40").Fire(); });
            Assert.Equal(DialogResult.OK, p.ShowDialogSync(main));
            Assert.Equal(64, p.Value);
        });
    }

    [AvaloniaFact]
    public void ErrorListShowsWarningsAndActivatingHighlights()
    {
        WithMain((main, ui) =>
        {
            Program.Config.WarningsEnabled = true;
            // find a room with at least one warning
            int found = -1;
            (int a, int r) = (0, 0);
            for (a = 0; a < Version.AreaNames.Length && found < 0; a++)
                for (r = 0; r < Version.RoomsPerArea[a] && found < 0; r++)
                {
                    main.JumpToRoom(a, r);
                    if (main.roomRuleValidator != null && main.roomRuleValidator.Errors.Count > 0) found = 1;
                }
            if (found < 0) { o.WriteLine("no room with warnings in this ROM"); return; }
            a--; r--;
            HeadlessTestHelper.Pump();
            var panel = main.Find<ErrorListPanel>("errorList");
            Assert.True(panel.IsVisible);
            Assert.True(panel.Items.Count > 0);
            Assert.Equal(main.roomRuleValidator.Errors.Count, panel.Items.Count);
            panel.Collapsed = false;
            HeadlessTestHelper.Pump();
            Shot(main, "FormMain-warnings");
            var roomView = main.Find<RoomView>("roomView");
            Assert.Null(roomView.HighlightedWarning);
            panel.Activate(0);
            Assert.Equal(panel.Items[0].Area, roomView.HighlightedWarning);

            // fixing the block clears the warning list (the validator is updated by EditBlocks)
            Program.Config.WarningsEnabled = false;
            main.RoomRuleValidationSettingsChanged();
            Assert.False(panel.IsVisible);
            Assert.Null(AppState.RoomRuleValidator);
        });
    }

    [AvaloniaFact]
    public void DoorOutsideOfTheRoomIsAWarningThatFollowsUndo()
    {
        WithMain((main, ui) =>
        {
            Program.Config.WarningsEnabled = true;
            main.RoomRuleValidationSettingsChanged();
            Room room = main.Room;
            if (room.doorList.Count == 0) { o.WriteLine("first room has no doors"); return; }
            var validator = main.roomRuleValidator;
            Assert.NotNull(validator);
            int before = validator.ObjectErrors.Count;

            // stretch the first door past the right border of the room
            Door door = (Door)room.doorList[0].Copy();
            door.xEnd = (byte)(room.Width + 1);
            main.PerformAction(new mage.Actions.RoomEditor.EditRoomObject(door, 0, false));
            HeadlessTestHelper.Pump();
            var error = Assert.Single(validator.ObjectErrors.Skip(before));
            Assert.IsType<mage.Warnings.Rules.ObjectOutOfBoundsRule>(error.Rule);
            Assert.Equal(door.TileBounds, error.Area);
            var panel = main.Find<ErrorListPanel>("errorList");
            Assert.Contains(error, panel.Items);
            panel.Activate(panel.Items.ToList().IndexOf(error));
            Assert.Equal(door.TileBounds, main.Find<RoomView>("roomView").HighlightedWarning);

            main.Room.undoRedo.Undo(main.Room);
            HeadlessTestHelper.Pump();
            Assert.Equal(before, validator.ObjectErrors.Count);

            // fix through the warning's context menu: the door is moved back into the room
            main.PerformAction(new mage.Actions.RoomEditor.EditRoomObject(door.Copy(), 0, false));
            HeadlessTestHelper.Pump();
            error = Assert.Single(validator.ObjectErrors.Skip(before));
            // a context request (right click, menu key) on the list opens the menu of the selected row
            var listBox = panel.FindControl<ListBox>("list");
            listBox.SelectedIndex = panel.Items.ToList().IndexOf(error);
            listBox.RaiseEvent(new ContextRequestedEventArgs());
            HeadlessTestHelper.Pump();
            Assert.True(listBox.ContextMenu.IsOpen);
            Assert.Contains(listBox.ContextMenu.Items.OfType<MenuItem>(), m => (m.Header as string) == "Remove the door");
            listBox.ContextMenu.Close();
            var menu = panel.OpenFixMenu(panel.Items.ToList().IndexOf(error));
            var fixes = menu.Items.OfType<MenuItem>().Where(m => m.Tag is mage.Warnings.FixStrategy).ToList();
            Assert.Equal(new[] { "Resize the door to fit the room", "Remove the door" }.Length, fixes.Count);
            Assert.StartsWith("Move the door", fixes[0].Header as string);
            fixes[0].RaiseEvent(new Avalonia.Interactivity.RoutedEventArgs(MenuItem.ClickEvent));
            menu.Close();
            HeadlessTestHelper.Pump();
            Assert.Equal(before, validator.ObjectErrors.Count);
            Rectangle fixedBounds = room.doorList[0].TileBounds;
            Assert.True(new Rectangle(0, 0, room.Width, room.Height).Contains(fixedBounds));
            Assert.Equal(door.TileBounds.Size, fixedBounds.Size);

            Program.Config.WarningsEnabled = false;
            main.RoomRuleValidationSettingsChanged();
        });
    }
}

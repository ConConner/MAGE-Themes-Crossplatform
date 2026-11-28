using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using mage.Tools;
using System.Reflection;
using Xunit;

namespace mage.Desktop.Tests.WpEditorsMisc;

public class FormHeaderTests
{
    /// <summary>The window stub of FormMain never loads a room: give it one (what the real FormMain does after opening a ROM).</summary>
    internal static FormMain MainWithRoom(int area, int room)
    {
        var main = new FormMain { SkipUnsavedChangesPrompt = true };   // (the real window would ask to save the ROM edited by the test when it is closed)
        typeof(FormMain).GetProperty("Room").GetSetMethod(true).Invoke(main, new object[] { new Room(area, room) });
        return main;
    }

    private static int HeaderOffset(int a, int r) => ROM.Stream.ReadPtr(Version.AreaHeaderOffset + a * 4) + r * 0x3C;

    [AvaloniaFact]
    public void ShowsTheHeaderOfTheCurrentRoom()
    {
        HeadlessTestHelper.WithRom(() =>
        {
            TestUtil.CloseAllWindows();
            MiscTestUtil.Light();
            var main = MainWithRoom(1, 3);
            var form = new FormHeader(main);
            form.Show();
            HeadlessTestHelper.Pump();

            Assert.Equal(1, form.FindControl<ComboBox>("comboBox_area").SelectedIndex);
            Assert.Equal(3, form.FindControl<ComboBox>("comboBox_room").SelectedIndex);
            int offset = HeaderOffset(1, 3);
            Assert.Equal(Hex.ToString(ROM.Stream.Read8(offset)), form.FindControl<TextBox>("textBox_tileset").Text);
            Assert.Equal(Hex.ToString(ROM.Stream.ReadPtr(offset + 0x8)), form.FindControl<TextBox>("textBox_BG0pointer").Text);
            Assert.Equal(Hex.ToString(ROM.Stream.Read16(offset + 0x3A)), form.FindControl<TextBox>("textBox_music").Text);
            Assert.Equal("Offset: " + Hex.ToString(offset), form.FindControl<TextBlock>("lbl_offset").Text);
            Assert.False(form.FindControl<Button>("button_apply").IsEnabled);

            // the room list follows the area
            var rooms = form.FindControl<ComboBox>("comboBox_room");
            Assert.Equal(Version.RoomsPerArea[1], rooms.ItemCount);
            form.FindControl<ComboBox>("comboBox_area").SelectedIndex = 0;
            HeadlessTestHelper.Pump();
            Assert.Equal(Version.RoomsPerArea[0], rooms.ItemCount);
            Assert.Equal(0, rooms.SelectedIndex);
            Assert.Equal("Offset: " + Hex.ToString(HeaderOffset(0, 0)), form.FindControl<TextBlock>("lbl_offset").Text);
            form.FindControl<ComboBox>("comboBox_area").SelectedIndex = 1;
            rooms.SelectedIndex = 3;
            HeadlessTestHelper.Pump();

            MiscTestUtil.Shot(form, "FormHeader-light");
            MiscTestUtil.Dark();
            MiscTestUtil.Shot(form, "FormHeader-dark");
            MiscTestUtil.Light();
            form.Close();
            main.Close();
        });
    }

    [AvaloniaFact]
    public void EditingAndApplyingWritesTheSameBytesAsTheCoreEdit()
    {
        HeadlessTestHelper.WithRom(() =>
        {
            TestUtil.CloseAllWindows();
            int a = 1, r = 3;
            int offset = HeaderOffset(a, r);
            byte[] backup = ROM.BackupData();

            // ---- Core edit: tileset 0x0B, BG3 scroll 0x05, spriteset pointers/sets, mapX/mapY, music 0x2A
            ROM.Stream.Write8(offset, 0x0B);
            ROM.Stream.Write8(offset + 0x1C, 0x05);
            ROM.Stream.Write8(offset + 0x24, 0x02);
            ROM.Stream.Write8(offset + 0x35, 7);
            ROM.Stream.Write8(offset + 0x36, 9);
            ROM.Stream.Write16(offset + 0x3A, 0x2A);
            byte[] expected = MiscTestUtil.RomBytes(offset, 0x3C);
            ROM.RestoreData(backup);
            ROM.ResetEditedLists();
            Assert.NotEqual(expected, MiscTestUtil.RomBytes(offset, 0x3C));

            // ---- same edit through the UI
            var main = MainWithRoom(a, r);
            var form = new FormHeader(main);
            form.Show();
            HeadlessTestHelper.Pump();
            var apply = form.FindControl<Button>("button_apply");
            Assert.False(apply.IsEnabled);

            form.FindControl<TextBox>("textBox_tileset").Text = Hex.ToString((byte)0x0B);
            HeadlessTestHelper.Pump();
            Assert.True(apply.IsEnabled);
            form.FindControl<TextBox>("textBox_BG3scroll").Text = Hex.ToString((byte)0x05);
            form.FindControl<TextBox>("textBox_defaultSpriteset").Text = Hex.ToString((byte)0x02);
            form.FindControl<TextBox>("textBox_mapX").Text = Hex.ToString((byte)7);
            form.FindControl<TextBox>("textBox_mapY").Text = Hex.ToString((byte)9);
            form.FindControl<TextBox>("textBox_music").Text = Hex.ToString((ushort)0x2A);
            HeadlessTestHelper.Pump();
            // the music drop down follows the text box (when a music list is configured)
            var musList = form.FindControl<ComboBox>("comboBoxMuslist");
            if (musList.ItemCount > 0x2A) Assert.Equal(0x2A, musList.SelectedIndex);

            form.RaiseClick(apply);
            HeadlessTestHelper.Pump();
            Assert.False(apply.IsEnabled);
            Assert.Equal(expected, MiscTestUtil.RomBytes(offset, 0x3C));

            // invalid text: message box, nothing written
            form.FindControl<TextBox>("textBox_tileset").Text = "ZZ";
            HeadlessTestHelper.Pump();
            TestUtil.WhenShown<mage.UI.MessageBoxWindow>(w => w.Close());
            form.RaiseClick(apply);
            Assert.Equal(expected, MiscTestUtil.RomBytes(offset, 0x3C));
            form.Close();
            main.Close();
        });
    }

    [AvaloniaFact]
    public void OpenMapDialogReturnsTheClickedMapSquare()
    {
        HeadlessTestHelper.WithRom(() =>
        {
            TestUtil.CloseAllWindows();
            var main = MainWithRoom(1, 3);
            var form = new FormHeader(main);
            form.Show();
            HeadlessTestHelper.Pump();

            TestUtil.WhenShown<FormMinimapDialog>(d =>
            {
                HeadlessTestHelper.Pump();
                MiscTestUtil.Shot(d, "FormMinimapDialog");
                // (the headless MouseDown helper only works for plain windows, not for dialogs shown modally: call the handlers)
                var canvas = d.FindControl<mage.Controls.PixelCanvas>("gfxView_map");
                var args = new mage.Controls.PixelPointerEventArgs { X = 5 * 8 + 3, Y = 4 * 8 + 3, Button = MouseButton.Left };
                var t = typeof(FormMinimapDialog);
                t.GetMethod("gfxView_map_MouseMove", BindingFlags.NonPublic | BindingFlags.Instance).Invoke(d, new object[] { canvas, args });
                Assert.Equal(new System.Drawing.Rectangle(5 * 8, 4 * 8, 8 * main.Room.WidthInScreens, 8 * main.Room.HeightInScreens), canvas.CursorRect);   // the red rectangle has the size of the room in map squares
                t.GetMethod("gfxView_map_MouseClick", BindingFlags.NonPublic | BindingFlags.Instance).Invoke(d, new object[] { canvas, args });
            });
            form.RaiseClick(form.FindControl<Button>("btn_open_map"));
            HeadlessTestHelper.Pump();
            Assert.Equal(Hex.ToString(5), form.FindControl<TextBox>("textBox_mapX").Text);
            Assert.Equal(Hex.ToString(4), form.FindControl<TextBox>("textBox_mapY").Text);
            form.Close();
            main.Close();
        });
    }
}

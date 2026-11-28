using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using mage.Bookmarks;
using mage.Dialogs;
using mage.Desktop.Tests.WPMain;
using mage.Editors;
using mage.Editors.NewEditors;
using mage.Options;
using mage.Tools;
using mage.UI;
using mage.Utility;
using System;
using System.Linq;
using Xunit;

namespace mage.Desktop.Tests.Audit;

/// <summary>Final audit, part 3: the seams between windows - one editor launches another one through its real button.</summary>
public class CrossEditorTests
{
    private static int Count<T>() where T : Window => WindowManager.GetOpen<T>().Count();

    /// <summary>Opens an editor through the main menu, clicks <paramref name="button"/> in it and returns the new window of type <typeparamref name="T"/>.</summary>
    private static T Launch<T>(FormMain main, string menu, Window from, string button, bool needsGraphics = true) where T : Window
    {
        int before = Count<T>();
        from.Click(button);
        Assert.True(Count<T>() == before + 1, $"{from.GetType().Name}.{button} did not open a new {typeof(T).Name}");
        T w = WindowManager.GetOpen<T>().Last();
        Assert.True(w.IsVisible);
        if (needsGraphics) Assert.True(AuditUtil.ShowsGraphics(w), $"{typeof(T).Name} opened from {from.GetType().Name}.{button} shows no ROM graphics");
        AuditUtil.Shot(w, $"{from.GetType().Name}.{button}-{typeof(T).Name}");
        return w;
    }

    private static Window OpenViaMenu(FormMain main, string menu)
    {
        var before = WindowManager.OpenWindows.ToList();
        main.Click(menu);
        return WindowManager.OpenWindows.Except(before).Last();
    }

    [AvaloniaFact]
    public void TilesetEditorLaunchesGraphicsPaletteTileTableAndAnimationEditors()
    {
        AuditUtil.WithMain((main, ui) =>
        {
            var tileset = OpenViaMenu(main, "menuItem_tilesetEditor");
            // RLE graphics, LZ77 graphics -> graphics editor, palette -> palette editor
            var gfx = Launch<FormGraphicsNew>(main, "", tileset, "button_editRLE");
            Launch<FormGraphicsNew>(main, "", tileset, "button_editLZ77");
            var pal = Launch<FormPaletteNew>(main, "", tileset, "button_editPalette");
            // the graphics editor's palette button opens a palette editor too
            Launch<FormPaletteNew>(main, "", gfx, "button_editPal");
            Launch<FormTileTableNew>(main, "", tileset, "button_editTileTable");
            Launch<FormAnimation>(main, "", tileset, "button_editAnimTileset", needsGraphics: true);
            var anim2 = Launch<FormAnimation>(main, "", tileset, "button_editAnimPalette", needsGraphics: true);
            Assert.Equal(2, anim2.Find<TabControl>("tabControl").SelectedIndex);
            Assert.Empty(ui.Messages);
        });
    }

    [AvaloniaFact]
    public void TileTableMinimapTextAndSamusLaunchGraphicsAndPaletteEditors()
    {
        AuditUtil.WithMain((main, ui) =>
        {
            var tt = OpenViaMenu(main, "menuItem_tileTableEditor");
            Launch<FormGraphicsNew>(main, "", tt, "button_editGfx");

            var map = OpenViaMenu(main, "menuItem_minimapEditor");
            Launch<FormGraphicsNew>(main, "", map, "toolStripButton1");

            var text = OpenViaMenu(main, "menuItem_textEditor");
            Launch<FormPaletteNew>(main, "", text, "button_editPalette");
            Launch<FormGraphicsNew>(main, "", text, "button_editGfx");

            bool old = Program.VibecodedFeatures;
            try
            {
                Program.VibecodedFeatures = true;
                var samus = OpenViaMenu(main, "menuItem_samusEditor");
                Launch<FormPaletteNew>(main, "", samus, "button_editPalette");
            }
            finally { Program.VibecodedFeatures = old; }
            Assert.Empty(ui.Messages);
        });
    }

    [AvaloniaFact]
    public void SpriteAndSpritesetEditorsLaunchGraphicsPaletteAndSpriteEditors()
    {
        AuditUtil.WithMain((main, ui) =>
        {
            var sprite = OpenViaMenu(main, "menuItem_spriteEditor");
            Launch<FormGraphicsNew>(main, "", sprite, "button_editGFX");
            Launch<FormPaletteNew>(main, "", sprite, "button_editPalette");

            var set = OpenViaMenu(main, "menuItem_spritesetEditor");
            // spriteset -> sprite editor (a second sprite editor, like the original: not deduplicated)
            Launch<FormSprite>(main, "", set, "button_editSprite");
            Assert.Empty(ui.Messages);
        });
    }

    [AvaloniaFact]
    public void WeaponAndAnimationEditorsLaunchGraphicsAndPaletteEditors()
    {
        AuditUtil.WithMain((main, ui) =>
        {
            var weapon = (FormWeapon)OpenViaMenu(main, "menuItem_weaponEditor");
            var tree = weapon.Find<TreeView>("treeView");
            var root = (TreeViewItem)tree.Items[0];
            root.IsExpanded = true;
            tree.SelectedItem = root.Items.Cast<TreeViewItem>().First();
            HeadlessTestHelper.Pump();
            Launch<FormGraphicsNew>(main, "", weapon, "button_gfx");
            Launch<FormPaletteNew>(main, "", weapon, "button_palette");

            var anim = (FormAnimation)OpenViaMenu(main, "menuItem_animationEditor");
            anim.Find<TabControl>("tabControl").SelectedIndex = 1;
            HeadlessTestHelper.Pump();
            Launch<FormGraphicsNew>(main, "", anim, "button_gfxEdit");
            anim.Find<TabControl>("tabControl").SelectedIndex = 2;
            HeadlessTestHelper.Pump();
            Launch<FormPaletteNew>(main, "", anim, "button_palEdit");
            Assert.Empty(ui.Messages);
        });
    }

    [AvaloniaFact]
    public void HeaderEditorOpensItsPresetAndMapDialogs()
    {
        AuditUtil.WithMain((main, ui) =>
        {
            var header = OpenViaMenu(main, "menuItem_headerEditor");
            foreach (var (button, type) in new (string, Type)[]
            {
                ("btn_tileset_preset", typeof(TilesetDialog)),
                ("btn_transparency_preset", typeof(TransparencyDialog)),
                ("btn_bg3_presets", typeof(BG3ScrollDialog)),
                ("btn_bg0_prop", typeof(BackgroundPropertyDialog)),
                ("btn_bg1_prop", typeof(BackgroundPropertyDialog)),
                ("btn_bg2_prop", typeof(BackgroundPropertyDialog)),
                ("btn_bg3_prop", typeof(BackgroundPropertyDialog)),
                ("btn_open_map", typeof(FormMinimapDialog)),
            })
            {
                bool shown = false;
                AuditUtil.WhenModalShown(type, w =>
                {
                    shown = true;
                    Assert.True(w.IsVisible);
                    AuditUtil.Shot(w, $"FormHeader.{button}-{type.Name}");
                    if (type == typeof(FormMinimapDialog)) Assert.True(AuditUtil.ShowsGraphics(w), "map dialog shows no map");
                    w.Close();
                });
                header.Click(button);
                Assert.True(shown, $"{button} did not open {type.Name}");
            }
            Assert.Empty(ui.Messages);
        });
    }

    [AvaloniaFact]
    public void DoorEditorOpensConnectionEditorAndEnemyEditorOpensSpriteEditor()
    {
        AuditUtil.WithMain((main, ui) =>
        {
            // find a room with a door and a sprite
            Room found = null;
            for (int a = 0; a < Version.AreaNames.Length && found == null; a++)
                for (int r = 0; r < Version.RoomsPerArea[a] && found == null; r++)
                {
                    Room room = new Room(a, r);
                    if (room.doorList.Count > 0 && room.enemyList.Count > 0 && room.doorList[0].yStart != room.enemyList[0].yPos) found = room;
                }
            Assert.NotNull(found);
            main.JumpToRoom(found.AreaID, found.RoomID);
            main.Click("menuItem_editObjects");
            var roomView = main.Find<RoomView>("roomView");
            var surface = roomView.Surface;
            var menu = roomView.ContextMenu;

            // right click on the door -> Edit Door
            Door door = main.Room.doorList[0];
            int px = door.xStart * 16 + 8, py = door.yStart * 16 + 8;
            main.Move(surface, px, py);
            main.Press(surface, px, py, MouseButton.Right);
            main.Release(surface, px, py, MouseButton.Right);
            Assert.True(menu.IsOpen);
            main.Click("contextItem_editDoor");
            menu.Close();
            var doorForm = AuditUtil.Opened<FormEditDoor>();
            Assert.NotNull(doorForm);
            AuditUtil.Shot(doorForm, "FormEditDoor");

            // an event connection that does not exist -> "would you like to add one now?" (RecordingUi answers Yes) -> connection editor, tab 1
            doorForm.Find<CheckBox>("checkBox_event").IsChecked = true;
            HeadlessTestHelper.Pump();
            doorForm.Click("button_apply");
            Assert.Contains(ui.Messages, m => m.Contains("event based connection") || m.Contains("area connection") || m.Contains("connected door"));
            var conn = AuditUtil.Opened<FormConnection>();
            Assert.NotNull(conn);
            AuditUtil.Shot(conn, "FormEditDoor-FormConnection");
            conn.Close();
            doorForm.Close();
            ui.Messages.Clear();

            // enemy editor -> sprite editor
            Enemy en = main.Room.enemyList[0];
            px = en.xPos * 16 + 8; py = en.yPos * 16 + 8;
            // (the first move after a context menu only resets the selection, like the original)
            main.Move(surface, 3 * 16 + 8, 3 * 16 + 8);
            main.Move(surface, 3 * 16 + 9, 3 * 16 + 8);
            main.Move(surface, px, py);
            main.Press(surface, px, py, MouseButton.Right);
            main.Release(surface, px, py, MouseButton.Right);
            Assert.True(menu.IsOpen);
            main.Click("contextItem_editSprite");
            menu.Close();
            var enemyForm = AuditUtil.Opened<FormEditEnemy>();
            Assert.NotNull(enemyForm);
            AuditUtil.Shot(enemyForm, "FormEditEnemy");
            Launch<FormSprite>(main, "", enemyForm, "button_editSprite");
        });
    }

    [AvaloniaFact]
    public void EmulatorPreferencesOpenOnTheToolsPage()
    {
        AuditUtil.WithMain((main, ui) =>
        {
            Assert.NotNull(Test.ShowEmulatorPreferences);
            bool shown = false;
            AuditUtil.WhenModalShown(typeof(FormOption), w =>
            {
                shown = true;
                var opt = (FormOption)w;
                Assert.Equal("Tools", opt.CurrentPage?.Name);
                AuditUtil.Shot(w, "FormOption-ShowEmulatorPreferences");
                w.Close();
            });
            Test.ShowEmulatorPreferences();
            Assert.True(shown);
            // and the status bar's emulator drop down "edit emulator path" entry uses the same dialog (FormMain.axaml.cs)
        });
    }
}

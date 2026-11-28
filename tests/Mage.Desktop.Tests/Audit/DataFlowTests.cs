using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using mage.Controls;
using mage.Desktop.Tests.GfxPal;
using mage.Desktop.Tests.WPMain;
using mage.Editors;
using mage.Editors.NewEditors;
using mage.Tools;
using mage.UI;
using System;
using System.Linq;
using Xunit;

namespace mage.Desktop.Tests.Audit;

/// <summary>Final audit, part 4: data flowing between windows (add tool -> editors / main window, editor apply -> other open editors).</summary>
public class DataFlowTests
{
    private static long Hash(mage.Drawing.Bitmap b)
    {
        long h = 17;
        for (int y = 0; y < b.Height; y++)
            for (int x = 0; x < b.Width; x++)
                h = h * 31 + b.GetPixel(x, y).ToArgb();
        return h;
    }

    [AvaloniaFact]
    public void AddToolCreatesDataAndOpensTheNewEditors()
    {
        AuditUtil.WithMain((main, ui) =>
        {
            // tileset -> FormTileset on the new tileset
            int tilesets = Version.NumOfTilesets;
            main.Click("menuItem_addTileset");
            var add = AuditUtil.Opened<FormAdd>();
            add.Find<RadioButton>("radioButton_tilesetBlank").IsChecked = true;
            add.Click("button_add");
            Assert.Equal(tilesets + 1, Version.NumOfTilesets);
            var ts = AuditUtil.Opened<FormTileset>();
            Assert.NotNull(ts);
            Assert.Equal(tilesets, ts.Find<ComboBox>("comboBox_tileset").SelectedIndex);
            AuditUtil.Shot(ts, "Add-FormTileset");

            // spriteset -> FormSpriteset on the new spriteset
            int sets = Version.NumOfSpritesets;
            main.Click("menuItem_addSpriteset");
            add = AuditUtil.Opened<FormAdd>();
            add.Find<RadioButton>("radioButton_spritesetBlank").IsChecked = true;
            add.Click("button_add");
            Assert.Equal(sets + 1, Version.NumOfSpritesets);
            Assert.NotNull(AuditUtil.Opened<FormSpriteset>());

            // animation tileset -> FormAnimation on the new entry
            int anims = Version.NumOfAnimTilesets;
            main.Click("menuItem_addAnim");
            add = AuditUtil.Opened<FormAdd>();
            add.Find<RadioButton>("radioButton_animTileset").IsChecked = true;
            add.Find<RadioButton>("radioButton_animBlank").IsChecked = true;
            add.Click("button_add");
            Assert.Equal(anims + 1, Version.NumOfAnimTilesets);
            var anim = AuditUtil.Opened<FormAnimation>();
            Assert.NotNull(anim);
            AuditUtil.Shot(anim, "Add-FormAnimation");

            // blank room: the main window jumps to the new room
            byte area = main.Room.AreaID;
            int rooms = Version.RoomsPerArea[area];
            main.Click("menuItem_addRoom");
            add = AuditUtil.Opened<FormAdd>();
            add.Find<ComboBox>("comboBox_roomArea").SelectedIndex = area;
            add.Find<RadioButton>("radioButton_roomBlank").IsChecked = true;
            add.Click("button_add");
            Assert.Equal(rooms + 1, Version.RoomsPerArea[area]);
            Assert.Equal((area, rooms), (main.Room.AreaID, main.Room.RoomID));
            Assert.Equal(rooms + 1, main.Find<ComboBox>("comboBox_room").Items.Count);
            AuditUtil.Shot(main, "Add-MainWithNewRoom");

            // room sprites / background for the current room
            main.Click("menuItem_addEnemyset");
            add = AuditUtil.Opened<FormAdd>();
            add.Find<RadioButton>("radioButton_enemyBlank").IsChecked = true;
            add.Click("button_add");
            main.Click("menuItem_addBG");
            add = AuditUtil.Opened<FormAdd>();
            add.Find<RadioButton>("radioButton_bgBlank").IsChecked = true;
            add.Click("button_add");
            Assert.DoesNotContain(ui.Messages, m => m.Contains("xception") || m.Contains("rror"));
        });
    }

    [AvaloniaFact]
    public void GraphicsEditorApplyRefreshesTheMainWindowAndOtherEditors()
    {
        AuditUtil.WithMain((main, ui) =>
        {
            var tileView = main.Find<PixelCanvas>("tileView");
            var tt = (FormTileTableNew)Open(main, "menuItem_tileTableEditor");
            var gfxEditor = (FormGraphicsNew)Open(main, "menuItem_graphicsEditor");
            var ttGfx = tt.Find<PixelCanvas>("gfxView");

            long mainBefore = Hash(tileView.Image);
            long ttBefore = Hash(ttGfx.Image);

            // select everything and delete it (pen colour = left colour), then apply
            var canvas = gfxEditor.Find<PixelCanvas>("tileDisplay_gfx");
            GfxPalSupport.Down(canvas, gfxEditor, 2, 2);
            GfxPalSupport.Up(canvas, gfxEditor, 2, 2);
            GfxPalSupport.Down(gfxEditor.Find<PixelCanvas>("tileDisplay_palette"), gfxEditor, 17 * 3 + 8, 8);
            GfxPalSupport.Up(gfxEditor.Find<PixelCanvas>("tileDisplay_palette"), gfxEditor, 17 * 3 + 8, 8);
            for (int i = 0; i < 40; i++)   // a few strokes over tile 0..4
            {
                GfxPalSupport.Down(canvas, gfxEditor, i, 3);
                GfxPalSupport.Move(canvas, gfxEditor, i + 1, 3);
                GfxPalSupport.Up(canvas, gfxEditor, i + 1, 3);
            }
            Assert.True(gfxEditor.Find<Button>("button_apply").IsEnabled);
            gfxEditor.Click("button_apply");
            HeadlessTestHelper.Pump();

            Assert.NotEqual(ttBefore, Hash(ttGfx.Image));   // FormTileTableNew.UpdateEditor() reloaded the graphics
            Assert.NotEqual(mainBefore, Hash(tileView.Image));  // FormMain.UpdateEditor() -> ReloadRoom redrew the tileset
            AuditUtil.Shot(main, "GraphicsApply-Main");
            AuditUtil.Shot(tt, "GraphicsApply-TileTable");
        });
    }

    private static Window Open(FormMain main, string menu)
    {
        var before = WindowManager.OpenWindows.ToList();
        main.Click(menu);
        return WindowManager.OpenWindows.Except(before).Last();
    }
}

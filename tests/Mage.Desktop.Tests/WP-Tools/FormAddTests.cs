using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using mage.Platform;
using mage.Editors.NewEditors;
using mage.UI;
using System;
using System.Linq;
using Xunit;

namespace mage.Desktop.Tests.WpTools;

public class FormAddTests
{
    private static T Find<T>(Window w, string name) where T : Control => w.FindControl<T>(name);

    private static FormAdd Open(FormMain main, int tab)
    {
        var form = new FormAdd(main, tab);
        form.Show();
        HeadlessTestHelper.Pump();
        return form;
    }

    [AvaloniaFact]
    public void EveryTabOpensAndRenders()
    {
        HeadlessTestHelper.WithRom(() =>
        {
            TestUtil.CloseAllWindows();
            ToolsTestUtil.Light();
            string[] names = { "background", "roomsprites", "room", "tileset", "spriteset", "animation", "graphics", "palette" };
            for (int tab = 0; tab < names.Length; tab++)
            {
                var form = Open(ToolsTestUtil.MainWithRoom(0, 1), tab);
                Assert.Equal(tab, Find<TabControl>(form, "tabControl").SelectedIndex);
                Assert.False(Find<Button>(form, "button_add").IsEnabled, "nothing selected yet");
                ToolsTestUtil.Shot(form, "FormAdd-" + names[tab] + "-light");
                if (tab == 2) { ToolsTestUtil.Dark(); ToolsTestUtil.Shot(form, "FormAdd-room-dark"); ToolsTestUtil.Light(); }
                form.Close();
            }

            // the lists are filled from the ROM
            var f = Open(ToolsTestUtil.MainWithRoom(0, 1), 3);
            Assert.Equal(Version.NumOfTilesets, Find<ComboBox>(f, "comboBox_tileset").ItemCount);
            f.FindControl<TabControl>("tabControl").SelectedIndex = 4;
            HeadlessTestHelper.Pump();
            Assert.Equal(Version.NumOfSpritesets, Find<ComboBox>(f, "comboBox_spriteset").ItemCount);
            f.FindControl<TabControl>("tabControl").SelectedIndex = 2;
            HeadlessTestHelper.Pump();
            Assert.Equal(Version.AreaNames.Length, Find<ComboBox>(f, "comboBox_roomArea").ItemCount);
            Assert.Equal(Version.RoomsPerArea[0], Find<ComboBox>(f, "comboBox_roomCopyRoom").ItemCount);
            Find<ComboBox>(f, "comboBox_roomCopyArea").SelectedIndex = 1;
            HeadlessTestHelper.Pump();
            Assert.Equal(Version.RoomsPerArea[1], Find<ComboBox>(f, "comboBox_roomCopyRoom").ItemCount);
            f.Close();
        });
    }

    [AvaloniaFact]
    public void AddBlankRoomMatchesCore()
    {
        HeadlessTestHelper.WithRom(() =>
        {
            TestUtil.CloseAllWindows();
            byte[] original = ToolsTestUtil.Snapshot();
            int rooms0 = Version.RoomsPerArea[0];

            var form = Open(ToolsTestUtil.MainWithRoom(0, 1), 2);
            Find<RadioButton>(form, "radioButton_roomBlank").IsChecked = true;
            HeadlessTestHelper.Pump();
            Assert.True(Find<Button>(form, "button_add").IsEnabled);
            Find<TextBox>(form, "textBox_roomWidth").Text = "2";
            Find<TextBox>(form, "textBox_roomHeight").Text = "1";
            Assert.True(Find<CheckBox>(form, "chb_screens").IsChecked);   // size in screens
            form.RaiseClick(Find<Button>(form, "button_add"));
            HeadlessTestHelper.Pump();
            Assert.Equal(rooms0 + 1, Version.RoomsPerArea[0]);
            byte[] viaUi = ToolsTestUtil.Snapshot();
            Assert.True(ToolsTestUtil.CountDifferences(original, viaUi) > 0);
            form.Close();

            ToolsTestUtil.ReloadRom();
            Add.BlankRoom(0, 2 * 15 + 4, 1 * 10 + 4);
            Assert.Equal(ToolsTestUtil.Snapshot(), viaUi);
        });
    }

    [AvaloniaFact]
    public void AddRoomCopyAndInvalidSize()
    {
        HeadlessTestHelper.WithRom(() =>
        {
            TestUtil.CloseAllWindows();
            byte[] original = ToolsTestUtil.Snapshot();
            var form = Open(ToolsTestUtil.MainWithRoom(0, 1), 2);

            // invalid size: error box, nothing added
            Find<RadioButton>(form, "radioButton_roomBlank").IsChecked = true;
            Find<TextBox>(form, "textBox_roomWidth").Text = "zz";
            Find<TextBox>(form, "textBox_roomHeight").Text = "1";
            string title = null;
            TestUtil.WhenShown<MessageBoxWindow>(w => { title = w.Title; MageDialog.Click(w.Buttons[0]); });
            form.RaiseClick(Find<Button>(form, "button_add"));
            HeadlessTestHelper.Pump();
            Assert.Equal("Error", title);
            Assert.Equal(original, ToolsTestUtil.Snapshot());

            // copy room 2 of area 1 into area 3
            Find<RadioButton>(form, "radioButton_roomCopy").IsChecked = true;
            Find<ComboBox>(form, "comboBox_roomArea").SelectedIndex = 3;
            Find<ComboBox>(form, "comboBox_roomCopyArea").SelectedIndex = 1;
            HeadlessTestHelper.Pump();
            Find<ComboBox>(form, "comboBox_roomCopyRoom").SelectedIndex = 2;
            form.RaiseClick(Find<Button>(form, "button_add"));
            HeadlessTestHelper.Pump();
            byte[] viaUi = ToolsTestUtil.Snapshot();
            Assert.True(ToolsTestUtil.CountDifferences(original, viaUi) > 0);
            form.Close();

            ToolsTestUtil.ReloadRom();
            Add.RoomCopy(3, 1, 2);
            Assert.Equal(ToolsTestUtil.Snapshot(), viaUi);
        });
    }

    [AvaloniaFact]
    public void AddTilesetAndSpritesetBlankAndCopyMatchCoreAndOpenTheEditor()
    {
        HeadlessTestHelper.WithRom(() =>
        {
            TestUtil.CloseAllWindows();
            byte[] original = ToolsTestUtil.Snapshot();
            int numTs = Version.NumOfTilesets, numSs = Version.NumOfSpritesets;

            // blank tileset
            var main = ToolsTestUtil.MainWithRoom(0, 1);
            var form = Open(main, 3);
            Find<RadioButton>(form, "radioButton_tilesetBlank").IsChecked = true;
            form.RaiseClick(Find<Button>(form, "button_add"));
            HeadlessTestHelper.Pump();
            Assert.Equal(numTs + 1, Version.NumOfTilesets);
            Assert.Single(WindowManager.GetOpen<FormTileset>());   // the new tileset is opened in its editor
            // then a copy of tileset 3
            Find<RadioButton>(form, "radioButton_tilesetCopy").IsChecked = true;
            Find<ComboBox>(form, "comboBox_tileset").SelectedIndex = 3;
            form.RaiseClick(Find<Button>(form, "button_add"));
            HeadlessTestHelper.Pump();
            Assert.Equal(numTs + 2, Version.NumOfTilesets);
            form.Close();
            TestUtil.CloseAllWindows();

            // spriteset: blank + copy
            var form2 = Open(main, 4);
            Find<RadioButton>(form2, "radioButton_spritesetBlank").IsChecked = true;
            form2.RaiseClick(Find<Button>(form2, "button_add"));
            HeadlessTestHelper.Pump();
            Assert.Equal(numSs + 1, Version.NumOfSpritesets);
            Assert.Single(WindowManager.GetOpen<FormSpriteset>());
            Find<RadioButton>(form2, "radioButton_spritesetCopy").IsChecked = true;
            Find<ComboBox>(form2, "comboBox_spriteset").SelectedIndex = 2;
            form2.RaiseClick(Find<Button>(form2, "button_add"));
            HeadlessTestHelper.Pump();
            Assert.Equal(numSs + 2, Version.NumOfSpritesets);
            byte[] viaUi = ToolsTestUtil.Snapshot();
            form2.Close();
            TestUtil.CloseAllWindows();

            ToolsTestUtil.ReloadRom();
            Add.BlankTileset();
            Add.TilesetCopy(3);
            Add.BlankSpriteset();
            Add.SpritesetCopy(2);
            Assert.Equal(ToolsTestUtil.Snapshot(), viaUi);
            Assert.True(ToolsTestUtil.CountDifferences(original, viaUi) > 0);
        });
    }

    [AvaloniaFact]
    public void AddAnimationsMatchCore()
    {
        HeadlessTestHelper.WithRom(() =>
        {
            TestUtil.CloseAllWindows();
            byte[] original = ToolsTestUtil.Snapshot();
            int at = Version.NumOfAnimTilesets, ag = Version.NumOfAnimGfx, ap = Version.NumOfAnimPalettes;

            var form = Open(ToolsTestUtil.MainWithRoom(0, 1), 5);
            // the tab starts on "Tileset" (the number list is built from the ROM)
            Assert.True(Find<RadioButton>(form, "radioButton_animTileset").IsChecked);
            Assert.Equal(at, Find<ComboBox>(form, "comboBox_animNum").ItemCount);
            Assert.False(Find<TextBlock>(form, "label_animationStates").IsVisible);
            ToolsTestUtil.Shot(form, "FormAdd-animation-tileset");

            Find<RadioButton>(form, "radioButton_animBlank").IsChecked = true;
            form.RaiseClick(Find<Button>(form, "button_add"));
            Assert.Equal(at + 1, Version.NumOfAnimTilesets);

            // graphics: blank with 3 states
            Find<RadioButton>(form, "radioButton_animGfx").IsChecked = true;
            HeadlessTestHelper.Pump();
            Assert.Equal(ag, Find<ComboBox>(form, "comboBox_animNum").ItemCount);
            Assert.True(Find<TextBlock>(form, "label_animationStates").IsVisible);
            Find<TextBox>(form, "textBox_animationState").Text = "3";
            ToolsTestUtil.Shot(form, "FormAdd-animation-graphics");
            form.RaiseClick(Find<Button>(form, "button_add"));
            Assert.Equal(ag + 1, Version.NumOfAnimGfx);

            // palette: blank (states limited to 15), then a copy
            Find<RadioButton>(form, "radioButton_animPalette").IsChecked = true;
            HeadlessTestHelper.Pump();
            Find<TextBox>(form, "textBox_animationState").Text = "FF";
            form.RaiseClick(Find<Button>(form, "button_add"));
            Assert.Equal(ap + 1, Version.NumOfAnimPalettes);
            Find<RadioButton>(form, "radioButton_animCopy").IsChecked = true;
            Assert.False(Find<TextBlock>(form, "label_animationStates").IsVisible);
            Find<ComboBox>(form, "comboBox_animNum").SelectedIndex = 1;
            form.RaiseClick(Find<Button>(form, "button_add"));
            Assert.Equal(ap + 2, Version.NumOfAnimPalettes);
            byte[] viaUi = ToolsTestUtil.Snapshot();
            form.Close();

            ToolsTestUtil.ReloadRom();
            Add.BlankAnimTileset();
            Add.BlankAnimGfx(3);
            Add.BlankAnimPalette(0xF);
            Add.AnimPaletteCopy(1);
            Assert.Equal(ToolsTestUtil.Snapshot(), viaUi);
            Assert.True(ToolsTestUtil.CountDifferences(original, viaUi) > 0);
        });
    }

    [AvaloniaFact]
    public void AddBackgroundAndRoomSpritesMatchCore()
    {
        HeadlessTestHelper.WithRom(() =>
        {
            TestUtil.CloseAllWindows();
            byte[] original = ToolsTestUtil.Snapshot();
            const int area = 0, roomNum = 1;
            var main = ToolsTestUtil.MainWithRoom(area, roomNum);
            Room room = main.Room;

            // background: blank RLE BG 1
            var form = Open(main, 0);
            Find<ComboBox>(form, "comboBox_bg").SelectedIndex = 1;
            HeadlessTestHelper.Pump();
            Assert.True(Find<RadioButton>(form, "radioButton_bgRLE").IsChecked);
            Assert.False(Find<RadioButton>(form, "radioButton_bgLZ77").IsEnabled);
            Find<RadioButton>(form, "radioButton_bgBlank").IsChecked = true;
            form.RaiseClick(Find<Button>(form, "button_add"));
            HeadlessTestHelper.Pump();

            // BG 3 only exists as LZ77
            Find<ComboBox>(form, "comboBox_bg").SelectedIndex = 3;
            HeadlessTestHelper.Pump();
            Assert.True(Find<RadioButton>(form, "radioButton_bgLZ77").IsChecked);
            Assert.False(Find<RadioButton>(form, "radioButton_bgRLE").IsEnabled);

            // room sprites: blank spriteset in slot "First"
            form.FindControl<TabControl>("tabControl").SelectedIndex = 1;
            HeadlessTestHelper.Pump();
            Find<ComboBox>(form, "comboBox_enemySet").SelectedIndex = 1;
            Find<RadioButton>(form, "radioButton_enemyBlank").IsChecked = true;
            form.RaiseClick(Find<Button>(form, "button_add"));
            HeadlessTestHelper.Pump();
            byte[] viaUi = ToolsTestUtil.Snapshot();
            Assert.True(ToolsTestUtil.CountDifferences(original, viaUi) > 0);
            form.Close();

            ToolsTestUtil.ReloadRom();
            var stream = ROM.Stream;
            Room r2 = new Room(area, roomNum);
            int offset = Add.BlankBgRLE(r2.Width, r2.Height);
            Header.FixBgProp(area, roomNum, 1, true);
            stream.WritePtr(Header.GetBgPointer(area, roomNum, 1), offset);
            ROM.RemoveBG(area, roomNum, Layer.BG1);
            int es = Add.BlankEnemySet();
            int ptr = stream.ReadPtr(Version.AreaHeaderOffset + area * 4) + (roomNum * 0x3C) + 0x20 + 1 * 8;
            stream.WritePtr(ptr, es);
            Assert.Equal(ToolsTestUtil.Snapshot(), viaUi);
        });
    }

    [AvaloniaFact]
    public void AddGraphicsWritesThemBookmarksThemAndOpensTheEditor()
    {
        HeadlessTestHelper.WithRom(() =>
        {
            TestUtil.CloseAllWindows();
            var oldCollections = Bookmarks.BookmarkManager.ProjectCollections;
            Bookmarks.BookmarkManager.ProjectCollections = new();
            string tmp = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "mage-add-gfx-" + Guid.NewGuid() + ".gfx");
            try
            {
                var form = Open(ToolsTestUtil.MainWithRoom(0, 1), 6);
                var add = Find<Button>(form, "button_add");
                var height = Find<NumericUpDown>(form, "numericUpDown_gfxHeight");
                var tiles = Find<NumericUpDown>(form, "numericUpDown_gfxTiles");

                // LZ77 by default: any tile count, the height follows (32 tiles = 1 row of 32)
                Assert.True(Find<RadioButton>(form, "radioButton_gfxLZ77").IsChecked);
                Assert.True(tiles.IsEnabled);
                tiles.Value = 40;
                Assert.Equal(2, height.Value);
                Assert.Equal("Enter a name for the bookmark.", Find<TextBlock>(form, "label_gfxBookmark").Text);
                Find<RadioButton>(form, "radioButton_gfxBlank").IsChecked = true;
                Assert.False(add.IsEnabled, "no name yet");
                Find<TextBox>(form, "textBox_gfxName").Text = "Enemies/Bat";
                Assert.Equal("Bookmark: Enemies/Bat", Find<TextBlock>(form, "label_gfxBookmark").Text);
                Assert.Equal("0x500 bytes, 32 x 2 tiles", Find<TextBlock>(form, "label_gfxSize").Text);
                Assert.True(add.IsEnabled);
                ToolsTestUtil.Shot(form, "FormAdd-graphics-blank");

                form.RaiseClick(add);
                HeadlessTestHelper.Pump();
                var bookmark = Bookmarks.BookmarkManager.FindProjectBookmark(new[] { "Enemies", "Bat" });
                Assert.NotNull(bookmark);
                GFX added = GFX.TryLoadCompressed(ROM.Stream, bookmark.Value);
                Assert.NotNull(added);
                Assert.Equal(40, added.TileCount);
                var editor = WindowManager.GetOpen<FormGraphicsNew>().Single();
                Assert.Equal(Hex.ToString(bookmark.Value), Find<TextBox>(editor, "textBox_imageOffset").Text);
                Assert.True(Find<CheckBox>(editor, "checkBox_compressed").IsChecked);
                editor.Close();
                // the same name can't be used twice
                Assert.False(add.IsEnabled);
                Assert.Contains("already exists", Find<TextBlock>(form, "label_gfxBookmark").Text);

                // uncompressed: whole rows only, an import is padded to them
                Find<RadioButton>(form, "radioButton_gfxUncomp").IsChecked = true;
                Assert.False(tiles.IsEnabled);
                Find<NumericUpDown>(form, "numericUpDown_gfxWidth").Value = 4;
                Assert.Equal(2 * 4, tiles.Value);
                byte[] raw = new byte[6 * 0x20];
                for (int i = 0; i < raw.Length; i++) raw[i] = (byte)(i * 7);
                System.IO.File.WriteAllBytes(tmp, raw);
                FileDialogs.TestHandler = (kind, title, filter) => new[] { tmp };
                form.RaiseClick(Find<Button>(form, "button_gfxBrowse"));
                Assert.True(Find<RadioButton>(form, "radioButton_gfxImport").IsChecked);
                Find<TextBox>(form, "textBox_gfxName").Text = "Imported";
                Assert.Equal("Bookmark: GFX Data/Imported", Find<TextBlock>(form, "label_gfxBookmark").Text);
                Assert.Equal("0x100 bytes, 4 x 2 tiles (padded)", Find<TextBlock>(form, "label_gfxSize").Text);
                form.RaiseClick(add);
                HeadlessTestHelper.Pump();
                int offset = Bookmarks.BookmarkManager.FindProjectBookmark(new[] { "GFX Data", "Imported" }).Value;
                for (int i = 0; i < raw.Length; i++) Assert.Equal(raw[i], ROM.Stream.Read8(offset + i));
                Assert.Equal(0, ROM.Stream.Read8(offset + raw.Length + 1));
                foreach (var w in WindowManager.GetOpen<FormGraphicsNew>().ToList()) w.Close();

                // files that aren't raw tiles are refused
                Assert.NotNull(FormAdd.ValidateGfxFile(new byte[0x21]));
                Assert.NotNull(FormAdd.ValidateGfxFile(Array.Empty<byte>()));
                Assert.Null(FormAdd.ValidateGfxFile(raw));
                form.Close();
            }
            finally
            {
                FileDialogs.TestHandler = null;
                Bookmarks.BookmarkManager.ProjectCollections = oldCollections;
                if (System.IO.File.Exists(tmp)) System.IO.File.Delete(tmp);
            }
        });
    }

    [AvaloniaFact]
    public void AddPaletteWritesItBookmarksItAndOpensTheEditor()
    {
        HeadlessTestHelper.WithRom(() =>
        {
            TestUtil.CloseAllWindows();
            var oldCollections = Bookmarks.BookmarkManager.ProjectCollections;
            Bookmarks.BookmarkManager.ProjectCollections = new();
            string tmp = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "mage-add-pal-" + Guid.NewGuid() + ".pal");
            try
            {
                var form = Open(ToolsTestUtil.MainWithRoom(0, 1), 7);
                var add = Find<Button>(form, "button_add");
                Assert.Equal(0, Find<ComboBox>(form, "comboBox_palFormat").SelectedIndex);
                Assert.False(Find<ComboBox>(form, "comboBox_palFormat").IsEnabled, "the format is only for imports");

                // blank: 3 rows of black
                Find<RadioButton>(form, "radioButton_palBlank").IsChecked = true;
                Find<NumericUpDown>(form, "numericUpDown_palRows").Value = 3;
                Assert.False(add.IsEnabled, "no name yet");
                Find<TextBox>(form, "textBox_palName").Text = "Blank";
                Assert.Equal("Bookmark: PAL Data/Blank", Find<TextBlock>(form, "label_palBookmark").Text);
                Assert.Equal("0x60 bytes, 3 row(s)", Find<TextBlock>(form, "label_palSize").Text);
                Assert.True(add.IsEnabled);
                ToolsTestUtil.Shot(form, "FormAdd-palette-blank");
                form.RaiseClick(add);
                HeadlessTestHelper.Pump();
                int blank = Bookmarks.BookmarkManager.FindProjectBookmark(new[] { "PAL Data", "Blank" }).Value;
                for (int i = 0; i < 0x60; i++) Assert.Equal(0, ROM.Stream.Read8(blank + i));
                Assert.Single(WindowManager.GetOpen<FormPaletteNew>());
                foreach (var w in WindowManager.GetOpen<FormPaletteNew>().ToList()) w.Close();

                // import of a YY-CHR palette (24 bit RGB, guessed from the .pal extension)
                byte[] rgb = new byte[48];
                rgb[3] = 0xF8; rgb[4] = 0x00; rgb[5] = 0x08;     // colour 1: r = 31, b = 1
                System.IO.File.WriteAllBytes(tmp, rgb);
                FileDialogs.TestHandler = (kind, title, filter) => new[] { tmp };
                form.RaiseClick(Find<Button>(form, "button_palBrowse"));
                Assert.True(Find<RadioButton>(form, "radioButton_palImport").IsChecked);
                Assert.Equal(2, Find<ComboBox>(form, "comboBox_palFormat").SelectedIndex);
                Find<TextBox>(form, "textBox_palName").Text = "Imports/Red";
                Assert.Equal("0x20 bytes, 1 row(s)", Find<TextBlock>(form, "label_palSize").Text);
                // as raw GBA colours 48 bytes are not whole rows
                Find<ComboBox>(form, "comboBox_palFormat").SelectedIndex = 0;
                Assert.Contains("whole number of palette rows", Find<TextBlock>(form, "label_palSize").Text);
                Assert.False(add.IsEnabled);
                Find<ComboBox>(form, "comboBox_palFormat").SelectedIndex = 2;
                form.RaiseClick(add);
                HeadlessTestHelper.Pump();
                int red = Bookmarks.BookmarkManager.FindProjectBookmark(new[] { "Imports", "Red" }).Value;
                Assert.Equal(0x041F, ROM.Stream.Read16(red + 2));
                foreach (var w in WindowManager.GetOpen<FormPaletteNew>().ToList()) w.Close();
                form.Close();

                // Tile Layer Pro: 15 bit BGR (what MAGE exports) and 24 bit RGB; NES palettes are refused
                byte[] tpl = new byte[4 + 32];
                tpl[0] = (byte)'T'; tpl[1] = (byte)'P'; tpl[2] = (byte)'L'; tpl[3] = 2;
                tpl[6] = 0xFF; tpl[7] = 0xFF;
                Assert.Equal(PalFileType.TLP, FormAdd.GuessPalFormat(tpl, "x.bin"));
                byte[] converted = FormAdd.ConvertPaletteFile(tpl, PalFileType.TLP, out string error);
                Assert.Null(error);
                Assert.Equal(0x7FFF, converted[2] | converted[3] << 8);
                tpl[3] = 1;
                Assert.Null(FormAdd.ConvertPaletteFile(tpl, PalFileType.TLP, out error));
                Assert.Contains("NES", error);
                Assert.Equal(PalFileType.Raw, FormAdd.GuessPalFormat(new byte[32], "x.pal"));
            }
            finally
            {
                FileDialogs.TestHandler = null;
                Bookmarks.BookmarkManager.ProjectCollections = oldCollections;
                if (System.IO.File.Exists(tmp)) System.IO.File.Delete(tmp);
            }
        });
    }
}

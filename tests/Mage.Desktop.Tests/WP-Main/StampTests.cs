using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using mage.Controls;
using mage.Editors;
using mage.Platform;
using mage.Stamps;
using mage.UI;
using System;
using System.IO;
using System.Linq;
using Xunit;

namespace mage.Desktop.Tests.WPMain;

/// <summary>Stamp editor and stamp placing mode of the room editor (vibecoded features).</summary>
public class StampTests
{
    private static bool HasRom => HeadlessTestHelper.RomPath != null;

    private static void WithRom(Action<string, RecordingUi> test)
    {
        string rom = MainTestHelper.CopyRom(out string dir);
        bool vibecoded = Program.VibecodedFeatures;
        // saving a project sets these, and loading a ROM without project doesn't reset them
        var (versionCreated, dateCreated, versionModified, dateModified) =
            (Version.VersionCreated, Version.DateCreated, Version.VersionModified, Version.DateModified);
        using var ui = new RecordingUi { Answer = DialogResult.No };
        try
        {
            test(rom, ui);
        }
        finally
        {
            TestUtil.CloseAllWindows();
            Program.VibecodedFeatures = vibecoded;
            (Version.VersionCreated, Version.DateCreated, Version.VersionModified, Version.DateModified) =
                (versionCreated, dateCreated, versionModified, dateModified);
            StampManager.Clear();
            Directory.Delete(dir, true);
        }
    }

    // the first main window of a test run loads the settings, which sets the vibecoded features too
    private static FormMain OpenMain(string rom)
    {
        var main = MainTestHelper.OpenMain(rom);
        Program.VibecodedFeatures = true;
        return main;
    }

    [AvaloniaFact]
    public void StampToolsAreOnlyShownWithVibecodedFeatures()
    {
        if (!HasRom) return;
        WithRom((rom, ui) =>
        {
            var main = OpenMain(rom);
            var tool = main.Find<ToolToggle>("toolStrip_stamp");
            Assert.True(tool.IsVisible);
            Assert.True(main.Find<IconMenuItem>("menuItem_stampEditor").IsVisible);
            tool.Fire();
            Assert.True(tool.Checked);

            Program.VibecodedFeatures = false;
            Assert.False(tool.IsVisible);
            Assert.False(main.Find<IconMenuItem>("menuItem_stampEditor").IsVisible);
            Assert.False(main.Find<CheckMenuItem>("menuItem_stamp").IsVisible);
            Assert.False(tool.Checked);
            Assert.False(main.Find<GroupPanel>("groupBox_stamps").IsVisible);
            main.Close();
        });
    }

    [AvaloniaFact]
    public void StampsAreBuiltInTheEditorPlacedInTheRoomAndSavedInTheProject()
    {
        if (!HasRom) return;
        WithRom((rom, ui) =>
        {
            var main = OpenMain(rom);
            var surface = main.Find<RoomView>("roomView").Surface;
            var tool = main.Find<ToolToggle>("toolStrip_stamp");
            byte tileset = main.Room.tileset.number;

            // entering the mode selects every editable layer and shows the stamp list next to the room
            tool.Fire();
            Assert.True(tool.Checked);
            Assert.True(main.Find<CheckMenuItem>("menuItem_stamp").Checked);
            foreach (string n in new[] { "checkBox_editBG0", "checkBox_editBG1", "checkBox_editBG2", "checkBox_editCLP" })
            {
                var cb = main.Find<OptionCheckBox>(n);
                Assert.Equal(cb.Enabled, cb.Checked);
            }
            Assert.True(main.Find<GroupPanel>("groupBox_stamps").IsVisible);
            Assert.True(main.Find<Border>("panel_stampSettings").IsVisible);
            Assert.True(main.Find<Button>("button_addCollection").IsVisible);
            Assert.False(main.Find<Button>("button_editStamps").IsVisible);
            Assert.Equal(0, main.Find<StampList>("stampList_room").Count);

            // the editor starts without a collection for the tileset
            main.Find<Button>("button_addCollection").Fire();
            HeadlessTestHelper.Pump();
            var editor = WindowManager.OpenWindows.OfType<FormStampEditor>().Single();
            Assert.True(editor.Find<Button>("button_createCollection").IsVisible);
            Assert.False(editor.Find<Button>("button_add").IsEnabled);
            Assert.Equal("No collection for this tileset", editor.Find<TextBlock>("label_stampCount").Text);

            editor.Find<Button>("button_createCollection").Fire();
            HeadlessTestHelper.Pump();
            Assert.False(editor.Find<Button>("button_createCollection").IsVisible);
            Assert.Equal("1 stamp", editor.Find<TextBlock>("label_stampCount").Text);
            Assert.NotNull(StampManager.Get(tileset));
            // the room editor follows: the collection exists, its stamp is still empty and not listed
            Assert.True(main.Find<Button>("button_editStamps").IsVisible);
            Assert.Equal(0, main.Find<StampList>("stampList_room").Count);

            // pick tile 1 of the tileset and paint two blocks (BG1 and clipdata are edited by default)
            var tiles = editor.Find<PixelCanvas>("tileView");
            var canvas = editor.Find<PixelCanvas>("canvasView");
            Assert.True(canvas.IsVisible);
            editor.Click(tiles, 16 + 8, 8);
            int z = canvas.Zoom * 16;
            editor.Click(canvas, 8 * z + 4, 8 * z + 4);
            editor.Click(canvas, 9 * z + 4, 8 * z + 4);
            Assert.Equal("Size: 2 x 1", editor.Find<TextBlock>("statusLabel_size").Text);
            Assert.True(editor.Find<Button>("button_undo").IsEnabled);
            Assert.True(editor.Find<Button>("button_apply").IsEnabled);
            HeadlessTestHelper.Screenshot(editor, "stamps/FormStampEditor.png");

            // undo and redo the second block
            editor.Find<Button>("button_undo").Fire();
            Assert.Equal("Size: 1 x 1", editor.Find<TextBlock>("statusLabel_size").Text);
            editor.Find<Button>("button_redo").Fire();
            Assert.Equal("Size: 2 x 1", editor.Find<TextBlock>("statusLabel_size").Text);

            editor.Find<Button>("button_apply").Fire();
            Assert.False(editor.Find<Button>("button_apply").IsEnabled);
            Stamp stamp = StampManager.Get(tileset)!.Stamps.Single();
            Assert.Equal(2, stamp.Width);
            Assert.Equal(1, stamp.Height);
            Assert.Equal(1, stamp.Blocks[0, 0].BG1);
            Assert.Equal(1, stamp.Blocks[1, 0].BG1);
            Assert.True(StampManager.Edited);

            // applying lists the stamp in the room editor
            var list = main.Find<StampList>("stampList_room");
            Assert.Equal(1, list.Count);
            list.SelectedIndex = 0;
            editor.Close();
            HeadlessTestHelper.Pump();

            // the cursor has the size of the stamp, a click places it with empty tiles keeping the room's blocks
            Block before = main.Room.backgrounds.GetBlock(4, 6);
            main.Move(surface, 4 * 16 + 8, 6 * 16 + 8);
            Assert.Equal(2 * 16, main.Find<RoomView>("roomView").redRect.Width + 1);
            main.Press(surface, 4 * 16 + 8, 6 * 16 + 8);
            main.Release(surface, 4 * 16 + 8, 6 * 16 + 8);
            Block placed = main.Room.backgrounds.GetBlock(4, 6);
            if (main.Find<OptionCheckBox>("checkBox_editBG1").Enabled) Assert.Equal(1, placed.BG1);
            Assert.Equal(before.CLP, placed.CLP);
            Assert.Equal(before.BG0, placed.BG0);
            Assert.True(main.Room.undoRedo.CanUndo);
            HeadlessTestHelper.Screenshot(main, "stamps/FormMain-stampMode.png");

            // selecting a single layer leaves the mode and edits only that background
            main.Find<OptionCheckBox>("checkBox_editCLP").Checked = false;
            Assert.False(tool.Checked);
            Assert.False(main.Find<GroupPanel>("groupBox_stamps").IsVisible);
            Assert.False(main.Find<Border>("panel_stampSettings").IsVisible);
            int editedBgs = new[] { "checkBox_editBG0", "checkBox_editBG1", "checkBox_editBG2" }.Count(n => main.Find<OptionCheckBox>(n).Checked);
            Assert.True(editedBgs <= 1);

            // saving writes the stamps into the project file
            main.Find<IconMenuItem>("menuItem_saveROM").Fire();
            Assert.False(StampManager.Edited);
            string proj = Path.ChangeExtension(rom, ".proj");
            Assert.True(File.Exists(proj));
            Assert.Contains("ProjectStamps", File.ReadAllText(proj));
            main.Close();

            // and opening the ROM again loads them
            StampManager.Clear();
            main = OpenMain(rom);
            Assert.Equal(2, StampManager.Get(tileset)!.Stamps.Single().Width);
            main.Close();
        });
    }

    [AvaloniaFact]
    public void StampsAreExportedAndImportedThroughFiles()
    {
        if (!HasRom) return;
        WithRom((rom, ui) =>
        {
            var main = OpenMain(rom);
            byte tileset = main.Room.tileset.number;
            string dir = Path.GetDirectoryName(rom);
            var old = FileDialogs.TestHandler;
            try
            {
                main.OpenStampEditor(tileset, -1);
                HeadlessTestHelper.Pump();
                var editor = WindowManager.OpenWindows.OfType<FormStampEditor>().Single();
                Assert.False(editor.Find<DropDownButton>("statusButton_export").IsEnabled);

                // importing into a tileset without collection creates it
                string stampPath = Path.Combine(dir, "one" + StampFile.StampExtension);
                StampFile.ExportStamp(stampPath, new Stamp(new Block[,] { { new Block { BG1 = 3 } }, { new Block { BG1 = 4 } } }), 0);
                FileDialogs.TestHandler = (kind, title, filter) => { Assert.Equal(FileDialogs.PickKind.OpenFiles, kind); return new[] { stampPath }; };
                editor.Find<MenuItem>("button_importStamp").Fire();
                HeadlessTestHelper.Pump();
                Assert.Equal("1 stamp", editor.Find<TextBlock>("label_stampCount").Text);
                Assert.True(editor.Find<DropDownButton>("statusButton_export").IsEnabled);
                Assert.Equal("Size: 2 x 1", editor.Find<TextBlock>("statusLabel_size").Text);

                // export the collection
                string collectionPath = Path.Combine(dir, "all" + StampFile.CollectionExtension);
                FileDialogs.TestHandler = (kind, title, filter) => { Assert.Equal(FileDialogs.PickKind.SaveFile, kind); return new[] { collectionPath }; };
                editor.Find<MenuItem>("button_exportCollection").Fire();
                Assert.Single(StampFile.ImportCollection(collectionPath));

                // importing a collection into an existing one asks whether to replace or add
                FileDialogs.TestHandler = (kind, title, filter) => new[] { collectionPath };
                TestUtil.WhenShown<mage.Dialogs.StampImportDialog>(d =>
                {
                    HeadlessTestHelper.Screenshot(d, "stamps/StampImportDialog.png");
                    d.AddButton.Fire();
                });
                editor.Find<MenuItem>("button_importCollection").Fire();
                HeadlessTestHelper.Pump();
                Assert.Equal("2 stamps", editor.Find<TextBlock>("label_stampCount").Text);

                TestUtil.WhenShown<mage.Dialogs.StampImportDialog>(d => d.ReplaceButton.Fire());
                editor.Find<MenuItem>("button_importCollection").Fire();
                HeadlessTestHelper.Pump();
                Assert.Equal("1 stamp", editor.Find<TextBlock>("label_stampCount").Text);

                // broken files are reported
                string broken = Path.Combine(dir, "broken" + StampFile.StampExtension);
                File.WriteAllText(broken, "{");
                FileDialogs.TestHandler = (kind, title, filter) => new[] { broken };
                ui.Messages.Clear();
                editor.Find<MenuItem>("button_importStamp").Fire();
                HeadlessTestHelper.Pump();
                Assert.Equal("1 stamp", editor.Find<TextBlock>("label_stampCount").Text);
                Assert.Contains(ui.Messages, m => m.StartsWith("Import failed: ") && m.Contains("broken.mgs: The file is not a valid MAGE stamp."));

                editor.Find<Button>("button_apply").Fire();
                Assert.Single(StampManager.Get(tileset)!.Stamps);
                editor.Close();
                main.Close();
            }
            finally
            {
                FileDialogs.TestHandler = old;
            }
        });
    }
}

using Avalonia.Controls;
using Avalonia.Interactivity;
using mage.Stamps;
using mage.Actions;
using mage.Actions.RoomEditor;
using mage.Bookmarks;
using mage.Compiling;
using mage.Data;
using mage.Dialogs;
using mage.Editors;
using mage.Editors.NewEditors;
using mage.Options;
using mage.Platform;
using mage.Properties;
using mage.Tools;
using mage.Tweaks;
using mage.UI;
using mage.Updates;
using mage.Utility;
using mage.Drawing;
using System;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Threading.Tasks;
using DialogResult = mage.Platform.DialogResult;
using MessageBox = mage.Platform.MessageBox;
using Bitmap = mage.Drawing.Bitmap;
using Rectangle = System.Drawing.Rectangle;

namespace mage;

// menu strip + tool strip handlers
public partial class FormMain
{
    #region menu strip

    // file
    private void menuItem_openROM_Click(object sender, RoutedEventArgs e)
    {
        OpenDialog();
    }

    private void menuItem_saveROM_Click(object sender, RoutedEventArgs e)
    {
        SaveROM();
    }

    private void menuItem_saveROMAs_Click(object sender, RoutedEventArgs e)
    {
        string file = FileDialogs.SaveFile(this, "Save ROM as", "GBA ROM files (*.gba)|*.gba");
        if (file != null)
        {
            filename = file;
            UpdateRecentFiles();
            SaveROM();
        }
    }

    public void CreateBackup()
    {
        if (!menuItem_createBackup.IsEnabled || room == null) return;

        // add current room if not yet added
        room.SaveObjects();

        // get file name
        char s = Path.DirectorySeparatorChar;
        bool moveInFolder = Version.ProjectConfig.BackupsMoveIntoSeperateDirectory;

        string directory = Path.GetDirectoryName(filename) + s;
        if (moveInFolder)
        {
            directory += "Backups" + s;
            Directory.CreateDirectory(directory);
        }

        string backup = directory + DateTime.Now.ToString(Version.ProjectConfig.BackupDateFormatString) + ".gba";

        // save backup
        byte[] copy = ROM.BackupData();
        ROM.SaveROM(backup, false);
        if (!ProjectConfig.IsDefault(Version.ProjectConfig) || BookmarkManager.ProjectCollections.Count > 0 || TweakManager.ProjectTweaks.Count > 0) Version.UpdateProject();
        if (StampManager.HasAnyStamps) Version.UpdateProject();
        Version.SaveProject(backup);
        ROM.RestoreData(copy);
    }

    private void menuItem_createBackup_Click(object sender, RoutedEventArgs e)
    {
        CreateBackup();
    }

    public void CreateCompilation(string goalFileName)
    {
        if (filename == goalFileName)
        {
            MessageBox.Show("Compiled ROM should not overwrite the currently opened ROM. Choose a different location.",
                "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
            return;
        }

        // Create temp ROM
        string tempFileName = Path.Combine(Path.GetTempPath(), "temp.gba");
        SaveROM();
        ROM.SaveROM(tempFileName, false);

        // Compile
        ScriptOutputResult result = ScriptOutputHook.Run(Version.ProjectConfig.CompilationScriptPath, tempFileName);
        if (result.Result == DialogResult.Cancel) return;

        string outputRomPath = tempFileName;
        if (result.NewOutputPath != null) outputRomPath = result.NewOutputPath;

        // Copy new ROM
        if (goalFileName == outputRomPath) return; // Already done
        if (File.Exists(goalFileName)) File.Delete(goalFileName);
        try { File.Copy(outputRomPath, goalFileName); }
        catch (Exception e)
        {
            MessageBox.Show($"Could not save compiled ROM.\n\n{e.Message}", "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
            return;
        }
    }

    private void btn_saveCompiled_Click(object sender, RoutedEventArgs e)
    {
        if (!Version.ProjectConfig.EnableProjectCompilation) return;

        string file = FileDialogs.SaveFile(this, "Compile ROM", "GBA ROM files (*.gba)|*.gba");
        if (file != null) CreateCompilation(file);
    }

    private void menuItem_clearRecentFiles_Click(object sender, RoutedEventArgs e)
    {
        Settings.Default.recentFiles.Clear();
        Settings.Default.Save();
        DisplayRecentFiles();
    }

    // edit
    private void menuItem_editMode_Click(object sender, RoutedEventArgs e)
    {
        ToggleEditMode();
    }

    private void menuItem_forceClipdata_Click(object sender, RoutedEventArgs e)
    {
        menuItem_forceClipdata.Checked = !menuItem_forceClipdata.Checked;
    }

    private void menuItem_undo_Click(object sender, RoutedEventArgs e)
    {
        Undo();
    }

    private void menuItem_redo_Click(object sender, RoutedEventArgs e)
    {
        Redo();
    }

    private void menuItem_editBG0_Click(object sender, RoutedEventArgs e)
    {
        checkBox_editBG0.Checked = !checkBox_editBG0.Checked;
    }

    private void menuItem_editBG1_Click(object sender, RoutedEventArgs e)
    {
        checkBox_editBG1.Checked = !checkBox_editBG1.Checked;
    }

    private void menuItem_editBG2_Click(object sender, RoutedEventArgs e)
    {
        checkBox_editBG2.Checked = !checkBox_editBG2.Checked;
    }

    private void menuItem_editCLP_Click(object sender, RoutedEventArgs e)
    {
        checkBox_editCLP.Checked = !checkBox_editCLP.Checked;
    }

    // view
    private void menuItem_viewBG0_Click(object sender, RoutedEventArgs e)
    {
        checkBox_viewBG0.Checked = !checkBox_viewBG0.Checked;
    }

    private void menuItem_viewBG1_Click(object sender, RoutedEventArgs e)
    {
        checkBox_viewBG1.Checked = !checkBox_viewBG1.Checked;
    }

    private void menuItem_viewBG2_Click(object sender, RoutedEventArgs e)
    {
        checkBox_viewBG2.Checked = !checkBox_viewBG2.Checked;
    }

    private void menuItem_viewBG3_Click(object sender, RoutedEventArgs e)
    {
        checkBox_viewBG3.Checked = !checkBox_viewBG3.Checked;
    }

    private void menuItem_viewClipCollision_Click(object sender, RoutedEventArgs e)
    {
        var item = menuItem_viewClipCollision;
        item.Checked = !item.Checked;

        roomView.RedrawAll();
    }

    private void menuItem_viewClipBreakable_Click(object sender, RoutedEventArgs e)
    {
        var item = menuItem_viewClipBreakable;
        item.Checked = !item.Checked;

        menuItem_viewClipValues.Checked = false;

        roomView.RedrawAll();
    }

    private void menuItem_viewClipValues_Click(object sender, RoutedEventArgs e)
    {
        var item = menuItem_viewClipValues;
        item.Checked = !item.Checked;

        menuItem_viewClipBreakable.Checked = false;

        roomView.RedrawAll();
    }

    private void menuItem_viewSprites_Click(object sender, RoutedEventArgs e)
    {
        menuItem_viewSprites.Checked = !menuItem_viewSprites.Checked;
        toolStrip_viewSprites.Checked = !toolStrip_viewSprites.Checked;
        roomView.RedrawAll();
    }

    private void menuItem_outlineSprites_Click(object sender, RoutedEventArgs e)
    {
        menuItem_outlineSprites.Checked = !menuItem_outlineSprites.Checked;
        toolStrip_outlineSprites.Checked = !toolStrip_outlineSprites.Checked;
        roomView.RedrawAll();
    }

    private void menuItem_outlineDoors_Click(object sender, RoutedEventArgs e)
    {
        menuItem_outlineDoors.Checked = !menuItem_outlineDoors.Checked;
        toolStrip_outlineDoors.Checked = !toolStrip_outlineDoors.Checked;
        roomView.RedrawAll();
    }

    private void menuItem_outlineScrolls_Click(object sender, RoutedEventArgs e)
    {
        menuItem_outlineScrolls.Checked = !menuItem_outlineScrolls.Checked;
        toolStrip_outlineScrolls.Checked = !toolStrip_outlineScrolls.Checked;
        roomView.RedrawAll();
    }

    private void menuItem_outlineEffect_Click(object sender, RoutedEventArgs e)
    {
        menuItem_outlineEffect.Checked = !menuItem_outlineEffect.Checked;
        toolStrip_outlineEffect.Checked = !toolStrip_outlineEffect.Checked;
        roomView.RedrawAll();
    }

    private void menuItem_outlineScreens_Click(object sender, RoutedEventArgs e)
    {
        menuItem_outlineScreens.Checked = !menuItem_outlineScreens.Checked;
        roomView.RedrawAll();
    }

    private void menuItem_viewAnimPal_Click(object sender, RoutedEventArgs e)
    {
        menuItem_viewAnimPal.Checked = !menuItem_viewAnimPal.Checked;
        ROM.useAnimPalette = menuItem_viewAnimPal.Checked;
        ReloadRoom(false);
    }

    private void menuItem_motherShipHatches_Click(object sender, RoutedEventArgs e)
    {
        menuItem_motherShipHatches.Checked = !menuItem_motherShipHatches.Checked;
        ROM.useMotherShipHatches = menuItem_motherShipHatches.Checked;
        ReloadRoom(false);
    }

    private void menuItem_clipboard_Click(object sender, RoutedEventArgs e)
    {
        if (clipboard == null || !clipboard.IsVisible)
        {
            clipboard = new FormClipboard();
            clipboard.Show();
            UpdateClipboard();
        }
    }

    private void menuItem_zoom100_Click(object sender, RoutedEventArgs e)
    {
        UpdateZoom(0);
    }

    private void menuItem_zoom200_Click(object sender, RoutedEventArgs e)
    {
        UpdateZoom(1);
    }

    private void menuItem_zoom400_Click(object sender, RoutedEventArgs e)
    {
        UpdateZoom(2);
    }

    private void menuItem_zoom800_Click(object sender, RoutedEventArgs e)
    {
        UpdateZoom(3);
    }

    private void menuItem_zoomIn_Click(object sender, RoutedEventArgs e)
    {
        UpdateZoom(zoom + 1);
    }

    private void menuItem_zoomOut_Click(object sender, RoutedEventArgs e)
    {
        UpdateZoom(zoom - 1);
    }

    // editors
    private void menuItem_headerEditor_Click(object sender, RoutedEventArgs e)
    {
        if (!FindOpenForm(typeof(FormHeader), false))
        {
            ShowForm(new FormHeader(this));
        }
    }

    private void menuItem_tilesetEditor_Click(object sender, RoutedEventArgs e)
    {
        if (!FindOpenForm(typeof(FormTileset), false))
        {
            ShowForm(new FormTileset(this, room.tileset.number));
        }
    }

    private void menuItem_graphicsEditor_Click(object sender, RoutedEventArgs e)
    {
        int gfxOffset = room.tileset.RLEgfx.Offset;
        int palOffset = room.tileset.palette.Offset + 0x20;

        // PORT-NOTE: only the new graphics editor is ported (Program.LegacyEditors branch dropped)
        if (!FindOpenForm(typeof(FormGraphicsNew), false))
        {
            ShowForm(new FormGraphicsNew(this, gfxOffset, 32, 0, palOffset));
        }
    }

    private void menuItem_paletteEditor_Click(object sender, RoutedEventArgs e)
    {
        if (!FindOpenForm(typeof(FormPaletteNew), false))
        {
            ShowForm(new FormPaletteNew(true, room.tileset.number));
        }
    }

    private void menuItem_tileTableEditor_Click(object sender, RoutedEventArgs e)
    {
        if (!FindOpenForm(typeof(FormTileTableNew), false))
        {
            ShowForm(new FormTileTableNew(room));
        }
    }

    private void menuItem_animationEditor_Click(object sender, RoutedEventArgs e)
    {
        if (!FindOpenForm(typeof(FormAnimation), false))
        {
            ShowForm(new FormAnimation(this, 0, room.tileset.animTileset.number));
        }
    }

    private void menuItem_oamViewer_Click(object sender, RoutedEventArgs e)
    {
        if (!FindOpenForm(typeof(FormOam), false))
        {
            const byte defaultSprite = 0x12; // Funnily enough the first enemy in Fusion and Zm are both sprite ID 12

            // Look up the default sprite's OAM, graphics and palette. Whatever can't be found is left blank for the user to fill in
            int? oamOffset = Version.TryGetPrimarySpriteOAM(defaultSprite, out int oam) ? oam : null;

            int tableOffset = (defaultSprite - 0x10) * 4;
            int? gfxOffset = ReadSpriteTablePointer(Version.SpriteGfxOffset + tableOffset);
            int? palOffset = ReadSpriteTablePointer(Version.SpritePaletteOffset + tableOffset);

            ShowForm(new FormOam(this, gfxOffset, palOffset, oamOffset, !Version.IsMF));
        }
    }

    // Reads a pointer from a sprite table, or returns null if the table entry or the pointer is not valid
    private static int? ReadSpriteTablePointer(int tableEntryOffset)
    {
        try
        {
            int pointer = ROM.Stream.ReadPtr(tableEntryOffset);
            if (pointer <= 0 || pointer >= ROM.Stream.Length) return null;
            return pointer;
        }
        catch (IndexOutOfRangeException)
        {
            return null;
        }
    }

    private void menuItem_samusEditor_Click(object sender, RoutedEventArgs e)
    {
        if (!FindOpenForm(typeof(FormSamus), false))
        {
            ShowForm(new FormSamus(this));
        }
    }

    private void menuItem_spriteEditor_Click(object sender, RoutedEventArgs e)
    {
        if (!FindOpenForm(typeof(FormSprite), false))
        {
            ShowForm(new FormSprite(this, 0x12));
        }
    }

    private void menuItem_spritesetEditor_Click(object sender, RoutedEventArgs e)
    {
        if (!FindOpenForm(typeof(FormSpriteset), false))
        {
            byte spritesetNum = room.spritesets[enemySet].number;
            ShowForm(new FormSpriteset(this, spritesetNum));
        }
    }

    private void menuItem_connectionEditor_Click(object sender, RoutedEventArgs e)
    {
        if (!FindOpenForm(typeof(FormConnection), false))
        {
            ShowForm(new FormConnection(this, 0));
        }
    }

    private void menuItem_minimapEditor_Click(object sender, RoutedEventArgs e)
    {
        if (!FindOpenForm(typeof(FormMinimapNew), false))
        {
            ShowForm(new FormMinimapNew(this));
        }
    }

    private void menuItem_textEditor_Click(object sender, RoutedEventArgs e)
    {
        if (!FindOpenForm(typeof(FormText), false))
        {
            ShowForm(new FormText(this));
        }
    }

    private void menuItem_demoEditor_Click(object sender, RoutedEventArgs e)
    {
        if (!FindOpenForm(typeof(FormDemo), false))
        {
            ShowForm(new FormDemo());
        }
    }

    private void menuItem_physicsEditor_Click(object sender, RoutedEventArgs e)
    {
        if (!FindOpenForm(typeof(FormPhysics), false))
        {
            ShowForm(new FormPhysics());
        }
    }

    private void menuItem_weaponEditor_Click(object sender, RoutedEventArgs e)
    {
        if (!FindOpenForm(typeof(FormWeapon), false))
        {
            ShowForm(new FormWeapon(this));
        }
    }

    private void menuItem_creditsEditor_Click(object sender, RoutedEventArgs e)
    {
        if (!FindOpenForm(typeof(FormCredits), false))
        {
            ShowForm(new FormCredits());
        }
    }

    // tools
    private void menuItem_roomOptions_Click(object sender, RoutedEventArgs e)
    {
        ShowModal(new FormRoomOptions(this));
    }

    private void menuItem_testRoom_Click(object sender, RoutedEventArgs e)
    {
        if (!Version.IsMF)
        {
            ShowModal(new FormTestRoom(this, TestRoomSettingsZM));
        }
        else
        {
            ShowModal(new FormTestRoomFusion(this, TestRoomSettingsMF));
        }
    }

    private void menuItem_clipShortcuts_Click(object sender, RoutedEventArgs e)
    {
        if (!FindOpenForm(typeof(FormShortcuts), false))
        {
            ShowForm(new FormShortcuts(this));
        }
    }

    private void menuItem_importTileset_Click(object sender, RoutedEventArgs e)
    {
        string file = FileDialogs.OpenFile(this, "Import tileset", "MAGE tileset (*.mgt)|*.mgt|All files (*.*)|*.*");
        if (file != null)
        {
            ShowModal(new FormImportTileset(this, file));
        }
    }

    private void menuItem_importRLE_Click(object sender, RoutedEventArgs e)
    {
        ShowModal(new FormPortBG(this, 0));
    }

    private void menuItem_importLZ77_Click(object sender, RoutedEventArgs e)
    {
        ShowModal(new FormPortBG(this, 1));
    }

    private void menuItem_importRoom_Click(object sender, RoutedEventArgs e)
    {
        string file = FileDialogs.OpenFile(this, "Import room", "MAGE room (*.mgr)|*.mgr|All files (*.*)|*.*");
        if (file != null)
        {
            ShowModal(new FormImportRoom(this, file));
        }
    }

    private void menuItem_importTilesetImage_Click(object sender, RoutedEventArgs e)
    {
        ShowModal(new FormImportRLEBG(this));
    }

    private void menuItem_importLZ77BGimage_Click(object sender, RoutedEventArgs e)
    {
        ShowModal(new FormImportLZ77BG(this));
    }

    private void menuItem_importEnding_Click(object sender, RoutedEventArgs e)
    {
        if (!FindOpenForm(typeof(FormImportEnding), false))
        {
            ShowForm(new FormImportEnding());
        }
    }

    private void menuItem_exportTileset_Click(object sender, RoutedEventArgs e)
    {
        ShowModal(new FormExportTileset(this));
    }

    private void menuItem_exportBG_Click(object sender, RoutedEventArgs e)
    {
        ShowModal(new FormPortBG(this, 2));
    }

    private void menuItem_exportRoom_Click(object sender, RoutedEventArgs e)
    {
        string file = FileDialogs.SaveFile(this, "Export room", "MAGE room (*.mgr)|*.mgr");
        if (file != null)
        {
            room.Export(file);
        }
    }

    private void menuItem_bulkExportScreens_Click(object sender, RoutedEventArgs e)
    {
        //Bulk room exporting
        //Get Filename
        string file = FileDialogs.SaveFile(this, "Export rooms", "MAGE room archive (*.zip)|*.zip");
        if (file == null) return;

        byte area = Room.AreaID;

        //Setup zip file
        // PORT-NOTE: the original used FileMode.CreateNew (fails when overwriting an existing file after the dialog confirmed it)
        using (var fileStream = new FileStream(file, FileMode.Create))
        using (var archive = new ZipArchive(fileStream, ZipArchiveMode.Create, true))
        {
            //Loop through rooms
            for (byte room = 0; room < Version.RoomsPerArea[area]; room++)
            {
                Room r = new Room(area, room);
                ByteStream roomStream = r.ExportToBytestream();
                string name = $"{areaNames[area]}_{Hex.ToString(room)}.mgr";

                //Adding to zip file
                var zipArchiveEntry = archive.CreateEntry(name, CompressionLevel.Fastest);
                using (var zipStream = zipArchiveEntry.Open())
                {
                    zipStream.Write(roomStream.Data, 0, roomStream.Length);
                }
            }
        }
    }

    private void menuItem_exportTilesetImage_Click(object sender, RoutedEventArgs e)
    {
        string file = FileDialogs.SaveFile(this, "Export tileset image", "PNG files (*.png)|*.png");
        if (file != null)
        {
            room.vram.Image.Save(file);
        }
    }

    private void menuItem_exportBG0image_Click(object sender, RoutedEventArgs e)
    {
        string file = FileDialogs.SaveFile(this, "Export BG0 image", "PNG files (*.png)|*.png");
        if (file != null)
        {
            room.backgrounds.BG0img.Save(file);
        }
    }

    private void menuItem_exportBG3image_Click(object sender, RoutedEventArgs e)
    {
        string file = FileDialogs.SaveFile(this, "Export BG3 image", "PNG files (*.png)|*.png");
        if (file != null)
        {
            room.backgrounds.BG3img.Save(file);
        }
    }

    private void menuItem_exportRoomImage_Click(object sender, RoutedEventArgs e)
    {
        string file = FileDialogs.SaveFile(this, "Export room image", "PNG files (*.png)|*.png");
        if (file != null)
        {
            roomView.BackgroundImage.Save(file);
        }
    }

    private void menuItem_exportCroppedRoomImage_Click(object sender, RoutedEventArgs e)
    {
        string file = FileDialogs.SaveFile(this, "Export cropped room image", "PNG files (*.png)|*.png");
        if (file != null)
        {
            Rectangle cropArea = new Rectangle(16 * 2, 16 * 2, (room.Width - 4) * 16, (room.Height - 4) * 16);
            using Bitmap roomBitmap = new Bitmap(roomView.BackgroundImage);
            roomBitmap.Clone(cropArea, roomView.BackgroundImage.PixelFormat).Save(file);
        }
    }

    private void menuItem_exportPixelRoomImage_Click(object sender, RoutedEventArgs e)
    {
        RoomPixelImageExportDialog dialog = new RoomPixelImageExportDialog();
        if (ShowModal(dialog) != DialogResult.OK) return;
        PixelImageColors colors = dialog.Colors;

        string file = FileDialogs.SaveFile(this, "Export pixel room image", "PNG files (*.png)|*.png");
        if (file != null)
        {
            using Bitmap image = new Bitmap(room.Width - 4, room.Height - 4);
            room.backgrounds.clipTypes.DrawCollisionPixel(image, colors, true);
            image.Save(file);
        }
    }

    private void menuItem_areaImage_Click(object sender, RoutedEventArgs e)
    {
        ShowModal(new AreaImageExportDialog(this, roomsPerArea, room.AreaID));
    }

    private void button_exportAreaPixel_Click(object sender, RoutedEventArgs e)
    {
        ShowModal(new AreaImageExportDialog(this, roomsPerArea, room.AreaID, true));
    }

    private void menuItem_LZ77comp_Click(object sender, RoutedEventArgs e)
    {
        CompressFile(true);
    }

    private void menuItem_LZ77decomp_Click(object sender, RoutedEventArgs e)
    {
        CompressFile(false);
    }

    private void menuItem_tileBuilder_Click(object sender, RoutedEventArgs e)
    {
        if (!FindOpenForm(typeof(FormTileBuilder), false))
        {
            ShowForm(new FormTileBuilder(this));
        }
    }

    private void menuItem_addItem_Click(object sender, RoutedEventArgs e)
    {
        FindOpenForm(typeof(FormAdd), true);

        int index = menuItem_add.Items.IndexOf(sender);
        ShowForm(new FormAdd(this, index));
    }

    private void menuItem_patches_Click(object sender, RoutedEventArgs e)
    {
        if (!FindOpenForm(typeof(FormPatches), false))
        {
            ShowForm(new FormPatches());
        }
    }

    private void menuItem_clearRom_Click(object sender, RoutedEventArgs e)
    {
        if (!RomClearer.IsSupported)
        {
            MessageBox.Show("Clearing is only supported for Zero Mission (U) and Fusion (U).",
                "Clear ROM", MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }

        RomClearer.Asset selection;
        FormClearRom dialog = new FormClearRom();
        if (dialog.ShowDialogSync(this) != DialogResult.OK) return;
        selection = dialog.Selection;
        if (dialog.CreateBackup) CreateBackup();

        // close all editors first, so none of them can write old data after clearing
        foreach (Avalonia.Controls.Window w in WindowManager.OpenWindows.ToList())
        {
            if (w != this) w.Close();
        }
        if (WindowManager.OpenWindows.Count(w => w != this) > 0)
        {
            MessageBox.Show("Close all other windows before clearing the ROM.", "Clear ROM", MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }

        RomClearer.Result result;
        try
        {
            result = RomClearer.Clear(selection);
        }
        catch (Exception ex)
        {
            MessageBox.Show("The ROM could not be cleared. Nothing was changed.\n\n" + ex.Message,
                "Clear ROM", MessageBoxButtons.OK, MessageBoxIcon.Error);
            return;
        }

        // reload everything that was read from the ROM
        DoorData.GetData();
        InitializePart1();
        ROM.MarkEdited();

        MessageBox.Show("The ROM was cleared. Save the ROM to keep the changes.\n\n" + RomClearer.Summarize(result),
            "Clear ROM", MessageBoxButtons.OK, MessageBoxIcon.Information);
    }

    // options (the "default view" items are real toggle items: Avalonia toggles them before the click handler runs)
    private void menuItem_defaultClipBreakable_Click(object sender, RoutedEventArgs e)
    {
        menuItem_defaultClipValues.IsChecked = false;
    }

    private void menuItem_defaultClipValues_Click(object sender, RoutedEventArgs e)
    {
        menuItem_defaultClipBreakable.IsChecked = false;
    }

    private void menuItem_tooltips_Click(object sender, RoutedEventArgs e)
    {
        HideTooltips(menuItem_tooltips.IsChecked);
    }

    private bool tooltipsHidden;

    public void HideTooltips(bool hide)
    {
        tooltipsHidden = hide;
        if (hide)
        {
            ResetRoomTip(false);
            ResetTileTip(false);
        }
    }

    private void themeToolStripMenuItem_Click(object sender, RoutedEventArgs e)
    {
        ShowModal(new FormOption("Preferences", PageLists.ApplicationOptionPages, "Appearance"));
    }

    private void menuItem_bookmarks_Click(object sender, RoutedEventArgs e)
    {
        if (!FindOpenForm(typeof(FormBookmarks), false))
        {
            ShowForm(new FormBookmarks());
        }
    }

    // help
    private void menuItem_viewHelp_Click(object sender, RoutedEventArgs e)
    {
        if (!FindOpenForm(typeof(HelpViewer), true))
        {
            ShowForm(new HelpViewer());
        }
    }

    private void menuItem_about_Click(object sender, RoutedEventArgs e)
    {
        if (!FindOpenForm(typeof(FormAbout), false))
        {
            ShowForm(new FormAbout());
        }
    }

    private void checkForUpdatesToolStripMenuItem_Click(object sender, RoutedEventArgs e)
    {
        _ = new UpdateChecker().CheckAsync(true);
    }

    // methods
    private void CompressFile(bool compress)
    {
        string input = FileDialogs.OpenFile(this, compress ? "File to compress" : "File to decompress", "All files (*.*)|*.*");
        if (input != null)
        {
            try
            {
                byte[] inputData = File.ReadAllBytes(input);

                string output = FileDialogs.SaveFile(this, "Save result", "All files (*.*)|*.*");
                if (output != null)
                {
                    ByteStream inputStream = new ByteStream(inputData);
                    ByteStream outputStream = new ByteStream();

                    if (compress)
                    {
                        Compress.CompLZ77(inputStream, inputData.Length, outputStream);
                    }
                    else
                    {
                        Compress.DecompLZ77(inputStream, outputStream);
                    }

                    outputStream.Export(output);
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show("Operation could not be completed.\n\n" + ex.Message,
                "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }
    }

    private void tweaksToolStripMenuItem_Click(object sender, RoutedEventArgs e)
    {
        ShowForm(new FormTweaks());
    }

    private void flipRoomToolStripMenuItem_Click(object sender, RoutedEventArgs e)
        => PerformAction(new FlipRoom(room, true, false));

    private void flipRoomVToolStripMenuItem_Click(object sender, RoutedEventArgs e)
        => PerformAction(new FlipRoom(room, false, true));

    private void programSettingsToolStripMenuItem_Click(object sender, RoutedEventArgs e)
    {
        ShowModal(new FormOption("Preferences", PageLists.ApplicationOptionPages, "Appearance"));
    }

    private void menuItem_projectSettings_Click(object sender, RoutedEventArgs e)
    {
        ShowModal(new FormOption("Project Settings", PageLists.ProjectOptionsPages, "Overview"));
    }

    #endregion

    #region tool strip

    private void toolStrip_undo_DropDownOpening(object sender, EventArgs e)
    {
        PopulateUndoRedoList((MenuFlyout)toolStrip_undo.Flyout, undoRedo.UndoStack, true);
    }

    private void toolStrip_redo_DropDownOpening(object sender, EventArgs e)
    {
        PopulateUndoRedoList((MenuFlyout)toolStrip_redo.Flyout, undoRedo.RedoStack, false);
    }

    private void toolStrip_add_Click(object sender, RoutedEventArgs e)
    {
        FindOpenForm(typeof(FormAdd), true);
        ShowForm(new FormAdd(this, 0));
    }

    #endregion
}

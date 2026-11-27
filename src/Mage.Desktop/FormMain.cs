// STUB (WP-Integration): replaced by WP-Main – keep the public members listed below, they are used by: FormEditScroll.cs, Program.cs, FormShortcuts.cs, FormEditDoor.cs, RoomView.cs, FormEditEnemy.cs, Dialogs/AreaImageExportDialog.cs, Tools/HelpViewer.cs, Tools/FormTestRoomFusion.cs, Tools/FormTileBuilder.cs, Tools/RoomViewSettings.cs, Tools/FormRoomOptions.cs, Tools/FormImportRoom.cs, Tools/FormAdd.cs, Tools/FormPortBG.cs, Tools/FormImportRLEBG.cs, Tools/FormTestRoom.cs, Tools/FormImportLZ77BG.cs, Tools/FormExportTileset.cs, Tools/FormImportTileset.cs, Editors/FormTileset.cs, Editors/FormSamus.cs, Editors/FormWeapon.cs, Editors/FormAnimation.cs, Editors/FormConnection.cs, Editors/FormOam.cs, Editors/FormSprite.cs, Editors/FormText.cs, Editors/FormSpriteset.cs, Editors/FormHeader.cs, Options/PagesApplication/PageAppearance.cs, Options/PagesApplication/PageRom.cs, Options/PagesApplication/PageDefaults.cs, Options/PagesApplication/PageRules.cs, Options/PagesProject/PageOverview.cs, Options/PagesProject/PageCompiling.cs, Editors/NewEditors/FormPaletteNew.cs, Editors/NewEditors/FormTileTableNew.cs, Editors/NewEditors/FormGraphicsNew.cs, Editors/NewEditors/FormMinimapNew.cs, Utility/BackupService.cs, Actions/RoomEditor/EditBlocks.cs, Utility/Test.cs, Utility/Draw.cs, Program.cs (now Core hooks: IRoomViewOptions/IRoomTestHost, AppState.RoomRuleValidator, BackupService.BackupRequested, AppState.VibecodedFeaturesChanged)
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Avalonia.Controls;
using mage.Actions;
using mage.Platform;
using mage.UI;

namespace mage;

/// <summary>
/// STUB (Window) for <c>mage/FormMain.cs</c>, owned by <b>WP-Main</b>. Only the members used from outside the class exist; bodies do nothing.
/// Main window. In the stub the window part (menu, status bar) is in FormMain.axaml / FormMain.axaml.cs; the members the other windows and the
/// Core hooks use are in this file (partial class). Implements the Core UI-hook interfaces <c>IRoomViewOptions</c> / <c>IRoomTestHost</c> and <c>Editor</c>.
/// See docs/UI-API.md.
/// </summary>
[Stub("WP-Main")]
public partial class FormMain : Window, Editor, IRoomTestHost
{
    public static FormMain Instance { get; private set; }   // set by the constructor, cleared when the window closes

    public Room Room { get; private set; }   // IRoomTestHost; the stub never loads a room

    public string filename { get; private set; }   // IRoomTestHost: path of the opened ROM

    public int EnemySet => 0;   // IRoomViewOptions

    public int SpritesetNum => 0;

    public bool ViewSprites => false;   // IRoomViewOptions

    public bool OutlineSprites => false;   // IRoomViewOptions

    public bool OutlineDoors => false;   // IRoomViewOptions

    public bool OutlineScrolls => false;   // IRoomViewOptions

    public bool OutlineScreens => false;   // IRoomViewOptions

    public bool OutlineEffect => false;

    public bool ViewCollision => false;   // IRoomViewOptions

    public bool ViewBreakable => false;   // IRoomViewOptions

    public bool ViewValues => false;   // IRoomViewOptions

    public ushort Clipdata { get; set; }   // clipdata value selected in the toolbar (used by FormShortcuts)

    public ushort Bg3Color;   // GBA colour of the room view background (Settings.bg3color)

    public EventHandler NewRomLoaded;   // raised after a ROM was opened

    public Avalonia.Media.FontFamily pfc { get; set; }   // original: PrivateFontCollection (zm_digits font); main.pfc.Families[0] becomes main.pfc

    public Avalonia.Media.FontFamily MonoFont(float size) => new Avalonia.Media.FontFamily("Cascadia Mono, Consolas, Menlo, DejaVu Sans Mono, monospace");   // original: Font MonoFont(float size); the size is applied by the caller (FontSize)

    public void OpenROM(string path)
    {
        try
        {
            byte[] file = File.ReadAllBytes(path);
            if (!ROM.CheckROM(file, out string result))
            {
                MessageBox.Show(result, "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
                return;
            }
            filename = path;
            ROM.Initialize(file);
            Version.LoadProject(filename);
        }
        catch (Exception e)
        {
            MessageBox.Show("Error loading file.\n\n" + e.GetType().ToString() + '\n' + e.Message, "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
            return;
        }
        ROM.ResetEditedLists();   // FormMain.InitializePart1 does this after opening
        Title = Path.GetFileName(filename) + " - MAGE";
        NewRomLoaded?.Invoke(this, EventArgs.Empty);
    }

    public void CreateBackup() { /* STUB: called on the UI thread by CoreHooks when BackupService.BackupRequested fires */ }

    public void UpdateVibecodedFeatures() { /* STUB: show/hide the vibecoded menu items (called by CoreHooks on AppState.VibecodedFeaturesChanged) */ }

    public void ReloadRoom(bool reset) { /* STUB */ }

    public void JumpToRoom(int a, int r) { /* STUB */ }

    public void LoadAddedRoom(int a) { /* STUB */ }

    public void PerformAction(RoomAction a) { /* STUB: original runs the action, pushes it on the undo stack and redraws */ }

    public void HideTooltips(bool hide) { /* STUB */ }

    public void PopulateEmulatorList() { /* STUB */ }

    public void PopulateThemeList(object sender, EventArgs e) { /* STUB */ }

    public void RoomRuleValidationSettingsChanged() { /* STUB */ }

    public void UpdateCompilationButton() { /* STUB */ }

    public void UpdateRoomNumbers() { /* STUB */ }

    public void UpdateUiAfterClear() { /* STUB */ }

    public void UpdateEditor() { ReloadRoom(false); }   // mage.Editor

    /// <summary>Calls <see cref="Editor.UpdateEditor"/> on every open window that implements it (original: Application.OpenForms).</summary>
    public static void UpdateEditors()
    {
        foreach (Avalonia.Controls.Window f in WindowManager.OpenWindows.ToList())
            if (f is Editor editor) editor.UpdateEditor();
    }

    /// <summary>Brings the open window of exactly type <paramref name="t"/> to the front (or closes it when <paramref name="close"/>); true if there was one.</summary>
    public static bool FindOpenForm(Type t, bool close)
    {
        foreach (Avalonia.Controls.Window w in WindowManager.OpenWindows.ToList())
        {
            if (w.GetType() != t) continue;
            if (close) w.Close(); else w.Activate();
            return true;
        }
        return false;
    }

    public static string LoadAssemblyResourceAsString(string resourceName) => mage.Properties.Resources.LoadAssemblyResourceAsString(resourceName);   // now in Core

    public Avalonia.Controls.MenuItem menuItem_defaultBG0 = CheckItem("BG0");   // original: ToolStripMenuItem (Checked -> IsChecked)

    public Avalonia.Controls.MenuItem menuItem_defaultBG1 = CheckItem("BG1");

    public Avalonia.Controls.MenuItem menuItem_defaultBG2 = CheckItem("BG2");

    public Avalonia.Controls.MenuItem menuItem_defaultBG3 = CheckItem("BG3");

    public Avalonia.Controls.MenuItem menuItem_defaultClipBreakable = CheckItem("Clip breakable");

    public Avalonia.Controls.MenuItem menuItem_defaultClipCollision = CheckItem("Clip collision");

    public Avalonia.Controls.MenuItem menuItem_defaultClipValues = CheckItem("Clip values");

    public Avalonia.Controls.MenuItem menuItem_defaultDoors = CheckItem("Doors");

    public Avalonia.Controls.MenuItem menuItem_defaultScreens = CheckItem("Screens");

    public Avalonia.Controls.MenuItem menuItem_defaultScrolls = CheckItem("Scrolls");

    public Avalonia.Controls.MenuItem menuItem_defaultSpriteOutlines = CheckItem("Sprite outlines");

    public Avalonia.Controls.MenuItem menuItem_defaultSprites = CheckItem("Sprites");

    public Avalonia.Controls.MenuItem menuItem_tooltips = CheckItem("Tooltips");

    private static Avalonia.Controls.MenuItem CheckItem(string header) => new Avalonia.Controls.MenuItem { Header = header, ToggleType = Avalonia.Controls.MenuItemToggleType.CheckBox };
}

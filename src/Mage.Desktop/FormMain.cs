using Avalonia.Controls;
using mage.Actions;
using mage.Actions.RoomEditor;
using mage.Bookmarks;
using mage.Data;
using mage.Platform;
using mage.UI;
using mage.Warnings;
using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using DRect = System.Drawing.Rectangle;

namespace mage;

/// <summary>
/// Main window (port of <c>mage/FormMain.cs</c>). This part holds the state and the members used by the other windows and the Core hooks
/// (<see cref="IRoomViewOptions"/>, <see cref="IRoomTestHost"/>, <c>AppState.RoomRuleValidator</c> ...). The window is split over
/// FormMain.axaml(.cs) (start-up, settings, ROM handling), FormMain.Menu.cs, FormMain.RoomLoad.cs and FormMain.Mouse.cs.
/// </summary>
public partial class FormMain : Window, Editor, IRoomTestHost
{
    #region properties
    public static FormMain Instance { get; private set; }
    public EventHandler NewRomLoaded;

    public Room Room
    {
        get { return room; }
        set { room = value; }
    }
    public int EnemySet { get { return enemySet; } }
    public int SpritesetNum { get { return room.spritesets[enemySet].number; } }

    private bool EditBGs { get { return menuItem_editBGs.Checked; } }
    private bool EditBG0 { get { return checkBox_editBG0.Checked; } }
    private bool EditBG1 { get { return checkBox_editBG1.Checked; } }
    private bool EditBG2 { get { return checkBox_editBG2.Checked; } }
    private bool EditCLP { get { return checkBox_editCLP.Checked; } }
    private bool FillMode { get { return EditBGs && toolStrip_fill.Checked; } }
    private bool DoorMode { get { return EditBGs && toolStrip_door.Checked; } }
    private bool StampMode { get { return EditBGs && toolStrip_stamp.Checked; } }
    private bool EditAnyBG
    {
        get
        {
            return (checkBox_editBG0.Checked || checkBox_editBG1.Checked
                || checkBox_editBG2.Checked || checkBox_editCLP.Checked);
        }
    }

    public bool ViewSprites { get { return toolStrip_viewSprites.Checked; } }
    public bool OutlineSprites { get { return toolStrip_outlineSprites.Checked; } }
    public bool OutlineDoors { get { return toolStrip_outlineDoors.Checked; } }
    public bool OutlineScrolls { get { return toolStrip_outlineScrolls.Checked; } }
    public bool OutlineEffect { get { return toolStrip_outlineEffect.Checked; } }
    public bool ViewCollision { get { return menuItem_viewClipCollision.Checked; } }
    public bool ViewBreakable { get { return menuItem_viewClipBreakable.Checked; } }
    public bool ViewValues { get { return menuItem_viewClipValues.Checked; } }
    public bool OutlineScreens { get { return menuItem_outlineScreens.Checked; } }
    public ushort Clipdata
    {
        get { return (ushort)Math.Max(0, comboBox_clipdata.SelectedIndex); }
        set { comboBox_clipdata.SelectedIndex = value; }
    }
    public ushort Bg3Color = 0;

    /// <summary>The "zm_digits" font (original: PrivateFontCollection; <c>main.pfc.Families[0]</c> becomes <c>main.pfc</c>). Embedded as an Avalonia resource
    /// (<c>Assets/Fonts/zm_digits.ttf</c>, the same file as the Core resource).</summary>
    public Avalonia.Media.FontFamily pfc { get; set; } = new Avalonia.Media.FontFamily("avares://MAGE/Assets/Fonts/zm_digits.ttf#ZM digits");
    public sRamZm TestRoomSettingsZM { get; set; } = null;
    public sRamMf TestRoomSettingsMF { get; set; } = null;

    #endregion

    #region fields

    // rom and file info
    public string filename { get; private set; }
    private string[] areaNames;
    private byte[] roomsPerArea;

    // related to current room
    private Room room;
    public RuleValidator roomRuleValidator;
    private bool skipEvents;
    private int enemySet;
    private RoomUndoRedo undoRedo;
    private int zoom;
    private bool contextMenuOpen
    {
        get => ctxtMenuOpen;
        set
        {
            ctxtMenuOpen = value;
            if (value == false) Sound.PlaySound("close.wav");
        }
    }
    private bool ctxtMenuOpen = false;

    // tile view cursor / selection (original: Drawables on the TileDisplay)
    private bool tileCursorVisible;
    private bool tileSelectionVisible;
    private DRect tileCursorRect;
    private DRect tileSelectionRect;
    private Point TileCursorIndex;

    // Temporary Bookmarks
    private List<BookmarkFolder> ZMGlobalBookmarks { get; set; }
    private List<BookmarkFolder> MFGlobalBookmarks { get; set; }

    #endregion

    /// <summary>Monospaced typeface for the clipdata list (original: "Input" if installed, else Consolas).
    /// The size is applied by the caller (<c>FontSize</c>).</summary>
    public Avalonia.Media.FontFamily MonoFont(float size)
        => new Avalonia.Media.FontFamily("Input Mono, Input, Cascadia Mono, Consolas, Menlo, DejaVu Sans Mono, monospace");

    /// <summary>Shows the menu entries of vibecoded features depending on <see cref="Program.VibecodedFeatures"/>.</summary>
    public void UpdateVibecodedFeatures()
    {
        menuItem_samusEditor.IsVisible = Program.VibecodedFeatures;
        menuItem_clearRom.IsVisible = Program.VibecodedFeatures;

        // stamps
        menuItem_stampEditor.IsVisible = menuItem_stamp.IsVisible = toolStrip_stamp.IsVisible = Program.VibecodedFeatures;
        if (!Program.VibecodedFeatures) SetStampMode(false);
    }

    public static string LoadAssemblyResourceAsString(string resourceName) => mage.Properties.Resources.LoadAssemblyResourceAsString(resourceName);   // now in Core

    /// <summary>Calls <see cref="Editor.UpdateEditor"/> on every open window that implements it (original: Application.OpenForms).</summary>
    public static void UpdateEditors()
    {
        foreach (Window f in WindowManager.OpenWindows.ToList())
        {
            if (f is Editor editor) editor.UpdateEditor();
        }
    }

    /// <summary>Brings the open window of exactly type <paramref name="t"/> to the front (or closes it when <paramref name="close"/>); true if there was one.</summary>
    public static bool FindOpenForm(Type t, bool close)
    {
        foreach (Window frm in WindowManager.OpenWindows.ToList())
        {
            if (frm.GetType() == t)
            {
                if (close) { frm.Close(); }
                else { frm.Activate(); }
                return true;
            }
        }
        return false;
    }

    /// <summary>Shows a non-modal window owned by the main window.</summary>
    private void ShowForm(Window form)
    {
        if (form is MageDialog { IsDisposed: true }) return;
        // No owner, like the WinForms original (form.Show()): an owned window always floats above its owner
        // (a child window on macOS), so the main window could never be brought in front of an editor.
        form.Show();
    }

    /// <summary>Shows a modal dialog and waits for it (WinForms <c>ShowDialog()</c>).</summary>
    private mage.Platform.DialogResult ShowModal(MageDialog dialog)
    {
        if (dialog.IsDisposed) return mage.Platform.DialogResult.None;
        return dialog.ShowDialogSync(this);
    }

    public void UpdateEditor()
    {
        ReloadRoom(false);
    }
}

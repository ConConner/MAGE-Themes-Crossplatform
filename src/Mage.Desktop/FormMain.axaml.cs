using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Platform.Storage;
using Avalonia.Threading;
using mage.Stamps;
using mage.Actions;
using mage.Bookmarks;
using mage.Compiling;
using mage.Data;
using mage.Options;
using mage.Platform;
using mage.Properties;
using mage.Theming;
using mage.Tweaks;
using mage.UI;
using mage.Updates;
using mage.Utility;
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.IO;
using System.Linq;
using System.Text.Json;
using DialogResult = mage.Platform.DialogResult;
using MessageBox = mage.Platform.MessageBox;

namespace mage;

// start-up, settings, recent files, ROM handling
public partial class FormMain
{
    public FormMain()
    {
        InitializeComponent();
        Instance = this;
        Closed += (_, _) => { if (Instance == this) Instance = null; };

        AppStartup.Initialize();   // idempotent; normally already done by App
        errorList.WarningIcon = Properties.Resources.error;

        InitializeSettings();
        DisplayRecentFiles();
        PopulateThemeList(null, null);
        PopulateEmulatorList();
        SetupHotKeys();
        SetupEvents();

        ThemeSwitcher.ThemeChanged += SwitchedTheme;
        Closed += (_, _) => ThemeSwitcher.ThemeChanged -= SwitchedTheme;

        // Enable experimental features
        seperator_flip.IsVisible = menuItem_flip_h.IsVisible = menuItem_flip_v.IsVisible = Program.ExperimentalFeaturesEnabled;
        UpdateVibecodedFeatures();

        // tile view
        UpdateTilesetZoom(0);

        roomTimer.Tick += roomTimer_Tick;
        tileTimer.Tick += tileTimer_Tick;
        if (menuItem_tooltips.IsChecked == true) HideTooltips(true);

        NativeMenuHelper.AttachNativeMenu(this, menuStrip);   // macOS: system menu bar
        Title = "MAGE X Themes";
    }

    /// <summary>The update check only runs in the real application (not in headless tests).</summary>
    protected override void OnOpened(EventArgs e)
    {
        base.OnOpened(e);
        if (Application.Current?.ApplicationLifetime is IClassicDesktopStyleApplicationLifetime)
            _ = new UpdateChecker().CheckAsync();
    }

    #region opening/closing

    private void DisplayRecentFiles()
    {
        var recent = Settings.Default.recentFiles;
        if (recent == null)
        {
            recent = new System.Collections.Specialized.StringCollection();
            Settings.Default.recentFiles = recent;
        }
        if (recent.Count == 0)
        {
            menuItem_recentFiles.IsEnabled = false;
        }
        else
        {
            var items = menuItem_recentFiles.Items;
            while (items.Count > 2) items.RemoveAt(2);
            menuItem_recentFiles.IsEnabled = true;

            foreach (string file in recent)
            {
                var recentItem = new MenuItem { Header = file.Replace("_", "__") };
                recentItem.Tag = file;
                recentItem.Click += recentItem_Click;
                items.Add(recentItem);
            }
        }
    }

    private void UpdateRecentFiles()
    {
        var recent = Settings.Default.recentFiles;
        int index = recent.IndexOf(filename);
        if (index != -1)
        {
            recent.RemoveAt(index);
        }
        else
        {
            if (recent.Count >= 10)
            {
                recent.RemoveAt(9);
            }
        }
        recent.Insert(0, filename);
        Settings.Default.Save();
        DisplayRecentFiles();
    }

    /// <summary>The window bound part of the settings (application wide settings are loaded by <see cref="AppStartup"/>).</summary>
    private void InitializeSettings()
    {
        menuItem_defaultBG0.IsChecked = Settings.Default.viewBG0;
        menuItem_defaultBG1.IsChecked = Settings.Default.viewBG1;
        menuItem_defaultBG2.IsChecked = Settings.Default.viewBG2;
        menuItem_defaultBG3.IsChecked = Settings.Default.viewBG3;
        menuItem_defaultClipCollision.IsChecked = Settings.Default.viewClipCollision;
        menuItem_defaultClipBreakable.IsChecked = Settings.Default.viewClipBreakable;
        menuItem_defaultClipValues.IsChecked = Settings.Default.viewClipValues;
        menuItem_defaultSprites.IsChecked = Settings.Default.viewSprites;
        menuItem_defaultSpriteOutlines.IsChecked = Settings.Default.viewSpriteOutlines;
        menuItem_defaultDoors.IsChecked = Settings.Default.viewDoors;
        menuItem_defaultScrolls.IsChecked = Settings.Default.viewScrolls;
        menuItem_defaultScreens.IsChecked = Settings.Default.viewScreenOutlines;
        menuItem_tooltips.IsChecked = Settings.Default.tooltips;

        zoom = Settings.Default.zoom;
        if (zoom == 0) { menuItem_zoom100.Checked = true; }
        else if (zoom == 1) { menuItem_zoom200.Checked = true; }
        else if (zoom == 2) { menuItem_zoom400.Checked = true; }
        else if (zoom == 3) { menuItem_zoom800.Checked = true; }
        roomView.UpdateZoom(zoom, false);
        UpdateRoomZoomControls();

        //Room Viewer Settings
        Bg3Color = Settings.Default.bg3color;

        //Loading Test Room settings
        try
        {
            string testRoomSettingsZM = Settings.Default.testRoomSRAM;
            if (!string.IsNullOrEmpty(testRoomSettingsZM))
                TestRoomSettingsZM = JsonSerializer.Deserialize<sRamZm>(testRoomSettingsZM);
        }
        catch { TestRoomSettingsZM = null; }
        if (TestRoomSettingsZM == null) TestRoomSettingsZM = new();

        try
        {
            string testRoomSettingsMF = Settings.Default.testRoomSramMF;
            if (!string.IsNullOrEmpty(testRoomSettingsMF))
                TestRoomSettingsMF = JsonSerializer.Deserialize<sRamMf>(testRoomSettingsMF);
        }
        catch { TestRoomSettingsMF = null; }
        if (TestRoomSettingsMF == null) TestRoomSettingsMF = new();

        // Bookmarks
        try { ZMGlobalBookmarks = BookmarkManager.DeserializeCollections(Settings.Default.ZMglobalBookmarks); }
        catch { ZMGlobalBookmarks = new(); }
        try { MFGlobalBookmarks = BookmarkManager.DeserializeCollections(Settings.Default.MFglobalBookmarks); }
        catch { MFGlobalBookmarks = new(); }
    }

    /// <summary>Writes all settings (original <c>SaveSettings</c>, called on closing). Also used by App when the process is asked to terminate.</summary>
    internal void SaveSettings()
    {
        Settings.Default.viewBG0 = menuItem_defaultBG0.IsChecked;
        Settings.Default.viewBG1 = menuItem_defaultBG1.IsChecked;
        Settings.Default.viewBG2 = menuItem_defaultBG2.IsChecked;
        Settings.Default.viewBG3 = menuItem_defaultBG3.IsChecked;
        Settings.Default.viewClipCollision = menuItem_defaultClipCollision.IsChecked;
        Settings.Default.viewClipBreakable = menuItem_defaultClipBreakable.IsChecked;
        Settings.Default.viewClipValues = menuItem_defaultClipValues.IsChecked;
        Settings.Default.viewSprites = menuItem_defaultSprites.IsChecked;
        Settings.Default.viewSpriteOutlines = menuItem_defaultSpriteOutlines.IsChecked;
        Settings.Default.viewDoors = menuItem_defaultDoors.IsChecked;
        Settings.Default.viewScrolls = menuItem_defaultScrolls.IsChecked;
        Settings.Default.viewScreenOutlines = menuItem_defaultScreens.IsChecked;
        Settings.Default.hexadecimal = Hex.ToHex;
        Settings.Default.tooltips = menuItem_tooltips.IsChecked;
        Settings.Default.zoom = zoom;
        Settings.Default.experimentalFeatures = Program.ExperimentalFeaturesEnabled;
        Settings.Default.legacyEditors = Program.LegacyEditors;
        Settings.Default.vibecodedFeatures = Program.VibecodedFeatures;

        //Config
        var configOptions = new JsonSerializerOptions()
        {
            Converters = {
                new ColorJsonConverter()
            }
        };
        Settings.Default.config = JsonSerializer.Serialize(Program.Config, configOptions);

        //Room Viewer Settings
        Settings.Default.bg3color = Bg3Color;

        //Saving themes
        ThemeSwitcher.SaveToSettings();

        //Saving TestROM save
        Settings.Default.testRoomSRAM = JsonSerializer.Serialize(TestRoomSettingsZM);
        Settings.Default.testRoomSramMF = JsonSerializer.Serialize(TestRoomSettingsMF);

        //Sound
        Settings.Default.soundPackPath = Sound.SoundPacksPath;
        Settings.Default.soundPackName = Sound.SoundPackName;

        //Music lists
        Settings.Default.musiclistsPath = MusicList.ListsPath;
        Settings.Default.musiclistName = MusicList.SelectedListName;

        //Bookmarks
        Settings.Default.ZMglobalBookmarks = BookmarkManager.SerializeCollections(ZMGlobalBookmarks);
        Settings.Default.MFglobalBookmarks = BookmarkManager.SerializeCollections(MFGlobalBookmarks);

        Settings.Default.Save();
    }

    private void LoadInternalBookmarks() => BookmarkManager.LoadInternalBookmarks();

    private void recentItem_Click(object sender, RoutedEventArgs e)
    {
        // PORT-NOTE: opening the ROM rebuilds the recent files list, which detaches the clicked item from the menu before Avalonia can
        // close it (the menu stayed open), so the menu is closed first.
        menuStrip.Close();
        if (!CheckUnsaved()) { return; }

        // open ROM
        var item = (MenuItem)sender;
        OpenROM((string)item.Tag);
    }

    protected override void OnClosing(WindowClosingEventArgs e)
    {
        base.OnClosing(e);
        if (!CheckUnsaved()) { e.Cancel = true; }
        SaveSettings();
    }

    public void PopulateEmulatorList()
    {
        var flyout = (MenuFlyout)statusStrip_emulator.Flyout;
        var items = flyout.Items;
        items.Clear();
        statusStrip_emulator.IsVisible = Program.Config.EmulatorPaths.Count > 1;
        if (Program.Config.SelectedEmulatorPath == "") statusStrip_emulatorText.Text = "No Emulator Selected";
        else statusStrip_emulatorText.Text = Path.GetFileNameWithoutExtension(Program.Config.SelectedEmulatorPath);

        foreach (string path in Program.Config.EmulatorPaths)
        {
            string name = Path.GetFileNameWithoutExtension(path);
            var i = new MenuItem { Header = name.Replace("_", "__") };
            i.Click += (o, e) =>
            {
                Program.Config.SelectedEmulatorPath = path;
                statusStrip_emulatorText.Text = name;
            };
            items.Add(i);
        }

        items.Add(new Separator());

        var editEmulatorPath = new MenuItem { Header = "Edit Emulators" };
        editEmulatorPath.Click += (o, e) => ShowModal(new FormOption("Preferences", PageLists.ApplicationOptionPages, "Tools"));
        items.Add(editEmulatorPath);
    }

    public void PopulateThemeList(object sender, EventArgs e)
    {
        var flyout = (MenuFlyout)statusStrip_theme.Flyout;
        var items = flyout.Items;
        items.Clear();
        statusStrip_themeText.Text = ThemeSwitcher.ProjectThemeName;

        foreach (string name in ThemeSwitcher.Themes.Keys)
        {
            var i = new MenuItem { Header = name.Replace("_", "__") };
            i.Click += (o, ev) => { ThemeSwitcher.ProjectThemeName = name; ThemeSwitcher.Persist(); };
            items.Add(i);
        }

        items.Add(new Separator());

        var editThemes = new MenuItem { Header = "Edit Themes" };
        editThemes.Click += themeToolStripMenuItem_Click;
        items.Add(editThemes);
    }

    private void SwitchedTheme(object sender, EventArgs e)
    {
        statusStrip_themeText.Text = ThemeSwitcher.ProjectThemeName;
    }

    public void UpdateCompilationButton()
    {
        bool visible = Version.ProjectConfig.EnableProjectCompilation && File.Exists(Version.ProjectConfig.CompilationScriptPath);
        btn_saveCompiled.IsVisible = visible;
    }

    #endregion

    #region ROM handling

    private void OpenDialog()
    {
        if (!CheckUnsaved()) { return; }

        string file = FileDialogs.OpenFile(this, "Open ROM", "GBA ROM files (*.gba)|*.gba");
        if (file != null) OpenROM(file);
    }

    public void OpenROM(string path)
    {
        try
        {
            byte[] file = File.ReadAllBytes(path);

            string result;
            if (!ROM.CheckROM(file, out result))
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
            MessageBox.Show("Error loading file.\n\n" + e.GetType().ToString() + '\n'
                + e.Message, "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
            return;
        }

        InitializePart1();
    }

    private void SaveROM()
    {
        // save edited room objects
        room.SaveObjects();

        // save all edited lists and compress backgrounds
        ROM.SaveROM(filename, true);
        if (!ProjectConfig.IsDefault(Version.ProjectConfig) || BookmarkManager.ProjectCollections.Count > 0 || BookmarkManager.ProjectCollections.Count > 0) Version.UpdateProject();
        if (StampManager.HasAnyStamps) Version.UpdateProject();
        bool newProject = Version.SaveProject(filename);
        StampManager.Edited = false;
        if (newProject)
        {
            string message = "Project saved to " + Path.ChangeExtension(filename, ".proj");
            message += "\n\nDo not modify or erase this file. It is necessary for tracking added data. MAGE may no longer work if it is missing.";
            MessageBox.Show(message, "New Project", MessageBoxButtons.OK, MessageBoxIcon.Information);
        }

        // rewrite file name
        this.Title = Path.GetFileName(filename) + " - MAGE X Themes";

        Sound.PlaySound("save.wav");
    }

    /// <summary>Test hook: windows of tests that edit the ROM directly (without opening it through the window) close without the
    /// "Do you want to save changes?" prompt.</summary>
    public bool SkipUnsavedChangesPrompt { get; set; }

    private bool CheckUnsaved()
    {
        if (SkipUnsavedChangesPrompt) return true;
        if (ROM.Stream != null && room != null)
        {
            if (room.IsEdited() || ROM.IsEdited() || StampManager.Edited)
            {
                var result = MessageBox.Show("Do you want to save changes to the ROM?",
                    "Unsaved Changes", MessageBoxButtons.YesNoCancel);
                if (result == DialogResult.Cancel) { return false; }
                if (result == DialogResult.Yes) { SaveROM(); }
            }
        }
        return true;
    }

    private void InitializePart1()
    {
        // disable controls
        EnableControls(false);

        // close open forms
        foreach (Window w in WindowManager.OpenWindows.ToList())
        {
            if (w != this) w.Close();
        }

        // initialize edited lists
        room = null;
        ROM.ResetEditedLists();

        // viewing options
        menuItem_viewAnimPal.Checked = ROM.useAnimPalette = true;
        menuItem_motherShipHatches.Checked = ROM.useMotherShipHatches = false;
        menuItem_motherShipHatches.IsVisible = menuItem_motherShipHatches.IsEnabled = !Version.IsMF;

        // get area names and rooms per area
        areaNames = Version.AreaNames;
        roomsPerArea = Version.RoomsPerArea;
        skipEvents = true;
        comboBox_area.Items.Clear();
        foreach (string name in areaNames) comboBox_area.Items.Add(name);
        skipEvents = false;

        // load internal bookmarks
        LoadInternalBookmarks();
        BookmarkManager.GlobalCollections = Version.IsMF ? MFGlobalBookmarks : ZMGlobalBookmarks;

        // show file name
        this.Title = Path.GetFileName(filename) + " - MAGE X Themes";

        // update recent files
        UpdateRecentFiles();

        // load first room by default
        if (comboBox_area.SelectedIndex != 0)
        {
            comboBox_area.SelectedIndex = 0;
        }
        else { LoadRoom(0, 0, true); }

        groupBox_location.Enabled = true;

        if (Version.ProjectConfig.BackupsCreatePeriodically)
        {
            Version.BackupService = BackupService.FromMinutes(Version.ProjectConfig.BackupsAutoCreationInterval);
            Version.BackupService.Start();
        }
        else Version.BackupService = null;
    }

    private void InitializePart2()
    {
        // room view
        roomView.Main = this;
        roomTimer.Stop();
        tileTimer.Stop();

        // load clipdata list
        comboBox_clipdata.FontFamily = MonoFont(8f);      // Monospaced typeface looks better for this list - alexman25
        comboBox_clipdata.FontSize = 11;
        string[] clipdata = Version.Clipdata;
        char[] sep = new char[] { ' ' };
        skipEvents = true;
        comboBox_clipdata.Items.Clear();
        for (int i = 0; i < clipdata.Length; i++)
        {
            string line = Hex.ToString(i) + " ";
            string[] sides = clipdata[i].Split(sep, 2);
            if (sides.Length > 1) { line += sides[1]; }
            comboBox_clipdata.Items.Add(line);
        }
        comboBox_clipdata.SelectedIndex = 0;
        skipEvents = false;

        UpdateDoorToolbar();

        // enable controls
        EnableControls(true);
        UpdateCompilationButton();
        menuItem_editBGs.Checked = toolStrip_editBGs.Checked = true;
        menuItem_editObjects.Checked = toolStrip_editObjects.Checked = false;

        NewRomLoaded?.Invoke(this, null);
        Sound.PlaySound("load.wav");
    }

    private void EnableControls(bool val)
    {
        menuItem_saveROM.IsEnabled = val;
        menuItem_saveROMas.IsEnabled = val;
        menuItem_createBackup.IsEnabled = val;
        menuStrip_edit.IsEnabled = val;
        menuStrip_view.IsEnabled = val;
        menuStrip_options.IsEnabled = val;
        menuStrip_editors.IsEnabled = val;
        menuStrip_tools.IsEnabled = val;

        foreach (Control item in toolStrip.Children)
        {
            if (item is Button) item.IsEnabled = true;
        }
        toolStrip_open.IsEnabled = true;

        label_spriteset.IsEnabled = val;
        comboBox_spriteset.IsEnabled = val;
        groupBox_viewBG.Enabled = val;
        groupBox_editBG.Enabled = val;
        groupBox_tileset.Enabled = val;
        groupBox_room.Enabled = val;
        menuItem_projectSettings.IsEnabled = val;
        menuItem_defaultView.IsEnabled = val;
        menuItem_tooltips.IsEnabled = val;
        menuItem_bookmarks.IsEnabled = val;

        // handle each status strip item seperately
        statusLabel_clip.IsEnabled = val;
        statusLabel_coor.IsEnabled = val;
        lbl_spring.IsEnabled = val;
        statusLabel_sel.IsEnabled = val;
    }

    private void FormMain_DragOver(object sender, DragEventArgs e)
    {
        var files = e.DataTransfer.TryGetFiles();
        e.DragEffects = files != null && files.Length == 1 ? DragDropEffects.Copy : DragDropEffects.None;
    }

    private void FormMain_DragDrop(object sender, DragEventArgs e)
    {
        var files = e.DataTransfer.TryGetFiles()?.ToList();
        if (files == null || files.Count != 1) return;
        string path = files[0].TryGetLocalPath();
        if (path == null) return;
        OpenDroppedFile(path);
    }

    /// <summary>Body of the original <c>FormMain_DragDrop</c> (also used by tests).</summary>
    public void OpenDroppedFile(string path)
    {
        bool romLoaded = ROM.Stream != null;

        switch (Path.GetExtension(path).ToLowerInvariant())   // PORT-NOTE: case-insensitive (photo.PNG), the original compared the extension as is
        {
            case ".mgt":
                if (!romLoaded) break;
                ShowModal(new FormImportTileset(this, path));
                break;

            case ".rlebg":
                if (!romLoaded) break;
                ShowModal(new FormPortBG(this, 0, path));
                break;

            case ".lzbg":
                if (!romLoaded) break;
                ShowModal(new FormPortBG(this, 1, path));
                break;

            case ".mgr":
                if (!romLoaded) break;
                ShowModal(new FormImportRoom(this, path));
                break;

            // All supported image formats: *.png;*.bmp;*.gif;*.jpeg;*.jpg;*.tif;*.tiff
            case ".png":
            case ".bmp":
            case ".gif":
            case ".jpeg":
            case ".jpg":
            case ".tif":
            case ".tiff":
                if (!romLoaded) break;
                ShowModal(new FormImportRLEBG(this, path));
                break;

            default:
                // Open rom
                if (!CheckUnsaved()) { return; }
                OpenROM(path);
                break;
        }
    }

    #endregion

    #region key bindings and event wiring that XAML cannot express

    /// <summary>Shortcuts of the original menu (WinForms <c>ShortcutKeys</c>): shown in the menu and active window wide.</summary>
    private void SetupHotKeys()
    {
        void Key(MenuItem item, string gesture)
        {
            KeyGesture g = HotKeys.Parse(gesture);
            item.InputGesture = g;
            this.BindHotKey(g, () =>
            {
                if (item.IsEnabled && item.IsEffectivelyEnabled) item.RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
            });
        }

        Key(menuItem_openROM, "Ctrl+O");
        Key(menuItem_saveROM, "Ctrl+S");
        Key(menuItem_saveROMas, "Ctrl+Shift+S");
        Key(btn_saveCompiled, "Ctrl+Shift+C");
        Key(menuItem_createBackup, "Ctrl+B");
        Key(menuItem_undo, "Ctrl+Z");
        Key(menuItem_redo, "Ctrl+Y");
        Key(menuItem_editBG0, "Alt+D1");
        Key(menuItem_editBG1, "Alt+D2");
        Key(menuItem_editBG2, "Alt+D3");
        Key(menuItem_editCLP, "Alt+D4");
        Key(menuItem_viewBG0, "Ctrl+D1");
        Key(menuItem_viewBG1, "Ctrl+D2");
        Key(menuItem_viewBG2, "Ctrl+D3");
        Key(menuItem_viewBG3, "Ctrl+D4");
        Key(menuItem_viewClipCollision, "Ctrl+D5");
        Key(menuItem_viewClipBreakable, "Ctrl+D6");
        Key(menuItem_viewClipValues, "Ctrl+D7");
        Key(menuItem_viewSprites, "F1");
        Key(menuItem_outlineSprites, "F2");
        Key(menuItem_outlineDoors, "F3");
        Key(menuItem_outlineScrolls, "F4");
        Key(menuItem_outlineScreens, "F5");
        Key(menuItem_viewAnimPal, "F6");
        Key(menuItem_motherShipHatches, "F7");
        Key(menuItem_zoom100, "Ctrl+D0");
        Key(menuItem_zoomIn, "Ctrl+Oemplus");
        Key(menuItem_zoomOut, "Ctrl+OemMinus");
        // keypad variants of the zoom keys
        this.BindHotKey(new KeyGesture(Avalonia.Input.Key.Add, HotKeys.Primary), () => menuItem_zoomIn.RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent)));
        this.BindHotKey(new KeyGesture(Avalonia.Input.Key.Subtract, HotKeys.Primary), () => menuItem_zoomOut.RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent)));
    }

    private void SetupEvents()
    {
        roomView.Scrolled += roomView_Scrolled;
        InitDoorToolbar();
        InitStampPanel();
        roomView.RoomMouseDown += roomView_MouseDown;
        roomView.RoomMouseMove += roomView_MouseMove;
        roomView.RoomMouseUp += roomView_MouseUp;
        roomView.RoomMouseLeave += roomView_MouseLeave;
        roomView.RoomDoubleClick += roomView_DoubleClick;

        tileView.PixelPointerPressed += tileView_PixelPointerPressed;
        tileView.PixelPointerMoved += tileView_PixelPointerMoved;
        tileView.PixelPointerReleased += tileView_PixelPointerReleased;
        tileView.PixelPointerExited += (_, _) => tileView_MouseLeave();
        tileView.PixelPointerWheelChanged += tileView_Scrolled;

        AddHandler(KeyDownEvent, FormMain_KeyDown, RoutingStrategies.Tunnel);
        AddHandler(DragDrop.DragOverEvent, FormMain_DragOver);
        AddHandler(DragDrop.DropEvent, FormMain_DragDrop);
    }

    #endregion
}

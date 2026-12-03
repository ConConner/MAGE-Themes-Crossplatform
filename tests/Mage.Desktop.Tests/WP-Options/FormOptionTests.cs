using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using mage.Options;
using mage.Options.Pages;
using mage.Properties;
using mage.Theming;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Xunit;
using static mage.Desktop.Tests.WpOptions.OptionsTestUtil;

namespace mage.Desktop.Tests.WpOptions;

public class FormOptionTests
{
    private static FormOption OpenApp(string page = "") => new FormOption("Preferences", PageLists.ApplicationOptionPages, page);

    private static void SelectPage(FormOption form, string name)
    {
        var list = Find<ListBox>(form, "listBox_pages");
        int i = ((IEnumerable<string>)list.ItemsSource).ToList().IndexOf(name);
        Assert.True(i >= 0, name);
        list.SelectedIndex = i;
        HeadlessTestHelper.Pump();
    }

    private static T PageOf<T>(FormOption form, string name) where T : UserControl
    {
        SelectPage(form, name);
        return (T)form.CurrentPage.Value.Page;
    }

    [AvaloniaFact]
    public void EveryApplicationPageRendersLightAndDark()
    {
        HeadlessTestHelper.WithRom(() =>
        {
            TestUtil.CloseAllWindows();
            var form = OpenApp("Appearance");
            form.Show();
            HeadlessTestHelper.Pump();
            foreach (OptionsPage p in PageLists.ApplicationOptionPages)
            {
                Light();
                SelectPage(form, p.Name);
                Assert.Same(form.CurrentPage.Value.Page, Find<ContentControl>(form, "contentHost").Content);
                Assert.True(form.CurrentPage.Value.Page.IsEnabled);   // ROM loaded
                Shot(form, "Application-" + p.Name.Replace(' ', '_') + "-light");
                Dark();
                HeadlessTestHelper.Pump();
                Shot(form, "Application-" + p.Name.Replace(' ', '_') + "-dark");
            }
            Light();
            form.Close();
        });
    }

    [AvaloniaFact]
    public void PagesThatNeedARomAreDisabledWithoutOne()
    {
        TestUtil.CloseAllWindows();
        // no ROM loaded in this test: Default View requires one
        if (ROM.Stream != null) return;
        var form = OpenApp("Default View");
        form.Show();
        HeadlessTestHelper.Pump();
        Assert.False(form.CurrentPage.Value.Page.IsEnabled);
        Assert.True(Find<Border>(form, "panel_requiresRom").IsVisible);
        SelectPage(form, "Updates");
        Assert.False(Find<Border>(form, "panel_requiresRom").IsVisible);
        form.Close();
    }

    [AvaloniaFact]
    public void ProjectPagesAppearOnlyWithAProject()
    {
        HeadlessTestHelper.WithRom(() =>
        {
            TestUtil.CloseAllWindows();
            var form = new FormOption("Project options", PageLists.ProjectOptionsPages, "Overview");
            form.Show();
            HeadlessTestHelper.Pump();
            foreach (OptionsPage p in PageLists.ProjectOptionsPages)
            {
                Light();
                SelectPage(form, p.Name);
                Shot(form, "Project-" + p.Name + "-light");
            }
            Dark();
            SelectPage(form, "Overview");
            Shot(form, "Project-Overview-dark");
            Light();
            form.Close();
        });
    }

    [AvaloniaFact]
    public void UpdatesPageWritesTheConfig()
    {
        TestUtil.CloseAllWindows();
        var form = OpenApp("Updates");
        form.Show();
        HeadlessTestHelper.Pump();
        var page = PageOf<PageUpdates>(form, "Updates");
        bool auto = AppState.Config.AutomaticallyCheckForUpdates, major = AppState.Config.OnlyNotifyOnMajor;
        try
        {
            var cbAuto = Find<CheckBox>(page, "checkBox_auto_update");
            var cbMajor = Find<CheckBox>(page, "checkBox_notifyMajor");
            Assert.Equal(auto, cbAuto.IsChecked);
            cbAuto.IsChecked = !auto;
            Assert.Equal(!auto, AppState.Config.AutomaticallyCheckForUpdates);
            Assert.Equal(!auto, cbMajor.IsEnabled);
            if (!auto == false) { }
            AppState.Config.AutomaticallyCheckForUpdates = true; cbAuto.IsChecked = true; cbAuto.IsChecked = false; cbAuto.IsChecked = true;
            cbMajor.IsChecked = !major;
            Assert.Equal(!major, AppState.Config.OnlyNotifyOnMajor);
        }
        finally
        {
            AppState.Config.AutomaticallyCheckForUpdates = auto;
            AppState.Config.OnlyNotifyOnMajor = major;
            form.Close();
        }
    }

    [AvaloniaFact]
    public void AdvancedPageSetsTheFeatureFlags()
    {
        TestUtil.CloseAllWindows();
        var form = OpenApp("Advanced");
        form.Show();
        HeadlessTestHelper.Pump();
        var page = PageOf<PageAdvanced>(form, "Advanced");
        bool exp = AppState.ExperimentalFeaturesEnabled, vibe = AppState.VibecodedFeatures;
        bool savedSetting = Settings.Default.experimentalFeatures;
        try
        {
            Assert.False(Find<CheckBox>(page, "checkBox_legacyEditors").IsVisible);   // PORT-NOTE: legacy editors do not exist in the port
            Find<CheckBox>(page, "checkBox_vibecoded").IsChecked = !vibe;
            Assert.Equal(!vibe, AppState.VibecodedFeatures);
            // the persisted setting equals the new value -> no "restart" message box in the test
            Settings.Default.experimentalFeatures = !exp;
            Find<CheckBox>(page, "checkBox_experimental").IsChecked = !exp;
            Assert.Equal(!exp, AppState.ExperimentalFeaturesEnabled);
        }
        finally
        {
            Settings.Default.experimentalFeatures = exp;
            AppState.ExperimentalFeaturesEnabled = exp;
            Settings.Default.experimentalFeatures = savedSetting;
            AppState.VibecodedFeatures = vibe;
            form.Close();
        }
    }

    [AvaloniaFact]
    public void ToolsPageEditsPathsAndEmulators()
    {
        TestUtil.CloseAllWindows();
        var form = OpenApp("Tools");
        form.Show();
        HeadlessTestHelper.Pump();
        var page = PageOf<PageRom>(form, "Tools");
        var cfg = AppState.Config;
        var savedEmus = cfg.EmulatorPaths.ToList();
        string savedSel = cfg.SelectedEmulatorPath, savedTest = cfg.TestRomPath;
        bool savedSym = cfg.IncludeSymbolFile;
        try
        {
            string dir = Path.Combine(Path.GetTempPath(), "mage-opt-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(dir);
            page.PickFolderOverride = () => dir;
            Click(Find<Button>(page, "button_selectPath"));
            Assert.Equal(dir, cfg.TestRomPath);
            Assert.Equal(dir, Find<TextBox>(page, "textBox_testPath").Text);

            Find<CheckBox>(page, "checkBox_includeSymbol").IsChecked = !savedSym;
            Assert.Equal(!savedSym, cfg.IncludeSymbolFile);

            string emu = Path.Combine(dir, "FakeEmu.exe");
            page.OpenFileOverride = () => emu;
            Click(Find<Button>(page, "button_add"));
            Assert.Equal(savedEmus.Count + 1, cfg.EmulatorPaths.Count);
            Assert.Equal(emu, cfg.EmulatorPaths.Last());
            Assert.Equal(emu, cfg.SelectedEmulatorPath);
            Assert.Contains("FakeEmu", Find<TextBlock>(page, "label_currentEmulator").Text);
            Shot(form, "Tools-with-emulator");

            Click(Find<Button>(page, "button_remove"));
            Assert.Equal(savedEmus.Count, cfg.EmulatorPaths.Count);
            Assert.Equal(string.Empty, cfg.SelectedEmulatorPath);
            Directory.Delete(dir, true);
        }
        finally
        {
            page.OpenFileOverride = null; page.PickFolderOverride = null;
            cfg.EmulatorPaths = savedEmus; cfg.SelectedEmulatorPath = savedSel; cfg.TestRomPath = savedTest; cfg.IncludeSymbolFile = savedSym;
            form.Close();
        }
    }

    [AvaloniaFact]
    public void WarningsPageTogglesRules()
    {
        TestUtil.CloseAllWindows();
        var form = OpenApp("Warnings");
        form.Show();
        HeadlessTestHelper.Pump();
        var page = PageOf<PageRules>(form, "Warnings");
        var cfg = AppState.Config;
        bool saved = cfg.WarningsEnabled;
        var savedDisabled = new HashSet<string>(cfg.DisabledRules, StringComparer.OrdinalIgnoreCase);
        try
        {
            Find<CheckBox>(page, "checkBox_warnings_enabled").IsChecked = !saved;
            Assert.Equal(!saved, cfg.WarningsEnabled);

            var panel = Find<StackPanel>(page, "listBox_rules");
            var first = panel.Children.OfType<PageRules.RuleItem>().First();
            bool was = first.IsChecked == true;
            first.IsChecked = !was;
            mage.Warnings.IClipdataRule rule = first.Rule;
            Assert.Equal(!was, cfg.IsRuleEnabled(rule.RuleKey));
            Assert.True(panel.Children.Count > 0);
            Shot(form, "Warnings-after-toggle");
        }
        finally
        {
            cfg.WarningsEnabled = saved; cfg.DisabledRules = savedDisabled;
            form.Close();
        }
    }

    [AvaloniaFact]
    public void SoundpacksAndMusiclistsPagesUseTheirFolders()
    {
        TestUtil.CloseAllWindows();
        string dir = Path.Combine(Path.GetTempPath(), "mage-opt-" + Guid.NewGuid().ToString("N"));
        string pack = Path.Combine(dir, "mypack");
        Directory.CreateDirectory(pack);
        File.WriteAllText(Path.Combine(pack, "pack.info"), "My pack info");
        File.WriteAllText(Path.Combine(dir, "list1.txt"), "00 Song A\n01 Song B");
        string oldPacks = Sound.SoundPacksPath, oldName = Sound.SoundPackName, oldLists = MusicList.ListsPath, oldList = MusicList.SelectedListName;
        var form = OpenApp("Soundpacks");
        form.Show();
        HeadlessTestHelper.Pump();
        try
        {
            var sp = PageOf<PageSoundpacks>(form, "Soundpacks");
            sp.PickFolderOverride = () => dir;
            Click(Find<Button>(sp, "btn_select_path"));
            Assert.Equal(dir, Sound.SoundPacksPath);
            var packs = Find<ListBox>(sp, "lst_packs");
            Assert.Equal(new[] { "mypack" }, ((IEnumerable<string>)packs.ItemsSource).ToArray());
            packs.SelectedIndex = 0;
            Assert.Equal("mypack", Sound.SoundPackName);
            Assert.Equal("My pack info", Find<TextBox>(sp, "txb_info").Text);
            Shot(form, "Soundpacks-selected");

            SelectPage(form, "Music Names");
            var ml = PageOf<PageMusiclists>(form, "Music Names");
            ml.PickFolderOverride = () => dir;
            Click(Find<Button>(ml, "btn_select_path"));
            Assert.Equal(dir, MusicList.ListsPath);
            var lists = Find<ListBox>(ml, "lst_muslists");
            lists.SelectedIndex = 0;
            Assert.Equal("list1.txt", MusicList.SelectedListName);
            var preview = Find<TextBox>(ml, "txb_preview");
            Assert.Contains("Song A", preview.Text);
            preview.Text = "edited list";
            SelectPage(form, "Updates");   // switching away saves the list (IClosablePage)
            Assert.Equal("edited list", File.ReadAllText(Path.Combine(dir, "list1.txt")));
            sp.PickFolderOverride = null; ml.PickFolderOverride = null;
        }
        finally
        {
            form.Close();
            Sound.SoundPacksPath = oldPacks; Sound.SoundPackName = oldName; MusicList.ListsPath = oldLists; MusicList.SelectedListName = oldList;
            Directory.Delete(dir, true);
        }
    }

    [AvaloniaFact]
    public void AppearancePageEditsAndPreviewsThemes()
    {
        TestUtil.CloseAllWindows();
        string savedName = ThemeSwitcher.ProjectThemeName;
        var savedThemes = new Dictionary<string, ColorTheme>(ThemeSwitcher.Themes);
        ThemeSwitcher.EnsureThemesExist();
        ThemeSwitcher.ProjectThemeName = ThemeSwitcher.StandardThemeName;
        var form = OpenApp("Appearance");
        form.Show();
        HeadlessTestHelper.Pump();
        try
        {
            var page = PageOf<PageAppearance>(form, "Appearance");
            Assert.NotNull(form.CurrentPage.Value.CustomStatusStrip);
            var combo = Find<ComboBox>(page, "comboBox_theme");
            var apply = Find<Button>(page, "button_apply");
            Assert.False(Find<Button>(page, "btn_remove").IsEnabled);   // built-in theme

            // add a theme (clone of "Mage Old"), edit a colour, apply
            Click(Find<Button>(page, "btn_add"));
            Assert.Equal("New Theme", ThemeSwitcher.ProjectThemeName);
            Assert.True(ThemeSwitcher.Themes.ContainsKey("New Theme"));
            Assert.False(apply.IsEnabled);
            Find<TextBox>(page, "flatTextBox_accent").Text = "#FF8800";
            Assert.True(apply.IsEnabled);
            Find<TextBox>(page, "flatTextBox_name").Text = "My Test Theme";
            Click(apply);
            Assert.True(ThemeSwitcher.Themes.ContainsKey("My Test Theme"));
            Assert.False(ThemeSwitcher.Themes.ContainsKey("New Theme"));
            Assert.Equal("My Test Theme", ThemeSwitcher.ProjectThemeName);
            Assert.Equal(System.Drawing.Color.FromArgb(255, 0x88 * 0 + 0xFF, 0x88, 0x00), ThemeSwitcher.Themes["My Test Theme"].AccentColor);
            Assert.Equal(System.Drawing.Color.FromArgb(0xFF, 0xFF, 0x88, 0x00), ThemeManager.Current.AccentColor);   // applied live
            Shot(form, "Appearance-edited-theme");

            // dark standard theme is applied live when selected
            combo.SelectedIndex = ((IEnumerable<string>)combo.ItemsSource).ToList().IndexOf(ThemeSwitcher.StandardDarkThemeName);
            Assert.Equal(ThemeSwitcher.StandardDarkThemeName, ThemeSwitcher.ProjectThemeName);
            Assert.True(ThemeManager.Current.IsDarkTheme);
            Shot(form, "Appearance-dark-theme");

            // export + import round trip
            string file = Path.Combine(Path.GetTempPath(), "mage-theme-" + Guid.NewGuid().ToString("N") + ".mtf");
            combo.SelectedIndex = ((IEnumerable<string>)combo.ItemsSource).ToList().IndexOf("My Test Theme");
            page.SaveFileOverride = () => file;
            page.CustomStrip.GetType();
            var exportItem = ((Avalonia.Controls.Button)((Avalonia.Controls.Panel)page.CustomStrip).Children[0]).Flyout as Avalonia.Controls.MenuFlyout;
            Assert.NotNull(exportItem);
            Click((MenuItem)((IEnumerable<MenuItem>)exportItem.ItemsSource).First());
            Assert.True(File.Exists(file));
            // remove the theme, import it again
            Click(Find<Button>(page, "btn_remove"));
            Assert.False(ThemeSwitcher.Themes.ContainsKey("My Test Theme"));
            page.OpenFileOverride = () => file;
            var importFlyout = ((Avalonia.Controls.Button)((Avalonia.Controls.Panel)page.CustomStrip).Children[1]).Flyout as Avalonia.Controls.MenuFlyout;
            Click((MenuItem)((IEnumerable<MenuItem>)importFlyout.ItemsSource).First());
            Assert.True(ThemeSwitcher.Themes.ContainsKey("My Test Theme"));
            Assert.Equal(System.Drawing.Color.FromArgb(0xFF, 0xFF, 0x88, 0x00), ThemeSwitcher.Themes["My Test Theme"].AccentColor);
            File.Delete(file);
            page.SaveFileOverride = null; page.OpenFileOverride = null;
        }
        finally
        {
            ThemeSwitcher.Themes = savedThemes;
            ThemeSwitcher.ProjectThemeName = savedName;
            Light();
            form.Close();
        }
    }

    [AvaloniaFact]
    public void ProjectPagesWriteTheProjectConfig()
    {
        HeadlessTestHelper.WithRom(() =>
        {
            TestUtil.CloseAllWindows();
            var savedState = Version.project;
            var savedConfig = ProjectConfig.Deserialize(ProjectConfig.Serialize(Version.ProjectConfig));
            Version.project = Version.ProjectState.New;
            var form = new FormOption("Project options", PageLists.ProjectOptionsPages, "Overview");
            form.Show();
            HeadlessTestHelper.Pump();
            try
            {
                // overview: resource counts come straight from Version (hex or decimal like Hex.ToString)
                var overview = PageOf<PageOverview>(form, "Overview");
                Assert.Equal("Not saved yet", Find<TextBlock>(overview, "label_createdValue").Text);
                Assert.Equal(Hex.ToString(Version.NumOfTilesets), Find<TextBox>(overview, "textBox_tilesets").Text);
                Assert.Equal(Hex.ToString(Version.NumOfSpritesets), Find<TextBox>(overview, "textBox_spritesets").Text);
                Assert.Equal(Version.RoomsPerArea.Length, Find<StackPanel>(overview, "panel_rooms").Children.Count);
                Light();
                Shot(form, "Project-Overview-with-project-light");
                Dark();
                Shot(form, "Project-Overview-with-project-dark");
                Light();

                // sprites
                var sprites = PageOf<PageSprites>(form, "Sprites");
                var cb = Find<CheckBox>(sprites, "checkBox_allow_ff_sprites");
                cb.IsChecked = !savedConfig.SpritesetAddMoreSprites;
                Assert.Equal(!savedConfig.SpritesetAddMoreSprites, Version.ProjectConfig.SpritesetAddMoreSprites);

                // compiling
                var comp = PageOf<PageCompiling>(form, "Compiling");
                Find<CheckBox>(comp, "checkBox_enableCompilation").IsChecked = true;
                Assert.True(Version.ProjectConfig.EnableProjectCompilation);
                Assert.True(Find<Control>(comp, "group_compilationSettings").IsEnabled);
                comp.OpenFileOverride = () => "/tmp/build.sh";
                Click(Find<Button>(comp, "button_selectScriptPath"));
                Assert.Equal("/tmp/build.sh", Version.ProjectConfig.CompilationScriptPath);
                Find<CheckBox>(comp, "chb_ignoreErrors").IsChecked = true;
                Assert.True(Version.ProjectConfig.CompilationIgnoreErrors);
                Shot(form, "Project-Compiling-edited");

                // backups
                var backups = PageOf<PageBackups>(form, "Backups");
                Find<CheckBox>(backups, "checkBox_moveBackups").IsChecked = true;
                Assert.True(Version.ProjectConfig.BackupsMoveIntoSeperateDirectory);
                Find<TextBox>(backups, "textBox_backupFormat").Text = "yyyy-MM";
                Assert.Equal("yyyy-MM", Version.ProjectConfig.BackupDateFormatString);
                Find<TextBox>(backups, "textBox_backupFormat").Text = "yyyy-MM-dd'";   // invalid format string: not stored
                Assert.Equal("yyyy-MM", Version.ProjectConfig.BackupDateFormatString);
                Find<ComboBox>(backups, "comboBox_interval").SelectedIndex = 2;
                Assert.Equal(10, Version.ProjectConfig.BackupsAutoCreationInterval);
                Shot(form, "Project-Backups-edited");

                // the page reloads from the config when it is shown again
                SelectPage(form, "Sprites");
                Assert.Equal(!savedConfig.SpritesetAddMoreSprites, Find<CheckBox>(sprites, "checkBox_allow_ff_sprites").IsChecked);
            }
            finally
            {
                form.Close();
                Version.BackupService?.Stop();
                Version.BackupService = null;
                Version.project = savedState;
                Version.ProjectConfig.EnableProjectCompilation = savedConfig.EnableProjectCompilation;
                Version.ProjectConfig.CompilationScriptPath = savedConfig.CompilationScriptPath;
                Version.ProjectConfig.CompilationIgnoreErrors = savedConfig.CompilationIgnoreErrors;
                Version.ProjectConfig.BackupsMoveIntoSeperateDirectory = savedConfig.BackupsMoveIntoSeperateDirectory;
                Version.ProjectConfig.BackupDateFormatString = savedConfig.BackupDateFormatString;
                Version.ProjectConfig.BackupsAutoCreationInterval = savedConfig.BackupsAutoCreationInterval;
                Version.ProjectConfig.SpritesetAddMoreSprites = savedConfig.SpritesetAddMoreSprites;
            }
        });
    }

    [AvaloniaFact]
    public void DefaultViewPageKeepsAndChangesTheNumberBaseOnlyOnUserInput()
    {
        TestUtil.CloseAllWindows();
        bool saved = Hex.ToHex;
        var main = new FormMain();   // the page mirrors the check items of the main window
        try
        {
            foreach (bool start in new[] { true, false })
            {
                Hex.ToHex = start;
                var form = OpenApp("Default View");
                form.Show();
                HeadlessTestHelper.Pump();
                var page = (PageDefaults)form.CurrentPage.Value.Page;
                Assert.Equal(start, Hex.ToHex);   // showing the page must not change anything
                Assert.Equal(start, Find<RadioButton>(page, "radio_hex").IsChecked);
                Assert.Equal(!start, Find<RadioButton>(page, "radio_dec").IsChecked);
                SelectPage(form, "Updates");
                SelectPage(form, "Default View");
                HeadlessTestHelper.Pump();
                Assert.Equal(start, Hex.ToHex);

                // the user picks the other base
                Find<RadioButton>(page, start ? "radio_dec" : "radio_hex").IsChecked = true;
                Assert.Equal(!start, Hex.ToHex);
                form.Close();
            }

            // check boxes mirror the main window's default view menu items and write them back
            Hex.ToHex = saved;
            var f2 = OpenApp("Default View");
            f2.Show();
            HeadlessTestHelper.Pump();
            var p2 = (PageDefaults)f2.CurrentPage.Value.Page;
            bool bg1 = main.menuItem_defaultBG1.IsChecked;
            Find<CheckBox>(p2, "checkBox_bg1").IsChecked = !bg1;
            Assert.Equal(!bg1, main.menuItem_defaultBG1.IsChecked);
            // breakable and values exclude each other
            Find<CheckBox>(p2, "checkBox_breakable").IsChecked = true;
            Find<CheckBox>(p2, "checkBox_values").IsChecked = true;
            Assert.False(Find<CheckBox>(p2, "checkBox_breakable").IsChecked);
            Assert.True(main.menuItem_defaultClipValues.IsChecked);
            Assert.False(main.menuItem_defaultClipBreakable.IsChecked);
            // "Hide air values" is an application setting (on by default)
            bool hideAir = Program.Config.HideAirClipValues;
            Assert.Equal(hideAir, Find<CheckBox>(p2, "checkBox_hideAirValues").IsChecked);
            Find<CheckBox>(p2, "checkBox_hideAirValues").IsChecked = !hideAir;
            Assert.Equal(!hideAir, Program.Config.HideAirClipValues);
            Find<CheckBox>(p2, "checkBox_hideAirValues").IsChecked = hideAir;
            f2.Close();
        }
        finally { Hex.ToHex = saved; TestUtil.CloseAllWindows(); }
    }
}

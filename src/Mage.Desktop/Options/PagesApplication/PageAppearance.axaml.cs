using Avalonia;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Media;
using mage.Theming;
using mage.UI;
using mage.Editors.NewEditors;
using mage.Platform;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Drawing;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text.RegularExpressions;
using Avalonia.Controls.Primitives;
using Avalonia.Layout;
using AColor = Avalonia.Media.Color;
using DColor = System.Drawing.Color;

namespace mage.Options.Pages;

/// <summary>Theme editor (port of <c>PageAppearance</c>): theme list with add / remove / rename, colour values with live preview,
/// import / export (.mtf, .zip) and the colour behind BG3 of the room view.</summary>
public partial class PageAppearance : UserControl, IReloadablePage
{
    bool init = false;
    /// <summary>Test hooks: replace the file dialogs.</summary>
    public Func<string> OpenFileOverride { get; set; }
    public Func<string> SaveFileOverride { get; set; }
    ColorTheme selectedTheme;
    private FormMain parent => FormMain.Instance;   // original: captured in the constructor
    private readonly ObservableCollection<string> themeNames = new();

    /// <summary>Status strip with the Import / Export drop downs (shown at the bottom of the options dialog, <see cref="OptionsPage.CustomStatusStrip"/>).</summary>
    public Control CustomStrip;

    private readonly MenuItem menuItem_import_theme = new() { Header = "Import Theme" };
    private readonly MenuItem menuItem_import_multiple = new() { Header = "Import Multiple Themes" };
    private readonly MenuItem menuItem_export_current = new() { Header = "Export Current Theme" };
    private readonly MenuItem menuItem_export_all = new() { Header = "Export All Themes" };
    private readonly Button button_import = new() { Content = "Import ▾", Padding = new Avalonia.Thickness(8, 2), Background = Brushes.Transparent, BorderThickness = new Avalonia.Thickness(0) };
    private readonly Button button_export = new() { Content = "Export ▾", Padding = new Avalonia.Thickness(8, 2), Background = Brushes.Transparent, BorderThickness = new Avalonia.Thickness(0) };

    private Border[] swatches;

    public PageAppearance()
    {
        InitializeComponent();
        swatches = new[] { panel_text, panel_background, panel_primary, panel_secondary, panel_accent };
        comboBox_theme.ItemsSource = themeNames;

        foreach (TextBox box in new[] { flatTextBox_accent, flatTextBox_background, flatTextBox_text, flatTextBox_secondary, flatTextBox_primary })
        {
            // TextChanged is raised asynchronously in Avalonia; the property change is synchronous (the `init` guard relies on that)
            TextBox b = box;
            b.PropertyChanged += (_, e) => { if (e.Property == TextBox.TextProperty) ColorValueChanged(b, EventArgs.Empty); };
        }
        flatTextBox_name.PropertyChanged += (_, e) => { if (e.Property == TextBox.TextProperty) flatTextBox_name_TextChanged(flatTextBox_name, EventArgs.Empty); };

        comboBox_theme.SelectionChanged += comboBox_theme_SelectedIndexChanged;
        button_apply.Click += button_apply_Click;
        btn_remove.Click += btn_remove_Click;
        btn_add.Click += btn_add_Click;
        pnl_color.PointerPressed += pnl_color_Click;

        // This code is so bad, I hate myself for not planning ahead.
        CustomStrip = BuildStatusStrip();

        pnl_color.Background = GBAtoRGB(parent?.Bg3Color ?? 0).ToBrush();

        LoadPage();
    }

    private Control BuildStatusStrip()
    {
        button_import.Flyout = new MenuFlyout { Placement = PlacementMode.TopEdgeAlignedRight, ItemsSource = new[] { menuItem_import_theme, menuItem_import_multiple } };
        button_export.Flyout = new MenuFlyout { Placement = PlacementMode.TopEdgeAlignedRight, ItemsSource = new[] { menuItem_export_current, menuItem_export_all } };
        menuItem_import_theme.Click += menuItem_import_Click;
        menuItem_import_multiple.Click += importAll_Click;
        menuItem_export_current.Click += menuItem_export_Click;
        menuItem_export_all.Click += exportAll_Click;
        var strip = new DockPanel { LastChildFill = false, Margin = new Avalonia.Thickness(4, 2) };
        DockPanel.SetDock(button_export, Dock.Right);
        DockPanel.SetDock(button_import, Dock.Right);
        strip.Children.Add(button_export);
        strip.Children.Add(button_import);
        return strip;
    }

    public void LoadPage()
    {
        loadAllThemes();
    }

    private void loadAllThemes()
    {
        init = true;
        themeNames.Clear();
        foreach (KeyValuePair<string, ColorTheme> pair in ThemeSwitcher.Themes)
        {
            themeNames.Add(pair.Key);
        }
        init = false;

        comboBox_theme.SelectedIndex = -1;
        comboBox_theme.SelectedIndex = themeNames.IndexOf(ThemeSwitcher.ProjectThemeName);
    }

    private string SelectedName => comboBox_theme.SelectedIndex >= 0 && comboBox_theme.SelectedIndex < themeNames.Count ? themeNames[comboBox_theme.SelectedIndex] : null;

    private void comboBox_theme_SelectedIndexChanged(object sender, SelectionChangedEventArgs e)
    {
        if (init) return;
        string key = SelectedName;
        if (key == null) return;
        ThemeSwitcher.ProjectThemeName = key;
        ThemeSwitcher.Persist();
        selectedTheme = ThemeSwitcher.ProjectTheme;

        init = true;
        //Load name
        flatTextBox_name.Text = key;

        //Load color values
        flatTextBox_text.Text = ColorOperations.ToHexString(selectedTheme.TextColor);
        flatTextBox_background.Text = ColorOperations.ToHexString(selectedTheme.BackgroundColor);
        flatTextBox_primary.Text = ColorOperations.ToHexString(selectedTheme.PrimaryOutline);
        flatTextBox_secondary.Text = ColorOperations.ToHexString(selectedTheme.SecondaryOutline);
        flatTextBox_accent.Text = ColorOperations.ToHexString(selectedTheme.AccentColor);
        init = false;

        button_apply.IsEnabled = false;
        UpdateColorPreview();

        //Prevent Mage Old from getting deleted
        if (key == ThemeSwitcher.StandardThemeName || key == ThemeSwitcher.StandardDarkThemeName)
        {
            btn_remove.IsEnabled = false;
            flatTextBox_name.IsEnabled = false;
            groupBox_colors.IsEnabled = false;
            return;
        }
        else
        {
            btn_remove.IsEnabled = true;
            flatTextBox_name.IsEnabled = true;
            groupBox_colors.IsEnabled = true;
        }
    }

    private static DColor SwatchColor(Border p) => p.Background is ISolidColorBrush b ? b.Color.ToDrawing() : DColor.Transparent;

    private void UpdateColorPreview()
    {
        foreach (Border p in swatches)
        {
            string key = p.Tag.ToString();
            p.Background = ThemeSwitcher.ProjectTheme.Colors[key].ToBrush();
        }
    }

    private void ColorValueChanged(object sender, EventArgs e)
    {
        if (init) return;
        TextBox box = sender as TextBox;
        Border associate = box == flatTextBox_text ? panel_text : box == flatTextBox_background ? panel_background
            : box == flatTextBox_primary ? panel_primary : box == flatTextBox_secondary ? panel_secondary : panel_accent;

        //Do a Regex check if value is actually a hex number
        string text = box.Text ?? "";
        text = Regex.Match(text, @"[0-9a-fA-F]+").Value;
        if (text.Length != 6) return; //if 6 numbers are not given
        text = text.Insert(0, "#");

        associate.Background = ColorTranslator.FromHtml(text).ToBrush();
        button_apply.IsEnabled = true;
    }

    private void button_apply_Click(object sender, RoutedEventArgs e)
    {
        string currentName = SelectedName;
        string newName = flatTextBox_name.Text ?? "";

        //Check if name is empty or contains only spaces
        if (newName.Trim().Length == 0 || newName.Length == 0)
        {
            MessageBox.Show($"Name cannot be empty!", "Invalid name", MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }

        //Check if new name already exists
        if (ThemeSwitcher.Themes.ContainsKey(newName) && newName != currentName)
        {
            MessageBox.Show($"\"{newName}\" is already used!", "Invalid name", MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }

        foreach (Border p in swatches)
        {
            string key = p.Tag.ToString();
            selectedTheme.Colors[key] = SwatchColor(p);
        }

        ThemeSwitcher.ProjectThemeName = currentName;
        UpdateColorPreview();
        button_apply.IsEnabled = false;

        //if name is different then currently, change name
        if (newName != currentName)
        {
            ThemeSwitcher.Themes.Add(newName, selectedTheme);
            ThemeSwitcher.Themes.Remove(currentName);
            int index = comboBox_theme.SelectedIndex;
            init = true;
            themeNames[index] = newName;
            comboBox_theme.SelectedIndex = index;
            init = false;
            // PORT-NOTE: replacing the item re-selects it in WinForms (SelectedIndexChanged -> ProjectThemeName = new name); done explicitly here
            ThemeSwitcher.ProjectThemeName = newName;
            parent?.PopulateThemeList(null, null);
        }
        ThemeSwitcher.Persist();
    }

    private void btn_remove_Click(object sender, RoutedEventArgs e)
    {
        string key = SelectedName;
        if (key == null) return;
        ThemeSwitcher.Themes.Remove(key);
        ThemeSwitcher.Persist();
        int lastIndex = comboBox_theme.SelectedIndex;
        init = true;
        themeNames.RemoveAt(lastIndex);
        init = false;
        comboBox_theme.SelectedIndex = -1;
        comboBox_theme.SelectedIndex = lastIndex != 0 ? lastIndex - 1 : 0;
        parent?.PopulateThemeList(null, null);
    }

    private void btn_add_Click(object sender, RoutedEventArgs e)
    {
        //Finding an unused name
        string name = "New Theme";
        int i = 1;
        while (themeNames.Contains(name))
        {
            name = $"New Theme {i}";
            i++;
        }
        //Very inefficient way of creating a clone of the standard theme but I cant be bothered to implement a proper deep clone function now
        ColorTheme newStandardTheme = ThemeSwitcher.Deserialize<ColorTheme>(ThemeSwitcher.Serialize(ThemeSwitcher.StandardTheme));
        ThemeSwitcher.Themes.Add(name, newStandardTheme);
        ThemeSwitcher.Persist();

        themeNames.Add(name);
        comboBox_theme.SelectedIndex = themeNames.IndexOf(name);
        parent?.PopulateThemeList(null, null);
    }

    private async void menuItem_export_Click(object sender, RoutedEventArgs e)
    {
        string name = SelectedName;
        if (name == null) return;
        string file = SaveFileOverride != null ? SaveFileOverride() : await FileDialogs.SaveFileAsync(OptionsUtil.OwnerOf(this), "Export theme", "MAGE Theme File (*.mtf)|*.mtf", name);
        if (file == null) return;
        //convert key pair to json object
        KeyValuePair<string, ColorTheme> theme = new KeyValuePair<string, ColorTheme>(name, selectedTheme);
        string data = ThemeSwitcher.Serialize(theme);
        File.WriteAllText(file, data);
    }

    private async void menuItem_import_Click(object sender, RoutedEventArgs e)
    {
        string file = OpenFileOverride != null ? OpenFileOverride() : await FileDialogs.OpenFileAsync(OptionsUtil.OwnerOf(this), "Import theme", "MAGE Theme File (*.mtf)|*.mtf|All files (*.*)|*.*");
        if (file == null) return;
        string data = File.ReadAllText(file);
        ImportNewTheme(data);
    }

    private async void importAll_Click(object sender, RoutedEventArgs e)
    {
        string file = OpenFileOverride != null ? OpenFileOverride() : await FileDialogs.OpenFileAsync(OptionsUtil.OwnerOf(this), "Import themes", "Zip Archive (*.zip)|*.zip|All files (*.*)|*.*");
        if (file == null) return;

        //opening the zip archive
        using (ZipArchive zip = ZipFile.Open(file, ZipArchiveMode.Read))
        {
            //looping through every entry
            foreach (ZipArchiveEntry entry in zip.Entries)
            {
                if (!string.Equals(Path.GetExtension(entry.Name), ".mtf", StringComparison.OrdinalIgnoreCase)) continue;

                using var reader = new StreamReader(entry.Open());
                string data = reader.ReadToEnd();

                ImportNewTheme(data);
            }
        }
    }

    private async void exportAll_Click(object sender, RoutedEventArgs e)
    {
        string file = SaveFileOverride != null ? SaveFileOverride() : await FileDialogs.SaveFileAsync(OptionsUtil.OwnerOf(this), "Export themes", "Zip Archive (*.zip)|*.zip", "themes.zip");
        if (file == null) return;

        //creating a new zip
        using (var stream = new MemoryStream())
        {
            using (var archive = new ZipArchive(stream, ZipArchiveMode.Create, true))
            {
                foreach (KeyValuePair<string, ColorTheme> pair in ThemeSwitcher.Themes)
                {
                    //Checking if standard theme
                    if (pair.Key == ThemeSwitcher.StandardThemeName || pair.Key == ThemeSwitcher.StandardDarkThemeName) continue;

                    string data = ThemeSwitcher.Serialize(pair);

                    //Writing the theme to an entry in the zip
                    var themeFile = archive.CreateEntry(pair.Key + ".mtf");
                    using (var entryStream = themeFile.Open()) using (var writer = new StreamWriter(entryStream))
                    {
                        writer.Write(data);
                    }
                }
            }

            //writing zip to file
            using (var fileStream = new FileStream(file, FileMode.Create))
            {
                stream.Seek(0, SeekOrigin.Begin);
                stream.CopyTo(fileStream);
            }
        }
    }

    /// <summary>
    /// Imports a theme from a file string
    /// </summary>
    /// <param name="data"></param>
    private void ImportNewTheme(string data)
    {
        KeyValuePair<string, ColorTheme> pair = ThemeSwitcher.Deserialize<KeyValuePair<string, ColorTheme>>(data);

        //Checking if name is correct
        string name = pair.Key;
        if (ThemeSwitcher.Themes.ContainsKey(name))
        {
            if (MessageBox.Show($"The name \"{name}\" is already used!\n\nDo still want to import the theme?\nThe name will be changed.", "Invalid name", MessageBoxButtons.YesNo, MessageBoxIcon.Information)
                != DialogResult.Yes) return;

            //Change name
            name = "New Theme";
            int i = 1;
            while (themeNames.Contains(name))
            {
                name = $"New Theme {i}";
                i++;
            }
        }

        //Adding theme to dictionary
        ThemeSwitcher.Themes.Add(name, pair.Value);
        ThemeSwitcher.Persist();
        themeNames.Add(name);
        comboBox_theme.SelectedIndex = themeNames.IndexOf(name);
        parent?.PopulateThemeList(null, null);
    }

    private void flatTextBox_name_TextChanged(object sender, EventArgs e)
    {
        if (init) return;
        button_apply.IsEnabled = true;
    }

    private static DColor GBAtoRGB(ushort color)
    {
        byte red = (byte)((color >> 10 & 0b11111) << 3);
        byte green = (byte)((color >> 5 & 0b11111) << 3);
        byte blue = (byte)((color & 0b11111) << 3);

        return DColor.FromArgb(red, green, blue);
    }

    private static ushort RGBtoGBA(DColor color)
    {
        byte red = (byte)(color.R >> 3);
        byte green = (byte)(color.G >> 3);
        byte blue = (byte)(color.B >> 3);

        return (ushort)(red << 10 | green << 5 | blue);
    }

    private void pnl_color_Click(object sender, Avalonia.Input.PointerPressedEventArgs e)
    {
        if (parent == null) return;
        // original: System.Windows.Forms.ColorDialog; the 15 bit colour picker of the palette editor does the same job (GBA colours only)
        // PORT-NOTE: FormColorPicker works on GBA colours directly, so no RGB -> GBA conversion is needed
        var dialog = new FormColorPicker(parent.Bg3Color);
        if (dialog.ShowDialogSync(OptionsUtil.OwnerOf(this)) != DialogResult.OK) return;

        //Set new background color
        ushort gbaColor = dialog.SelectedArgb;
        SetBg3Color(gbaColor);
    }

    /// <summary>Sets the colour behind BG3 (also used by tests).</summary>
    internal void SetBg3Color(ushort gbaColor)
    {
        parent.Bg3Color = gbaColor;

        //Set new color on Panel
        pnl_color.Background = GBAtoRGB(gbaColor).ToBrush();

        if (parent.Room == null) return;
        parent.ReloadRoom(false);
    }
}

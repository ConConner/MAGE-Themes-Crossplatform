using Avalonia;
using Avalonia.Controls;
using Avalonia.Interactivity;
using mage.UI;
using System;
using System.Collections.Generic;
using System.IO;

namespace mage.Options.Pages;

public partial class PageRom : UserControl, IReloadablePage
{
    // original: FormMain Parent = FormMain.Instance (captured in the constructor); read lazily here because the page list is created before the main window exists
    new FormMain Parent => FormMain.Instance;
    bool init = false;
    /// <summary>Test hooks: replace the file / folder dialogs.</summary>
    public Func<string> OpenFileOverride { get; set; }
    public Func<string> PickFolderOverride { get; set; }
    private readonly List<string> emulatorNames = new();
    private int selectedIndex;
    private int SelectedIndex
    {
        get => selectedIndex;
        set
        {
            selectedIndex = value;
            button_remove.IsEnabled = value != -1;
            if (value == -1)
            {
                AppState.Config.SelectedEmulatorPath = string.Empty;
                SetCurrentEmulatorLabel("---");
                Parent?.PopulateEmulatorList();
                return;
            }
            else AppState.Config.SelectedEmulatorPath = AppState.Config.EmulatorPaths[value];
            SetCurrentEmulatorLabel(AppState.Config.SelectedEmulatorPath);
            Parent?.PopulateEmulatorList();
        }
    }

    public PageRom()
    {
        InitializeComponent();
        textBox_testPath.PropertyChanged += (_, e) => { if (e.Property == TextBox.TextProperty) TextBox_testPath_TextChanged(); };
        listBox_emulators.SelectionChanged += listBox_emulators_SelectedIndexChanged;
        button_add.Click += button_add_Click;
        button_remove.Click += button_remove_Click;
        button_selectPath.Click += button_selectPath_Click;
        checkBox_includeSymbol.IsCheckedChanged += checkBox_includeSymbol_CheckedChanged;
        LoadPage();
    }

    private void RefreshList()
    {
        listBox_emulators.ItemsSource = null;
        listBox_emulators.ItemsSource = emulatorNames.ToArray();
    }

    public void LoadPage()
    {
        init = true;
        emulatorNames.Clear();
        foreach (string emulator in AppState.Config.EmulatorPaths)
        {
            emulatorNames.Add(Path.GetFileNameWithoutExtension(emulator));
        }
        RefreshList();
        if (AppState.Config.SelectedEmulatorPath != string.Empty)
        {
            int index = emulatorNames.IndexOf(Path.GetFileNameWithoutExtension(AppState.Config.SelectedEmulatorPath));
            listBox_emulators.SelectedIndex = index;
            // the SelectionChanged event is async-free in Avalonia but raised only on change; make sure the label is right
            SetCurrentEmulatorLabel(AppState.Config.SelectedEmulatorPath);
            button_remove.IsEnabled = index != -1;
        }
        else
        {
            SetCurrentEmulatorLabel("---");
            button_remove.IsEnabled = false;
        }

        textBox_testPath.Text = AppState.Config.TestRomPath;
        checkBox_includeSymbol.IsChecked = AppState.Config.IncludeSymbolFile;
        init = false;
    }

    private void SetCurrentEmulatorLabel(string path)
    {
        label_currentEmulator.Text = $"Current Emulator path: {path}";
    }

    private async void button_add_Click(object sender, RoutedEventArgs e)
    {
        // Linux executables have no extension: no filter there. macOS emulators are .app bundles, which Avalonia's picker cannot
        // return (see MacAppPicker): the native NSOpenPanel is used there.
        string filter = OperatingSystem.IsWindows() ? "GBA emulator (*.exe)|*.exe|All files (*.*)|*.*" : "All files (*.*)|*.*";
        string file = OpenFileOverride != null ? OpenFileOverride()
            : OperatingSystem.IsMacOS() ? MacAppPicker.PickApplication("Select emulator")
            : await FileDialogs.OpenFileAsync(OptionsUtil.OwnerOf(this), "Select emulator", filter);
        if (file == null) return;
        string name = Path.GetFileNameWithoutExtension(file);

        // PORT-NOTE: original compares the name with the full paths (never true); kept
        if (AppState.Config.EmulatorPaths.Contains(name))
        {
            int index = emulatorNames.IndexOf(name);
            listBox_emulators.SelectedIndex = index;
            return;
        }
        init = true;
        emulatorNames.Add(name);
        AppState.Config.EmulatorPaths.Add(file);
        RefreshList();
        init = false;
        listBox_emulators.SelectedIndex = emulatorNames.Count - 1;
        SelectedIndex = emulatorNames.Count - 1;
        Parent?.PopulateEmulatorList();
    }

    private void listBox_emulators_SelectedIndexChanged(object sender, SelectionChangedEventArgs e)
    {
        if (init) return;
        SelectedIndex = listBox_emulators.SelectedIndex;
    }

    private void button_remove_Click(object sender, RoutedEventArgs e)
    {
        if (SelectedIndex < 0 || SelectedIndex >= AppState.Config.EmulatorPaths.Count) return;
        int remove = SelectedIndex;
        init = true;
        AppState.Config.EmulatorPaths.RemoveAt(remove);
        emulatorNames.RemoveAt(remove);
        RefreshList();
        init = false;
        SelectedIndex = -1;
        Parent?.PopulateEmulatorList();
    }

    private async void button_selectPath_Click(object sender, RoutedEventArgs e)
    {
        string dir = PickFolderOverride != null ? PickFolderOverride() : await FileDialogs.PickFolderAsync(OptionsUtil.OwnerOf(this), "Select Test-ROM path");
        if (dir == null) return;
        textBox_testPath.Text = dir;
    }

    private void TextBox_testPath_TextChanged()
    {
        if (init) return;
        AppState.Config.TestRomPath = textBox_testPath.Text ?? "";
    }

    private void checkBox_includeSymbol_CheckedChanged(object sender, RoutedEventArgs e)
    {
        if (init) return;
        AppState.Config.IncludeSymbolFile = checkBox_includeSymbol.IsChecked == true;
    }
}

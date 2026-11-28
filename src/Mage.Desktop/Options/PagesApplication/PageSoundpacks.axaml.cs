using Avalonia.Controls;
using Avalonia.Interactivity;
using mage.UI;
using System.Collections.Generic;
using System.IO;

namespace mage.Options.Pages;

public partial class PageSoundpacks : UserControl
{
    private bool loading = false;
    /// <summary>Test hook: replaces the folder dialog.</summary>
    public System.Func<string> PickFolderOverride { get; set; }

    public PageSoundpacks()
    {
        InitializeComponent();
        btn_select_path.Click += btn_select_path_Click;
        lst_packs.SelectionChanged += lst_packs_SelectedIndexChanged;

        LoadPackNames();
    }

    /// <summary>
    /// Populates the list with all the available packs
    /// </summary>
    private void LoadPackNames()
    {
        loading = true;
        var names = new List<string>();
        lst_packs.ItemsSource = names;

        if (!Directory.Exists(Sound.SoundPacksPath)) { loading = false; return; }

        int selectIndex = -1;
        int count = -1;
        foreach (string dir in Directory.GetDirectories(Sound.SoundPacksPath))
        {
            //check if pack.info exists
            if (!File.Exists(Path.Combine(dir, "pack.info"))) continue;
            count++;

            string name = Path.GetFileName(dir);
            names.Add(name);

            if (name == Sound.SoundPackName) selectIndex = count;
        }
        lst_packs.ItemsSource = names.ToArray();

        textBox_path.Text = Sound.SoundPacksPath;
        lst_packs.SelectedIndex = selectIndex;
        loading = false;
        if (selectIndex >= 0) ShowPackInfo();
    }

    private async void btn_select_path_Click(object sender, RoutedEventArgs e)
    {
        string path = PickFolderOverride != null ? PickFolderOverride() : await FileDialogs.PickFolderAsync(OptionsUtil.OwnerOf(this), "Select soundpacks folder");
        if (path == null) return;

        Sound.SoundPacksPath = path;
        textBox_path.Text = path;

        LoadPackNames();
    }

    private void lst_packs_SelectedIndexChanged(object sender, SelectionChangedEventArgs e)
    {
        if (loading) return;
        int index = lst_packs.SelectedIndex;
        if (index == -1)
        {
            Sound.SoundPackName = "";
            return;
        }
        Sound.SoundPackName = lst_packs.SelectedItem?.ToString() ?? "";
        ShowPackInfo();
    }

    private void ShowPackInfo()
    {
        //Load pack.info
        string fullPath = Path.Combine(Sound.SoundPacksPath, Sound.SoundPackName);
        if (!Directory.Exists(fullPath)) return;
        fullPath = Path.Combine(fullPath, "pack.info");
        if (!File.Exists(fullPath)) return;

        txb_info.Text = File.ReadAllText(fullPath);
    }
}

using Avalonia.Controls;
using Avalonia.Interactivity;
using mage.UI;
using System;
using System.Collections.Generic;
using System.IO;

namespace mage.Options.Pages;

public partial class PageMusiclists : UserControl, IClosablePage
{
    private string currentFilePath = "";
    private bool loading = false;
    /// <summary>Test hook: replaces the folder dialog.</summary>
    public Func<string> PickFolderOverride { get; set; }

    public PageMusiclists()
    {
        InitializeComponent();

        txb_preview.IsReadOnly = false;
        btn_select_path.Click += btn_select_path_Click;
        lst_muslists.SelectionChanged += lst_muslists_SelectedIndexChanged;

        LoadMusicListNames();

        // original: Disposed += PageMusiclists_Disposed (save); a shared Avalonia control is never disposed, ClosedPage() does the saving
        DetachedFromVisualTree += (_, _) => SaveCurrentMusicList();
    }

    private void LoadMusicListNames()
    {
        SaveCurrentMusicList();

        // the list is rebuilt: remember the selected name (the original's Items.Clear() reset it through SelectedIndexChanged)
        string wanted = MusicList.SelectedListName;
        loading = true;
        lst_muslists.ItemsSource = new string[0];
        txb_preview.Text = "";

        textBox_path.Text = MusicList.ListsPath;

        if (!Directory.Exists(MusicList.ListsPath))
        {
            loading = false;
            return;
        }

        int selectIndex = -1;
        int count = -1;
        var names = new List<string>();

        foreach (string file in Directory.GetFiles(MusicList.ListsPath, "*.txt"))
        {
            count++;

            string name = Path.GetFileName(file);
            names.Add(name);

            if (name == wanted)
                selectIndex = count;
        }
        lst_muslists.ItemsSource = names.ToArray();
        lst_muslists.SelectedIndex = selectIndex;
        loading = false;

        SelectionChanged();
    }

    private async void btn_select_path_Click(object sender, RoutedEventArgs e)
    {
        SaveCurrentMusicList();

        string path = PickFolderOverride != null ? PickFolderOverride() : await FileDialogs.PickFolderAsync(OptionsUtil.OwnerOf(this), "Select musiclists folder");
        if (path == null)
            return;

        MusicList.ListsPath = path;
        textBox_path.Text = path;

        currentFilePath = "";

        LoadMusicListNames();
    }

    private void lst_muslists_SelectedIndexChanged(object sender, SelectionChangedEventArgs e)
    {
        if (loading) return;
        SelectionChanged();
    }

    private void SelectionChanged()
    {
        SaveCurrentMusicList();

        int index = lst_muslists.SelectedIndex;

        if (index == -1)
        {
            MusicList.SelectedListName = "";
            currentFilePath = "";
            txb_preview.Text = "";
            return;
        }

        MusicList.SelectedListName = lst_muslists.SelectedItem?.ToString() ?? "";

        currentFilePath = Path.Combine(MusicList.ListsPath, MusicList.SelectedListName);

        if (!File.Exists(currentFilePath))
        {
            txb_preview.Text = "";
            return;
        }

        txb_preview.Text = File.ReadAllText(currentFilePath);
    }

    private void SaveCurrentMusicList()
    {
        if (currentFilePath == "")
            return;

        if (!File.Exists(currentFilePath))
            return;

        File.WriteAllText(currentFilePath, txb_preview.Text ?? "");
    }

    public void ClosedPage()
    {
        SaveCurrentMusicList();
    }
}

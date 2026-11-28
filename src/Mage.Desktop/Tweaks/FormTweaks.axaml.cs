using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Layout;
using Avalonia.Media;
using mage.Platform;
using mage.Tweaks.ParameterControls;
using mage.UI;
using System;
using System.IO;
using System.Linq;
using System.Text.Json;

namespace mage.Tweaks;

/// <summary>Tweak manager: lists the project's tweaks (<see cref="TweakManager.ProjectTweaks"/>), shows name / author / description / parameters of the
/// selected one and applies / reverts / deletes it, imports <c>.mtw</c> files (port of <c>mage/Tweaks/FormTweaks.cs</c>).</summary>
public partial class FormTweaks : Window
{
    Tweak selectedTweak;
    ListBoxItem selectedItem;

    public FormTweaks()
    {
        InitializeComponent();

        // the properties panel is collapsed until a tweak is selected (original: pnl_main.Panel2Collapsed = true)
        SetPropertiesVisible(false);

        lst_tweaks.SelectionChanged += lst_tweaks_ItemSelectionChanged;
        btn_applyRevert.Click += btn_applyRevert_Click;
        btn_delete.Click += btn_delete_Click;
        btn_import.Click += btn_import_Click;

        PopulateTweaksList();
    }

    /// <summary>Test hook: replaces the open-file dialog of the import (returns the files to import).</summary>
    public Func<string[]> OpenFilesOverride { get; set; }

    private void SetPropertiesVisible(bool visible)
    {
        grp_properties.IsVisible = visible;
        splitter.IsVisible = visible;
        pnl_main.ColumnDefinitions[2].Width = visible ? new GridLength(300) : new GridLength(0);
        pnl_main.ColumnDefinitions[1].Width = visible ? GridLength.Auto : new GridLength(0);
    }

    private static Control CreateRow(Tweak t, out Image icon)
    {
        var grid = new Grid { ColumnDefinitions = new ColumnDefinitions("24,*,150") };
        icon = new Image { Width = 16, Height = 16, Source = StatusIcon(t.Applied) };
        grid.Children.Add(icon);
        var name = new TextBlock { Text = t.Name, TextTrimming = TextTrimming.CharacterEllipsis, VerticalAlignment = VerticalAlignment.Center };
        Grid.SetColumn(name, 1);
        grid.Children.Add(name);
        var author = new TextBlock { Text = t.Author, TextTrimming = TextTrimming.CharacterEllipsis, VerticalAlignment = VerticalAlignment.Center };
        Grid.SetColumn(author, 2);
        grid.Children.Add(author);
        return grid;
    }

    private static Avalonia.Media.Imaging.Bitmap StatusIcon(bool applied) => Icons.Get(applied ? "accept" : "transparent");

    private void PopulateTweaksList()
    {
        lst_tweaks.SelectedIndex = -1;
        lst_tweaks.Items.Clear();
        foreach (Tweak t in TweakManager.ProjectTweaks)
        {
            var item = new ListBoxItem { Content = CreateRow(t, out _), Tag = t };
            lst_tweaks.Items.Add(item);
        }
    }

    private void DisplayTweakProperties(Tweak t)
    {
        lbl_author.Text = t.Author;
        lbl_name.Text = t.Name;
        txb_description.Text = t.Description ?? "";

        bool hasParam = t.Parameters.Count > 0;
        lbl_parameters.IsVisible = hasParam;
        pnl_parameters.IsVisible = hasParam;
        sep_parameters.IsVisible = hasParam;
        pnl_parameters.IsEnabled = !t.Applied;

        btn_applyRevert.Content = t.Applied ? "Revert" : "Apply";

        DisplayTweakParameters(t);
    }

    private void DisplayTweakParameters(Tweak t)
    {
        pnl_parameters.Children.Clear();
        foreach (TweakParameter p in t.Parameters)
        {
            Control c = null;
            switch (p.Type)
            {
                case ParameterType.Value:
                    c = new TweakParameterValue(p);
                    break;
                case ParameterType.Selection:
                    c = new TweakParameterSelection(p);
                    break;
                case ParameterType.Toggle:
                    c = new TweakParameterToggle(p);
                    break;
            }

            if (c is null) continue;
            pnl_parameters.Children.Add(c);

            ToolTip.SetTip(c, p.Description);
        }
    }

    private void lst_tweaks_ItemSelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        var item = lst_tweaks.SelectedItem as ListBoxItem;
        bool itemSelected = item != null && lst_tweaks.Items.Contains(item);

        SetPropertiesVisible(itemSelected);
        grp_properties.IsEnabled = itemSelected;

        if (!itemSelected) return;
        Tweak t = TweakManager.ProjectTweaks[lst_tweaks.SelectedIndex];
        DisplayTweakProperties(t);
        selectedTweak = t;
        selectedItem = item;
    }

    private void btn_applyRevert_Click(object sender, RoutedEventArgs e)
    {
        if (selectedTweak == null) return;
        if (selectedTweak.Applied) Revert(selectedTweak);
        else Apply(selectedTweak);
        UpdateListItem(selectedItem, selectedTweak);
        DisplayTweakProperties(selectedTweak);
    }

    private void Apply(Tweak t)
    {
        try
        {
            if (!TweakValidation.Validate(t)) return;
            t.Apply(ROM.Stream);
        }
        catch (Exception e)
        {
            MessageBox.Show($"Could not apply Tweak.\n\n{e.Message}", "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
            return;
        }
    }

    private void Revert(Tweak t)
    {
        t.Revert(ROM.Stream);
    }

    private void UpdateListItem(ListBoxItem item, Tweak tweak)
    {
        if (item?.Content is Grid g && g.Children[0] is Image img) img.Source = StatusIcon(tweak.Applied);
    }

    private void btn_delete_Click(object sender, RoutedEventArgs e)
    {
        if (selectedTweak is null) return;

        if (MessageBox.Show("Deleting a Tweak cannot be undone. If this Tweak is currently applied, it will be reverted first.", "Delete Tweak",
            MessageBoxButtons.OKCancel, MessageBoxIcon.Warning)
            != DialogResult.OK) return;

        if (selectedTweak.Applied) Revert(selectedTweak);
        TweakManager.ProjectTweaks.Remove(selectedTweak);
        lst_tweaks.Items.Remove(selectedItem);

        selectedItem = null;
        selectedTweak = null;
    }

    private async void btn_import_Click(object sender, RoutedEventArgs e)
    {
        string[] files = OpenFilesOverride != null ? OpenFilesOverride()
            : await FileDialogs.OpenFilesAsync(this, "Select Tweaks", "Tweak files (*.mtw)|*.mtw");
        if (files == null || files.Length == 0) return;

        foreach (string file in files)
        {
            try { TweakManager.ProjectTweaks.Add(ImportTweak(file)); }
            catch (Exception ex)
            {
                MessageBox.Show($"Could not import tweak from:\n{file}\n\n{ex.Message}");
                continue;
            }
        }
        PopulateTweaksList();
    }

    private Tweak ImportTweak(string filename)
    {
        string json = File.ReadAllText(filename);
        Tweak t = JsonSerializer.Deserialize<Tweak>(json);
        return t;
    }
}

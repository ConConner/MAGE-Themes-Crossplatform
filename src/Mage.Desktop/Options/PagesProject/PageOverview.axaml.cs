using Avalonia.Controls;
using System;

namespace mage.Options.Pages;

public partial class PageOverview : UserControl, IReloadablePage
{
    bool createdRoomCounts = false;
    private FormMain subscribedTo;

    public PageOverview()
    {
        InitializeComponent();
        // original: FormMain.Instance.NewRomLoaded += NewRomLoaded; (kept while the page is shown, FormMain.Instance may not exist yet here)
        TrySubscribe();
        AttachedToVisualTree += (_, _) => TrySubscribe();
        DetachedFromVisualTree += (_, _) => Unsubscribe();
    }

    private void Unsubscribe()
    {
        if (subscribedTo != null) subscribedTo.NewRomLoaded -= NewRomLoaded;
        subscribedTo = null;
    }

    private void TrySubscribe()
    {
        FormMain main = FormMain.Instance;
        if (main == null || main == subscribedTo) return;
        if (subscribedTo != null) subscribedTo.NewRomLoaded -= NewRomLoaded;
        subscribedTo = main;
        main.NewRomLoaded += NewRomLoaded;
    }

    public void LoadPage()
    {
        TrySubscribe();
        if (Version.project == Version.ProjectState.None)
        {
            Clear();
            return;
        }

        group_rooms.IsVisible = true;
        group_resources.IsVisible = true;

        label_createdValue.Text = FormatDateVersion(Version.DateCreated, Version.VersionCreated);
        label_lastModifiedValue.Text = FormatDateVersion(Version.DateModified, Version.VersionModified);

        // Add num of rooms per area
        if (!createdRoomCounts)
        {
            panel_rooms.Children.Clear();
            for (int i = 0; i < Version.RoomsPerArea.Length; i++)
            {
                string areaName = Version.AreaNames[i];
                int numOfRooms = Version.RoomsPerArea[i];

                var row = new StackPanel { Orientation = Avalonia.Layout.Orientation.Horizontal, Spacing = 8 };
                row.Children.Add(new TextBox { Width = 48, Text = Hex.ToString(numOfRooms), IsReadOnly = true });
                row.Children.Add(new TextBlock { Text = $"rooms in {areaName}", VerticalAlignment = Avalonia.Layout.VerticalAlignment.Center });
                panel_rooms.Children.Add(row);
            }
            createdRoomCounts = true;
        }

        // Set Project resources
        textBox_tilesets.Text = Hex.ToString(Version.NumOfTilesets);
        textBox_animatedTilesets.Text = Hex.ToString(Version.NumOfAnimTilesets);
        textBox_animatedGraphics.Text = Hex.ToString(Version.NumOfAnimGfx);
        textBox_animatedPalettes.Text = Hex.ToString(Version.NumOfAnimPalettes);
        textBox_spritesets.Text = Hex.ToString(Version.NumOfSpritesets);
    }

    private void NewRomLoaded(object sender, EventArgs e)
    {
        createdRoomCounts = false;
    }

    private string FormatDateVersion(DateTime date, string version)
    {
        // A new project that hasn't been saved yet has no dates or versions
        if (string.IsNullOrWhiteSpace(version) || date == default)
        {
            return "Not saved yet";
        }
        return $"{date} in {TransformVersionString(version)}";
    }

    private string TransformVersionString(string version)
    {
        if (!System.Version.TryParse(version, out System.Version v))
        {
            return version;
        }
        bool isMageThemes = version.Split('.').Length == 4;
        string MAGE = isMageThemes ? "MAGE Themes" : "MAGE";
        return $"{MAGE} {v.Major}.{v.Minor}.{v.Build}";
    }

    private void Clear()
    {
        label_createdValue.Text = "No .proj file found";
        label_lastModifiedValue.Text = string.Empty;

        textBox_tilesets.Text = string.Empty;
        textBox_animatedTilesets.Text = string.Empty;
        textBox_animatedGraphics.Text = string.Empty;
        textBox_animatedPalettes.Text = string.Empty;
        textBox_spritesets.Text = string.Empty;

        group_rooms.IsVisible = false;
        group_resources.IsVisible = false;
    }
}

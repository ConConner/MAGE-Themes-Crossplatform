using Avalonia.Controls;
using Avalonia.Interactivity;

namespace mage.Options.Pages;

public partial class PageDefaults : UserControl, IReloadablePage
{
    // PORT-NOTE: original captured FormMain.Instance in the constructor; read lazily because PageLists is created before the main window exists
    new FormMain Parent => FormMain.Instance;
    bool init = false;

    public PageDefaults()
    {
        InitializeComponent();
        OptionsUtil.ExclusiveRadios(radio_hex, radio_dec);   // no GroupName: see OptionsUtil.ExclusiveRadios

        foreach (CheckBox cb in new[] { checkBox_bg0, checkBox_bg1, checkBox_bg2, checkBox_bg3, checkBox_collision, checkBox_sprites,
                     checkBox_spriteOutlines, checkBox_doors, checkBox_scrolls, checkBox_screenOutlines })
            cb.IsCheckedChanged += checkBox_ValueChanged;
        checkBox_breakable.IsCheckedChanged += checkBox_breakable_CheckedChanged;
        checkBox_values.IsCheckedChanged += checkBox_values_CheckedChanged;
        radio_hex.IsCheckedChanged += radio_hex_CheckedChanged;
        checkBox_hideTooltips.IsCheckedChanged += checkBox_hideTooltips_CheckedChanged;
        checkBox_hideAirValues.IsCheckedChanged += checkBox_hideAirValues_CheckedChanged;

        // This page uses a very stupid workaround to set these values because Biospark made bad decisions
        LoadPage();
    }

    public void LoadPage()
    {
        LoadValues();
    }

    private static bool Checked(MenuItem item) => item != null && item.IsChecked;

    private void LoadValues()
    {
        init = true;
        FormMain p = Parent;
        if (p != null)
        {
            checkBox_bg0.IsChecked = Checked(p.menuItem_defaultBG0);
            checkBox_bg1.IsChecked = Checked(p.menuItem_defaultBG1);
            checkBox_bg2.IsChecked = Checked(p.menuItem_defaultBG2);
            checkBox_bg3.IsChecked = Checked(p.menuItem_defaultBG3);

            checkBox_collision.IsChecked = Checked(p.menuItem_defaultClipCollision);
            checkBox_breakable.IsChecked = Checked(p.menuItem_defaultClipBreakable);
            checkBox_values.IsChecked = Checked(p.menuItem_defaultClipValues);

            checkBox_sprites.IsChecked = Checked(p.menuItem_defaultSprites);
            checkBox_spriteOutlines.IsChecked = Checked(p.menuItem_defaultSpriteOutlines);
            checkBox_doors.IsChecked = Checked(p.menuItem_defaultDoors);
            checkBox_scrolls.IsChecked = Checked(p.menuItem_defaultScrolls);
            checkBox_screenOutlines.IsChecked = Checked(p.menuItem_defaultScreens);
            checkBox_hideTooltips.IsChecked = Checked(p.menuItem_tooltips);
        }

        checkBox_hideAirValues.IsChecked = Program.Config.HideAirClipValues;

        radio_hex.IsChecked = Hex.ToHex;
        radio_dec.IsChecked = !Hex.ToHex;
        init = false;
    }

    private void SetValues()
    {
        FormMain p = Parent;
        if (p == null) return;
        p.menuItem_defaultBG0.IsChecked = checkBox_bg0.IsChecked == true;
        p.menuItem_defaultBG1.IsChecked = checkBox_bg1.IsChecked == true;
        p.menuItem_defaultBG2.IsChecked = checkBox_bg2.IsChecked == true;
        p.menuItem_defaultBG3.IsChecked = checkBox_bg3.IsChecked == true;

        p.menuItem_defaultClipCollision.IsChecked = checkBox_collision.IsChecked == true;
        p.menuItem_defaultClipBreakable.IsChecked = checkBox_breakable.IsChecked == true;
        p.menuItem_defaultClipValues.IsChecked = checkBox_values.IsChecked == true;

        p.menuItem_defaultSprites.IsChecked = checkBox_sprites.IsChecked == true;
        p.menuItem_defaultSpriteOutlines.IsChecked = checkBox_spriteOutlines.IsChecked == true;
        p.menuItem_defaultDoors.IsChecked = checkBox_doors.IsChecked == true;
        p.menuItem_defaultScrolls.IsChecked = checkBox_scrolls.IsChecked == true;
        p.menuItem_defaultScreens.IsChecked = checkBox_screenOutlines.IsChecked == true;
    }

    private void checkBox_ValueChanged(object sender, RoutedEventArgs e)
    {
        if (init) return;
        SetValues();
    }

    private void radio_hex_CheckedChanged(object sender, RoutedEventArgs e)
    {
        if (init) return;
        // the radio group raises the event for both buttons; only the "hex" button's state matters (same as the original handler)
        Hex.ToHex = radio_hex.IsChecked == true;
        Parent?.UpdateRoomNumbers();
    }

    private void checkBox_hideTooltips_CheckedChanged(object sender, RoutedEventArgs e)
    {
        // original has no init guard here
        bool hide = checkBox_hideTooltips.IsChecked == true;
        FormMain p = Parent;
        if (p == null) return;
        p.menuItem_tooltips.IsChecked = hide;
        p.HideTooltips(hide);
    }

    private void checkBox_hideAirValues_CheckedChanged(object sender, RoutedEventArgs e)
    {
        if (init) return;
        Program.Config.HideAirClipValues = checkBox_hideAirValues.IsChecked == true;
        Parent?.RedrawRoom();
    }

    private void checkBox_breakable_CheckedChanged(object sender, RoutedEventArgs e)
    {
        if (init) return;
        init = true;
        checkBox_values.IsChecked = false;
        init = false;
        checkBox_ValueChanged(sender, e);
    }

    private void checkBox_values_CheckedChanged(object sender, RoutedEventArgs e)
    {
        if (init) return;
        init = true;
        checkBox_breakable.IsChecked = false;
        init = false;
        checkBox_ValueChanged(sender, e);
    }
}

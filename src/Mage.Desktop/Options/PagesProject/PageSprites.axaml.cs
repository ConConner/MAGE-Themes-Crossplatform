using Avalonia.Controls;
using Avalonia.Interactivity;

namespace mage.Options.Pages;

public partial class PageSprites : UserControl, IReloadablePage
{
    private bool init = false;

    public PageSprites()
    {
        InitializeComponent();
        LoadPage();
        checkBox_allow_ff_sprites.IsCheckedChanged += checkBox_allow_ff_sprites_CheckedChanged;
    }

    public void LoadPage()
    {
        init = true;
        checkBox_allow_ff_sprites.IsChecked = Version.ProjectConfig.SpritesetAddMoreSprites;
        init = false;
        string spriteNum = Hex.ToString(0xFF);
        checkBox_allow_ff_sprites.Content = $"Allow usage of Sprite IDs up to {spriteNum} in Spriteset Editor";
    }

    private void checkBox_allow_ff_sprites_CheckedChanged(object sender, RoutedEventArgs e)
    {
        if (init) return;
        Version.ProjectConfig.SpritesetAddMoreSprites = checkBox_allow_ff_sprites.IsChecked == true;
    }
}

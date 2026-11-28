using Avalonia.Controls;
using Avalonia.Interactivity;

namespace mage.Options.Pages;

public partial class PageAdvanced : UserControl, IReloadablePage
{
    private bool init = false;

    public PageAdvanced()
    {
        InitializeComponent();
        LoadPage();
        checkBox_experimental.IsCheckedChanged += checkBox_experimental_CheckedChanged;
        checkBox_legacyEditors.IsCheckedChanged += checkBox_legacyEditors_CheckedChanged;
        checkBox_vibecoded.IsCheckedChanged += checkBox_vibecoded_CheckedChanged;
    }

    public void LoadPage()
    {
        // PORT-NOTE: the original read the values once in the constructor and LoadPage() was empty; reading them on every
        // show keeps the page in sync when the flags were changed elsewhere (e.g. the vibecoded menu).
        init = true;
        checkBox_experimental.IsChecked = AppState.ExperimentalFeaturesEnabled;
        checkBox_legacyEditors.IsChecked = AppState.LegacyEditors;
        checkBox_vibecoded.IsChecked = AppState.VibecodedFeatures;
        init = false;
    }

    private void checkBox_experimental_CheckedChanged(object sender, RoutedEventArgs e)
    {
        if (init) return;
        AppState.ExperimentalFeaturesEnabled = checkBox_experimental.IsChecked == true;
    }

    private void checkBox_legacyEditors_CheckedChanged(object sender, RoutedEventArgs e)
    {
        if (init) return;
        AppState.LegacyEditors = checkBox_legacyEditors.IsChecked == true;
    }

    private void checkBox_vibecoded_CheckedChanged(object sender, RoutedEventArgs e)
    {
        if (init) return;
        AppState.VibecodedFeatures = checkBox_vibecoded.IsChecked == true;
    }
}

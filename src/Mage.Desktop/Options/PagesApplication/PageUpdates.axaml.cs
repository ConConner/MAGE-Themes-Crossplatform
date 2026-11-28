using Avalonia.Controls;
using Avalonia.Interactivity;
using mage.Updates;

namespace mage.Options.Pages;

public partial class PageUpdates : UserControl, IReloadablePage
{
    private bool init = false;

    public PageUpdates()
    {
        InitializeComponent();
        LoadPage();
        checkBox_auto_update.IsCheckedChanged += checkBox_auto_update_CheckedChanged;
        checkBox_notifyMajor.IsCheckedChanged += checkBox_notifyMajor_CheckedChanged;
        button_checkNow.Click += button_checkNow_Click;
    }

    public void LoadPage()
    {
        init = true;
        checkBox_auto_update.IsChecked = AppState.Config.AutomaticallyCheckForUpdates;
        checkBox_notifyMajor.IsChecked = AppState.Config.OnlyNotifyOnMajor;
        checkBox_notifyMajor.IsEnabled = AppState.Config.AutomaticallyCheckForUpdates;
        init = false;
    }

    private void checkBox_auto_update_CheckedChanged(object sender, RoutedEventArgs e)
    {
        if (init) return;
        AppState.Config.AutomaticallyCheckForUpdates = checkBox_auto_update.IsChecked == true;
        checkBox_notifyMajor.IsEnabled = AppState.Config.AutomaticallyCheckForUpdates;
    }

    private void checkBox_notifyMajor_CheckedChanged(object sender, RoutedEventArgs e)
    {
        if (init) return;
        AppState.Config.OnlyNotifyOnMajor = checkBox_notifyMajor.IsChecked == true;
    }

    private void button_checkNow_Click(object sender, RoutedEventArgs e)
    {
        _ = new UpdateChecker().CheckAsync(true);
    }
}

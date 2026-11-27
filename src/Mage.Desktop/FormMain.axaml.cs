using Avalonia.Controls;
using Avalonia.Interactivity;
using mage.Platform;
using mage.UI;

namespace mage;

/// <summary>PLACEHOLDER main window (replaced by WP-Main): a menu bar with Debug → Control gallery.</summary>
public partial class FormMain : Window
{
    public static FormMain Instance { get; private set; }

    public FormMain()
    {
        InitializeComponent();
        Instance = this;
        NativeMenuHelper.AttachNativeMenu(this, menuStrip_main);   // macOS: system menu bar
        Closed += (_, _) => { if (Instance == this) Instance = null; };
    }

    private async void menuItem_open_Click(object sender, RoutedEventArgs e)
    {
        string path = await FileDialogs.OpenFileAsync(this, "Open ROM", "GBA ROM (*.gba)|*.gba|All files (*.*)|*.*");
        label_status.Text = path == null ? "Open cancelled" : "Selected: " + path;
    }

    private void menuItem_exit_Click(object sender, RoutedEventArgs e) => Close();

    private void menuItem_controlGallery_Click(object sender, RoutedEventArgs e)
        => WindowManager.ShowSingle<ControlGallery>(this);

    private void menuItem_messageBox_Click(object sender, RoutedEventArgs e)
    {
        DialogResult r = MessageBox.Show("Do you want to continue?", "Message box test", MessageBoxButtons.YesNoCancel, MessageBoxIcon.Question);
        label_status.Text = "Result: " + r;
    }

    private async void menuItem_about_Click(object sender, RoutedEventArgs e)
        => await MessageBoxAsync.Show(this, "MAGE - Metroid Advance Game Editor\n(placeholder window of the UI foundation)", "About", icon: MessageBoxIcon.Information);
}

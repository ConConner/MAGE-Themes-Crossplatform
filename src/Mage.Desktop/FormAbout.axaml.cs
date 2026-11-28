using Avalonia.Controls;
using Avalonia.Input;
using System;

namespace mage;

/// <summary>Port of <c>mage/FormAbout.cs</c>.</summary>
public partial class FormAbout : Window
{
    public FormAbout()
    {
        InitializeComponent();

        System.Version v = new System.Version(Program.Version);
        string vString = $"{v.Major}.{v.Minor}.{v.Build}";
        label_version.Text = $"Version 'Themes {vString}'\r\n\r\nCreated by biospark\r\nand ConConner";
    }

    private void linkLabel_clicked(object sender, PointerPressedEventArgs e)
    {
        var lbl = (TextBlock)sender;
        // original: Process.Start(new ProcessStartInfo(url) { UseShellExecute = true })
        _ = Launcher.LaunchUriAsync(new Uri(lbl.Text));
    }
}

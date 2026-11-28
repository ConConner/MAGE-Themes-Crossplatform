using Avalonia.Controls;
using Avalonia.Interactivity;
using mage.UI;
using System;

namespace mage.Updates;

/// <summary>"A new version is available" dialog of the update checker (port of <c>mage/Updates/FormUpdateAvailable.cs</c>).</summary>
public partial class FormUpdateAvailable : MageDialog
{
    string VersionTag;
    string DownloadURL;

    /// <summary>Test hook: replaces opening the browser (receives the url).</summary>
    public static Action<string> OpenUrlOverride { get; set; }

    public FormUpdateAvailable() : this("1.1.0", "https://github.com/ConConner/MAGE-Themes-Crossplatform/releases/latest") { }

    public FormUpdateAvailable(string version_tag, string version_url, bool hideSkip = false)
    {
        InitializeComponent();
        CancelButton = button_dismiss;

        label_mageVersion.Text = $"MAGE X Themes {version_tag}";
        this.VersionTag = version_tag;
        this.DownloadURL = version_url;

        textBox_description.Text = $"Version {version_tag} of MAGE X Themes is now available to download. " +
            $"\r\nView the release page to find a list of all new changes and bug fixes." +
            $"\r\n\r\nDo you want to download the newest version?";

        button_skip.IsVisible = !hideSkip;

        button_dismiss.Click += button_dismiss_Click;
        button_skip.Click += button_skip_Click;
        button_download.Click += button_download_Click;
        button_viewPage.Click += button_viewPage_Click;
    }

    private void button_dismiss_Click(object sender, RoutedEventArgs e) => Close();

    private void button_skip_Click(object sender, RoutedEventArgs e)
    {
        UpdateChecker.IgnoreVersion(VersionTag);   // Settings.updateCheckIgnoreVersions.Add(tag); Settings.Save()
        Close();
    }

    private void button_download_Click(object sender, RoutedEventArgs e)
    {
        OpenUrl(DownloadURL);
        Close();
    }

    private void button_viewPage_Click(object sender, RoutedEventArgs e)
    {
        OpenUrl("https://github.com/ConConner/MAGE-Themes-Crossplatform/releases/latest");
        Close();
    }

    private async void OpenUrl(string url)
    {
        if (OpenUrlOverride != null) { OpenUrlOverride(url); return; }
        try
        {
            if (Uri.TryCreate(url, UriKind.Absolute, out Uri uri) && TopLevel.GetTopLevel(this)?.Launcher is { } launcher)
            {
                if (await launcher.LaunchUriAsync(uri)) return;
            }
            // fallback: shell execute (Windows / macOS `open` / Linux xdg-open)
            System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo { FileName = url, UseShellExecute = true });
        }
        catch (Exception ex)
        {
            mage.Platform.MessageBox.Show($"Could not open {url}\n\n{ex.Message}", "Error", mage.Platform.MessageBoxButtons.OK, mage.Platform.MessageBoxIcon.Error);
        }
    }
}

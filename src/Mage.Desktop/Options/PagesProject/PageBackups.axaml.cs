using Avalonia;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Media;
using mage.Theming;
using mage.UI;
using mage.Utility;
using System;
using System.IO;

namespace mage.Options.Pages;

public partial class PageBackups : UserControl, IReloadablePage
{
    private bool init = false;

    public PageBackups()
    {
        InitializeComponent();
        char s = Path.DirectorySeparatorChar;
        checkBox_moveBackups.Content = $"Save Backups in a Backups{s} directory";
        checkBox_moveBackups.IsCheckedChanged += checkBox_moveBackups_CheckedChanged;
        // TextChanged is raised asynchronously in Avalonia; observing the property keeps the `init` guard working
        textBox_backupFormat.PropertyChanged += (_, e) => { if (e.Property == TextBox.TextProperty) textBox_backupFormat_TextChanged(); };
        checkBox_periodical.IsCheckedChanged += checkBox_periodical_CheckedChanged;
        comboBox_interval.SelectionChanged += comboBox_interval_SelectedIndexChanged;
    }

    public void LoadPage()
    {
        init = true;
        checkBox_moveBackups.IsChecked = Version.ProjectConfig.BackupsMoveIntoSeperateDirectory;
        textBox_backupFormat.Text = Version.ProjectConfig.BackupDateFormatString;
        checkBox_periodical.IsChecked = Version.ProjectConfig.BackupsCreatePeriodically;

        int selectedIndex = -1;
        switch (Version.ProjectConfig.BackupsAutoCreationInterval)
        {
            case 1: selectedIndex = 0; break;
            case 5: selectedIndex = 1; break;
            case 10: selectedIndex = 2; break;
            case 20: selectedIndex = 3; break;
            case 30: selectedIndex = 4; break;
            case 60: selectedIndex = 5; break;
            default: selectedIndex = -1; break;
        }
        comboBox_interval.SelectedIndex = selectedIndex;
        comboBox_interval.IsEnabled = label_interval.IsEnabled = checkBox_periodical.IsChecked == true;
        textBox_backupFormat.ClearValue(Avalonia.Controls.Primitives.TemplatedControl.BorderBrushProperty);
        init = false;
    }


    private bool validateDateTimeFormatString(string format)
    {
        DateTime time = DateTime.Now;
        try
        {
            _ = time.ToString(format);
            return true;
        }
        catch
        {
            return false;
        }
    }

    private void textBox_backupFormat_TextChanged()
    {
        if (init)
        {
            textBox_backupFormat.ClearValue(Avalonia.Controls.Primitives.TemplatedControl.BorderBrushProperty);
            return;
        }

        string text = textBox_backupFormat.Text ?? "";
        if (!validateDateTimeFormatString(text))
        {
            textBox_backupFormat.BorderBrush = Brushes.Red;
            return;
        }
        textBox_backupFormat.BorderBrush = (ThemeSwitcher.ProjectTheme?.AccentColor ?? System.Drawing.Color.Green).ToBrush();
        Version.ProjectConfig.BackupDateFormatString = text;
    }

    private void checkBox_moveBackups_CheckedChanged(object sender, RoutedEventArgs e)
    {
        if (init) return;
        Version.ProjectConfig.BackupsMoveIntoSeperateDirectory = checkBox_moveBackups.IsChecked == true;
    }

    private void checkBox_periodical_CheckedChanged(object sender, RoutedEventArgs e)
    {
        if (init) return;
        bool enabled = checkBox_periodical.IsChecked == true;
        comboBox_interval.IsEnabled = label_interval.IsEnabled = enabled;
        Version.ProjectConfig.BackupsCreatePeriodically = enabled;

        Version.BackupService?.Stop();
        if (enabled)
        {
            Version.BackupService = BackupService.FromMinutes(Version.ProjectConfig.BackupsAutoCreationInterval);
            Version.BackupService.Start();
        }
    }

    private void comboBox_interval_SelectedIndexChanged(object sender, SelectionChangedEventArgs e)
    {
        if (init) return;

        // Get interval
        int interval = 0;
        switch (comboBox_interval.SelectedIndex)
        {
            case 0: interval = 1; break;
            case 1: interval = 5; break;
            case 2: interval = 10; break;
            case 3: interval = 20; break;
            case 4: interval = 30; break;
            case 5: interval = 60; break;
            default: interval = 30; break;
        }
        Version.ProjectConfig.BackupsAutoCreationInterval = interval;

        // Update BackupService if enabled
        if (!Version.ProjectConfig.BackupsCreatePeriodically) return;
        Version.BackupService?.Stop();
        Version.BackupService = BackupService.FromMinutes(interval);
        Version.BackupService.Start();
    }
}

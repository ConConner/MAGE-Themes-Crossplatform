using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using mage.Properties;
using mage.Theming;
using mage.UI;
using System.IO;
using System.Linq;
using Xunit;

namespace mage.Desktop.Tests.WPMain;

public class SettingsPersistenceTests
{
    private static string SavedSelectedTheme()
        => System.Text.Json.JsonDocument.Parse(File.ReadAllText(Settings.SettingsFilePath)).RootElement.GetProperty("selectedTheme").GetString();

    [AvaloniaFact]
    public void ThemeChosenInTheStatusBarIsSavedImmediately()
    {
        TestUtil.CloseAllWindows();
        AppStartup.Initialize();
        string before = ThemeSwitcher.ProjectThemeName;
        var main = new FormMain();
        main.Show();
        HeadlessTestHelper.Pump();
        try
        {
            string other = before == ThemeSwitcher.StandardDarkThemeName ? ThemeSwitcher.StandardThemeName : ThemeSwitcher.StandardDarkThemeName;
            var items = ((MenuFlyout)main.Find<DropDownButton>("statusStrip_theme").Flyout).Items.OfType<MenuItem>();
            items.First(i => (string)i.Header == other).Fire();
            // written to disk right away, not only when the main window closes
            Assert.Equal(other, SavedSelectedTheme());

            // and restored by the start-up code
            Settings.Default.Reload();
            ThemeSwitcher.ProjectThemeName = before;
            AppStartup.LoadGlobalSettings();
            Assert.Equal(other, ThemeSwitcher.ProjectThemeName);
        }
        finally
        {
            ThemeSwitcher.ProjectThemeName = before;
            ThemeSwitcher.Persist();
            TestUtil.CloseAllWindows();
        }
    }
}

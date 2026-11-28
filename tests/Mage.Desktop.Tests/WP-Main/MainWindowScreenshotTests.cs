using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using mage.Theming;
using System.IO;
using Xunit;
using Xunit.Abstractions;

namespace mage.Desktop.Tests.WPMain;

public class MainWindowScreenshotTests
{
    private readonly ITestOutputHelper o;
    public MainWindowScreenshotTests(ITestOutputHelper o) { this.o = o; }

    [AvaloniaFact]
    public void ScreenshotsOfBrinstarRoom0()
    {
        if (HeadlessTestHelper.RomPath == null) return;
        string rom = MainTestHelper.CopyRom(out string dir);
        try
        {
            using var ui = new RecordingUi();
            ThemeManager.Apply(ThemeColors.StandardLight);
            var main = MainTestHelper.OpenMain(rom, 1150, 720);
            HeadlessTestHelper.Screenshot(main, "WP-Main/FormMain-light-z1.png");
            main.Find<CheckMenuItem>("menuItem_zoom200").Fire();
            HeadlessTestHelper.Screenshot(main, "WP-Main/FormMain-light-z2.png");
            ThemeManager.Apply(ThemeColors.StandardDark);
            HeadlessTestHelper.Screenshot(main, "WP-Main/FormMain-dark-z2.png");
            main.Find<CheckMenuItem>("menuItem_zoom100").Fire();
            HeadlessTestHelper.Screenshot(main, "WP-Main/FormMain-dark-z1.png");
            main.Close();
            ThemeManager.Apply(ThemeColors.StandardLight);
        }
        finally { Directory.Delete(dir, true); }
    }
}

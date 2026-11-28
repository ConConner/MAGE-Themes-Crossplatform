using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using mage.Theming;
using Xunit;
using Xunit.Abstractions;

namespace mage.Desktop.Tests.WPMain;

public class MainWindowScreenshotTests
{
    private readonly ITestOutputHelper o;
    public MainWindowScreenshotTests(ITestOutputHelper o) { this.o = o; }

    [AvaloniaFact]
    public void Screenshots()
    {
        TestUtil.CloseAllWindows();
        HeadlessTestHelper.WithRom(path =>
        {
            ThemeManager.Apply(ThemeColors.StandardLight);
            var main = new FormMain { Width = 1150, Height = 720 };
            main.Show();
            main.OpenROM(path);
            HeadlessTestHelper.Pump();
            HeadlessTestHelper.Screenshot(main, "WP-Main/FormMain-light-z1.png");
            ThemeManager.Apply(ThemeColors.StandardDark);
            HeadlessTestHelper.Pump();
            HeadlessTestHelper.Screenshot(main, "WP-Main/FormMain-dark-z1.png");
            main.Close();
        });
    }
}

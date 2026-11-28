using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Interactivity;
using mage.UI;
using System.Linq;
using Xunit;

namespace mage.Desktop.Tests;

public class FormMainTests
{
    [AvaloniaFact]
    public void MainWindowHasTheMenuBarOfTheOriginal()   // WP-Main replaced the placeholder window (was: Debug menu / control gallery)
    {
        TestUtil.CloseAllWindows();
        var main = new FormMain();
        main.Show();
        HeadlessTestHelper.Pump();
        Assert.Equal("MAGE X Themes", main.Title);

        var menu = main.FindControl<Menu>("menuStrip");
        Assert.NotNull(menu);
        var headers = menu.Items.OfType<MenuItem>().Select(m => (string)m.Header).ToList();
        Assert.Equal(new[] { "File", "Edit", "View", "Editors", "Tools", "Options", "Help" }, headers);

        HeadlessTestHelper.Screenshot(main, "formmain-empty.png");
        TestUtil.CloseAllWindows();
    }

    [AvaloniaFact]
    public void NativeMenuMirrorsTheMenuTree()
    {
        var menu = new Menu
        {
            Items =
            {
                new MenuItem
                {
                    Header = "_File",
                    Items =
                    {
                        new MenuItem { Header = "_Open", InputGesture = HotKeys.Parse("Ctrl+O") },
                        new Separator(),
                        new MenuItem { Header = "Check", ToggleType = MenuItemToggleType.CheckBox, IsChecked = true },
                    },
                },
            },
        };
        var native = NativeMenuHelper.Build(menu);
        var file = Assert.IsType<NativeMenuItem>(Assert.Single(native.Items));
        Assert.Equal("File", file.Header);
        Assert.Equal(3, file.Menu.Items.Count);
        var open = (NativeMenuItem)file.Menu.Items[0];
        Assert.Equal("Open", open.Header);
        Assert.Equal(HotKeys.Parse("Ctrl+O"), open.Gesture);
        Assert.IsType<NativeMenuItemSeparator>(file.Menu.Items[1]);
        var check = (NativeMenuItem)file.Menu.Items[2];
        Assert.True(check.IsChecked);

        int clicks = 0;
        ((MenuItem)menu.Items.OfType<MenuItem>().First().Items.OfType<MenuItem>().First()).Click += (_, _) => clicks++;
        // (click forwarding is exercised on macOS only)
        Assert.Equal(System.OperatingSystem.IsMacOS(), NativeMenuHelper.AttachNativeMenu(new Window(), menu));   // no-op on non-mac
    }
}

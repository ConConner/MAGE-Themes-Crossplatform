using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Layout;
using mage.Controls;
using mage.UI;
using Xunit;

namespace mage.Desktop.Tests;

/// <summary>A ContextMenu / ContextFlyout attached to a PixelCanvas opens on right click like on any control.</summary>
public class PixelCanvasContextMenuTests
{
    private static (Window, PixelCanvas) Host()
    {
        var canvas = new PixelCanvas
        {
            Source = Icons.Get("toolbar_save"),   // 16 x 16
            Zoom = 4,
            HorizontalAlignment = HorizontalAlignment.Left,
            VerticalAlignment = VerticalAlignment.Top,
        };
        var w = new Window { Width = 200, Height = 200, Content = canvas };
        w.Show();
        HeadlessTestHelper.Pump();
        return (w, canvas);
    }

    private static ContextMenu Menu() => new ContextMenu { Items = { new MenuItem { Header = "One" }, new MenuItem { Header = "Two" } } };

    [AvaloniaFact]
    public void AttachedContextMenuOpensOnRightClick()
    {
        var (w, c) = Host();
        var menu = Menu();
        c.ContextMenu = menu;
        int pressed = 0, released = 0;
        c.PixelPointerPressed += (_, e) => { if (e.IsRight) pressed++; };
        c.PixelPointerReleased += (_, e) => { if (e.IsRight) released++; };

        w.MouseDown(new Point(20, 20), MouseButton.Right);
        HeadlessTestHelper.Pump();
        w.MouseUp(new Point(20, 20), MouseButton.Right);
        HeadlessTestHelper.Pump();

        Assert.Equal(1, pressed);
        Assert.Equal(1, released);
        Assert.True(menu.IsOpen);
        menu.Close();
        w.Close();
    }

    [AvaloniaFact]
    public void AttachedContextFlyoutOpensOnRightClick()
    {
        var (w, c) = Host();
        var flyout = new MenuFlyout { Items = { new MenuItem { Header = "One" } } };
        c.ContextFlyout = flyout;

        w.MouseDown(new Point(20, 20), MouseButton.Right);
        w.MouseUp(new Point(20, 20), MouseButton.Right);
        HeadlessTestHelper.Pump();

        Assert.True(flyout.IsOpen);
        flyout.Hide();
        w.Close();
    }

    [AvaloniaFact]
    public void LeftClickDoesNotOpenTheContextMenu()
    {
        var (w, c) = Host();
        var menu = Menu();
        c.ContextMenu = menu;
        w.MouseDown(new Point(20, 20), MouseButton.Left);
        w.MouseUp(new Point(20, 20), MouseButton.Left);
        HeadlessTestHelper.Pump();
        Assert.False(menu.IsOpen);
        w.Close();
    }

    [AvaloniaFact]
    public void PixelPointerReleasedHandlerCanSuppressTheMenu()
    {
        var (w, c) = Host();
        var menu = Menu();
        c.ContextMenu = menu;
        c.PixelPointerReleased += (_, e) => { if (e.IsRight) e.Handled = true; };

        w.MouseDown(new Point(20, 20), MouseButton.Right);
        w.MouseUp(new Point(20, 20), MouseButton.Right);
        HeadlessTestHelper.Pump();

        Assert.False(menu.IsOpen);
        w.Close();
    }

    [AvaloniaFact]
    public void ContextRequestedIsRaisedOnceWithThePointerPosition()
    {
        var (w, c) = Host();
        int requested = 0;
        Point? at = null;
        c.ContextRequested += (_, e) => { requested++; e.TryGetPosition(c, out var p); at = p; };

        w.MouseDown(new Point(20, 24), MouseButton.Right);
        w.MouseUp(new Point(20, 24), MouseButton.Right);
        HeadlessTestHelper.Pump();

        Assert.Equal(1, requested);
        Assert.Equal(new Point(20, 24), at);
        w.Close();
    }
}

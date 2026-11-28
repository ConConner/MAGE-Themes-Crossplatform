using Avalonia.Controls;
using Avalonia.Interactivity;
using mage.Theming;
using System;
using System.IO;
using System.Linq;

namespace mage.Desktop.Tests.WpOptions;

internal static class OptionsTestUtil
{
    public const string ScreenDir = "WP-Options";

    public static string Shot(Window w, string name) => HeadlessTestHelper.Screenshot(w, Path.Combine(ScreenDir, name + ".png"));
    public static void Light() => ThemeManager.Apply(ThemeColors.StandardLight);
    public static void Dark() => ThemeManager.Apply(ThemeColors.StandardDark);

    /// <summary>Button / MenuItem / ToggleButton have no PerformClick: raises the click like a user.</summary>
    public static void Click(Control c)
    {
        if (c is MenuItem) c.RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
        else c.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        HeadlessTestHelper.Pump();
    }

    public static T Find<T>(Control root, string name) where T : Control
        => root.FindControl<T>(name) ?? throw new System.InvalidOperationException("control not found: " + name);

    /// <summary>Like <c>TestUtil.WhenShown</c> but polls with a timer (10 ms, up to 10 s): for windows that appear only after another nested dialog closed.</summary>
    public static void WhenShownLater<T>(Action<T> action) where T : Window
    {
        var timer = new Avalonia.Threading.DispatcherTimer { Interval = TimeSpan.FromMilliseconds(10) };
        int ticks = 0;
        timer.Tick += (_, _) =>
        {
            T w = mage.UI.WindowManager.GetOpen<T>().LastOrDefault();
            if (w == null)
            {
                if (++ticks > 1000) { timer.Stop(); throw new TimeoutException("window " + typeof(T).Name + " never appeared"); }
                return;
            }
            timer.Stop();
            action(w);
        };
        timer.Start();
    }
}

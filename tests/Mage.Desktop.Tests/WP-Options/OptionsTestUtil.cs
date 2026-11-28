using Avalonia.Controls;
using Avalonia.Interactivity;
using mage.Theming;
using System.IO;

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
}

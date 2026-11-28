using Avalonia.Controls;
using mage.Theming;
using System;
using System.IO;

namespace mage.Desktop.Tests.WpEditorsMisc;

/// <summary>Helpers shared by the WP-Editors-Misc tests.</summary>
internal static class MiscTestUtil
{
    public const string ScreenDir = "WP-Editors-Misc";

    /// <summary>Shows the window, renders it and writes /tmp/mage-screens/WP-Editors-Misc/&lt;name&gt;.png (never inside the repository).</summary>
    public static string Shot(Window w, string name)
        => HeadlessTestHelper.Screenshot(w, Path.Combine(ScreenDir, name + ".png"));

    public static void Light() => ThemeManager.Apply(ThemeColors.StandardLight);
    public static void Dark() => ThemeManager.Apply(ThemeColors.StandardDark);

    public static byte[] RomBytes(int offset, int length)
    {
        byte[] data = new byte[length];
        for (int i = 0; i < length; i++) data[i] = ROM.Stream.Read8(offset + i);
        return data;
    }

    /// <summary>Button/MenuItem have no PerformClick: raises the click event like a user click.</summary>
    public static void RaiseClick(this Window w, Control c)
    {
        if (c is MenuItem) c.RaiseEvent(new Avalonia.Interactivity.RoutedEventArgs(MenuItem.ClickEvent));
        else if (c is SplitButton sb) sb.RaiseEvent(new Avalonia.Interactivity.RoutedEventArgs(SplitButton.ClickEvent));
        else if (c is Avalonia.Controls.Primitives.ToggleButton tb && c is not null) { tb.RaiseEvent(new Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent)); }
        else c.RaiseEvent(new Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent));
    }
}

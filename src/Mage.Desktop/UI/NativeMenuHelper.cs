using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Interactivity;
using System;
using System.Linq;

namespace mage.UI;

/// <summary>
/// macOS shows the application menu in the system menu bar. <c>AttachNativeMenu</c> mirrors a regular Avalonia <see cref="Menu"/>
/// (which stays the single source of truth: define it once in XAML) into the window's <see cref="NativeMenu"/> on macOS and
/// hides the in-window menu. On all other systems it does nothing and returns false.
/// <code>
/// public FormMain() { InitializeComponent(); NativeMenuHelper.AttachNativeMenu(this, menu_main); }
/// </code>
/// Only Header, InputGesture, IsEnabled, IsChecked / ToggleType, separators, sub menus and Click are mirrored.
/// TODO-PORT: verify on macOS (the build server has none).
/// </summary>
public static class NativeMenuHelper
{
    public static bool AttachNativeMenu(Window window, Menu menu, bool force = false)
    {
        if (!force && !OperatingSystem.IsMacOS()) return false;
        var native = new NativeMenu();
        foreach (var item in menu.Items.OfType<object>())
            Convert(item, native);
        NativeMenu.SetMenu(window, native);
        menu.IsVisible = false;
        return true;
    }

    /// <summary>Builds the native menu for <paramref name="menu"/> (used by tests).</summary>
    public static NativeMenu Build(Menu menu)
    {
        var native = new NativeMenu();
        foreach (var item in menu.Items.OfType<object>())
            Convert(item, native);
        return native;
    }

    private static void Convert(object source, NativeMenu parent)
    {
        if (source is Separator) { parent.Items.Add(new NativeMenuItemSeparator()); return; }
        if (source is not MenuItem mi) return;

        var n = new NativeMenuItem { Header = StripAccess(mi.Header as string ?? mi.Header?.ToString() ?? "") };
        n.Gesture = mi.InputGesture;
        n.IsEnabled = mi.IsEnabled;
        mi.PropertyChanged += (_, e) =>
        {
            if (e.Property == InputElement.IsEnabledProperty) n.IsEnabled = mi.IsEnabled;
            else if (e.Property == MenuItem.HeaderProperty) n.Header = StripAccess(mi.Header?.ToString() ?? "");
            else if (e.Property == MenuItem.IsCheckedProperty && n.IsChecked != mi.IsChecked) n.IsChecked = mi.IsChecked;
        };
        if (mi.ToggleType != MenuItemToggleType.None)
        {
            n.ToggleType = (NativeMenuItemToggleType)(int)mi.ToggleType;
            n.IsChecked = mi.IsChecked;
            n.PropertyChanged += (_, e) =>
            {
                if (e.Property == NativeMenuItem.IsCheckedProperty && mi.IsChecked != n.IsChecked) mi.IsChecked = n.IsChecked;
            };
        }
        n.Click += (_, _) =>
        {
            if (mi.ToggleType == MenuItemToggleType.None)
                mi.RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
            else
                mi.RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
        };

        var children = mi.Items.OfType<object>().ToList();
        if (children.Count > 0)
        {
            n.Menu = new NativeMenu();
            foreach (var c in children) Convert(c, n.Menu);
        }
        parent.Items.Add(n);
    }

    private static string StripAccess(string header)
    {
        // "_File" / "Save _As" -> remove single underscores, "__" -> "_"
        var sb = new System.Text.StringBuilder();
        for (int i = 0; i < header.Length; i++)
        {
            if (header[i] == '_')
            {
                if (i + 1 < header.Length && header[i + 1] == '_') { sb.Append('_'); i++; }
                continue;
            }
            sb.Append(header[i]);
        }
        return sb.ToString();
    }
}

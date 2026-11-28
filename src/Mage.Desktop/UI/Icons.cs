using Avalonia;
using Avalonia.Controls;
using Avalonia.Markup.Xaml;
using Avalonia.Media.Imaging;
using Avalonia.Platform;
using System;
using System.Collections.Concurrent;
using System.IO;

namespace mage.UI;

/// <summary>
/// The images of <c>mage/Resources</c> (toolbar icons, shortcut icons, misc png) as cached Avalonia bitmaps.
/// All files live flat in <c>Assets/Icons/</c> under their original file name.
/// <code>Image img = new Image { Source = Icons.Get("toolbar_save") };    // "toolbar_save.png" works too</code>
/// In XAML: <c>&lt;Image Source="{ui:Icon toolbar_save}"/&gt;</c> with <c>xmlns:ui="using:mage.UI"</c>
/// (or <c>Source="avares://MAGE/Assets/Icons/toolbar_save.png"</c>).
/// </summary>
public static class Icons
{
    private const string Root = "avares://MAGE/Assets/Icons/";
    private static readonly ConcurrentDictionary<string, Bitmap> Cache = new(StringComparer.OrdinalIgnoreCase);
    private static WindowIcon appIcon;

    private static string Normalize(string name)
    {
        if (string.IsNullOrEmpty(name)) throw new ArgumentException("icon name is empty", nameof(name));
        return Path.HasExtension(name) ? name : name + ".png";
    }

    /// <summary>Bitmap of the resource with this file name (with or without ".png"). Throws if there is no such file.</summary>
    public static Bitmap Get(string name)
    {
        string file = Normalize(name);
        return Cache.GetOrAdd(file, f => new Bitmap(AssetLoader.Open(new Uri(Root + f))));
    }

    /// <summary>Like <see cref="Get"/> but returns null if the icon does not exist.</summary>
    public static Bitmap TryGet(string name)
    {
        try { return Get(name); }
        catch (Exception) { return null; }
    }

    public static bool Exists(string name) => AssetLoader.Exists(new Uri(Root + Normalize(name)));

    /// <summary>The application icon (<c>Assets/mage.ico</c>) for <c>Window.Icon</c>; null if it cannot be loaded.</summary>
    public static WindowIcon AppIcon
    {
        get
        {
            if (appIcon != null) return appIcon;
            try { appIcon = new WindowIcon(AssetLoader.Open(new Uri("avares://MAGE/Assets/mage.ico"))); }
            catch (Exception) { /* e.g. headless platform */ }
            return appIcon;
        }
    }
}

/// <summary>XAML markup extension: <c>Source="{ui:Icon toolbar_save}"</c>.</summary>
public sealed class IconExtension : MarkupExtension
{
    public IconExtension() { }
    public IconExtension(string name) { Name = name; }
    public string Name { get; set; }
    public override object ProvideValue(IServiceProvider serviceProvider) => Icons.Get(Name);
}

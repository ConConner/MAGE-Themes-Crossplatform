using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Interactivity;
using mage.Controls;
using mage.Theming;
using System;
using System.IO;
using System.Linq;

namespace mage.Desktop.Tests.GfxPal;

/// <summary>Helpers shared by the graphics / palette editor tests.</summary>
internal static class GfxPalSupport
{
    /// <summary>Tileset of Brinstar room 0 (area 1) of the test ROM.</summary>
    public static Tileset BrinstarTileset()
    {
        Header h = new Header(ROM.Stream, 1, 0);
        return new Tileset(ROM.Stream, h.tileset);
    }

    public static byte BrinstarTilesetId() => new Header(ROM.Stream, 1, 0).tileset;

    /// <summary>Position (window coordinates) of the centre of image pixel (x, y) of the canvas.</summary>
    public static Point WindowPoint(PixelCanvas canvas, Window w, int x, int y)
    {
        Point? p = canvas.TranslatePoint(new Point((x + 0.5) * canvas.Zoom, (y + 0.5) * canvas.Zoom), w);
        if (p == null) throw new InvalidOperationException("canvas is not attached");
        return p.Value;
    }

    public static void Click(Button b) => b.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
    public static void Click(SplitButton b) => b.RaiseEvent(new RoutedEventArgs(SplitButton.ClickEvent));

    public static void Down(PixelCanvas c, Window w, int x, int y, MouseButton b = MouseButton.Left, RawInputModifiers m = RawInputModifiers.None)
    {
        w.MouseDown(WindowPoint(c, w, x, y), b, m);
    }

    public static void Move(PixelCanvas c, Window w, int x, int y, RawInputModifiers m = RawInputModifiers.LeftMouseButton)
    {
        w.MouseMove(WindowPoint(c, w, x, y), m);
    }

    public static void Up(PixelCanvas c, Window w, int x, int y, MouseButton b = MouseButton.Left, RawInputModifiers m = RawInputModifiers.None)
    {
        w.MouseUp(WindowPoint(c, w, x, y), b, m);
    }

    public static void Key(Window w, Key key, RawInputModifiers m = RawInputModifiers.None)
    {
        w.KeyPress(key, m, (PhysicalKey)Enum.Parse(typeof(PhysicalKey), key.ToString()), null);
        w.KeyRelease(key, m, (PhysicalKey)Enum.Parse(typeof(PhysicalKey), key.ToString()), null);
    }

    /// <summary>
    /// Runs <paramref name="action"/> (posted to the dispatcher) as soon as a window of type <typeparamref name="T"/> opens.
    /// Unlike <c>TestUtil.WhenShown</c> this does not poll, so it also works when the dialog is opened from a simulated key / pointer event
    /// (the headless input helpers drain the dispatcher queue before delivering the event).
    /// </summary>
    public static void OnShown<T>(Action<T> action) where T : Window
    {
        EventHandler handler = null;
        handler = (_, _) =>
        {
            T w = mage.UI.WindowManager.GetOpen<T>().LastOrDefault();
            if (w == null) return;
            mage.UI.WindowManager.OpenWindowsChanged -= handler;
            Avalonia.Threading.Dispatcher.UIThread.Post(() => action(w), Avalonia.Threading.DispatcherPriority.Background);
        };
        mage.UI.WindowManager.OpenWindowsChanged += handler;
    }

    public static void Dark() => ThemeManager.Apply(ThemeColors.StandardDark);
    public static void Light() => ThemeManager.Apply(ThemeColors.StandardLight);

    public static string ScreenDir
    {
        get
        {
            string d = Path.Combine(HeadlessTestHelper.ScreenshotDirectory, "WP-Editors-GfxPal");
            Directory.CreateDirectory(d);
            return d;
        }
    }
}

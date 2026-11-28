using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.VisualTree;
using mage.Controls;
using mage.UI;
using mage.Desktop.Tests.WPMain;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Xunit;

namespace mage.Desktop.Tests.Audit;

/// <summary>Helpers of the final cross-window audit: windows are opened through the real menu items / buttons of the real <see cref="FormMain"/>.</summary>
internal static class AuditUtil
{
    public static string ScreenDir => Path.Combine(HeadlessTestHelper.ScreenshotDirectory, "Audit");

    public static bool HasRom => HeadlessTestHelper.RomPath != null;

    /// <summary>Runs <paramref name="body"/> with the real main window and the ROM loaded (copy of the test ROM, message boxes recorded).</summary>
    public static void WithMain(Action<FormMain, RecordingUi> body)
    {
        if (!HasRom) return;
        string rom = MainTestHelper.CopyRom(out string dir);
        var oldHandler = FileDialogs.TestHandler;
        FileDialogs.TestHandler = (kind, title, filter) => null;   // the headless platform has no file picker: every dialog is cancelled unless a test says otherwise
        try
        {
            using var ui = new RecordingUi();
            FormMain main = MainTestHelper.OpenMain(rom);
            main.SkipUnsavedChangesPrompt = true;
            try { body(main, ui); }
            finally
            {
                TestUtil.CloseAllWindows();
                Assert.DoesNotContain(ui.Messages, m => m.Contains("Exception", StringComparison.OrdinalIgnoreCase));
            }
        }
        finally
        {
            FileDialogs.TestHandler = oldHandler;
            try { Directory.Delete(dir, true); } catch { }
        }
    }

    /// <summary>Fires a menu item / button the way a click would; asserts that the control is enabled and visible like a user needs it to be.</summary>
    public static void Click(this Window w, string name)
    {
        if (Environment.GetEnvironmentVariable("MAGE_AUDIT_TRACE") != null) File.AppendAllText("/tmp/claude-1000/audit-trace.txt", w.GetType().Name + "." + name + "\n");
        Control c = w.FindControl<Control>(name) ?? throw new InvalidOperationException($"control '{name}' not found in {w.GetType().Name}");
        Assert.True(c.IsEffectivelyEnabled, $"{w.GetType().Name}.{name} is disabled");
        Assert.True(c.IsEffectivelyVisible || c is MenuItem, $"{w.GetType().Name}.{name} is not visible");
        switch (c)
        {
            case MenuItem mi: mi.RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent)); break;
            case Button b: b.RaiseEvent(new RoutedEventArgs(Button.ClickEvent)); break;
            default: throw new InvalidOperationException(c.GetType().Name + " cannot be clicked");
        }
        HeadlessTestHelper.Pump();
    }

    /// <summary>Closes every window except the main window.</summary>
    public static void CloseOthers(FormMain main)
    {
        foreach (Window x in WindowManager.OpenWindows.ToList()) if (!ReferenceEquals(x, main)) x.Close();
        HeadlessTestHelper.Pump();
    }

    /// <summary>
    /// For a modal dialog opened by the next call (which blocks in a nested dispatcher loop): once a window of <paramref name="type"/> is open, runs
    /// <paramref name="action"/> on it. If it never appears the loop would block the test forever, so after 15 seconds every other dialog is closed (failing the test).
    /// </summary>
    public static void WhenModalShown(Type type, Action<Window> action)
    {
        var clock = System.Diagnostics.Stopwatch.StartNew();
        void Try()
        {
            Window w = WindowManager.OpenWindows.LastOrDefault(x => x.GetType() == type);
            if (w == null)
            {
                if (clock.Elapsed > TimeSpan.FromSeconds(15))
                {
                    foreach (Window x in WindowManager.OpenWindows.Where(x => x is MageDialog).ToList()) x.Close();
                    return;
                }
                Avalonia.Threading.Dispatcher.UIThread.Post(Try, Avalonia.Threading.DispatcherPriority.Background);
                return;
            }
            action(w);
        }
        Avalonia.Threading.Dispatcher.UIThread.Post(Try, Avalonia.Threading.DispatcherPriority.Background);
    }

    public static T Opened<T>() where T : Window => WindowManager.GetOpen<T>().LastOrDefault();

    /// <summary>All pixel canvases below the window (editors show ROM graphics in them).</summary>
    public static List<PixelCanvas> Canvases(Window w) => w.GetVisualDescendants().OfType<PixelCanvas>().ToList();

    /// <summary>True when one of the canvases shows an image that is not a single flat colour (= really contains ROM graphics).</summary>
    public static bool ShowsGraphics(Window w)
    {
        foreach (PixelCanvas c in Canvases(w))
        {
            var img = c.Image;
            if (img == null || img.Width < 2 || img.Height < 2) continue;
            int first = img.GetPixel(0, 0).ToArgb();
            for (int y = 0; y < Math.Min(img.Height, 512); y++)
                for (int x = 0; x < Math.Min(img.Width, 512); x++)
                    if (img.GetPixel(x, y).ToArgb() != first) return true;
        }
        return false;
    }

    public static string Shot(Window w, string name)
    {
        HeadlessTestHelper.Pump();
        return HeadlessTestHelper.Screenshot(w, Path.Combine(ScreenDir, name + ".png"));
    }
}

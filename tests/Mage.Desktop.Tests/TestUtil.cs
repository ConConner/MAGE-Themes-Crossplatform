using Avalonia.Controls;
using Avalonia.Threading;
using mage.UI;
using System;
using System.Linq;

namespace mage.Desktop.Tests;

internal static class TestUtil
{
    /// <summary>
    /// Posts a job that waits (re-posting itself) until a window of type <typeparamref name="T"/> is open, then runs
    /// <paramref name="action"/> on it. Used to "click" a dialog that is shown by a call that blocks in a nested loop.
    /// </summary>
    public static void WhenShown<T>(Action<T> action) where T : Window
    {
        // time based deadline (a count of re-posts can run out in microseconds when the window appears after a thread pool hop)
        var clock = System.Diagnostics.Stopwatch.StartNew();
        void Try()
        {
            T w = WindowManager.GetOpen<T>().LastOrDefault();
            if (w == null)
            {
                if (clock.Elapsed > TimeSpan.FromSeconds(20)) throw new TimeoutException("window " + typeof(T).Name + " never appeared");
                Dispatcher.UIThread.Post(Try, DispatcherPriority.Background);
                return;
            }
            action(w);
        }
        Dispatcher.UIThread.Post(Try, DispatcherPriority.Background);
    }

    public static void CloseAllWindows()
    {
        foreach (Window w in WindowManager.OpenWindows.ToList()) w.Close();
        HeadlessTestHelper.Pump();
    }
}

internal static class RenderUtil
{
    /// <summary>Reads a pixel (straight alpha BGRA -> System.Drawing.Color) of a rendered frame.</summary>
    public static System.Drawing.Color PixelAt(Avalonia.Media.Imaging.Bitmap frame, int x, int y)
        => PixelAt(mage.UI.BitmapConversion.GetBgra32(frame, out int w, out _), w, x, y);

    public static System.Drawing.Color PixelAt(byte[] bgra, int width, int x, int y)
    {
        int i = (y * width + x) * 4;
        return System.Drawing.Color.FromArgb(bgra[i + 3], bgra[i + 2], bgra[i + 1], bgra[i]);
    }

    public static byte[] Capture(Avalonia.Controls.Window w, out int width, out int height)
    {
        if (!w.IsVisible) w.Show();
        HeadlessTestHelper.Pump();
        var frame = Avalonia.Headless.HeadlessWindowExtensions.CaptureRenderedFrame(w);
        return mage.UI.BitmapConversion.GetBgra32(frame, out width, out height);
    }
}

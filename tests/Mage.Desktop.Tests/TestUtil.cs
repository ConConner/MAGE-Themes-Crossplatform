using Avalonia.Controls;
using Avalonia.Threading;
using mage.UI;
using System;
using System.Linq;

namespace mage.Desktop.Tests;

internal static class TestUtil
{
    /// <summary>The raw modifier of <see cref="HotKeys.Primary"/>: Control, or Command (Meta) on macOS. Use it for shortcuts and Ctrl+wheel/click gestures.</summary>
    public static Avalonia.Input.RawInputModifiers Primary { get; } =
        OperatingSystem.IsMacOS() ? Avalonia.Input.RawInputModifiers.Meta : Avalonia.Input.RawInputModifiers.Control;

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

    /// <summary>
    /// Closes every open window. Editors that think they have unsaved changes ask "save changes?" when they are closed; with the real message box that
    /// would block the whole test run forever (nobody clicks it), so while the windows are closed every question is answered with "No" (= discard; "Yes" would write
    /// the leftovers of an earlier test into the ROM of the current one) and recorded in <see cref="UnexpectedPrompts"/> / on stderr so a window that is dirty without
    /// the test having edited it does not go unnoticed.
    /// </summary>
    public static void CloseAllWindows()
    {
        var guard = new DiscardingUi();
        try
        {
            foreach (Window w in WindowManager.OpenWindows.ToList())
            {
                guard.Current = w.GetType().Name;
                w.Close();
            }
            HeadlessTestHelper.Pump();
        }
        finally { guard.Dispose(); }
    }

    /// <summary>Questions that were asked while the test harness closed windows ("window: message").</summary>
    public static readonly System.Collections.Generic.List<string> UnexpectedPrompts = new();

    private sealed class DiscardingUi : mage.Platform.IUiServices, IDisposable
    {
        private readonly mage.Platform.IUiServices previous = mage.Platform.Ui.Services;
        public string Current = "?";
        public DiscardingUi() { mage.Platform.Ui.Services = this; }
        public void Dispose() => mage.Platform.Ui.Services = previous;
        public void Post(Action action) => previous.Post(action);
        public mage.Platform.DialogResult ShowMessage(string text, string caption, mage.Platform.MessageBoxButtons buttons, mage.Platform.MessageBoxIcon icon, mage.Platform.MessageBoxDefaultButton defaultButton)
        {
            // a test that installed its own fake (RecordingUi / FakeUi) keeps answering the questions
            if (previous is not mage.UI.AvaloniaUiServices) return previous.ShowMessage(text, caption, buttons, icon, defaultButton);
            string caller = new System.Diagnostics.StackTrace().GetFrames()
                .Select(f => f.GetMethod()).FirstOrDefault(m => m?.DeclaringType != null && m.DeclaringType.FullName.StartsWith("mage.Desktop.Tests") && m.Name != "CloseAllWindows" && m.Name != "ShowMessage")
                ?.DeclaringType?.FullName ?? "?";
            string line = $"{Current} asked '{caption}: {text}' while the test harness closed it (called from {caller})";
            lock (UnexpectedPrompts) UnexpectedPrompts.Add(line);
            Console.Error.WriteLine("[CloseAllWindows] " + line);
            try { System.IO.File.AppendAllText(System.IO.Path.Combine(HeadlessTestHelper.ScreenshotDirectory, "closeall-prompts.log"), DateTime.Now.ToString("s") + " " + line + "\n"); } catch { }
            return buttons is mage.Platform.MessageBoxButtons.YesNo or mage.Platform.MessageBoxButtons.YesNoCancel ? mage.Platform.DialogResult.No : mage.Platform.DialogResult.OK;
        }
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

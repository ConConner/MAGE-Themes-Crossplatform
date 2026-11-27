using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Threading;
using System;
using System.IO;

namespace mage.Desktop.Tests;

/// <summary>Shared constants and helpers for headless UI tests.</summary>
public static class HeadlessTestHelper
{
    /// <summary>Skip reason for tests that need the real <c>mage.Drawing</c> implementation (Bitmap bodies were API stubs when the UI foundation was written).
    /// Remove the Skip once Mage.Drawing is merged.</summary>
    public const string NeedsDrawing = "needs Mage.Drawing implementation";

    /// <summary>Directory for screenshots (never inside the repository: they may show ROM graphics).</summary>
    public static string ScreenshotDirectory { get; } = Environment.GetEnvironmentVariable("MAGE_SCREENSHOT_DIR") ?? "/tmp/mage-screens";

    /// <summary>Lets pending dispatcher jobs run and forces a render pass.</summary>
    public static void Pump()
    {
        for (int i = 0; i < 3; i++)
        {
            Dispatcher.UIThread.RunJobs();
            AvaloniaHeadlessPlatform.ForceRenderTimerTick();
        }
    }

    /// <summary>Shows the window (if needed), renders and writes a PNG of the rendered frame. Returns the file name.</summary>
    public static string Screenshot(Window window, string path)
    {
        if (!Path.IsPathRooted(path)) path = Path.Combine(ScreenshotDirectory, path);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        if (!window.IsVisible) window.Show();
        Pump();
        var frame = window.CaptureRenderedFrame();
        if (frame == null) throw new InvalidOperationException("Window.CaptureRenderedFrame() returned null (is Skia rendering enabled?)");
        frame.Save(path);
        return path;
    }

    /// <summary>
    /// Runs <paramref name="action"/> with a copy of the test ROM loaded into <c>ROM</c>/<c>Version</c> (env var MAGE_TEST_ROM_ZM).
    /// TODO-PORT: implement when Mage.Core has landed (copy the ROM to a temp dir, ROM.LoadROM, run, delete copy). Until then
    /// the action is not run.
    /// </summary>
    public static bool WithRom(Action action)
    {
        string rom = Environment.GetEnvironmentVariable("MAGE_TEST_ROM_ZM");
        if (string.IsNullOrEmpty(rom) || !File.Exists(rom)) return false;
        // TODO-PORT: copy to temp, load via Core, then: action();
        return false;
    }
}

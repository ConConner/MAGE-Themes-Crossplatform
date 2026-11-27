using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Threading;
using System;
using System.IO;
using mage;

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

    /// <summary>Env var that points to the Zero Mission (U) test ROM (read only - a copy is opened).</summary>
    public const string RomEnvVar = "MAGE_TEST_ROM_ZM";

    /// <summary>Path of the test ROM from <c>MAGE_TEST_ROM_ZM</c>, or null if not set / missing.</summary>
    public static string RomPath
    {
        get
        {
            string rom = Environment.GetEnvironmentVariable(RomEnvVar);
            return !string.IsNullOrEmpty(rom) && File.Exists(rom) ? rom : null;
        }
    }

    /// <summary>
    /// Runs <paramref name="action"/> with a copy of the test ROM (env var <c>MAGE_TEST_ROM_ZM</c>) loaded into <c>ROM</c> / <c>Version</c>
    /// exactly like <c>FormMain.OpenROM</c> does it (<c>ROM.CheckROM</c>, <c>ROM.Initialize</c>, <c>Version.LoadProject</c>, then
    /// <c>ROM.ResetEditedLists</c> like <c>InitializePart1</c>). The ROM is copied to a temp directory first (MAGE writes <c>.proj</c> / backups next to
    /// the ROM); the directory is deleted afterwards. Returns false (and does not run the action) when no ROM is available - the test then
    /// has nothing to check and should return ("skip").
    /// </summary>
    public static bool WithRom(Action action) => WithRom(_ => action());

    /// <summary><see cref="WithRom(Action)"/> that passes the path of the ROM copy to the action.</summary>
    public static bool WithRom(Action<string> action)
    {
        string rom = RomPath;
        if (rom == null) return false;

        string dir = Path.Combine(Path.GetTempPath(), "mage-desktop-test-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        string copy = Path.Combine(dir, "test.gba");
        try
        {
            File.Copy(rom, copy);
            byte[] file = File.ReadAllBytes(copy);
            if (!ROM.CheckROM(file, out string result)) throw new InvalidDataException(result);
            ROM.Initialize(file);
            Version.LoadProject(copy);
            ROM.ResetEditedLists();
            action(copy);
            return true;
        }
        finally
        {
            try { Directory.Delete(dir, true); } catch { /* best effort */ }
        }
    }
}

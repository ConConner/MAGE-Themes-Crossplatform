using System;
using System.IO;
using System.Runtime.CompilerServices;

namespace mage.Desktop.Tests;

/// <summary>
/// Redirects the settings file into a temp directory before anything touches <c>Settings.Default</c> (tests never write the user's settings).
/// The directory is private to the test process and deleted when it exits, so a run never starts with the settings (recent files, config, ...)
/// left over by an earlier run: every run is hermetic.
/// </summary>
internal static class TestEnvironment
{
    [ModuleInitializer]
    internal static void Init()
    {
        if (Environment.GetEnvironmentVariable("MAGE_CONFIG_DIR") != null) return;
        string dir = Path.Combine(Path.GetTempPath(), "mage-desktop-tests-config-" + Environment.ProcessId);
        Directory.CreateDirectory(dir);
        Environment.SetEnvironmentVariable("MAGE_CONFIG_DIR", dir);
        AppDomain.CurrentDomain.ProcessExit += (_, _) =>
        {
            try { Directory.Delete(dir, true); } catch { /* best effort */ }
        };
    }
}

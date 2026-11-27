using System;
using System.IO;
using System.Runtime.CompilerServices;

namespace mage.Desktop.Tests;

/// <summary>Redirects the settings file into a temp directory before anything touches <c>Settings.Default</c> (tests never write the user's settings).</summary>
internal static class TestEnvironment
{
    [ModuleInitializer]
    internal static void Init()
    {
        if (Environment.GetEnvironmentVariable("MAGE_CONFIG_DIR") != null) return;
        string dir = Path.Combine(Path.GetTempPath(), "mage-desktop-tests-config");
        Directory.CreateDirectory(dir);
        Environment.SetEnvironmentVariable("MAGE_CONFIG_DIR", dir);
    }
}

using System.IO;
using System.Linq;
using Xunit;

namespace mage.Core.Tests;

public class EmulatorLaunchTests
{
    private static string MakeBundle(TempDir dir, string name, string plistExecutable, string exeFile)
    {
        string bundle = Path.Combine(dir.Path, name + ".app");
        Directory.CreateDirectory(Path.Combine(bundle, "Contents", "MacOS"));
        if (plistExecutable != null)
            File.WriteAllText(Path.Combine(bundle, "Contents", "Info.plist"),
                $"<?xml version=\"1.0\"?>\n<plist version=\"1.0\"><dict>\n  <key>CFBundleName</key><string>{name}</string>\n" +
                $"  <key>CFBundleExecutable</key>\n  <string>{plistExecutable}</string>\n</dict></plist>");
        if (exeFile != null) File.WriteAllText(Path.Combine(bundle, "Contents", "MacOS", exeFile), "");
        return bundle;
    }

    [Fact]
    public void AppBundleStartsTheExecutableInsideWithTheRom()
    {
        using var dir = new TempDir();
        string bundle = MakeBundle(dir, "Mesen", "Mesen", "Mesen");
        // the macOS picker returns bundles with a trailing slash
        var psi = Test.CreateEmulatorStartInfo(bundle + "/", "/roms/my hack.gba");
        Assert.Equal(Path.Combine(bundle, "Contents", "MacOS", "Mesen"), psi.FileName);
        Assert.Equal(new[] { "/roms/my hack.gba" }, psi.ArgumentList.ToArray());
        Assert.False(psi.UseShellExecute);
    }

    [Fact]
    public void BundleExecutableComesFromInfoPlist()
    {
        using var dir = new TempDir();
        string bundle = MakeBundle(dir, "mGBA", "mGBA-bin", "mGBA-bin");
        Assert.Equal(Path.Combine(bundle, "Contents", "MacOS", "mGBA-bin"), Test.GetBundleExecutable(bundle));
    }

    [Fact]
    public void BundleWithoutExecutableFallsBackToOpenNewInstance()
    {
        using var dir = new TempDir();
        string bundle = MakeBundle(dir, "Broken", null, null);
        var psi = Test.CreateEmulatorStartInfo(bundle, "/roms/zm.gba");
        Assert.Equal("open", psi.FileName);
        Assert.Equal(new[] { "-n", "-a", bundle, "--args", "/roms/zm.gba" }, psi.ArgumentList.ToArray());
    }

    [Fact]
    public void RealMacAppBundleResolvesItsExecutable()
    {
        // only on macOS (CI runs it there): a system app bundle, which may have a binary Info.plist
        string calculator = "/System/Applications/Calculator.app";
        if (!System.OperatingSystem.IsMacOS() || !Directory.Exists(calculator)) return;
        Assert.True(Test.IsMacAppBundle(calculator));
        string exe = Test.GetBundleExecutable(calculator);
        Assert.NotNull(exe);
        Assert.True(File.Exists(exe), exe);
        Assert.Equal(exe, Test.CreateEmulatorStartInfo(calculator + "/", "/tmp/x.gba").FileName);
    }

    [Fact]
    public void PlainExecutableIsStartedDirectly()
    {
        var psi = Test.CreateEmulatorStartInfo("/usr/bin/mgba-qt", "/roms/zm.gba");
        Assert.Equal("/usr/bin/mgba-qt", psi.FileName);
        Assert.Equal(new[] { "/roms/zm.gba" }, psi.ArgumentList.ToArray());
    }

    [Theory]
    [InlineData("/Applications/Mesen.app/", "/Applications/Mesen.app")]
    [InlineData("/Applications/Mesen.app", "/Applications/Mesen.app")]
    [InlineData(@"C:\Emus\mGBA.exe", @"C:\Emus\mGBA.exe")]
    [InlineData("/", "/")]
    [InlineData("", "")]
    [InlineData(null, null)]
    public void EmulatorPathsLoseTheTrailingSeparator(string path, string expected)
    {
        Assert.Equal(expected, Test.NormalizeEmulatorPath(path));
    }
}

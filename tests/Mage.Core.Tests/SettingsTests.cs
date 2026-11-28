using mage.Properties;
using System;
using System.Collections.Specialized;
using System.IO;
using Xunit;

namespace mage.Core.Tests;

public class SettingsTests : IDisposable
{
    private readonly TempDir dir = new();
    private readonly string oldEnv = Environment.GetEnvironmentVariable("MAGE_CONFIG_DIR");

    public SettingsTests()
    {
        Environment.SetEnvironmentVariable("MAGE_CONFIG_DIR", dir.Path);
        Settings.Default.Reload();
    }

    public void Dispose()
    {
        Environment.SetEnvironmentVariable("MAGE_CONFIG_DIR", oldEnv);
        Settings.Default.Reload();
        dir.Dispose();
    }

    [Fact]
    public void DefaultsMatchOriginalSettingsFile()
    {
        Settings s = Settings.Default;
        Assert.True(s.viewBG0 && s.viewBG1 && s.viewBG2 && s.viewBG3);
        Assert.True(s.viewSprites && s.viewSpriteOutlines && s.viewDoors);
        Assert.False(s.viewScrolls);
        Assert.False(s.viewScreenOutlines);
        Assert.True(s.hexadecimal);
        Assert.False(s.tooltips);
        Assert.Equal(0, s.zoom);
        Assert.Equal("default", s.soundPackName);
        Assert.Equal((ushort)0, s.bg3color);
        Assert.False(s.experimentalFeatures);
        Assert.False(s.legacyEditors);
        Assert.False(s.vibecodedFeatures);
        Assert.True(s.UpgradeRequired);
        Assert.Equal("", s.emulatorPath);
        Assert.Equal("", s.config);
        Assert.Null(s.recentFiles);
        Assert.Null(s.updateCheckIgnoreVersions);
    }

    [Fact]
    public void JsonRoundTrip()
    {
        Settings s = Settings.Default;
        s.viewBG2 = false;
        s.zoom = 3;
        s.emulatorPath = Path.Combine("some", "emu", "mgba");
        s.bg3color = 0x7C1F;
        s.themes = "{\"a\":1}";
        s.recentFiles = new StringCollection { "a.gba", "b.gba" };
        s.updateCheckIgnoreVersions = new StringCollection { "1.2.3" };
        s.UpgradeRequired = false;
        s.Save();

        Assert.True(File.Exists(Path.Combine(dir.Path, "settings.json")));

        // change in memory, then reload from disk
        s.zoom = 0;
        s.viewBG2 = true;
        s.recentFiles = null;
        s.Reload();

        Assert.False(s.viewBG2);
        Assert.Equal(3, s.zoom);
        Assert.Equal(Path.Combine("some", "emu", "mgba"), s.emulatorPath);
        Assert.Equal((ushort)0x7C1F, s.bg3color);
        Assert.Equal("{\"a\":1}", s.themes);
        Assert.Equal(new[] { "a.gba", "b.gba" }, ToArray(s.recentFiles));
        Assert.Equal(new[] { "1.2.3" }, ToArray(s.updateCheckIgnoreVersions));
        Assert.False(s.UpgradeRequired);
    }

    [Fact]
    public void FirstLoadOfTheProcessReadsRecentFiles()
    {
        // Regression: Settings.Default is created by a static initialiser that ran before the JSON options existed, so the first load of
        // a process could not read a non-empty recentFiles (StringCollection) - after opening a ROM every setting was lost at the next start.
        // A fresh AssemblyLoadContext gives Mage.Core a fresh static state, i.e. a real "first load".
        var s = Settings.Default;
        s.recentFiles = new StringCollection { "/roms/zm.gba", "/roms/mf.gba" };
        s.selectedTheme = "Mage Dark";
        s.zoom = 2;
        Assert.True(s.Save());

        var alc = new System.Runtime.Loader.AssemblyLoadContext("fresh-settings", isCollectible: true);
        try
        {
            var asm = alc.LoadFromAssemblyPath(typeof(Settings).Assembly.Location);
            var type = asm.GetType("mage.Properties.Settings")!;
            Assert.NotSame(typeof(Settings), type);
            object fresh = type.GetProperty("Default")!.GetValue(null)!;
            Assert.Null(type.GetProperty("LoadError")!.GetValue(null));
            var recent = (StringCollection)type.GetProperty("recentFiles")!.GetValue(fresh)!;
            Assert.Equal(new[] { "/roms/zm.gba", "/roms/mf.gba" }, System.Linq.Enumerable.Cast<string>(recent));
            Assert.Equal("Mage Dark", type.GetProperty("selectedTheme")!.GetValue(fresh));
            Assert.Equal(2, type.GetProperty("zoom")!.GetValue(fresh));
        }
        finally { alc.Unload(); }
    }

    [Fact]
    public void UnreadableFileIsKeptAndReported()
    {
        string file = Path.Combine(dir.Path, "settings.json");
        File.WriteAllText(file, "{ \"zoom\": \"not a number\" }");
        Settings.Default.Reload();
        Assert.NotNull(Settings.LoadError);
        Assert.Equal(0, Settings.Default.zoom);
        Assert.Equal("{ \"zoom\": \"not a number\" }", File.ReadAllText(Path.Combine(dir.Path, "settings.unreadable.json")));
    }

    [Fact]
    public void FailingSaveIsReported()
    {
        // the settings folder is a file -> the save must fail visibly (it used to be silent)
        string blocker = Path.Combine(dir.Path, "blocked");
        File.WriteAllText(blocker, "");
        Environment.SetEnvironmentVariable("MAGE_CONFIG_DIR", blocker);
        string reported = null;
        Action<string> handler = e => reported = e;
        Settings.SaveFailed += handler;
        try
        {
            Assert.False(Settings.Default.Save());
            Assert.NotNull(reported);
            Assert.Contains("blocked", reported);
            Assert.Equal(reported, Settings.Default.LastSaveError);
        }
        finally
        {
            Settings.SaveFailed -= handler;
            Environment.SetEnvironmentVariable("MAGE_CONFIG_DIR", dir.Path);
        }
        Assert.True(Settings.Default.Save());
        Assert.Null(Settings.Default.LastSaveError);
    }

    [Fact]
    public void CorruptFileYieldsDefaults()
    {
        File.WriteAllText(Path.Combine(dir.Path, "settings.json"), "{ this is not json");
        Settings s = Settings.Default;
        s.zoom = 2;
        s.Reload();
        Assert.Equal(0, s.zoom);
        Assert.True(s.hexadecimal);
    }

    [Fact]
    public void MissingFileYieldsDefaults()
    {
        Settings s = Settings.Default;
        s.zoom = 2;
        s.Reload();
        Assert.Equal(0, s.zoom);
    }

    [Fact]
    public void UpgradeIsNoOp()
    {
        Settings.Default.Upgrade();
        Assert.True(Settings.Default.UpgradeRequired);
    }

    private static string[] ToArray(StringCollection c)
    {
        string[] a = new string[c.Count];
        c.CopyTo(a, 0);
        return a;
    }
}

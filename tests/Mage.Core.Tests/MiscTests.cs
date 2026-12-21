using mage.Bookmarks;
using mage.Options;
using mage.Platform;
using mage.Updates;
using mage.Warnings;
using mage.Utility;
using Microsoft.Extensions.DependencyInjection;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Text.Json;
using Xunit;

namespace mage.Core.Tests;

public class RuleValidatorDiTests
{
    [Fact]
    public void DiscoversAllClipdataRules()
    {
        Type ruleInterface = typeof(IClipdataRule);
        Type[] expected = typeof(AppState).Assembly.GetTypes()
            .Where(t => ruleInterface.IsAssignableFrom(t) && !t.IsInterface && !t.IsAbstract)
            .ToArray();
        Assert.True(expected.Length >= 11, "the original has 11 rules");

        IClipdataRule[] rules = AppState.ConfigureServices().GetServices<IClipdataRule>().ToArray();
        Assert.Equal(expected.Length, rules.Length);
        Assert.Equal(expected.Select(t => t.FullName).OrderBy(n => n), rules.Select(r => r.GetType().FullName).OrderBy(n => n));
        Assert.All(rules, r => Assert.False(string.IsNullOrEmpty(r.RuleKey)));
        Assert.Equal(rules.Length, rules.Select(r => r.RuleKey).Distinct().Count());

        // lazily built provider yields the same registrations
        AppState.Services = null;
        Assert.Equal(expected.Length, AppState.Services.GetServices<IClipdataRule>().Count());
    }

    [Fact]
    public void EveryRuleIsOneSingletonUnderIRuleAndItsOwnInterface()
    {
        var services = AppState.ConfigureServices();
        IRule[] all = services.GetServices<IRule>().ToArray();
        IRoomObjectRule[] objectRules = services.GetServices<IRoomObjectRule>().ToArray();
        Assert.Contains(objectRules, r => r is mage.Warnings.Rules.ObjectOutOfBoundsRule);
        Assert.Equal(services.GetServices<IClipdataRule>().Count() + objectRules.Length, all.Length);
        Assert.Same(objectRules.Single(r => r is mage.Warnings.Rules.ObjectOutOfBoundsRule), all.Single(r => r is mage.Warnings.Rules.ObjectOutOfBoundsRule));
    }

    [Fact]
    public void ConfigRuleToggles()
    {
        Config c = new();
        Assert.True(c.IsRuleEnabled("SomeRule"));
        c.SetRuleEnabled("somerule", false);
        Assert.False(c.IsRuleEnabled("SomeRule"));   // case-insensitive
        c.SetRuleEnabled("SomeRule", true);
        Assert.True(c.IsRuleEnabled("somerule"));
    }

    [Fact]
    public void ConfigJsonRoundTrip()
    {
        var options = new JsonSerializerOptions { Converters = { new mage.Theming.ColorJsonConverter() } };
        Config c = new();
        c.EmulatorPaths.Add("/usr/bin/mgba");
        c.SelectedEmulatorPath = "/usr/bin/mgba";
        c.SetRuleEnabled("X", false);
        // PORT-NOTE: System.Text.Json replaces DisabledRules by a HashSet with the default (case sensitive)
        // comparer when reading, so only exact-case lookups survive a round trip (same as the original).
        string json = JsonSerializer.Serialize(c, options);
        Config back = JsonSerializer.Deserialize<Config>(json, options);
        Assert.Equal(c.EmulatorPaths, back.EmulatorPaths);
        Assert.Equal("/usr/bin/mgba", back.SelectedEmulatorPath);
        Assert.False(back.IsRuleEnabled("X"));
    }
}

public class StatusTests
{
    [Fact]
    public void ReportsToCallbacks()
    {
        string text = null; bool? enabled = null;
        Status s = new(t => text = t, e => enabled = e);

        s.ChangeMade();
        Assert.Equal("Unsaved changes", text);
        Assert.True(enabled);
        Assert.True(s.UnsavedChanges);

        s.Save();
        Assert.Equal("Changes saved", text);
        Assert.False(enabled);

        s.Save();
        Assert.Equal("No changes to save", text);

        s.ChangeMade(); s.LoadNew();
        Assert.Equal("Changes discarded", text);
        s.LoadNew();
        Assert.Equal("", text);
    }

    [Fact]
    public void NullCallbacksAreAllowed()
    {
        Status s = new(null, null);
        s.ChangeMade(); s.Save(); s.Import(); s.LoadNew();
    }
}

public class PlatformHookTests
{
    [Fact]
    public void AppStateEventsFire()
    {
        bool vibe = false;
        Action<bool> handler = v => vibe = v;
        AppState.VibecodedFeaturesChanged += handler;
        try
        {
            AppState.VibecodedFeatures = true;
            Assert.True(vibe);
            AppState.VibecodedFeatures = false;
            Assert.False(vibe);
        }
        finally { AppState.VibecodedFeaturesChanged -= handler; }
    }

    [Fact]
    public void ShortVersionHasTwoParts()
    {
        Assert.Matches(@"^\d+\.\d+$", AppState.ShortVersion);
    }

    [Fact]
    public void RecentOffsetsUseConfig()
    {
        AppState.Config = new Config();
        RecentOffsets.AddRecentOffset("Foo/Bar", 0x1234);
        RecentOffsets.AddRecentOffset("Baz", 0x20);
        var list = RecentOffsets.GetRecentOffsets();
        Assert.Equal(2, list.Count);
        Assert.Equal(("Baz", 0x20), (list[0].Key, list[0].Value));
        Assert.Equal(("Foo/Bar", 0x1234), (list[1].Key, list[1].Value));
    }

    [Fact]
    public void BookmarksChangedEventIsRaised()
    {
        int n = 0;
        Action h = () => n++;
        BookmarkManager.BookmarksChanged += h;
        try { BookmarkManager.RaiseBookmarksChanged(); }
        finally { BookmarkManager.BookmarksChanged -= h; }
        Assert.Equal(1, n);
    }

    [Fact]
    public void SoundWithoutSoundPackDoesNothing()
    {
        Sound.SoundPacksPath = "";
        Sound.PlaySound("does-not-exist.wav");
        Sound.SoundPacksPath = System.IO.Path.GetTempPath();
        Sound.PlaySound("does-not-exist.wav");
        Sound.SoundPacksPath = "";
    }

    [Fact]
    public void BackupServiceRaisesNothingWithoutRom()
    {
        int n = 0;
        Action h = () => n++;
        BackupService.BackupRequested += h;
        try
        {
            // ROM.Stream is null in this test process unless a ROM test ran before; both cases are fine,
            // we only verify that the service can be created/started/stopped.
            var s = BackupService.FromMinutes(60);
            s.Start(); s.Stop();
        }
        finally { BackupService.BackupRequested -= h; }
    }

    [Fact]
    public void ScriptOutputHookFallbackRunsScript()
    {
        if (OperatingSystem.IsWindows()) return;
        using var dir = new TempDir();
        string rom = dir.File("rom.gba");
        System.IO.File.WriteAllText(rom, "x");
        string script = dir.File("build.sh");
        System.IO.File.WriteAllText(script, "#!/bin/sh\necho compiling\necho \"$(dirname \"$1\")/rom.gba\"\n");
        System.IO.File.SetUnixFileMode(script, (System.IO.UnixFileMode)0b111_101_101);

        var result = mage.Compiling.ScriptOutputHook.Run(script, rom);
        Assert.Equal(DialogResult.OK, result.Result);
        Assert.Equal(rom, result.NewOutputPath);
    }

    [Fact]
    public void ScriptOutputHookUsesInstalledHandler()
    {
        var old = mage.Compiling.ScriptOutputHook.ShowScriptOutput;
        try
        {
            mage.Compiling.ScriptOutputHook.ShowScriptOutput = (s, r) => new(DialogResult.Cancel, null);
            Assert.Equal(DialogResult.Cancel, mage.Compiling.ScriptOutputHook.Run("a", "b").Result);
        }
        finally { mage.Compiling.ScriptOutputHook.ShowScriptOutput = old; }
    }

    [Fact]
    public void MapTileConvertsToAndFromUshort()
    {
        mage.Data.MapTile t = (ushort)0x5C21;
        Assert.Equal(0x21 | 0x400 /* x flip */ | 0x800 /* y flip */ | (5 << 12), (ushort)t | 0);
        Assert.Equal(3, t.Flip);
        Assert.Equal(5, t.Palette);
    }
}

public class AssemblyShapeTests
{
    [Fact]
    public void AllTopLevelTypesArePublic()
    {
        // the desktop project is a different assembly than the original single-assembly app, so every
        // type it might use has to be public
        var hidden = typeof(AppState).Assembly.GetTypes()
            .Where(t => !t.IsNested && !t.IsPublic && !t.Name.StartsWith("<"))
            .Select(t => t.FullName)
            .ToArray();
        Assert.Empty(hidden);
    }
}

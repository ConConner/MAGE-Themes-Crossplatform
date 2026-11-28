using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using mage.UI;
using System;
using System.IO;
using System.Linq;
using Xunit;

namespace mage.Desktop.Tests;

/// <summary>Checks of the window stubs created by WP-Integration (docs/UI-API.md is their contract).</summary>
public class StubTests
{
    private static string RepoRoot()
    {
        string dir = AppContext.BaseDirectory;
        while (dir != null && !File.Exists(Path.Combine(dir, "MAGE.Crossplatform.sln"))) dir = Path.GetDirectoryName(dir);
        return dir;
    }

    private static readonly string[] Owners =
    {
        "WP-Main", "WP-Editors-GfxPal", "WP-Editors-Tiles", "WP-Editors-Sprites", "WP-Editors-Samus", "WP-Editors-Misc", "WP-Tools", "WP-Options",
    };

    [Fact]
    public void StubsExistAndHaveAKnownOwner()
    {
        var stubs = StubInfo.AllStubTypes().ToList();
        Assert.True(stubs.Count >= 60, "expected the remaining stubs, found " + stubs.Count);   // (windows leave this list when their work package ports them)
        foreach (Type t in stubs)
            Assert.Contains(StubInfo.OwnerOf(t), Owners);
        // a few that other windows depend on
        foreach (string n in new[] { "FormMain", "RoomView", "FormOption", "FormBookmarks", "FormPaletteNew", "FormTileTableNew", "HelpViewer" })
            Assert.Contains(stubs, t => t.Name == n);
    }

    [Fact]
    public void EveryStubIsDocumentedAndHasTheHeaderComment()
    {
        string root = RepoRoot();
        Assert.NotNull(root);
        string doc = File.ReadAllText(Path.Combine(root, "docs", "UI-API.md"));
        foreach (Type t in StubInfo.AllStubTypes())
        {
            Assert.True(doc.Contains("### `" + t.Name + "`"), t.Name + " is missing in docs/UI-API.md");
            Assert.True(doc.Contains("`" + t.Namespace + "." + t.Name + "`"), t.Name + ": namespace missing in docs/UI-API.md");
        }

        // every stub source file starts with the header comment
        string src = Path.Combine(root, "src", "Mage.Desktop");
        var files = Directory.GetFiles(src, "*.cs", SearchOption.AllDirectories).Where(f => !f.Contains(Path.DirectorySeparatorChar + "obj" + Path.DirectorySeparatorChar));
        int found = 0;
        foreach (string f in files)
        {
            string text = File.ReadAllText(f);
            if (!text.Contains("[Stub(\"")) continue;
            found++;
            Assert.StartsWith("// STUB (WP-Integration): replaced by WP-", text);
            Assert.Contains("they are used by:", text.Substring(0, text.IndexOf('\n')));
        }
        Assert.True(found >= 60);
    }

    private static void ConstructEverything()
    {
        TestUtil.CloseAllWindows();
        var main = new FormMain();
        int constructed = 0;
        foreach (Type t in StubInfo.AllStubTypes().OrderBy(t => t.Name))
        {
            if (t.IsInterface) continue;
            object instance = StubInfo.Instantiate(t);
            Assert.True(instance != null, "could not construct " + t.Name);
            Assert.Equal(t, instance.GetType());
            // every stub ctor overload must be callable with default arguments and must not throw
            foreach (var ctor in t.GetConstructors().Where(c => c.GetParameters().Length > 0 && c.GetParameters().All(p => p.ParameterType != typeof(Type))))
            {
                var args = ctor.GetParameters().Select(p =>
                    p.ParameterType == typeof(FormMain) ? main :
                    p.ParameterType == typeof(string) ? "" :
                    p.ParameterType.IsArray ? Array.CreateInstance(p.ParameterType.GetElementType(), new int[p.ParameterType.GetArrayRank()]) :
                    p.ParameterType == typeof(System.Collections.Generic.List<Options.OptionsPage>) ? new System.Collections.Generic.List<Options.OptionsPage>() :
                    p.ParameterType.IsValueType && Nullable.GetUnderlyingType(p.ParameterType) == null ? Activator.CreateInstance(p.ParameterType) : null).ToArray();
                ctor.Invoke(args);
            }
            if (instance is Window w)
            {
                w.Show();
                HeadlessTestHelper.Pump();
                Assert.False(string.IsNullOrEmpty(w.Title));
                w.Close();
            }
            constructed++;
        }
        Assert.True(constructed >= 70);
        main.Close();
    }

    [AvaloniaFact]
    public void EveryStubCanBeConstructedAndShown()
    {
        ConstructEverything();
    }

    [AvaloniaFact]
    public void EveryStubCanBeConstructedWithARomLoaded()
    {
        if (!HeadlessTestHelper.WithRom(ConstructEverything)) return;   // no test ROM configured: nothing more to check
    }

    [AvaloniaFact]
    public void StubDialogsAreMageDialogsAndEditorsImplementEditor()
    {
        Assert.True(typeof(MageDialog).IsAssignableFrom(typeof(Options.FormOption)));
        Assert.True(typeof(MageDialog).IsAssignableFrom(typeof(Dialogs.TilesetDialog)));
        Assert.True(typeof(MageDialog).IsAssignableFrom(typeof(FormTestRoom)));
        Assert.False(typeof(MageDialog).IsAssignableFrom(typeof(FormHeader)));
        foreach (Type t in new[] { typeof(FormMain), typeof(Bookmarks.FormBookmarks), typeof(FormAnimation), typeof(FormSpriteset), typeof(FormSprite),
                                   typeof(FormText), typeof(Editors.FormTileTableNew), typeof(Editors.NewEditors.FormMinimapNew) })
            Assert.True(typeof(Editor).IsAssignableFrom(t), t.Name + " must implement mage.Editor");
    }

    [AvaloniaFact]
    public void MageDialogIsDisposedAfterClosing()
    {
        var d = new FormImportRoom(null, "");
        Assert.False(d.IsDisposed);
        d.Show();
        d.Close();
        Assert.True(d.IsDisposed);
    }
}

using mage.Bookmarks;
using mage.Properties;
using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using Xunit;

namespace mage.Core.Tests;

public class ResourcesTests
{
    private static PropertyInfo[] Props(Type type) => typeof(Resources)
        .GetProperties(BindingFlags.Public | BindingFlags.Static)
        .Where(p => p.PropertyType == type)
        .ToArray();

    [Fact]
    public void HasSameNumberOfResourcesAsOriginal()
    {
        // original Resources.Designer.cs: 156 bitmaps, 27 byte[], 30 strings
        Assert.Equal(156, Props(typeof(mage.Drawing.Bitmap)).Length);
        Assert.Equal(27, Props(typeof(byte[])).Length);
        Assert.Equal(30, Props(typeof(string)).Length);
    }

    [Fact]
    public void EveryStringResourceLoads()
    {
        foreach (PropertyInfo p in Props(typeof(string)))
        {
            string value = (string)p.GetValue(null);
            // MF_J_patches.txt and MF_J_pSpriteOAM.txt are empty files in the original as well
            if (p.Name is "MF_J_patches" or "MF_J_pSpriteOAM") { Assert.NotNull(value); continue; }
            Assert.False(string.IsNullOrEmpty(value), p.Name);
        }
    }

    [Fact]
    public void EveryByteResourceLoads()
    {
        foreach (PropertyInfo p in Props(typeof(byte[])))
        {
            byte[] value = (byte[])p.GetValue(null);
            Assert.NotNull(value);
            Assert.True(value.Length > 0, p.Name);
        }
    }

    [DrawingFact]
    public void EveryBitmapResourceLoads()
    {
        foreach (PropertyInfo p in Props(typeof(mage.Drawing.Bitmap)))
        {
            var value = (mage.Drawing.Bitmap)p.GetValue(null);
            Assert.NotNull(value);
            Assert.True(value.Width > 0 && value.Height > 0, p.Name);
        }
    }

    [DrawingFact]
    public void BitmapResourcesAreClones()
    {
        var a = Resources.accept;
        var b = Resources.accept;
        Assert.NotSame(a, b);
        Assert.Equal(a.Size, b.Size);
    }

    [Fact]
    public void PatchesAreIpsFiles()
    {
        byte[] ips = Resources.ZM_U_itemToggle;
        Assert.Equal("PATCH", Encoding.ASCII.GetString(ips, 0, 5));

        // same data through the ResourceManager shim used by FormPatches
        byte[] viaManager = (byte[])Resources.ResourceManager.GetObject("ZM_U_itemToggle");
        Assert.Equal(ips, viaManager);
        Assert.NotSame(ips, viaManager);

        Assert.Null(Resources.ResourceManager.GetObject("does_not_exist"));
    }

    [Fact]
    public void TextResourcesAreDecodedLikeResx()
    {
        // iso-8859-1 lists keep their text, no BOM left over
        Assert.DoesNotContain('﻿', Resources.ZM_clipdata);
        Assert.DoesNotContain('﻿', Resources.ZM_chars);
        Assert.NotEmpty(Resources.ZM_U_tileTables);
        Assert.Contains("\n", Resources.endings);
    }

    [Theory]
    [InlineData("mage.Resources.Bookmarks.ZM.ZM_U_GFX_Bookmarks.mbc")]
    [InlineData("mage.Resources.Bookmarks.ZM.ZM_U_PAL_Bookmarks.mbc")]
    [InlineData("mage.Resources.Bookmarks.ZM.ZM_U_OAM_Bookmarks.mbc")]
    [InlineData("mage.Docs.doc.html")]
    [InlineData("mage.Docs.legacy.html")]
    [InlineData("mage.Docs.technical.html")]
    public void LogicalResourceNamesMatchOriginal(string name)
    {
        Assembly core = typeof(Resources).Assembly;
        using Stream stream = core.GetManifestResourceStream(name);
        Assert.NotNull(stream);
        Assert.True(stream.Length > 0);
    }

    [Fact]
    public void LoadAssemblyResourceAsStringWorks()
    {
        Assert.Contains("<html", Resources.LoadHelpDocument("doc.html"), StringComparison.OrdinalIgnoreCase);
        Assert.Throws<FileNotFoundException>(() => Resources.LoadAssemblyResourceAsString("mage.nothing"));
    }

    [RomFact]
    public void LoadInternalBookmarksUsesThreeZmCollections()
    {
        using var rom = new RomFixture();
        BookmarkManager.LoadInternalBookmarks();
        Assert.Equal(3, BookmarkManager.InternalCollections.Count);
    }

    [Fact]
    public void InternalBookmarksDeserialize()
    {
        Assembly core = typeof(Resources).Assembly;
        foreach (string kind in new[] { "GFX", "PAL", "OAM" })
        {
            using Stream stream = core.GetManifestResourceStream($"mage.Resources.Bookmarks.ZM.ZM_U_{kind}_Bookmarks.mbc");
            using StreamReader reader = new(stream, Encoding.UTF8);
            BookmarkFolder collection = BookmarkManager.Deserialize(reader.ReadToEnd());
            Assert.NotNull(collection);
            Assert.NotEmpty(collection.Items);
        }
    }
}

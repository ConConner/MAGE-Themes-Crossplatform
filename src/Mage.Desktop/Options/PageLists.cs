using mage.Options.Pages;
using System.Collections.Generic;

namespace mage.Options;

/// <summary>The pages of the application preferences and of the project options (port of <c>mage/Options/PageLists.cs</c>).</summary>
public static class PageLists
{
    // PORT-NOTE: the original kept one static page instance per page (fields). An Avalonia control can only live in one visual tree and
    // a templated page that was detached from a closed dialog cannot be re-attached reliably, so every access creates a fresh set of pages
    // (they load their values from the settings when shown, so the behaviour is the same).
    public static List<OptionsPage> ApplicationOptionPages
    {
        get
        {
            var appearancePage = new PageAppearance();
            return new()
            {
                new() { Name = "Appearance", Page = appearancePage, RequiresROM = false, CustomStatusStrip = appearancePage.CustomStrip },
                new() { Name = "Default View", Page = new PageDefaults(), RequiresROM = true },
                new() { Name = "Tools", Page = new PageRom(), RequiresROM = false },
                new() { Name = "Warnings", Page = new PageRules(), RequiresROM = false },
                new() { Name = "Soundpacks", Page = new PageSoundpacks(), RequiresROM = false },
                new() { Name = "Updates", Page = new PageUpdates(), RequiresROM = false },
                new() { Name = "Music Names", Page = new PageMusiclists(), RequiresROM = false },
                new() { Name = "Advanced", Page = new PageAdvanced(), RequiresROM = false },
            };
        }
    }

    public static List<OptionsPage> ProjectOptionsPages => new()
    {
        new() { Name = "Overview", Page = new PageOverview(), RequiresROM = true },
        new() { Name = "Compiling", Page = new PageCompiling(), RequiresROM = true },
        new() { Name = "Backups", Page = new PageBackups(), RequiresROM = true },
        new() { Name = "Sprites", Page = new PageSprites(), RequiresROM = true },
    };
}

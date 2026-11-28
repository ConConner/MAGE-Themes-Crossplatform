using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.LogicalTree;
using System.Linq;
using Xunit;

namespace mage.Desktop.Tests.WPMain;

/// <summary>The app presents itself as the separate, AI-ported fork "MAGE X Themes".</summary>
public class BrandingTests
{
    private static T Find<T>(Window w, string name) where T : Control
        => w.GetLogicalDescendants().OfType<T>().First(c => c.Name == name);

    [AvaloniaFact]
    public void AboutNamesTheForkLinksToItsRepoAndDisclosesTheAiPort()
    {
        var about = new FormAbout();
        about.Show();
        try
        {
            Assert.Equal("About MAGE X Themes", about.Title);
            Assert.Equal("MAGE X Themes", Find<TextBlock>(about, "label_mage").Text);
            Assert.StartsWith("Version ", Find<TextBlock>(about, "label_version").Text);
            Assert.Equal("https://github.com/ConConner/MAGE-Themes-Crossplatform/issues", Find<TextBlock>(about, "linkLabel_forum").Text);
            Assert.Equal("https://github.com/ConConner/MAGE-Themes-Crossplatform", Find<TextBlock>(about, "linkLabel_repo").Text);

            string credits = Find<TextBlock>(about, "label_credits").Text;
            Assert.Contains("biospark", credits);
            Assert.Contains("MAGE Themes by ConConner", credits);
            Assert.Equal("Ported by AI", Find<TextBlock>(about, "label_aiNoticeTitle").Text);
            Assert.Contains("Claude", Find<TextBlock>(about, "label_aiNotice").Text);

            // nothing in the About box may still point at the original MAGE Themes repository
            foreach (var t in about.GetLogicalDescendants().OfType<TextBlock>())
                Assert.DoesNotContain("github.com/ConConner/MAGE-Themes/", (t.Text ?? "") + "/");
        }
        finally { about.Close(); }
    }

    [AvaloniaFact]
    public void ApplicationNameIsTheForkName()
    {
        Assert.Equal("MAGE X Themes", Avalonia.Application.Current!.Name);
    }
}

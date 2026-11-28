using System.Text.Json;
using mage.Updates;
using Xunit;

namespace Mage.Core.Tests;

public class UpdateCheckerTests
{
    private static JsonElement Release(params string[] names)
    {
        var assets = string.Join(",", System.Array.ConvertAll(names, n => $"{{\"name\":\"{n}\",\"browser_download_url\":\"https://dl/{n}\"}}"));
        return JsonDocument.Parse($"{{\"html_url\":\"https://page\",\"assets\":[{assets}]}}").RootElement;
    }

    private static readonly string[] All =
    {
        "MAGE-X-Themes-v1.28.0-linux-arm64.tar.gz", "MAGE-X-Themes-v1.28.0-linux-x64.tar.gz",
        "MAGE-X-Themes-v1.28.0-osx-arm64.app.zip", "MAGE-X-Themes-v1.28.0-osx-arm64.zip",
        "MAGE-X-Themes-v1.28.0-osx-x64.app.zip", "MAGE-X-Themes-v1.28.0-osx-x64.zip",
        "MAGE-X-Themes-v1.28.0-win-arm64.zip", "MAGE-X-Themes-v1.28.0-win-x64.zip",
    };

    [Theory]
    [InlineData("win-x64", "MAGE-X-Themes-v1.28.0-win-x64.zip")]
    [InlineData("win-arm64", "MAGE-X-Themes-v1.28.0-win-arm64.zip")]
    [InlineData("linux-x64", "MAGE-X-Themes-v1.28.0-linux-x64.tar.gz")]
    [InlineData("linux-arm64", "MAGE-X-Themes-v1.28.0-linux-arm64.tar.gz")]
    [InlineData("osx-arm64", "MAGE-X-Themes-v1.28.0-osx-arm64.app.zip")]
    [InlineData("osx-x64", "MAGE-X-Themes-v1.28.0-osx-x64.app.zip")]
    public void PicksTheAssetOfThePlatform(string rid, string expected)
    {
        Assert.Equal("https://dl/" + expected, UpdateChecker.SelectDownloadUrl(Release(All), rid));
    }

    [Fact]
    public void PlainMacZipIsUsedWithoutAppBundle()
    {
        Assert.Equal("https://dl/MAGE-X-Themes-v1.28.0-osx-arm64.zip",
            UpdateChecker.SelectDownloadUrl(Release("MAGE-X-Themes-v1.28.0-osx-arm64.zip", "MAGE-X-Themes-v1.28.0-win-x64.zip"), "osx-arm64"));
    }

    [Fact]
    public void OldSingleWindowsAssetOnlyOnWindows()
    {
        var old = Release("MAGE-Themes.zip");
        Assert.Equal("https://dl/MAGE-Themes.zip", UpdateChecker.SelectDownloadUrl(old, "win-x64"));
        Assert.Equal("https://page", UpdateChecker.SelectDownloadUrl(old, "linux-x64"));
    }

    [Fact]
    public void UnknownPlatformFallsBackToTheReleasePage()
    {
        Assert.Equal("https://page", UpdateChecker.SelectDownloadUrl(Release(All), "freebsd-x64"));
        Assert.Equal("https://page", UpdateChecker.SelectDownloadUrl(Release(), "linux-x64"));
    }
}

using System;
using System.Collections.Generic;
using System.Collections.Specialized;
using System.Diagnostics;
using System.Linq;
using System.Net.Http;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.Json;
using System.Threading.Tasks;
using mage.Platform;

namespace mage.Updates;

/// <summary>Describes a newer release found by <see cref="UpdateChecker"/> (what the original passed to FormUpdateAvailable).</summary>
public sealed record UpdateInfo(string VersionTag, string DownloadUrl, bool HideSkip);

public sealed class UpdateChecker
{
    /// <summary>
    /// UI hook: raised on the UI thread (via <see cref="Ui.Services"/>) when a newer version is available. The desktop shows its
    /// FormUpdateAvailable dialog (modal; version tag, download url, hideSkip). The dialog's "Skip" button calls
    /// <see cref="IgnoreVersion"/>, "Download" opens <see cref="UpdateInfo.DownloadUrl"/> in the browser and
    /// "View page" opens https://github.com/ConConner/MAGE-Themes-Crossplatform/releases/latest.
    /// </summary>
    public static event Action<UpdateInfo> UpdateAvailable;

    /// <summary>Remembers a version tag as "skipped" (Settings.updateCheckIgnoreVersions) and saves the settings.</summary>
    public static void IgnoreVersion(string versionTag)
    {
        Properties.Settings.Default.updateCheckIgnoreVersions ??= new StringCollection();
        Properties.Settings.Default.updateCheckIgnoreVersions.Add(versionTag);
        Properties.Settings.Default.Save();
    }

    private static readonly HttpClient _http = CreateClient();

    private static HttpClient CreateClient()
    {
        var http = new HttpClient();
        http.DefaultRequestHeaders.UserAgent.ParseAdd("Mozilla/5.0 (compatible; MAGE-X-Themes/1.0)");   // the GitHub API requires a User-Agent
        return http;
    }
    private const string Repo = "ConConner/MAGE-Themes-Crossplatform";
    private StringCollection ignoredVersions = Properties.Settings.Default.updateCheckIgnoreVersions;

    public async Task CheckAsync(bool ignoreIgnoredVersions = false)
    {
        if (ignoredVersions == null)
        {
            ignoredVersions = new StringCollection();
            Properties.Settings.Default.updateCheckIgnoreVersions = ignoredVersions;
        }
        if (!AppState.Config.AutomaticallyCheckForUpdates && !ignoreIgnoredVersions) return;

        try
        {
            var json = await _http.GetStringAsync($"https://api.github.com/repos/{Repo}/releases/latest");
            using var doc = JsonDocument.Parse(json);
            var tag = doc.RootElement.GetProperty("tag_name").GetString().TrimStart('v');
            var url = SelectDownloadUrl(doc.RootElement, RuntimeInformation.RuntimeIdentifier);

            System.Version oldVersion = new System.Version(AppState.Version);
            System.Version newVersion = new System.Version(tag);
            bool isNewMajor = newVersion.Minor > oldVersion.Minor;

            if (newVersion > oldVersion && (!ignoredVersions.Contains(tag) || ignoreIgnoredVersions)
                && (!AppState.Config.OnlyNotifyOnMajor || isNewMajor))
            {
                // must be shown on the UI thread, otherwise code that iterates or closes the open windows
                // (e.g. when loading a rom) touches the dialog from the wrong thread
                // it stays modal so it has to be dismissed before anything else (like opening a rom) can happen
                var info = new UpdateInfo(tag, url, ignoreIgnoredVersions);
                Ui.Services.Post(() => UpdateAvailable?.Invoke(info));
            }
            else if (ignoreIgnoredVersions)
            {
                Ui.Services.Post(() => MessageBox.Show("No new version found."));
            }
        }
        catch (Exception ex)
        {
            // PORT-NOTE: the original called Debugger.Break() here; removed (an offline machine is a normal situation).
            Debug.WriteLine(ex);
        }
    }

    /// <summary>
    /// Picks the download for this platform from a GitHub "latest release" JSON object. build/package.sh names the assets
    /// <c>MAGE-X-Themes-v&lt;version&gt;-&lt;rid&gt;.zip</c> (Windows), <c>.tar.gz</c> (Linux) and <c>.app.zip</c> (macOS bundle, preferred over the plain
    /// <c>osx-*.zip</c> folder). Falls back to any asset for the RID, then (Windows only) to the only asset of a single-asset release (the old
    /// Windows-only releases), then to the release page.
    /// </summary>
    public static string SelectDownloadUrl(JsonElement release, string rid)
    {
        var assets = new List<(string Name, string Url)>();
        if (release.TryGetProperty("assets", out JsonElement arr) && arr.ValueKind == JsonValueKind.Array)
        {
            foreach (JsonElement a in arr.EnumerateArray())
            {
                if (a.TryGetProperty("name", out JsonElement n) && a.TryGetProperty("browser_download_url", out JsonElement u))
                    assets.Add((n.GetString() ?? "", u.GetString()));
            }
        }

        rid = (rid ?? "").ToLowerInvariant();
        string preferred = rid.StartsWith("win") ? ".zip" : rid.StartsWith("osx") ? ".app.zip" : ".tar.gz";
        string[] suffixes = { $"-{rid}{preferred}", $"-{rid}.zip", $"-{rid}.tar.gz" };
        foreach (string suffix in suffixes)
        {
            foreach (var a in assets)
                if (a.Name.EndsWith(suffix, StringComparison.OrdinalIgnoreCase)) return a.Url;
        }
        if (assets.Count == 1 && rid.StartsWith("win")) return assets[0].Url;   // old releases: one Windows zip
        return release.TryGetProperty("html_url", out JsonElement page) ? page.GetString() : $"https://github.com/{Repo}/releases/latest";
    }
}

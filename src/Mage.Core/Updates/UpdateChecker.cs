using System;
using System.Collections.Generic;
using System.Collections.Specialized;
using System.Diagnostics;
using System.Linq;
using System.Net.Http;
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
    /// "View page" opens https://github.com/ConConner/MAGE-Themes/releases/latest.
    /// </summary>
    public static event Action<UpdateInfo> UpdateAvailable;

    /// <summary>Remembers a version tag as "skipped" (Settings.updateCheckIgnoreVersions) and saves the settings.</summary>
    public static void IgnoreVersion(string versionTag)
    {
        Properties.Settings.Default.updateCheckIgnoreVersions ??= new StringCollection();
        Properties.Settings.Default.updateCheckIgnoreVersions.Add(versionTag);
        Properties.Settings.Default.Save();
    }

    private static readonly HttpClient _http = new() { DefaultRequestHeaders = { { "User-Agen", "MageThemes" } } };
    private const string Repo = "ConConner/MAGE-Themes";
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
            _http.DefaultRequestHeaders.UserAgent.ParseAdd("Mozilla/5.0 (compatible; MageThemes/1.0)");
            var json = await _http.GetStringAsync($"https://api.github.com/repos/{Repo}/releases/latest");
            using var doc = JsonDocument.Parse(json);
            var tag = doc.RootElement.GetProperty("tag_name").GetString().TrimStart('v');
            var url = doc.RootElement.GetProperty("assets")[0].GetProperty("browser_download_url").GetString();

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
}

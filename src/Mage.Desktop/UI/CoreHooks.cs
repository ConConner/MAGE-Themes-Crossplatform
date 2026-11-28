using Avalonia.Threading;
using mage.Bookmarks;
using mage.Compiling;
using mage.Options;
using mage.Platform;
using mage.Updates;
using mage.Utility;
using System;

namespace mage.UI;

/// <summary>
/// Wires the "UI hooks" of Mage.Core (events / callbacks that stand in for the WinForms code that used to touch windows
/// directly, see "UI hooks the desktop must wire" in PORT-STATUS.md) to the desktop windows. Call <see cref="Install"/>
/// once at start-up (<c>AppStartup.Initialize</c> does); it is idempotent.
/// <list type="bullet">
/// <item><see cref="BackupService.BackupRequested"/> (thread-pool thread) → <c>FormMain.Instance.CreateBackup()</c> on the UI thread</item>
/// <item><see cref="UpdateChecker.UpdateAvailable"/> → modal <c>FormUpdateAvailable</c></item>
/// <item><see cref="Test.ShowEmulatorPreferences"/> → <c>FormOption("Preferences", ApplicationOptionPages, "Tools")</c></item>
/// <item><see cref="ScriptOutputHook.ShowScriptOutput"/> → modal <c>FormScriptOutput</c></item>
/// <item><see cref="AppState.VibecodedFeaturesChanged"/> → <c>FormMain.UpdateVibecodedFeatures()</c></item>
/// <item><see cref="AppState.ExperimentalFeaturesChanged"/> → "restart required" message box</item>
/// <item><see cref="BookmarkManager.BookmarksChanged"/> → open bookmark editors reload (<c>FormBookmarks.UpdateBookmarkEditor()</c>)</item>
/// </list>
/// <c>AppState.RoomRuleValidator</c> is assigned by <c>FormMain</c> itself (nothing to wire here).
/// </summary>
public static class CoreHooks
{
    private static bool installed;

    public static void Install()
    {
        if (installed) return;
        installed = true;

        BackupService.BackupRequested += OnBackupRequested;
        UpdateChecker.UpdateAvailable += OnUpdateAvailable;
        Test.ShowEmulatorPreferences = ShowEmulatorPreferences;
        ScriptOutputHook.ShowScriptOutput = ShowScriptOutput;
        AppState.VibecodedFeaturesChanged += OnVibecodedFeaturesChanged;
        AppState.ExperimentalFeaturesChanged += OnExperimentalFeaturesChanged;
        BookmarkManager.BookmarksChanged += OnBookmarksChanged;
    }

    private static void OnBackupRequested()
        => Dispatcher.UIThread.Post(() => FormMain.Instance?.CreateBackup());

    private static void OnUpdateAvailable(UpdateInfo info)
    {
        // modal: has to be dismissed before anything else (like opening a rom) can happen
        var dialog = new Updates.FormUpdateAvailable(info.VersionTag, info.DownloadUrl, info.HideSkip);
        dialog.ShowDialogSync(null);
    }

    private static void ShowEmulatorPreferences()
        => new FormOption("Preferences", PageLists.ApplicationOptionPages, "Tools").ShowDialogSync(null);

    private static ScriptOutputResult ShowScriptOutput(string scriptPath, string tempRomPath)
    {
        var dialog = new Compiling.FormScriptOutput(scriptPath, tempRomPath);
        DialogResult result = dialog.ShowDialogSync(null);
        return new ScriptOutputResult(result, dialog.NewOutputPath);
    }

    private static void OnVibecodedFeaturesChanged(bool value)
        => FormMain.Instance?.UpdateVibecodedFeatures();

    private static void OnExperimentalFeaturesChanged(bool value)
        => MessageBox.Show("You may need to restart the program for all changes to take effect.", "Restart required",
            MessageBoxButtons.OK, MessageBoxIcon.Information);

    private static void OnBookmarksChanged()
    {
        if (Dispatcher.UIThread.CheckAccess()) Bookmarks.FormBookmarks.UpdateBookmarkEditor();
        else Dispatcher.UIThread.Post(Bookmarks.FormBookmarks.UpdateBookmarkEditor);
    }
}

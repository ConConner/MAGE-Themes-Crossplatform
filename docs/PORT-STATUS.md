# Port status

Each work package maintains its own section. Use `TODO-PORT` items for anything missing.

## WP-Drawing

## WP-Core

Branch `t3/wp-core-toolkit-free-port`. `Mage.Core` (net10.0) builds on Linux with 0 errors and no CA1416; no reference to
WinForms / System.Drawing.Common / Drawing2D / Imaging anywhere under `src/Mage.Core` (the only textual hit of
"System.Windows.Forms" is a doc comment in the fixed contract file `Platform/Ui.cs`).
NuGet: FuzzySharp 2.0.2, Microsoft.Extensions.DependencyInjection 10.0.12, NCalcSync 6.3.3, System.Reactive 6.0.1 (same versions as `mage/mage.csproj`).
All types are public now (the original was one assembly; `AssemblyShapeTests` enforces it).

### Ported files (mirrored paths under `src/Mage.Core/`)
`Actions/**`, `Data/**`, `Room/**`, `Utility/**`, `Warnings/{ClipdataError,ClipdataLists,IClipdataRule,RuleValidator,TileContext}.cs`,
`Warnings/Rules/**`, `Compiling/{IScriptRunner,ScriptExecutor,ScriptResult}.cs`,
`Bookmarks/{Bookmark,BookmarkFolder,BookmarkItem,BookmarkJsonConverter,BookmarkManager,RecentOffsets}.cs`,
`Options/{Config,ProjectConfig}.cs`, `Tweaks/{Tweak,TweakManager,TweakParameter,TweakPatch,TweakValidation}.cs`,
`Theming/{ColorTheme,ColorOperations,ColorJsonConverter}.cs`, `Updates/UpdateChecker.cs`,
`ROM.cs, ByteStream.cs, Version.cs, SamusPose.cs, VramBG.cs, VramObj.cs, CorruptDataException.cs, Editor.cs`.
Only `using` changes (`System.Drawing.Imaging/Drawing2D` -> `mage.Drawing`, `System.Windows.Forms` -> `mage.Platform` where `MessageBox` is used,
`Program.X` -> `AppState.X`) plus the changes listed under "Deviations". Files were converted to LF / no BOM.

New files: `AppState.cs`, `Properties/Settings.cs`, `Properties/Resources.cs`, `Platform/IRoomViewOptions.cs`,
`Compiling/ScriptOutputHook.cs`, `Data/MapTile.cs`, `Data/PalFileType.cs`, `Dialogs/PixelImageColors.cs`,
`Resources/**` (213 files embedded, copied from `mage/Resources`), `Docs/*.html` (embedded).
Tools/tests: `tools/Mage.Cli` (`mage-cli info <rom>`, `mage-cli render-room <rom> <area> <room> <out.png> [flags]`, `--help`), `tests/Mage.Core.Tests`; both added to `MAGE.Crossplatform.sln`.

### Core API the desktop uses
* `mage.AppState`: `Services` (lazy DI container with all `IClipdataRule`s; `ConfigureServices()` rebuilds), `Version` (defaults to the Core assembly version "1.27.0.0"; the desktop may overwrite),
  `ShortVersion`, `ExperimentalFeaturesEnabled`, `LegacyEditors`, `VibecodedFeatures`, `Config` (never null; defaults to `new Config()`), `RoomRuleValidator`.
* `mage.Properties.Settings` (public; `Default`, `Save()`, `Reload()`, `Upgrade()` no-op, `UpgradeRequired`; same property names/types/defaults; strings default to `""`, the two `StringCollection`s to `null` like WinForms).
  JSON at `<ApplicationData>/MAGE-Themes/settings.json`, redirect with env `MAGE_CONFIG_DIR`. Extra statics: `Settings.ConfigDirectory`, `Settings.SettingsFilePath`.
* `mage.Properties.Resources`: all 213 property names/types of the original (156 `mage.Drawing.Bitmap`, 27 `byte[]`, 30 `string`; text decoded with the resx encodings through a `StreamReader`).
  Cached; bitmaps/byte[] are returned as **clones**. `Resources.ResourceManager.GetObject/GetString(name)` shim (used by `FormPatches` with dynamic patch names).
  Extras: `Resources.GetByName`, `ResourceNames`, `LoadFile("Icons/mage.ico")` (raw bytes of any embedded file, e.g. the app icon), `LoadAssemblyResourceAsString(manifestName)`
  (was `FormMain.LoadAssemblyResourceAsString`), `LoadHelpDocument("doc.html")` (for `HelpViewer`).
* Manifest names are unchanged: `mage.Resources.Bookmarks.ZM.ZM_U_GFX_Bookmarks.mbc` (+PAL/OAM), `mage.Docs.{doc,legacy,technical}.html`.
* `BookmarkManager.LoadInternalBookmarks()` = the non-UI body of `FormMain.LoadInternalBookmarks`.
* `Status(Action<string> setStatusText, Action<bool> setApplyEnabled = null)`.
* `Sound.PlaySound` (winmm on Windows, `paplay`/`aplay` on Linux, `afplay` on macOS; fire and forget).
* `Test.Room(IRoomTestHost main, ...)`, `Test.Demo`, `Test.Credits`: emulator launch uses `ProcessStartInfo` (no shell) + `ArgumentList`; macOS `.app` bundles via `open -a <app> --args <rom>`.
* `Draw.DrawRoom(Room, Bitmap, IRoomViewOptions)`.

### UI hooks the desktop must wire
| Hook | What the desktop does |
|---|---|
| `mage.Platform.IRoomViewOptions` (`EnemySet, ViewSprites, OutlineSprites, OutlineDoors, OutlineScrolls, ViewCollision, ViewBreakable, ViewValues, OutlineScreens`) | `FormMain` implements it (was: `Draw.DrawRoom(.., FormMain main)`). |
| `mage.Platform.IRoomTestHost : IRoomViewOptions` (`Room Room`, `string filename`) | `FormMain` implements it; passed to `Test.Room(...)`. (`filename` is a property here – FormMain already has `public string filename { get; }`.) |
| `AppState.RoomRuleValidator` (settable property) | `FormMain` assigns it whenever it creates/clears `roomRuleValidator` (used by `EditBlocks` to call `OnTilesChanged`; was `FormMain.Instance.roomRuleValidator`). |
| `AppState.VibecodedFeaturesChanged` (`event Action<bool>`) | refresh the vibecoded menu items (`FormMain.UpdateVibecodedFeatures`). Fires on every set. |
| `AppState.ExperimentalFeaturesChanged` (`event Action<bool>`) | show the "You may need to restart the program..." message. Fires only when the value differs from `Settings.experimentalFeatures` (same condition as the original). |
| `BackupService.BackupRequested` (`static event Action`, raised on a **thread-pool thread** when the timer elapses and a ROM is open) | call `FormMain.CreateBackup()` (marshal to the UI thread if needed). Subscribe once; `BackupService` instances are created in several places. |
| `BookmarkManager.BookmarksChanged` (`static event Action`; `RaiseBookmarksChanged()`) | bookmark editor windows reload (`FormBookmarks.UpdateEditor()`); replaces the static `FormBookmarks.UpdateBookmarkEditor()`. |
| `UpdateChecker.UpdateAvailable` (`static event Action<UpdateInfo>`; `UpdateInfo(VersionTag, DownloadUrl, HideSkip)`; raised through `Ui.Services.Post`) | show `FormUpdateAvailable`; its Skip button calls `UpdateChecker.IgnoreVersion(tag)`. `CheckAsync(bool ignoreIgnoredVersions = false)` is unchanged (still `Task`); "No new version found." goes through `MessageBox`. |
| `ScriptOutputHook.ShowScriptOutput` (`Func<string scriptPath, string tempRomPath, ScriptOutputResult>`; `ScriptOutputResult(DialogResult Result, string NewOutputPath)`) | show `FormScriptOutput` modally and return its `DialogResult`/`NewOutputPath`. `FormMain` can use `ScriptOutputHook.Run(...)` as well. If not set, Core runs the script headless. |
| `Test.ShowEmulatorPreferences` (`Action`) | open the preferences dialog on the "Tools" page (was `new FormOption("Preferences", PageLists.ApplicationOptionPages, "Tools").ShowDialog()`). |
| `Ui.Services` (existing contract) | message boxes / `Post`. |

Types that were declared inside UI files and had to move to Core – the desktop ports **must not declare them again**:
`mage.PalFileType` (was in `Editors/FormPalette.cs`), `mage.Dialogs.PixelImageColors` (was in `Dialogs/RoomPixelImageExportDialog.cs`),
`mage.Data.MapTile` (was the nested `FormMinimapNew.MapTile`; `FormMinimapNew` must use `mage.Data.MapTile`).
`ScriptExecutor` was `internal` and is now public (the script output window uses it).

### Not ported / left for the UI (TODO-PORT)
* `Bookmarks/RecentOffsets.cs`: TODO-PORT(UI) the context menu (`Context`, `ContextTextBox`, "Choose Bookmark..." -> `FormBookmarks(true)`). Core exposes `RecentOffsets.GetRecentOffsets()` and `RecentOffsets.AddRecentOffset(label, value)`.
* `Options/PageLists.cs` (list of option pages = UI controls), `IClosablePage`, `IReloadablePage`, `OptionsPage`: UI, not in Core.
* `Utility/Extensions.cs`: `SuspendDrawing/ResumeDrawing` dropped.
* `Warnings/ErrorListPanel.*`, `Compiling/FormScriptOutput`, `Updates/FormUpdateAvailable`, `Bookmarks/FormBookmarks` / `BookmarkCopyDialog`, `Theming/ThemeSwitcher` etc.: UI.
* `Program.MigrateSettings` (`Settings.Upgrade()` is a no-op; `UpgradeRequired` is still persisted).

### Deviations from the original (all intentional, cross-platform)
* `ScriptExecutor`: output path regex also accepts absolute POSIX paths (`/...`); `.ps1` scripts run with `pwsh` on non-Windows (`powershell` on Windows).
* `UpdateChecker`: `Debugger.Break()` in the catch block removed (PORT-NOTE); the original `"User-Agen"` header typo is kept.
* `Test.RunEmulator`: no `Process.Start(path, argString)` any more (see above); `.app` bundle detection on macOS.
* `Sound`: the inverted `silentFail` condition is kept (PORT-NOTE).
* `AppState.Config` creates a default instance on first access (original: null until `FormMain` loaded it).
* `Config.DisabledRules` loses its case-insensitive comparer after a JSON round trip (original behaviour, `System.Text.Json` replaces the set; documented in a test).
* `GifWriter` still relies on the GDI+ GIF layout (global colour table at byte 13, GCE at 781, image block at 789); `GifWriterTests` checks that the Mage.Drawing GIF encoder is compatible (verified with the Drawing implementation).
* `ROM.ResetEditedLists()` must be called after `ROM.Initialize` (like `FormMain.InitializePart1` does) – the CLI/tests do it; Core is unchanged (the edited lists are null until then).

### Tests (`tests/Mage.Core.Tests`, xunit 2.9.3, parallelisation disabled because ROM/Version are static)
ROM tests need `MAGE_TEST_ROM_ZM` (copied to a temp dir first). Skipped tests:
* `[DrawingFact]` / `[RomDrawingFact]` (skip reason constant `TestSkips.NeedsDrawing` = "needs Mage.Drawing implementation") skip **automatically while `mage.Drawing.Bitmap` throws `NotImplementedException`** (probed once at start-up) and enable themselves after the Drawing merge – no source change needed:
  `ResourcesTests.EveryBitmapResourceLoads`, `BitmapResourcesAreClones`, `RomTests.LoadsRoomsOfAllAreas`, `SavedRoomEditSurvivesReopen`, `DrawRoomProducesNonBlackImage`, `GifWriterTests.WritesAnimatedGifFromDrawingEncoder`.
* `[RomFact]` tests skip when the ROM variable is not set.
Verification with the (uncommitted) Drawing implementation of the parallel branch, overlaid in a scratch copy: all 59 tests pass (0 skipped), and `mage-cli render-room --overlays` rendered all 289 rooms of the Zero Mission (U) ROM without exception;
area 0 room 0 and area 2 room 10 were inspected visually and look like the game.
On this branch (Drawing stubs): with `MAGE_TEST_ROM_ZM` set 53 passed / 6 skipped (the Drawing ones); without ROM 44 passed / 15 skipped.

## WP-UIFoundation

## WP-Main

## WP-Editors-Graphics

## WP-Editors-Sprites

## WP-Editors-Misc

## WP-Tools

## WP-Options

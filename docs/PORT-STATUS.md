# Port status

Each work package maintains its own section. Use `TODO-PORT` items for anything missing.

## WP-Drawing

**Status: complete.** `src/Mage.Drawing` is fully implemented (no `NotImplementedException` left), 123 tests in
`tests/Mage.Drawing.Tests` pass (`dotnet test tests/Mage.Drawing.Tests`; perf checks can be selected / excluded with
`--filter "Category=Perf"`). `dotnet build src/Mage.Drawing -warnaserror` is clean.

Implemented
* `Bitmap`: all 7 formats in native GDI+ byte layout (stride = ((w*bpp+31)/32)*4). Pixels live in an ordinary managed
  `byte[]` (cheap for the many short-lived 8x8 tile bitmaps MAGE creates); it is pinned with a `GCHandle` only while a
  `LockBits` is active or a Graphics operation runs. `LockBits` with the native format hands out a pointer into the
  buffer (4bpp at an odd x falls back to a temp buffer), other formats use a temp buffer converted back on `UnlockBits`
  (not for `ReadOnly`). Conversions: everything -> everything non-indexed, indexed -> 32/24/16bpp through the palette,
  indexed -> same indexed format copies raw indices, anything else -> indexed throws `NotSupportedException`.
  `GetPixel/SetPixel/GetIndex/SetIndex/Palette` (copy semantics), `Clone`, `Clone(rect, fmt)`, `RotateFlip` (all 8
  variants, in place, swaps Width/Height), `MakeTransparent`, `Version`, `Dispose`.
* `CopyToBgra32` (span + pointer), `ToBgra32`, `FromBgra32`: one tight pointer loop per source format
  (5-bit expansion is the branch-free bit trick `x | ((x >> 5) & 0x070707)` which equals `(c<<3)|(c>>2)` and the 32 entry
  table; indexed formats look up a palette held as uint BGRA); images >= 1M pixels are exported with `Parallel.For`.
* `Image.FromFile/FromStream/Bitmap(string|Stream)/Bitmap.Decode` via StbImageSharp (PNG/BMP/GIF first frame/JPG/TGA ->
  Format32bppArgb); invalid data throws `ArgumentException`. `Save`: PNG and BMP (StbImageWriteSharp), JPEG (quality 90,
  bonus), GIF via our own `GifEncoder` (below). Unknown `ImageFormat` -> `NotSupportedException`.
* `GifEncoder`: GIF89a single frame, **byte layout identical to GDI+** so `mage/Utility/GifWriter.cs` works unchanged
  (`'GIF89a'`, LSD packed byte `0xF7` at offset 10, always a 256 entry global table at 13..780, always a graphic control
  extension at 781..788 (transparent flag + index), image descriptor at 789, LZW min code size 8, no local table,
  trailer `0x3B`). <=256 distinct colours are stored exactly (255 + transparent index 0 when the image has alpha < 128
  pixels), more are median-cut quantised from a 5-bit-per-channel histogram. LZW is the classic GIFCOMPR variable
  width/clear-code encoder. Verified by decoding with StbImageSharp and by a test that re-implements GifWriter's splice.
* `Graphics`: software rasteriser for every member of the contract, all non-indexed targets (indexed -> `InvalidOperationException`
  from `FromImage`). Details: `FillRectangle` x..x+w-1; `DrawRectangle` outlines (w+1)x(h+1), n-px pens use offsets
  -(n/2)..+((n-1)/2) without double blending of corner pixels; dashes follow the outline clockwise from the top-left;
  `DrawLine` is Bresenham with inclusive end points (wide pens: square brush, each pixel blended once);
  ellipse (pixel-centre test, outline = outer minus inner ellipse) and even-odd scanline polygon fill;
  `DrawImage` with nearest-neighbour scaling, mirroring for negative sizes, sub-rectangles, clipping and blending.
  Fast paths: same-format 16/24/32bpp row `memcpy` (SourceCopy, or source without alpha), Argb1555 -> 16bpp masked copy
  (only pixels with the alpha bit), Rgb555 <-> Argb1555 bit tricks; everything else converts rows through 0xAARRGGBB with
  per-destination-format generic (struct-specialised) loops. 4096 `DrawImage` calls of 16x16 Rgb555 tiles onto a
  1024x1024 Rgb555 bitmap take ~5-15 ms in Release.
  `Graphics` bumps `Bitmap.Version` once per public operation. `TranslateTransform`, `SetClip`, `Clear` (respects clip).

Deviations from GDI+ / things to know
* **DashOffset** semantics follow GDI+ (distance to the start of the pattern, i.e. pattern position = pixel index - offset).
  Ellipses ignore dash patterns.
* `TranslateTransform` is rounded to integers when applied; `SetClip` takes the rectangle in world coordinates **at the
  time of the call** (translation is applied once, then stored in device coordinates). Only one rectangular clip.
* Float overloads round to the nearest pixel (fills use pixel-centre coverage); no sub-pixel/anti-aliased output.
* `DrawImage`: only `GraphicsUnit.Pixel` (others throw `NotSupportedException`); `Graphics.DrawImage(bitmap, ...)` onto
  the same bitmap copies the source first. A destination `SourceCopy` with 16/32bpp alpha copies all source pixels.
* `MakeTransparent` converts the bitmap **in place** to Format32bppArgb (GDI+ does this by swapping the native image);
  pixels whose RGB equals the key (alpha ignored) become (0,0,0,0).
* `Bitmap` reads after `Dispose` throw `ObjectDisposedException` (GDI+: `ArgumentException`).
* Alpha blending rounds to nearest (+-1 compared to GDI+), straight alpha everywhere (GDI+ also premultiplies internally).
* Decoding always yields Format32bppArgb (GDI+ would give 8bppIndexed for palette PNG/GIF); `Save` of a 24/32bppRgb/555
  bitmap writes RGB-only PNG, of Argb formats RGBA.
* `BitmapData` got internal bookkeeping fields (still the contract's public surface).

Contract issues found (not changed)
* `Pen.DashStyle` and `Pen.DashPattern` are independent properties (setting `DashStyle` after `DashPattern` just switches the
  preset on); fine for MAGE, differs slightly from GDI+ where presets overwrite the pattern.
* `ColorPalette.Entries` is a fixed-size array: assigning a palette with another length than the bitmap's only copies
  the overlapping entries.
* `ColorPalette` has no indexer, so ported code must keep using `.Entries[i]`.

TODO-PORT: none for this package.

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

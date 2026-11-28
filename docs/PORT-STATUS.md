# Port status

The cross-platform port of MAGE Themes is **complete**: `mage/` (the original WinForms application, kept as the read-only reference) has a counterpart in
`src/Mage.Drawing` (System.Drawing replacement), `src/Mage.Core` (all logic) and `src/Mage.Desktop` (Avalonia UI) for every file except the deliberate omissions listed below.
This file starts with the overall summary (written by the final audit); the per-work-package sections after it are the detailed history / reference
(deviations, tests, `TODO-PORT` items of each package). `docs/PORTING.md` holds the architecture rules, `docs/UI-API.md` the public API the windows use to call each other
(the compile-only stubs it was written for are gone, it is documentation now), `docs/WINDOW-PORTING.md` the brief the window packages were built from.

## Summary

### What works
* **Everything the original does**, on Linux (verified headless with the Zero Mission (U) ROM), and by construction on Windows and macOS: open / save ROM, `.proj` projects, backups, the room editor
  (BG / clipdata / object editing, undo / redo, fill, copy / paste, zoom, test room, error list / rule validation), **every editor** (header, tileset, graphics, palette, tile table, animation, OAM, Samus,
  sprite, spriteset, map, connection, text, demo, physics, weapon, credits), **every tool and dialog** (add, import / export, patches, tweaks, bookmarks, clear ROM, options with all pages, help, about, update check, script output),
  themes, bookmarks, recent files / offsets, sounds, emulator launch.
* Same on-disk formats as the original (ROM edits, `.proj`, bookmarks, themes `.mtf`, tweaks `.mtw`, config / settings JSON, `.mgt/.mgr/.mgo/.rlebg/.lzbg` ...): the UI tests compare the ROM
  written through the windows byte for byte with the same edit made through the Core API.
* `dotnet build MAGE.Crossplatform.sln` is warning-free; the whole test suite is deterministic (5 consecutive runs, see "Test suite").

### How to build and test
```
export PATH=$HOME/.dotnet:$PATH DOTNET_CLI_TELEMETRY_OPTOUT=1 DOTNET_NOLOGO=1
export MAGE_TEST_ROM_ZM="/path/to/Metroid - Zero Mission (USA).gba"     # read only, a copy is opened; without it the ROM based tests do nothing
dotnet build MAGE.Crossplatform.sln
dotnet test  MAGE.Crossplatform.sln      # Mage.Drawing.Tests, Mage.Core.Tests, Mage.Desktop.Tests (headless Skia, no display needed)
```
Screenshots of the headless tests go to `/tmp/mage-screens/<package>/` (never into the repository: they show ROM graphics).

### Test suite
| Project | Tests | Notes |
|---|---|---|
| `Mage.Drawing.Tests` | 163 | pure managed, no ROM |
| `Mage.Core.Tests` | 63 | ROM based tests need `MAGE_TEST_ROM_ZM` (they skip / return without it) |
| `Mage.Desktop.Tests` | 325 | headless Avalonia + Skia; ROM based tests return immediately without `MAGE_TEST_ROM_ZM` |

`dotnet test MAGE.Crossplatform.sln` was run **5 times in a row on the final tree: 551 / 551 passed every time**, about 60 s per run (Desktop 55-64 s, Core 1 s, Drawing < 1 s); the per-test durations are
stable from run to run (largest spread: one test that opens 20 editors, 3.6-6.1 s).
* The Desktop tests run **sequentially** (`tests/Mage.Desktop.Tests/WP-Main/NoParallelization.cs`): the ROM / `Version` / `Settings` / `Ui.Services` / `FormMain.Instance` / open windows are process wide, and `Pump()` runs dispatcher jobs.
  Tests that change process wide state put it back (e.g. `Program.VibecodedFeatures`, `FileDialogs.TestHandler`, the recent offsets list); every test that needs a clean screen starts with `TestUtil.CloseAllWindows()`.
* **Two real causes of flaky runs were found and fixed** (the final audit hit them as a rare hang, about 1 run in 15, once as a 4.5 minute run, and once as three failing graphics editor tests). Each was diagnosed from the managed stack of the stuck test host
  (`dotnet-stack report`) or the failing stack trace:
  1. `InteractionTests.CoreHooksAreWiredToTheMainWindow` ran a `BackupService` with a 50 ms interval while the test thread called `HeadlessTestHelper.Pump()`. Every tick posts `FormMain.CreateBackup()` (two 16 MB ROM writes) to the UI thread and `Dispatcher.RunJobs()` runs
     until the queue is *empty*: as soon as one backup took longer than 50 ms (any disk hiccup) the timer refilled the queue faster than it drained and `Pump()` never returned. The test now waits for the timer thread to raise the event, stops the timer and only then pumps the (finite) queue.
  2. **Test order dependence.** xUnit v2 runs the test *classes* in a different random order every run, and the headless tests share process wide state. A window left open by one test (several tests never close the editors they open) was visible to the next: when a graphics
     editor applied an edit, `FormMain.UpdateEditors()` called `UpdateEditor()` on a stale `FormAnimation` of a ROM state that no longer existed (exception inside `Save()`, test failure), and a dirty editor left behind by a failed test made the next `TestUtil.CloseAllWindows()` ask
     "save changes?" through the real message box, which nobody can click (hang). Fix: the assembly-wide `[assembly: CleanSlate]` attribute (`tests/Mage.Desktop.Tests/CleanSlate.cs`) closes every window and restores `Ui.Services` / `FileDialogs.TestHandler` before and after every test, and
     `TestUtil.CloseAllWindows` answers such questions with "No" (a test's own fake keeps answering if it installed one) and logs them to `/tmp/mage-screens/closeall-prompts.log`, so a window that is dirty without the test having edited it is visible instead of blocking.
     (In the real application ROM changes close all editors - `FormMain.InitializePart1` - so this cannot happen there.)
  To provoke slow-disk timing the Desktop suite was run in a loop while a second process wrote 400 MB files (runs take 85-100 s instead of 63 s): before the fixes 3 of about 40 such runs hung or failed, with both fixes 14 of 14 passed (and no unexpected save prompt was logged).
* Everything else that could be time dependent was checked: the timing assertions have two orders of magnitude of headroom (edit + render + upload median 0.4 ms against a 50 ms limit, Debug build); the polling waits (animation timers, script output) wait *for the condition* with a
  4-20 s deadline instead of sleeping a fixed time; modal dialogs opened by the code under test are answered by `TestUtil.WhenShown` / `AuditUtil.WhenModalShown` (time based deadline, closes the dialog instead of blocking the run forever); there are no random inputs.
* The settings directory of the tests (`MAGE_CONFIG_DIR`) is private to each test process (`mage-desktop-tests-config-<pid>`, deleted at exit), so no run starts with the recent files / config of an earlier run.
* Test hooks (all `null` / off in the real application): `FileDialogs.TestHandler` (answers every file / folder picker), `FormMain.SkipUnsavedChangesPrompt`, the `*Override` file dialog hooks of individual windows,
  `RecentOffsetsMenu.ChooseBookmarkOverride`, `FormUpdateAvailable.OpenUrlOverride`, `HelpViewer.LaunchOverride`, `MAGE_CONFIG_DIR` (settings folder).

### Final audit (what the cross-window audit found and fixed)
The window packages were ported in parallel against compile-only stubs, so the seams between windows were the riskiest part. The audit tests live in `tests/Mage.Desktop.Tests/Audit/` and use the **real `FormMain`**
with the ROM loaded (screenshots: `/tmp/mage-screens/Audit/`):

| Test class | What it does |
|---|---|
| `MenuOpensWindowTests` | All 16 editors (+ the vibecoded Samus editor) are opened through their real menu item **and** their real tool strip button; each shows ROM graphics where it has any, a second click activates the open window (`FindOpenForm`), no message box. |
| `ToolsAndDialogsTests` | Every non-modal tool (shortcuts, bookmarks, tile builder, tweaks, patches, help, about, clipboard, import ending, all six *Add* entries, toolbar buttons) and every modal dialog (room options, test room, preferences, project settings, export tileset / BG, import from image, area / pixel image export, clear ROM) through the menus; the file based import / export items with the file picker "cancelled". |
| `CrossEditorTests` | The launch paths between editors, through the real buttons: tileset editor -> graphics / palette / tile table / animation editors, tile table / map / text / Samus / sprite / weapon / animation -> graphics / palette editor, spriteset editor and enemy editor -> sprite editor, header editor -> tileset / transparency / BG3 scroll / BG property / map dialogs, door editor -> connection editor (real context menu of the room view), `Test.ShowEmulatorPreferences` -> options on the "Tools" page. |
| `DataFlowTests` | The add tool creates data and opens the new editors (tileset, spriteset, animation, room -> main window jumps to it, room sprites, background); applying the graphics editor refreshes the main window's tileset and an open tile table editor (`FormMain.UpdateEditors` / `Editor.UpdateEditor`). |
| `RecentOffsetsTests` | The offset boxes of the editors have the recent offsets menu and remember typed offsets. |

Findings / fixes (the editors, tools, dialogs and launch paths themselves all worked; the real problems were at the edges):
* **Closing the main window did not end the process** when an editor was open that has no owner (the static `FormGraphicsNew.OpenGraphicsEditor` / `FormPaletteNew.OpenPaletteEditor` helpers show unowned windows, and
  Avalonia's default shutdown mode is "last window closed"). `App` now uses `ShutdownMode.OnMainWindowClose` like WinForms' `Application.Run(new FormMain())`.
* **`RecentOffsets` context menu was never wired** (the original's `FlatTextBox.ValueBox = true` boxes: right click = recent offsets + "Choose Bookmark...", leaving the box remembers the offset). New attached property
  `RecentOffsetsMenu.ValueBox` (`src/Mage.Desktop/Bookmarks/RecentOffsetsMenu.cs`), set in XAML on exactly the 29 boxes that have `ValueBox = true` in the original Designer files (animation: 1, header: 8, OAM: 3, Samus: 5, sprite: 2,
  tileset: 4, graphics editor: 2, palette editor: 1, tile table editor: 3).
* Stub-era workarounds removed: `ToolsUi.SetMainRoom` (reflection on the then private `FormMain.Room` setter) and the reflection in the tests (`Room`, `filename`); stale "stub" wording in tests / docs; unused `NeedsDrawing`.
* The pre-existing test hooks could not drive `FormMain`'s own file dialogs: new `FileDialogs.TestHandler` (null in the real app) answers every picker for tests (the headless platform has no file picker).
* Cross-platform hygiene (step 4): `Version.ConvertClipdata` still split on `"\r\n"` only (the embedded resources have LF; used by the clipdata conversion when importing rooms from the other game); `OamSerializer.FromASM` (user `.asm` files) and the
  music list parser now accept CRLF / LF / CR; Cmd is the primary modifier on macOS for the Ctrl+wheel / Ctrl+pointer gestures of the room view and all `PixelCanvas` editors (`PixelPointerEventArgs.Ctrl`, `RoomView`, OAM views)
  – the keyboard shortcuts already went through `HotKeys`; the emulator picker filtered `*.exe;*.app` (hid every Linux executable): platform dependent filter now; a failing emulator start (wrong file, no executable bit) shows a message instead of an unhandled exception;
  dropped files are matched case-insensitively (`photo.PNG`); `.mtf` entries in theme zips likewise. No hard-coded `\`, drive letters or `.exe` assumptions remain (the only `.exe` mentions are the emulator filter and `powershell` vs `pwsh` in `ScriptExecutor`),
  `Process.Start` of URLs always uses `UseShellExecute = true` / the Avalonia launcher with an `xdg-open` / `open` fallback, every font name has a fallback list, resource names are exact-case (checked by script), all 136 icon references resolve.
* Warnings (step 5): the nine warnings of Core (unused variable / fields, inexact `Stream.Read` in `GifWriter` -> `ReadExactly`) and the xUnit one are gone without behaviour changes.

### Known deviations from the original (all intentional; details in the package sections below)
* **No embedded web browser**: help / technical docs / legacy docs are extracted to `<LocalApplicationData>/MAGE-Themes/help/` and opened in the system browser (the update dialog too).
* `GfxView` / `TileView` / `TileDisplay` / `InterpolatedPictureBox` are replaced by `mage.Controls.PixelCanvas`; selection rectangles are animated "marching ants" instead of the static dashes.
* Settings live in `<ApplicationData>/MAGE-Themes/settings.json` (`MAGE_CONFIG_DIR` redirects it), `Properties.Settings` / `Properties.Resources` are re-implementations with the same names.
* Clipboard formats of the OAM / palette / Samus editors are JSON text / custom formats (no `DataFormats` objects); same content.
* Sound: `winmm` on Windows, `paplay` / `aplay` on Linux, `afplay` on macOS (fire and forget). Emulators are started without a shell (`open -a` for macOS `.app` bundles).
* WinForms group boxes / tool strips are Grid / StackPanel layouts (no absolute positions) so windows resize with any font; the only exception is the status-screen artwork of the test-room windows (`Canvas` in a `Viewbox`).
* The "legacy editors" option is hidden: only the *New* graphics / palette / tile table / map editors exist (deliberately dropped, see below).
* A handful of original bugs are kept bug for bug (marked `PORT-NOTE`), a few crashes / dead ends were fixed where the port could not reproduce them faithfully (each is a `PORT-NOTE` in the code and listed in the package sections).
* Avalonia differences that required code changes (listed per package): `TextChanged` is asynchronous, combo boxes drop their selection when the items are replaced, toggle buttons toggle before `Click`, radio buttons without `GroupName`.

### Not verifiable here (no Fusion ROM, no macOS / Windows machine, no display)
* **Fusion** (MF) code paths: every `Version.IsMF` branch compiles and follows the original, but only a Zero Mission (U) ROM exists. (Fusion test-room window, Fusion map tile types, hatch lock events, Fusion bookmarks / rules.)
* **macOS**: native menu bar (`NativeMenuHelper`), Cmd shortcuts, `.app` emulator launch via `open -a`, `afplay`. **Windows**: `winmm` playback, the `.exe` picker. Both are plain, guarded code but never ran.
* **Native dialogs**: the real file / folder pickers, the real clipboard of a desktop session (headless clipboard only), drag & drop of files from the OS (tested through `OpenDroppedFile`), real browser / emulator launch.
* **Real display behaviour**: focus handling, window stacking of unowned editors, flyout / context menu placement (the recent offsets menu opens at the pointer headless), GPU rendering (headless uses Skia software rendering), X11 / Wayland chrome.

### Deliberate omissions (completeness audit)
`mage/` has 233 non-designer `.cs` files. Every one has a counterpart in `src/` except these (all intentional):

| Original | Why there is none |
|---|---|
| `Editors/FormGraphics`, `FormPalette`, `FormTileTable`, `FormMinimap` | legacy editors, replaced by the `*New` editors (task brief) |
| `GfxView.cs`, `TileView.cs`, `Controls/TileDisplay.cs`, `Controls/Records.cs` (`Drawable` ...), `Theming/CustomControls/InterpolatedPictureBox.cs` | replaced by `PixelCanvas` |
| `Theming/CustomControls/Flat{TextBox,ComboBox,NumericUpDown,TabControl,CheckedListBox,TrackBar}.cs`, `Theming/MenuStrip*.cs`, `Theming/ContextMenuCustomRenderer.cs` | WinForms theming controls; Avalonia styles (`Theming/MageStyles.axaml`, `ThemeManager`) do the theming |

All designer files were compared with the port by script: every control that has an event handler exists in the port (name for name), and every handler of the original Designer exists in the port's XAML / code-behind (and is wired).
The 24 handler registrations whose *name* does not exist are replaced by Avalonia mechanisms: `FormMain` `menuItem_defaultView_Click` / `menuItem_defaultClipCollision_Click` (the "default view" items are real toggle items), `comboBox_room.KeyPress`
(Avalonia combo boxes are not editable), `tileView.TileMouse*` (-> `PixelCanvas` pointer events), `toolStrip_undo/redo.DropDownItemClicked` (-> the flyout items' own `Click`), `splitContainer1.SplitterMoved` (not needed);
`FormBookmarks` `tree_bookmarks_ItemDrag/DragEnter/NodeMouseClick` (-> `DragDrop.DoDragDropAsync`, `DragOver`, the tree's own selection), `FormCredits.CellValueChanged` (-> the commit handler), `FormSamus.contextMenu_oamNoSelection_Opening`
(one context menu), `FormSprite.textBox_iceResistance_TextChanged` (-> `ValueChanged`), `FormTweaks.lst_tweaks_Resize` (column resize). All 28 shortcut keys of the original main window and the FormDemo shortcuts are bound (`HotKeys`, Cmd on macOS).
Items that are not wired in the original either: `FormOam.button_editPal_Click` (handler without a button in the original Designer), `Import Rooms...` (hidden). Items that appear only with the "vibecoded features" setting (as in the original): Samus editor, Clear ROM, Flip Room H / V.

---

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
* Decoding yields Format32bppArgb except palette PNGs and GIFs, see "Infra fixups" (since then like GDI+); `Save` of a 24/32bppRgb/555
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
The skip attributes are a leftover of the time before Mage.Drawing existed; the probe now always succeeds, so nothing is skipped any more (only `[RomFact]` tests skip when `MAGE_TEST_ROM_ZM` is not set).

## WP-UIFoundation

**Status: done.** Everything of PORTING.md §7 is in `src/Mage.Desktop` (builds with 0 warnings on Linux) and covered by
`tests/Mage.Desktop.Tests` (see the summary at the top for the final test counts).
Screenshots (never in git): `/tmp/mage-screens/*.png` (`control-gallery.png` shows every control in light + dark).

Run the tests: `dotnet test tests/Mage.Desktop.Tests` (headless Skia, no display needed). Open the gallery in the real app:
*Debug → Control gallery* in the placeholder main window (`WindowManager.ShowSingle<ControlGallery>()`).

### Quick reference (final public API)

All types are public; namespaces as in §7. Conventions used everywhere: Avalonia **11.3.23**, `System.Drawing.Color/Point/Rectangle`
in the API of the ported WinForms controls (conversion via `mage.UI.Colors`), `mage.Platform.DialogResult/MessageBox*` from Core.

#### App shell (`App.axaml(.cs)`, `Program.cs`, `app.manifest`)
* `Program.BuildAvaloniaApp()` = `UsePlatformDetect().WithInterFont().LogToTrace()`; `Program.Main` starts the classic desktop lifetime.
  The old `mage.Program` statics (`Version`, `Config`, ...) were added later by WP-Integration (`mage.Program` facade over Core `AppState`).
* `App.Initialize` loads FluentTheme + DataGrid + ColorPicker styles + `Theming/MageStyles.axaml`, calls `ThemeManager.Initialize` and
  `WindowManager.Initialize`; `OnFrameworkInitializationCompleted` installs `AvaloniaUiServices` into `mage.Platform.Ui.Services`,
  hooks `Dispatcher.UIThread.UnhandledException` / `AppDomain.UnhandledException` (shows an error message box; only with the real desktop
  lifetime, not in headless tests) and opens `mage.FormMain`. `App.ShowUnhandled(Exception)` is public.
* `FormMain` is a **placeholder** window (menu *File / Debug → Control gallery / Help*), replaced by WP-Main (keep `FormMain.Instance`).
* Window icon: `Icons.AppIcon` (`Assets/mage.ico`); `MageDialog`s set it automatically.

#### Icons – `mage.UI.Icons`
All images of `mage/Resources/Icons`, `mage/Resources/*.png` and `mage/Resources/Misc/*.png` are in `Assets/Icons/` (flat, original names).
```csharp
Bitmap b = Icons.Get("toolbar_save");          // Avalonia bitmap, cached; ".png" and case are optional
button.Content = new Image { Source = Icons.Get("zoom_in"), Width = 16 };
Icons.TryGet("nope") == null;  Icons.Exists("toolbar_open");
```
XAML: `xmlns:ui="using:mage.UI"` → `<Image Source="{ui:Icon toolbar_save}"/>` or `Source="avares://MAGE/Assets/Icons/toolbar_save.png"`.

#### Dialogs – `AvaloniaUiServices`, `MageDialog`, `DialogExtensions`, `MessageBoxAsync`
```csharp
// Core + ported code: unchanged
DialogResult r = mage.Platform.MessageBox.Show("Save?", "MAGE", MessageBoxButtons.YesNoCancel, MessageBoxIcon.Question);
// new UI code
await MessageBoxAsync.Show(this, "Done", "MAGE", icon: MessageBoxIcon.Information);   // Task<DialogResult>

// a dialog window (axaml root <ui:MageDialog ...>), x:Name the buttons like the WinForms fields
public partial class FormJump : MageDialog {
    public FormJump() { InitializeComponent(); AcceptButton = button_ok; CancelButton = button_cancel; }
    void button_ok_Click(object s, RoutedEventArgs e) => DialogResult = DialogResult.OK;   // closes the window
}
var dlg = new FormJump();
if (dlg.ShowDialogSync(this) == DialogResult.OK) { ... }          // blocks in a nested dispatcher frame
string text = new FormInput().ShowDialogSync<string>(this);       // dialog calls Close("text")
```
* `ShowDialogSync(this Window dlg, Window owner = null)` returns `MageDialog.DialogResult`, or for plain windows the value passed to
  `Close(DialogResult)`; `ShowDialogSync<T>` returns the `Close(T)` argument. `owner == null` → active/main window; **no window at
  all (start-up)** → an invisible 1x1 "ghost" owner window is used so the dialog is still modal and blocking.
* `MageDialog`: `DialogResult` (setting ≠ None closes), `AcceptButton` (Enter), `CancelButton` (Esc), closing with the title bar =
  `Cancel`. XAML: `<Button ui:MageDialog.Result="OK"/>` sets the result on click (WinForms `Button.DialogResult`). `MageDialog.Click(button)`
  raises a click programmatically (`Button` has no `PerformClick`).
* Message boxes: vector icons per `MessageBoxIcon`, selectable text, default button focused + accent coloured, Enter/Esc,
  max width 600, centred on owner. Title-bar close → OK (OK box), No (YesNo), Abort (AbortRetryIgnore), else Cancel. Esc works like the
  title bar. `AvaloniaUiServices.ShowMessage` is callable from any thread (marshals to the UI thread).
* `SyncHelper.Wait(Task)` / `SyncHelper.Run(() => ...)` = the nested-frame helper used by all sync variants.

#### `FileDialogs`
```csharp
string path  = await FileDialogs.OpenFileAsync(this, "Open ROM", "GBA ROM (*.gba)|*.gba|All files (*.*)|*.*", initialDirectory: dir);
string[] all = await FileDialogs.OpenFilesAsync(this, "Import", "PNG (*.png)|*.png");
string save  = FileDialogs.SaveFile(this, "Export", "PNG (*.png)|*.png", defaultName: "tiles.png");   // sync (nested loop)
string dir2  = FileDialogs.PickFolder(this, "Select folder");
```
Returns local paths, `null` on cancel (or when no window exists). `FileDialogs.ParseFilter(filter)` → `FilePickerFileType`s (`*.*` → pattern
`*`), `FileDialogs.DefaultExtension(filter)` (used for Save). All sync variants exist as `OpenFile/OpenFiles/SaveFile/PickFolder`.

#### `ClipboardService`
```csharp
ClipboardService.SetText("x");  string t = ClipboardService.GetText();     // + SetTextAsync/GetTextAsync
ClipboardService.SetImage(bmp); mage.Drawing.Bitmap img = ClipboardService.GetImage();   // null if none; ContainsImage()
```
Images go out as PNG bytes in the platform formats `image/png` **and** `PNG` (read back from either; falls back to Avalonia's bitmap format).
The clipboard of the active/main window is used (`ClipboardService.GetClipboard()`); with no window open the calls are no-ops / return null.

#### `BitmapConversion`, `Colors`
```csharp
WriteableBitmap wb = bmp.ToAvalonia();                 // Bgra8888 / Unpremul copy via Bitmap.CopyToBgra32
bmp.UpdateAvalonia(ref wb);                            // reuses wb when the size matches, else replaces (disposes) it
mage.Drawing.Bitmap back = BitmapConversion.FromAvalonia(anyAvaloniaBitmap);
byte[] bgra = BitmapConversion.GetBgra32(avaloniaBitmap, out int w, out int h);
Avalonia.Media.Color a = System.Drawing.Color.Red.ToAvalonia();   System.Drawing.Color d = a.ToDrawing();
IBrush brush = color.ToBrush();   IPen pen = color.ToPen(2);      // also for Avalonia colours
```
Note: `mage.UI.Colors` collides with `Avalonia.Media.Colors` when both namespaces are imported – use `using Colors = Avalonia.Media.Colors;`.

#### `mage.Controls.PixelCanvas` (replaces GfxView / TileView / TileDisplay / InterpolatedPictureBox / plain PictureBoxes)
All coordinates/rectangles are **image pixels** (the control multiplies by `Zoom`); mouse events deliver image pixels.
```csharp
var canvas = new PixelCanvas { Image = bmp /* mage.Drawing.Bitmap */, Zoom = 4, ShowGrid = true, GridSize = 16 };
scrollViewer.Content = canvas;                       // measures to image size × zoom -> scrolls
canvas.PixelPointerPressed += (s, e) => { if (e.IsLeft) Draw(e.X, e.Y, e.Ctrl); };     // e.X/e.Y floor(pos/zoom), may be out of range while captured
canvas.PixelPointerMoved   += (s, e) => { if (e.Properties.IsLeftButtonPressed) Draw(e.X, e.Y); };
canvas.PixelPointerWheelChanged += (s, e) => { if (e.Ctrl) { Zoom(e.Delta.Y); e.Handled = true; } };
canvas.CursorRect    = new Rectangle(x, y, 1, 1);    // red 1 px outline   (X = -1 / empty = none)
canvas.SelectionRect = new Rectangle(x, y, w, h);    // marching ants (timer only while selection + attached)
canvas.Overlay += (s, e) => e.Context.DrawRectangle(null, pen, new Rect(x * e.Scale, y * e.Scale, w * e.Scale, h * e.Scale));
Core draws into bmp → canvas.Refresh();              // re-uploads only if Image.Version changed (also checked on every render)
```
* Properties: `Image` (`mage.Drawing.Bitmap`), `Source` (ready Avalonia bitmap, e.g. `Icons.Get`; ignored if `Image` set), `Zoom` (int ≥ 1, styled),
  `ZoomShift` (log2), `ShowGrid`, `GridSize`/`GridCellWidth`/`GridCellHeight`, `GridColor` (Avalonia `Color`, default 50 % white), `SelectionRect`,
  `CursorRect`, `CursorColor` (Avalonia `Color`, default red), `BackgroundColor` (Avalonia `Color`), `ShowCheckerboard`, `SwallowCtrlWheel`, `ImageSize`, `IsMarching`.
  XAML-bindable (`StyledProperty`): Image, Source, Zoom, ShowGrid, GridCellWidth/Height, GridColor, SelectionRect, CursorRect, CursorColor, BackgroundColor, ShowCheckerboard.
* Events `PixelPointerPressed/Moved/Released/Exited/WheelChanged` → named `PixelPointerPressed`, `PixelPointerMoved`, `PixelPointerReleased`, `PixelPointerExited`,
  **`PixelPointerWheelChanged`**; args `PixelPointerEventArgs { X, Y, Pixel, Position, Button (MouseButton), IsLeft/IsRight/IsMiddle, UpdateKind, Modifiers, Ctrl/Shift/Alt,
  Properties (button state), Delta, ClickCount, InImage, OriginalEvent, Handled }`. The pointer is captured on press and released when all buttons are up.
* Extension points: `protected virtual void RenderOverlay(DrawingContext ctx, double scale)` and event `Overlay(PixelCanvasOverlayEventArgs { Context, Scale, Size })`;
  both draw in screen pixels above grid/cursor/selection.
* Helpers: `ControlToPixel(Point)`, `PixelToControl(Rectangle)`, `Refresh()`. Ctrl+wheel is swallowed (zoom gesture; see ExtendedPanel). `Focusable` is false by default
  (set `Focusable = true` to receive `KeyDown` and take focus on click).
* Rendering uses `RenderOptions.BitmapInterpolationMode = None` and aliased edges; 4096×4096 @ zoom 4 measures to 16384² and is clipped by the ScrollViewer.

#### `HexNumericUpDown`, `HexTextBox`
```csharp
HexNumericUpDown.DefaultHexadecimal = Settings.Default.hexadecimal;      // static; app sets it (initial value of Hexadecimal of NEW controls)
var n = new HexNumericUpDown { Minimum = 0, Maximum = 0xFFFF, Value = 0x1234 };   // shows "1234"; n.Hexadecimal = false → "4660"
int v = (int)n.Value;   n.ValueChanged += (s, e) => ...;                 // e.NewValue is decimal?
var t = new HexTextBox { Value = 0x08000000 };  if (t.IsValid) use(t.Value);  t.TryGetValue(out int i);  t.LongValue
```
`HexNumericUpDown : NumericUpDown` (Fluent look; `Value` is hidden by a non-nullable `decimal`; WinForms defaults Min 0 / Max 100 / Value 0; `IsReadOnly`, `Increment`, `ValueChanged`
standard). Typed text accepts an optional `0x`. `HexTextBox : TextBox` parses like `Hex.ToInt` (`Convert.ToInt32(text, radix)` → "FFFFFFFF" = -1), invalid text sets `IsValid=false`
and the `:invalid` pseudo class (red border). Both have `Hexadecimal` (styled, initial = `DefaultHexadecimal`; the HexTextBox keeps its own static `DefaultHexadecimal`).

#### Colour controls (`System.Drawing.Color` in the API, same members/events as the WinForms originals)
`ColorSwatch` (new, simple: `Color`, `IsSelected`, `Click`), `DualColorSwatch` (`PrimaryColor`, `SecondaryColor`, `SwapColors()`, `SetColors()`, `ColorsChanged/…Swapped`),
`DualColorBox` (now public), `ColorBar` (`Channel`, `Value/Red/Green/Blue` 0..31, `SetColor`, `SelectedColor`, `ValueChanged` while dragging, `ValueCommitted` when done),
`HsvColorPicker` (`Hue/Saturation/Value` 0..255, `SetRgb5/SetRgb8/SetColor`, `GetRgb5`, `SelectedColor`, `ColorChanged/ColorCommitted`, static `HsvToRgb/RgbToHsv`),
`RecentColorDisplay` (`AddColor(s)`, `Colors`, `ColorClicked(RecentColorClickedEventArgs)`, `Capacity`, `HitTest`), `Seperator`, `ExtendedPanel : ScrollViewer`.
```csharp
colorBar_red.ValueChanged += (s, e) => UpdateFromBars();          // set size in XAML: Width/Height as usual, they measure to 256x20 etc. when unconstrained
recent.AddColor(Color.Red);  swatch.SetColors(Color.Black, Color.White);
```
Theme colours that `ThemeSwitcher.ChangeTheme(Control)` assigned in WinForms (`BorderColor`, `MarkerColor`, `SwatchOutlineColor`, `OutlineColor`, `HighlightColor`, ...) are **defaults**
here: unless a colour is assigned explicitly it is taken from `ThemeManager` (per control, honouring `ThemeVariantScope`) and the control repaints on theme changes.
`HsvColorPicker.BackColor` (gap colour; the original used `Control.BackColor`) defaults to transparent.

#### `mage.Theming.ThemeManager` / `ThemeColors` / `ThemeKeys`
```csharp
ThemeManager.Apply(new ThemeColors(t.BackgroundColor, t.TextColor, t.PrimaryOutline, t.SecondaryOutline, t.AccentColor));   // from Core ColorTheme
ThemeManager.Apply(ThemeColors.StandardDark);          // "Mage Dark";  ThemeColors.StandardLight = "Mage Old"
ThemeManager.Current;  ThemeManager.ThemeChanged;  ThemeManager.GetColors(controlOrVariant);
```
XAML never hard-codes colours: `Background="{DynamicResource MagePanelBackgroundBrush}"` (keys in `ThemeKeys`: `Background`, `Foreground`, `ForegroundDisabled`, `Accent`,
`AccentForeground`, `PrimaryOutline`, `SecondaryOutline`, `InputBackground`, `PanelBackground`, `CanvasBackground`, `Selection`; colours = key, brushes = key + `Brush`).
`Apply` picks Fluent's Dark/Light variant by background luminance (<0.5 = dark, like `ColorTheme.IsDarkTheme`) and maps the five colours onto Fluent's palette (accent, region,
base/alt/chrome/list), so *all* standard controls follow. Both variants are kept (`SetVariantColors`) so a `ThemeVariantScope` can show light and dark side by side.
`ThemeColors` mirrors `ColorTheme` (`BackgroundColor, TextColor, PrimaryOutline, SecondaryOutline, AccentColor`, `TextColorDisabled`, `TextColorHighlight` (contrast colour, same algorithm), `IsDarkTheme`).
TODO-PORT: `ThemeManager.Apply(ColorTheme)` overload + `ThemeSwitcher` facade (Themes dictionary, `ProjectThemeName`, JSON) once Core has `ColorTheme`; the Options page does the mapping.

#### `HotKeys`, `WindowManager`, `NativeMenuHelper`
```csharp
menuItem_save.InputGesture = HotKeys.Parse("Ctrl+S");            // WinForms strings: "Ctrl+Shift+Z", "Control, Shift, Z", "F5", "Alt+Enter", "Del", "Ctrl+D1", "Ctrl+Oemplus"
this.BindHotKey("Ctrl+Z", Undo);   HotKeys.Gesture(Key.S, KeyModifiers.Shift);   HotKeys.IsPrimary(e.KeyModifiers);   // Primary = Meta on macOS else Control
WindowManager.ShowSingle<FormPalette>(this, () => new FormPalette(rom));   // second call activates the open one
WindowManager.Show<FormAbout>(this);  WindowManager.OpenWindows;  WindowManager.GetOpen<T>();  WindowManager.CloseAll(except: main);  WindowManager.ActiveWindow / MainWindow
NativeMenuHelper.AttachNativeMenu(this, menuStrip_main);          // macOS only: mirrors the Menu into the system menu bar and hides it (UNTESTED on macOS)
```

#### Tests (`tests/Mage.Desktop.Tests`)
`TestAppBuilder` (real Skia + headless, `UseHeadlessDrawing=false`), `HeadlessTestHelper.Screenshot(window, path)` (relative paths go to `/tmp/mage-screens`, override with env var
`MAGE_SCREENSHOT_DIR`), `HeadlessTestHelper.Pump()`, `HeadlessTestHelper.WithRom(Action)` (copies the test ROM and loads it through Core),
`TestUtil.WhenShown<T>(w => ...)` (posts an action for a window that a *blocking* call is about to show – how the dialog tests "click" buttons), `RenderUtil.Capture/PixelAt`.
Tests that need a real `mage.Drawing.Bitmap` are `[AvaloniaFact(Skip = HeadlessTestHelper.NeedsDrawing)]` – **re-enable after merging WP-Drawing** (grep `NeedsDrawing`; they also contain the
Image.Version refresh, 4096² measure and clipboard-image round-trip tests).

### Deviations from §7 / notes
* `HexNumericUpDown` hides `Value` with a `decimal` (instead of `decimal?`); `ValueChanged` is the standard `NumericUpDown` event (args `NewValue/OldValue : decimal?`; old `(object, EventArgs)` handlers still bind).
  `Hexadecimal` is per control, initialised from the static `DefaultHexadecimal` (no reference to Core `Settings`).
* `ThemeManager.Apply(ThemeColors)` instead of `Apply(ColorTheme)` (Core not available when written) – see TODO below. `ThemeManager.Current` is `ThemeColors`.
* `PixelCanvas`: the wheel event is `PixelPointerWheelChanged`; `GridColor`/`CursorColor`/`BackgroundColor` are Avalonia `Color`s (XAML-bindable); added `Source`, `GridCellWidth/Height`,
  `ShowCheckerboard`, `SwallowCtrlWheel`, `IsMarching`, `ControlToPixel`, `PixelToControl`. Marching ants: black/white dashes 2-on/3-off, phase advances every 100 ms.
* `ShowDialogSync` without any window uses an invisible 1×1 "ghost" owner (instead of a non-modal `Show()` + nested frame) so the dialog is modal and returns `Close(result)` values.
* `ExtendedPanel` is a `ScrollViewer` (WinForms `Panel` with `AutoScroll`); the original "ignore wheel while Ctrl" is implemented by `PixelCanvas.SwallowCtrlWheel` (the scroll presenter sees the wheel
  before the panel). `RecentColorDisplay.AddColors` keeps the original behaviour (first item ends up most recent, although the original comment claims the opposite: PORT-NOTE in the test).
* `StatusAdapter` is **not** implemented (needs Core `Status`).
* The WinForms `Drawable`/`TileDisplay` classes (`Records.cs`, `TileDisplay*.cs`, `TileTableTooltip.cs`) are not ported here: use `PixelCanvas` (+ `Overlay` for the rectangles); `TileTableTooltip` belongs to WP-Editors.
* Interactive dialogs (file pickers, clipboard on real platforms, X11/macOS/Windows window chrome) cannot be exercised headless; macOS `NativeMenuHelper` untested.

### TODO-PORT (all resolved in the later packages)
* `StatusAdapter`, `ThemeManager.Apply(ColorTheme)` + `ThemeSwitcher` facade, the `DefaultHexadecimal` wiring, the `mage.Program` facade + command line handling, `HeadlessTestHelper.WithRom` and the real `FormMain` were all done by WP-Integration / WP-Main.
* Still not verifiable on the build server: `NativeMenuHelper` on macOS and the "ghost owner" start-up dialog on a real display (Windows / Linux / macOS) – see "Not verifiable here" in the summary.

## WP-Integration (historical: the window stubs described here were replaced by the real windows and have been deleted)

**Status: done.** Branch `t3/wp-integration-window-stubs`. Made the parallel window ports possible: every unported WinForms window exists as a
compile-safe stub, plus the application glue. Solution builds with 0 warnings / 0 errors, `dotnet test` passes for all projects
(Desktop: 144 tests; ROM tests run when `MAGE_TEST_ROM_ZM` is set, otherwise they do nothing).

### Window stubs (Part B) – contract in [docs/UI-API.md](UI-API.md)
* 81 stubs in `src/Mage.Desktop/<original path>.cs` (same namespace / class name, `[mage.UI.Stub("<owner WP>")]`, header comment
  `// STUB (WP-Integration): replaced by <WP> – keep the public members listed below, they are used by: <files>`). Window → `Window`,
  `ShowDialog()` windows → `mage.UI.MageDialog`, controls → `UserControl`. Constructors never throw (they only call `StubInfo.Apply`, which sets
  a title / "STUB – replaced by WP-x" content).
* The members of every stub were derived with a **Roslyn cross reference of the whole original `mage/` source** (all symbols of the stubbed types that are
  referenced from other classes, callers in already ported Core files and legacy editors excluded) – not by hand-grepping. `docs/UI-API.md`
  lists every stub with owner, kind, translated signature and original callers. The stub `FormMain` (`FormMain.cs` + `FormMain.axaml(.cs)`) is a real window
  (File → Open ROM / Debug → Control gallery / **Debug → Stub windows** (opens every stub) / Help) and implements `Editor`, `IRoomTestHost`
  (→ `IRoomViewOptions`); `OpenROM(path)` really loads the ROM through the Core APIs, `UpdateEditors()` / `FindOpenForm()` work on `WindowManager`.
* Not stubbed (as instructed): legacy `FormGraphics/FormPalette/FormTileTable/FormMinimap`, `GfxView`, `TileView`, `Controls/TileDisplay|Records`, `Theming/CustomControls/*`
  and the WinForms theme renderers. Callers of the legacy editors were dropped from the stub API (only the *New* editors exist).
* Classes the brief did not assign (assigned here): `Controls/TileTableTooltip` → WP-Editors-Tiles; `PictureBoxInterpolation` (inside `Tools/FormTestRoom.cs`) → WP-Tools;
  `Tweaks/ParameterControls/*` + `ITweakParameterControl` → WP-Options; `Options/{PageLists,OptionsPage,IClosablePage,IReloadablePage}` and the 12 option pages → WP-Options;
  `Tools/RoomViewSettings`, `Tools/FormRoomOptions` → WP-Main; **new** `Bookmarks/RecentOffsetsMenu` (UI half of `RecentOffsets`) → WP-Options.
* Type translations (also in each stub's comments): WinForms `Form` → `Window`/`MageDialog`; `System.Drawing.Bitmap/Image` → `mage.Drawing.*`; `ListBox`/`TreeNode`/`ToolStripMenuItem`/`StatusStrip` →
  Avalonia `ListBox`/`TreeViewItem`/`MenuItem`/`Control`; `PrivateFontCollection pfc` + `Font MonoFont(size)` → `FontFamily`; `RoomView.Scrolled` → `PointerWheelEventArgs`.
  `Form.IsDisposed` → `MageDialog.IsDisposed` (+ `Abort()` for constructors that closed themselves).

### Glue (Part A)
| Item | Where |
|---|---|
| `ThemeManager.Apply(ColorTheme)` (+ `ThemeColors.FromTheme`) | `Theming/ThemeManager.cs`, `Theming/ThemeColors.cs` |
| `mage.Theming.ThemeSwitcher` facade: `Themes`, built-in themes, `ProjectThemeName/ProjectTheme`, `ThemeChanged`, JSON helpers, `LoadFromSettings/SaveToSettings`; WinForms `ChangeTheme/InjectPaintOverrides` are **no-ops** | `Theming/ThemeSwitcher.cs` |
| `mage.UI.StatusAdapter.Create(TextBlock, params Control[])` | `UI/StatusAdapter.cs` |
| `mage.Program` facade (`Version`, `ShortVersion`, `Config`, `ExperimentalFeaturesEnabled`, `LegacyEditors`, `VibecodedFeatures`, `Services`, `CommandLineArgs`) + `Main` | `Program.cs` |
| `mage.UI.AppStartup` (version, settings migration, DI, `CoreHooks.Install`, `Hex.ToHex`, **`HexNumericUpDown/HexTextBox.DefaultHexadecimal`**, feature flags, `Config`, themes, sound + music list paths). `App` calls it on start-up (real desktop lifetime only), then opens `args[0]` if it is an existing file (like the original `Main`) and plays `mage.wav` | `UI/AppStartup.cs`, `App.axaml.cs` |
| `mage.UI.CoreHooks.Install()` – `BackupService.BackupRequested` → `FormMain.CreateBackup()` (UI thread), `UpdateChecker.UpdateAvailable` → `FormUpdateAvailable`, `Test.ShowEmulatorPreferences` → `FormOption(.., "Tools")`, `ScriptOutputHook` → `FormScriptOutput`, `AppState.VibecodedFeaturesChanged` → `FormMain.UpdateVibecodedFeatures()`, `AppState.ExperimentalFeaturesChanged` → "restart required" message box, `BookmarkManager.BookmarksChanged` → `FormBookmarks.UpdateBookmarkEditor()` | `UI/CoreHooks.cs` |
| FluentTheme `DensityStyle="Compact"`, `ControlContentThemeFontSize` 13, `Window` font 13, DataGrid 13 / row 22 – verified with the control gallery screenshot (`/tmp/mage-screens/control-gallery.png`) | `App.axaml`, `Theming/MageStyles.axaml` |
| `HeadlessTestHelper.WithRom(Action)` / `WithRom(Action<string>)` (copy of `MAGE_TEST_ROM_ZM` in a temp dir, `ROM.CheckROM/Initialize`, `Version.LoadProject`, `ROM.ResetEditedLists`; returns false when no ROM) and `TestEnvironment` (redirects `MAGE_CONFIG_DIR` to a temp dir so tests never touch the user's settings) | `tests/Mage.Desktop.Tests` |
| ~~`StubAttribute`, `StubInfo`~~ (removed with the stubs) | `UI/Stubs.cs` (deleted) |

**What stays in WP-Main's `FormMain.InitializeSettings`**: only the window-bound settings (view-option menu check states, zoom, `Bg3Color`, test-room SRAM
`testRoomSRAM/testRoomSramMF`, `ZM/MFglobalBookmarks`, recent files). Everything application-wide is done by `AppStartup` (and `SaveSettings` still has to write
`Config`, `ThemeSwitcher.SaveToSettings()`, `Hex.ToHex`, the feature flags, sound / music list paths).
Remaining `TODO-PORT` of UIFoundation that is now done: `StatusAdapter`, `ThemeManager.Apply(ColorTheme)` + ThemeSwitcher facade, `DefaultHexadecimal` wiring, `Program` facade, `WithRom`.

### Tests (`tests/Mage.Desktop.Tests`)
`StubTests` (removed together with the stubs) checked that every stub was documented in UI-API.md and could be constructed; `IntegrationTests` (ThemeManager/ThemeSwitcher/StatusAdapter/Program facade/AppStartup/hex defaults, every Core hook
loaded**; dialogs derive from `MageDialog`, editors implement `Editor`), `IntegrationTests` (ThemeManager/ThemeSwitcher/StatusAdapter/Program facade/AppStartup/hex defaults, every Core hook
reaches its window, `WithRom`, `FormMain` incl. `OpenROM` with the real ROM, `UpdateEditors`/`FindOpenForm`) are still there.

### Notes for the other work packages
* (historical) Replacing a stub meant: delete `<Name>.cs`, add `<Name>.axaml(.cs)`, keep the members of `docs/UI-API.md`.
* No Core / Drawing API was changed.

## WP-Main

**Status: done.** Branch `t3/wp-main-room-editor-resume` (continues `t3/wp-main-room-editor-3`). The main window, the room view and all dialogs / small windows of the package are real
`.axaml` + code-behind ports; every public member of `docs/UI-API.md` is kept (`FormMain` also implements `Editor`, `IRoomViewOptions` (via `IRoomTestHost`)). No Core change.

| Window | Notes |
|---|---|
| `FormMain` (`FormMain.axaml`, `.axaml.cs`, `FormMain.cs`, `.Menu.cs`, `.RoomLoad.cs`, `.Mouse.cs`, `FormMainControls.cs`) | Complete menu bar (every item, shortcut (`HotKeys`, shown in the menu and active window wide), recent files, default-view toggles), main tool strip, room tool strip (undo/redo split buttons with the 16 entry history, edit modes, fill, layer move, view/outline toggles, zoom), location / view / edit panels, tileset panel with clipdata list + zoom, status bar (coordinates, selection, clipdata, emulator + theme drop downs), error list, context menu, plain keys (W/A/S/D door resize, T test room, G go through door, Delete, `[` `]`, F fill), drag&drop of files, unsaved-changes prompt (open / close / drop), project load (`.proj`), periodic backups, settings load/save (`SaveSettings` on close), `IRoomViewOptions`/`IRoomTestHost`, `AppState.RoomRuleValidator`, `BackupService.BackupRequested` -> `CreateBackup` (via `CoreHooks`, UI thread), vibecoded / experimental menu entries. All 227 methods of the original `FormMain.cs` were compared one by one (scripted similarity check + manual review of everything that differs), see deviations. |
| `RoomView` | `UserControl` with its own `ScrollViewer`; the room is rendered by the unchanged Core/`Redraw` code into a 15 bit bitmap and only the redrawn rectangle is converted to BGRA and uploaded (`Upload(rect)`); overlays (red cursor, marching-ants selection, pulsing rule warnings, highlighted warning) are drawn in `Render`. Pointer events are exposed as `RoomMouseDown/Move/Up/Leave/DoubleClick` + `Scrolled` (Ctrl+wheel zoom). `redRect` / `selRect` keep the WinForms semantics (view pixels). |
| `FormEditDoor`, `FormEditEnemy` (preview via `SpriteGFX`), `FormEditScroll` | 1:1 ports, apply button starts disabled like the original, apply = `EditRoomObject` through `PerformAction`. |
| `FormClipboard`, `FormShortcuts`, `FormAbout`, `Warnings/ErrorListPanel`, `Tools/RoomViewSettings`, `Tools/FormRoomOptions` | Ported (error list: `ListBox` with the same columns (icon, position, rule, description), collapsible header, resize grip, `ErrorActivated` highlights the tile; room options: resize / clear data with the screens/blocks boxes). |
| `Dialogs/{FormEditDoorPresets, AreaImageExportDialog, RoomPixelImageExportDialog, BackgroundPropertyDialog, BG3ScrollDialog}` | Ported (`MageDialog`, `ShowDialogSync`). |

### Deviations / PORT-NOTEs
* The window / room view is split over several partial files; `FormMain.Room` has a public setter like the original (it was private in the stubs; fixed in the final audit).
* `FormMain.pfc` is an `Avalonia.Media.FontFamily` pointing at `Assets/Fonts/zm_digits.ttf` (new file, same font as the Core resource; the original used a `PrivateFontCollection`), `MonoFont(size)` returns a family list with "Input Mono" first.
* Tooltips of the room / tile view: the WinForms `Timer` + `ToolTip` pair became an Avalonia `ToolTip` attached to the canvas (same caption texts, same 'disable tooltips' option).
* **Avalonia combo boxes drop the selection when items are replaced / removed** (WinForms kept it): `comboBox_area_SelectedIndexChanged` and `UpdateRoomNumbers` set `skipEvents` and restore the selection (PORT-NOTE in the code; `UpdateRoomNumbers` was broken before this fix).
* **`TextChanged` is asynchronous** in Avalonia: `FormRoomOptions` / `FormEditDoor` use the property-changed route like the other windows; tests pump the dispatcher after setting text.
* `Program.LegacyEditors` branches dropped (only the *New* editors exist). `FormMain_DragEnter` -> `DragOver`. The splitter-moved repaint of the clipdata combo is not needed.
* Original bug (PORT-NOTE): `FileMode.CreateNew` when overwriting an existing export file.
* macOS: `NativeMenuHelper.AttachNativeMenu` mirrors the menu bar into the system menu bar.
* `Import Rooms...` (hidden in the original) stays hidden and unwired.

### Tests (`tests/Mage.Desktop.Tests/WP-Main/`, namespace `mage.Desktop.Tests.WPMain`)
* `MainWindowTests`: open the ROM through `FormMain`, switch areas/rooms, toggle every view option, block edit via simulated pointer events + undo + redo + save == the same edit through Core (byte identical ROM).
* `InteractionTests`: enemy drag and door drag via pointer events == the same move through Core (byte identical ROM, one undo step per drag), right-drag copy + left-click paste + fill, keyboard shortcuts (F1, Ctrl+2, Alt+2/4, Ctrl+= / Ctrl+-, Delete, Ctrl+Z/Y, `]`), context menu (opens only in object mode, enabled states, add sprite), unsaved-changes prompt (cancel keeps the window), recent files, settings saved on close and loaded by the next window, `UpdateRoomNumbers`, embedded digits font, Core hooks (`AppState.RoomRuleValidator`, `BackupService` -> backup file created on the UI thread, vibecoded menu entries).
* `RoomViewTests`: partial redraw == full redraw for every overlay option; edit + render + upload of a big room (< 50 ms), huge room edit stays fast.
* `WindowsTests`: edit door / enemy / scroll windows change the room like Core, door presets, shortcuts window selects clipdata, clipboard window, room options resize/clear, room view settings, export / BG dialogs, error list highlights.
* `MainWindowScreenshotTests`: `/tmp/mage-screens/WP-Main/FormMain-{light,dark}-z{1,2}.png` (Brinstar room 0), plus a PNG of every window; all looked at (the door window was widened because its right column was clipped).

### Not verified
* Native file dialogs, real macOS menu bar / `Cmd` shortcuts, real GPU rendering (headless renders through Skia software), Fusion code paths (cannot be loaded here), starting emulators (`Test Room`).
* Drag&drop of real files from the OS (tested through `OpenDroppedFile`).

### Infrastructure notes
* **Test parallelism**: `WP-Main/NoParallelization.cs` disables xUnit parallelisation for the whole test assembly (shared static ROM/`Ui.Services`/`FormMain.Instance` + `Pump()` running other queued tests nested made the full run hang with ~200 tests; sequential run = ~30 s).
* `FormMain.SkipUnsavedChangesPrompt` (test hook): `FormHeaderTests.MainWithRoom` and the audit tests set it, because the real window asks to save an edited ROM when it is closed (message boxes answered by `RecordingUi` would also work).
* `RecordingUi` (tests) must stay installed while windows are closed after a failed assertion, otherwise the real "unsaved changes" message box blocks the test run.
* Headless: `Window.MouseMove` needs `RawInputModifiers.LeftMouseButton` / `RightMouseButton` for drags; `ContextMenu.Open()` does not raise `Opening` (use a real right click).


**Status: done.** Branch `t3/oam-sprite-editors-resume`. `FormOam`, `FormSprite`, `FormSpriteset` are real `.axaml` + code-behind ports (stubs removed); the public members of
`docs/UI-API.md` are kept (`FormOam(FormMain, int?, int?, int?, bool)`, `FormSprite(FormMain, byte)` + `UpdateEditor()`, `FormSpriteset(FormMain, byte)` + `UpdateEditor()`).
All three code-behinds were diffed method by method against the originals (every original method exists in the port; the differences are the Avalonia API translation only).
No Core / Drawing change. `0 errors`, no warnings in the owned files.

| Window | Notes |
|---|---|
| `FormOam` | Data/OAM/Part control groups, frame + part combos, hex part properties, size combo, flips, palette + graphics (VRAM) views, OAM frame canvas with part outlines (hovered / selected / all), origin lines, multi selection rectangle, dragging with snap (Shift = axis lock, Alt = no snap), arrow-key movement with the 600 ms undo-group debounce, cut/copy/paste (+ "paste here"), layer reorder, frame add/duplicate/remove/move, animation preview (`DispatcherTimer`, per-frame duration), undo/redo split buttons with history flyouts (`Actions/OamEditor/*`), import/export `.mgo` (`OamSerializer`), `.asm` and `.gif`, Ctrl+wheel zoom, edit palette (stub `FormPaletteNew.OpenPaletteEditor`). |
| `FormSprite` | Stats, vulnerability, drop probability (hex) + percentage boxes kept in sync, graphics / palette pointers, AI offset, preview (`PixelCanvas`), launching `FormGraphicsNew` / `FormPaletteNew` through their stub API, apply identical to the original. |
| `FormSpriteset` | Slots, sprite / GFX row combos, graphics + palette views with the bold GFX/palette row labels, preview, add/remove slot, apply (+ `main.ReloadRoom`), raw import/export. |

### Deviations
* **TileDisplay + Drawable** -> `PixelCanvas` + a private `Drawable` class drawn from the canvas `Overlay` event (pens are Avalonia `IPen`s; the dashed selection pens are the original 2/3 dash pattern). Zoom values stay shifts (`maxZoom 4`, `Zoom = 1 << shift`).
* **Clipboard**: custom clipboard formats are not portable; the parts are stored as the original JSON, as text with the prefix `MageOamParts:` (`ClipboardService`). `Copy`/`Paste` otherwise identical.
* Context menu: `ContextRequested` on the OAM canvas picks the selection / no-selection menu like the two `Opening` events did. "Paste here" uses the position of the right click.
* Mouse position for "paste at cursor" comes from the last pointer position over the canvas instead of `Cursor.Position`.
* `PORT-NOTE`s: clicking the grid line below the last palette row can no longer select the non-existing row 16; the key-debounce timer stops after its first tick (the WinForms timer kept firing every 600 ms, which also kept `KeyDebounceWindowActive` true forever); `FormSprite` ignores the -1 selection reported while the sprite list is rebuilt.
* The percentage total of `FormSprite` shows e.g. `100.10000000000002%` like the original (floating point sum, original behaviour, not changed).
* Test hooks: `FormOam.OpenFileOverride/SaveFileOverride`, `FormSpriteset.OpenFileOverride/SaveFileOverride` replace the native file dialogs; `FormOam.AnimationTimer_Tick` is public.
* OAM view is centred on the scrollable canvas (like `AutoScrollPosition` of the original), not on the frame origin.

### Tests (`tests/Mage.Desktop.Tests/WP-Editors-Sprites/EditorsSpritesTests.cs`, 11 tests, ROM based)
Spriteset: opens + renders (graphics / palette / preview, light + dark screenshots), slot edit/add/remove + apply compared with the Core `Spriteset` write, raw import/export.
Sprite: opens + renders, stats / drops / vulnerability edit + apply compared with `SpriteStats`. Oam: renders (screenshots light + dark + empty editor, `/tmp/mage-screens/WP-Editors-Sprites/`, looked at),
part edit through the property controls + save compared with the same edit through Core types (serialised OAM identical), part drag with simulated pointer events, animation preview advances
frames, add/reorder/copy/paste/cut/undo/delete parts and frame operations, import/export (`.mgo`, `.asm`), graphics/palette offset controls, empty editor + invalid offsets.

### Not verified
* Native file dialogs, GIF export content, Fusion paths (`!Version.IsMF` branches), the real `FormGraphicsNew`/`FormPaletteNew` launched from the editors (other packages' windows), clipboard on a real desktop (headless clipboard only).

## WP-Editors-Misc

**Status: done.** Branch `t3/wp-editors-misc-port-2` (continues the interrupted `t3/wp-editors-misc-port`). All eight windows are real `.axaml` + code-behind
ports, the public members of `docs/UI-API.md` are kept (`FormText(FormMain)`, `FormCredits()`, `FormDemo()`, `FormConnection(FormMain, int tab)`, `FormHeader(FormMain)`,
`FormPhysics()`, `FormMinimapNew(FormMain)`, `FormMinimapDialog(byte, Size)` + `SelectedPoint`). `0 warnings / 0 errors`, `dotnet test tests/Mage.Desktop.Tests` = 162 passed.
No Core / Drawing change.

| Window | Notes |
|---|---|
| `FormText` | Text list / language / number combos, word-wrap + mark-newlines options, in-game text preview (8bpp `Mage.Drawing.Bitmap` in a `PixelCanvas`, zoom 100-1600 % via the status-bar drop down), parse / apply identical to the original (`Write(..., prevLen*2, ptr, false)` repoints when the text grows). |
| `FormCredits` | `DataGrid` (type = ComboBox cell, text = mono text cell, > 35 chars turns red while typing and is rejected on commit), Add/Delete line buttons + Del key (the WinForms "new row" of the grid), import/export `.txt`, Test Credits. Works on an `ObservableCollection` mirror of `Credits.Entries` (Avalonia's grid needs `INotifyCollectionChanged`, Core has a `BindingList`) which is copied back before write/test/export. |
| `FormDemo` | Input list (`DataGrid`, multi-select, context menu Insert/Delete/Cut/Copy/Paste Insert/Paste Write + the WinForms shortcuts Ins/Del/Ctrl+X/C/V/B), RAM tree (`TreeView`, values appended as `(xx)`), Set / Apply / Test Demo / import-export `.mgd`. |
| `FormConnection` | Four tabs (area connections, event based door connections, location names with language, hatch lock events incl. MF variant: "When" column + radio buttons hidden, ZM: hatch 6/7 added). Lists are `DataGrid`s with the mono font from `FormMain.MonoFont`. |
| `FormHeader` | All header fields (`HexTextBox` so invalid values get the red border), preset buttons call `TilesetDialog`, `TransparencyDialog`, `BG3ScrollDialog`, `BackgroundPropertyDialog`, `FormMinimapDialog` through their stub APIs (`ShowDialogSync`), music drop-down synced with the music box, apply + `main.ReloadRoom(true)` for the open room. |
| `FormMinimapNew` | Tile picker + map in two `PixelCanvas`es, area / display-state combos, tile type combos, flip H/V (buttons + H/X/V/Y keys), room outlines (overlay with the two dashed pens), grid, zoom (buttons + Ctrl+wheel), draw (left drag), select (right drag), Ctrl+A, G = jump to room, undo/redo split buttons with history drop-downs (`GenericUndoRedo`, `DrawMapTileAction` from Core), import/export raw + PNG, Expand Tiles, Edit GFX. Uses `mage.Data.MapTile` from Core. |
| `FormMinimapDialog` | `PixelCanvas` (256 px map shown at zoom 2 = the original 512 px), red rectangle follows the mouse (`8 * room size` map pixels), click returns `SelectedPoint`. |
| `FormPhysics` | `DataGrid` with bold section rows, value box + Apply writes 1 / 2 byte values to every offset. |

### Deviations
* `FormCredits`/`FormDemo`/... namespaces are the ones of the UI-API stubs (`mage`), `FormCredits` was `mage.Editors` in the original.
* **Layout**: WinForms group boxes are `HeaderedContentControl Classes="group"` (new style file `Editors/MiscStyles.axaml`, included with `<StyleInclude Source="avares://MAGE/Editors/MiscStyles.axaml"/>`; Avalonia has no GroupBox). Tool strips are plain `StackPanel`s of `Button`/`ToggleButton`/`SplitButton` (`Classes="tool"`).
* **`TextChanged` is asynchronous in Avalonia** (raised after the assignment returned), the WinForms handlers were synchronous and rely on a `loading` flag. Windows with such flags observe `TextBox.TextProperty` through `PropertyChanged` (FormDemo, FormHeader, FormConnection); `FormText` additionally remembers the programmatically set text (`loadedText`) because it uses the real event.
* `FormText`: the Avalonia `TextBox` may report `\n` line breaks, the parser needs the WinForms `\r\n` -> the text is normalised in `ParseText` (PORT-NOTE). Zoom is `PixelCanvas.Zoom = 1 << zoom`.
* `FormConnection.GetLocationTextPtr` split `textLists` on `"\r\n"` only; with LF line endings (Linux checkout / embedded resource) nothing was found -> now splits on `\r\n`, `\r`, `\n` (PORT-NOTE).
* `FormMinimapNew`: `TileDisplay` + `Drawable` are replaced by `PixelCanvas` + a small private `Marker` (cursor = `CursorRect`, selection = `SelectionRect` marching ants instead of the static black/white dashes) and a private `TileArgs` that reproduces `TileDisplayArgs` (control position minus tile grid origin, pixel position, tile index). Room outlines are drawn in the canvas `Overlay` event. Zoom values stay shifts (`1 << zoom`, `maxZoom 4`). Rooms that fail to load are skipped in the outline list (the original crashed).
* `FormMinimapNew`/`FormHeader` tolerate `main.Room == null` (only happens in tests that build a `FormMain` without loading a ROM); the real FormMain always has one.
* `FormCredits`: no validation of the row on `DataGridViewDataError`; the 35-character limit is checked while typing (red) and when committing a cell (message box, edit cancelled), as `CellValidating` did.

### Tests (`tests/Mage.Desktop.Tests/WP-Editors-Misc/`, namespace `mage.Desktop.Tests.WpEditorsMisc`)
Every window opens with the ZM test ROM, is rendered (screenshots `/tmp/mage-screens/WP-Editors-Misc/*.png`, light + dark for FormText, FormDemo, FormConnection (area tab), FormHeader,
FormMinimapNew, FormCredits, FormPhysics; looked at) and has at least one edit test that drives the UI and compares the ROM with the same edit made through Core / direct writes
(text append, demo input + RAM byte, area connection add/remove, door events, location names, hatch lock add, header fields + map dialog, credits lines, physics values,
map tile draw + undo/redo, selection flip).

### Not verified / remarks
* File dialogs (import / export buttons), `Test Demo` / `Test Credits` (start an emulator) and the Fusion code paths (MF: credits alignment, demo RAM, hatch locks, map tile types) cannot be exercised here.
* The preset dialogs of `FormHeader` (`TilesetDialog`, `TransparencyDialog`, `BG3ScrollDialog`, `BackgroundPropertyDialog`, `FormMinimapDialog`) are exercised through the real `FormMain` by `tests/Mage.Desktop.Tests/Audit/CrossEditorTests` (final audit).
* Real-window checks on a display (focus / key handling of the map canvases: `PixelCanvas.Focusable = true`, keys work after a click like in WinForms; drop-down flyouts) were done headless only.

### Infrastructure notes
* `x:Name` on a `DataGridColumn` does not generate a field (Avalonia name generator) - look the column up in `Columns`.
* `Avalonia.Headless` `MouseDown/MouseMove` throw "TopLevel must be a headless window" for modal dialogs shown through `ShowDialogSync`; tests invoke the dialog's handlers instead.
* (resolved) `FormMain.Room` is public now; the tests assign it directly (`FormHeaderTests.MainWithRoom`, `ToolsTestUtil.MainWithRoom`).

## WP-Tools

**Status: done.** Branch `t3/port-tool-windows`. All eleven windows + `PictureBoxInterpolation` are real `.axaml` + code-behind ports (stubs removed), the public members of
`docs/UI-API.md` are kept (`FormAdd(FormMain, int)`, `FormClearRom()` + `CreateBackup`/`Selection`, `FormImportEnding()`, `FormImportLZ77BG(FormMain)`, `FormImportRLEBG(FormMain, string = "")`,
`FormImportRoom(FormMain, string)`, `FormPatches()`, `FormPortBG(FormMain, int, string = "")`, `FormTestRoom(FormMain, sRamZm = null)`, `FormTestRoomFusion(FormMain, sRamMf = null)`,
`mage.Tools.HelpViewer(string page = null, string fragment = null)`). Every code-behind was ported method by method from the original. `0 errors`, no warnings in the owned files,
`dotnet test tests/Mage.Desktop.Tests` = 208 passed (ROM `MAGE_TEST_ROM_ZM` set), Core tests 59 passed.

| Window | Notes |
|---|---|
| `FormClearRom` (dialog) | Four group boxes with the 15 asset check boxes (+ the tool tips of the original), dependency locking (`RomClearer.WithDependencies`), notes label, backup check box, Select All / None, Clear. The actual clearing stays in `FormMain` (as in the original). |
| `FormPatches` | `DataGrid` (Patches / Author / Applied) instead of the `ListView`; Apply writes the IPS patch via Core `Patch`, the row switches to "Yes". |
| `FormImportEnding` | Ending combo, requirements, image in a `PixelCanvas` (scrollable), Open (PNG/BMP/GIF/JPEG/TIFF) → Go (`Quantize.Kmeans`, preview) → Apply (`Ending.SaveEnding`), status bar text of the original. |
| `FormImportRoom` | Replace (current / original room) + Import (BGs, sprites, doors, scrolls) + convert clipdata + preserve data; a wrong file closes the dialog from the constructor (`Abort()`, callers check `IsDisposed`). |
| `FormImportLZ77BG`, `FormImportRLEBG` | Open image → options / palette rows (auto or `ListBox` multi select) → `PortImage` → writes palette / graphics / tile table; `FormImportRLEBG(main, file)` opens the image directly. |
| `FormPortBG` | Import RLE / LZ77 background (file dialog in the constructor, cancelled → `Abort()`), export background. |
| `FormTestRoom`, `FormTestRoomFusion` | The status-screen artwork windows: all item / beam / suit pictures are `PictureBoxInterpolation` (toggle by click), numeric boxes in the game colours, suit combo / lock level combo, Play → Core `Test.Room` (writes `test.gba` into the configured test folder and starts the configured emulator), Cancel. |
| `PictureBoxInterpolation` | Now in its own file `Tools/PictureBoxInterpolation.cs`: an Avalonia `Image` with `Checked`, `InterpolationMode` (`BitmapInterpolationMode`, default none = nearest neighbour), `Picture` (a Core `mage.Drawing.Bitmap`, stretched) and a `Click` event (+ `PerformClick()`). |
| `HelpViewer` | Small window (menu *Docs* → MAGE Help / Technical Information / Legacy Editors + three buttons). Avalonia has no web browser control: the three embedded documents (`mage.Docs.*`, with the project-theme CSS injected exactly like the original `GetCustomCSS`) are written to `<LocalApplicationData>/MAGE-Themes/help/` and the requested page (+ `#fragment`) is opened with the system browser (`Process.Start` `UseShellExecute=true`, fallback `xdg-open` / `open`). Links between the pages and anchors work because all pages live in one folder. The docs contain no images. Static API: `HelpViewer.ExtractDocs()`, `GetPageUrl(page, fragment)`, `OpenInBrowser(url)`, `CacheDirectory`, `LaunchOverride`. |

### Deviations / notes
* **FormTestRoom / FormTestRoomFusion layout**: the original is a fixed 720x480 (Fusion: 720x552) picture with controls placed on it. A `Canvas` inside a `Viewbox` keeps that (scales with the window) – the only place where absolute positions are used (PORT-NOTE in the axaml). The ZM digits font is taken from `FormMain.pfc` (`FontFamily.Default` while the stub FormMain has none). The custom `FlatTextBox`/`FlatComboBox` borders are plain borderless `TextBox`/`ComboBox` in the game colours.
* `FormPortBG`/`FormImportRLEBG`: when no file is passed the constructor shows the file dialog (`FormPortBG.OpenFileOverride` static test hook; `OpenFileOverride`/`SaveFileOverride` instance hooks on the other windows).
* `PORT-NOTE`s: `FormPatches` – a missing patch resource no longer shifts the following rows (original `continue` skipped the `j++`); `FormTestRoom(Fusion)` – `Hex.radix` is restored when a value is invalid (original left it at 10).
* (resolved in the final audit) `FormImportRoom` assigns `main.Room = rm` directly; the reflection helper `ToolsUi.SetMainRoom` was removed.
* `FormAdd`: `main.Focus()` → `main.Activate()`; the editors it opens (`FormTileset`, `FormSpriteset`, `FormAnimation`) are shown with `Show()` like in the original. The tab pages' "initialised" flags are a `bool[]` (original: `TabPage.Tag`).
* Long running operations (`FormImportEnding` convert / save) call `ToolsUi.FlushUi()` (`Dispatcher.RunJobs`) after setting the status text instead of `Refresh()`; they still block the UI thread like the original.

### Core changes (minimal, marked `// WP-Tools`)
* `Version.PatchList` and `Ending.GetData` split the embedded list files only on `"\r\n"`; the embedded resources have LF line endings, so the patch list had one line (→ `IndexOutOfRange` in `FormPatches`) and `Ending` could not find its pointers. Both now split on `\r\n`, `\r`, `\n`. (`Version.cs` line ~181 `Split("\r\n")` of another list was left untouched.)

### Tests (`tests/Mage.Desktop.Tests/WP-Tools/`, namespace `mage.Desktop.Tests.WpTools`, 20 tests, all ROM based)
Screenshots in `/tmp/mage-screens/WP-Tools/*.png` (light + dark; looked at). Each test that edits compares the ROM (or the produced file) with the same operation made through the Core API:
patch applied through `FormPatches` == `Patch.Apply`; `FormClearRom` dependency locking + `RomClearer.Clear` with its selection on the temp ROM copy; `FormTestRoom` toggles items / values and **Play writes the same `test.gba` as `Test.Room`** (fake emulator script, temp test folder) incl. invalid input; `FormTestRoomFusion` toggles / save state; `HelpViewer` extracts the three themed documents, builds page + anchor URLs, menu / buttons (launcher replaced); LZ77 BG and RLE tileset import from a PNG generated in a temp dir == `PortImage` sequence of Core; wrong image dimensions message; `FormPortBG` export == `BG.WriteRLE/LZ77`, RLE import == `BG.Import`, cancelled dialog → `IsDisposed`; `FormImportRoom` == `Room.Import` (+ wrong file type); `FormImportEnding` PNG → convert → apply, the ending stored in the ROM equals the converted preview pixel by pixel; `FormAdd` every tab renders and fills its lists, blank / copy room, tileset, spriteset, animation tileset / graphics / palette, background, room sprites == `Add.*` Core calls. `StubTests.MageDialogIsDisposedAfterClosing` now uses `FormClearRom` (it used the `FormImportRoom` stub with a `null` main).

### Not verified
* Native file dialogs and the real system browser / emulator launch (test hooks replace them; `Process.Start` of the browser and `xdg-open` fallback untested), Fusion ROM paths (`FormTestRoomFusion` only opens/toggles; `Test.Room` for MF not run), macOS `open -a` emulator start, the ZM digits font on a real display (`FormMain.pfc` is covered by `InteractionTests`). The tools are exercised through the real `FormMain` menus by the audit tests.

## WP-Options

**Status: done.** Branch `t3/wp-options-port-2` (continues the rate-limit-interrupted `t3/wp-options-port`, whose WIP was reviewed against the originals; five pages were kept, the rest written).
All windows / pages of the package are real `.axaml` + code-behind ports and keep the public members of `docs/UI-API.md`. No Core / Drawing change.

| Window | Notes |
|---|---|
| `FormOption` (+ `OptionsPage`, `PageLists`, `IClosablePage`, `IReloadablePage`) | `MageDialog`; page list on the left, the page (and the optional custom status strip of the page) on the right, "requires ROM" banner, `IReloadablePage.LoadPage()` on every switch, `IClosablePage.ClosedPage()` when switching away / closing. `CurrentPage` exposes the shown page. `OptionGroup` (new, `Options/OptionGroup.cs`) is the group-box replacement used by the pages. |
| Application pages | `PageAppearance` (theme list, add / remove / rename ("Confirm Edit"), 5 hex colour boxes with live swatches, `ThemeSwitcher.ProjectThemeName` -> `ThemeManager.Apply` applies the theme live, `.mtf` import / export + zip import / export in the custom status strip, colour behind BG3 via the 15 bit `FormColorPicker`), `PageDefaults` (view defaults mirror the `FormMain.menuItem_default*` check items, number base, tooltips), `PageRom` ("Tools": emulator list add / remove – the file picker accepts `*.exe;*.app` so macOS `.app` bundles work –, test-ROM folder, symbol-file option), `PageRules` (check boxes per `IClipdataRule` from `AppState.Services`, generic / MF / ZM groups, writes `AppState.Config.SetRuleEnabled`), `PageSoundpacks`, `PageMusiclists` (folder pickers, `.txt` list editor saved when switching away / closing), `PageUpdates`, `PageAdvanced` (the "legacy editors" check box exists but is **hidden** – only the New editors are ported). |
| Project pages | `PageOverview` (project dates, room counts per area, resource counts), `PageCompiling` (script path picker `*.bat;*.ps1;*.sh`), `PageBackups` (format string validated like the original, red border when invalid, periodic `BackupService`), `PageSprites`. All read / write `Version.ProjectConfig`. |
| `FormTweaks` + `TweakParameterValue/Selection/Toggle`, `ITweakParameterControl` | List (icon = applied, name, author), properties panel appears when a tweak is selected, dynamic parameter controls from `Tweak.Parameters` (tool tip = parameter description), Apply (Core `TweakValidation` + `Tweak.Apply(ROM.Stream)`) / Revert / Delete (confirmation), "Add Tweak -> Import..." (`.mtw`, multiple files). The parameter controls implement `ITweakParameterControl` (the original controls did not). |
| `FormBookmarks`, `BookmarkCopyDialog`, `RecentOffsetsMenu` | Three collection lists (internal read only / global / project, add / remove / import / export), `TreeView` of `BookmarkNode : TreeViewItem` (`Tag` = `BookmarkItem`; folder / bookmark vector icons), search (fuzzy, 500 ms throttle), details (name / value / description), context menu + tool buttons (create bookmark / folder / copy / export folder / delete), drag & drop moves (`DragDrop.DoDragDropAsync`, drop on folder = append, on bookmark = insert after it, on empty space = collection root, a folder cannot be dropped into itself), expand-depth menu, dialog mode (`FormBookmarks(true)`, `ResultValue` = the chosen `BookmarkNode`, double click). `RecentOffsetsMenu.Create(TextBox)` / `Show(anchor, textBox)` = the recent-offsets context menu ("Choose Bookmark..." opens `FormBookmarks(true)` and calls `RecentOffsets.AddRecentOffset`). **Wired in the final audit** as the attached property `RecentOffsetsMenu.ValueBox="True"` (= `FlatTextBox.ValueBox`): right click on the offset boxes of the editors opens the menu, leaving the box remembers the offset as a recent offset (see "Final audit"). |
| `FormUpdateAvailable` | Skip = `UpdateChecker.IgnoreVersion`, Download / View release page open the browser (`TopLevel.Launcher`, fallback `Process.Start` shell execute). |
| `FormScriptOutput` | Runs `ScriptExecutor` when shown, streams stdout / stderr lines (posted to the UI thread) into a read-only mono-spaced box, OK + `NewOutputPath` on success, "Compilation Failed" panel with "Continue with original ROM" on failure (auto-continue with `CompilationIgnoreErrors`), Cancel / closing kills a running script. |

### Deviations / PORT-NOTEs
* **`PageLists.ApplicationOptionPages` / `ProjectOptionsPages` are properties that build a fresh set of pages on every access** (the original had static field instances). A detached, templated Avalonia page cannot be re-attached to a second dialog reliably; the pages load their values from the settings when shown, so behaviour is the same.
* `TextChanged` is asynchronous in Avalonia: pages with `init` guards observe `TextBox.TextProperty` through `PropertyChanged` instead (Appearance, Backups, Compiling, Tools, Bookmarks).
* Radio buttons use no `GroupName` (`OptionsUtil.ExclusiveRadios`): Avalonia puts the buttons of a never attached page into one process wide group, so unused page instances unchecked the shown page's buttons (this once flipped `Hex.ToHex`).
* `BookmarkCopyDialog`: the collection list is also filled for the initial target (the original showed an empty list until the target was toggled).
* Pages read `FormMain.Instance` lazily (the original captured it in the constructor) and tolerate `null` (tests / start-up).
* `PageRom`: the original compares the emulator *name* with the stored *paths* (never equal) before adding; kept. `FormTweaks`: the three buttons / drop-down of the strip are `Add Tweak ▾ -> Import...`.
* `TweakParameterSelection`: malformed options show the message box and the control is disabled (the original continued and crashed on `null` options).
* `FormBookmarks`: moving an item inside the same folder removed the *new* entry from the data list in the original (`List.Remove` finds the first equal reference) so the tree and the data disagreed – the old entry is now removed first (PORT-NOTE in `moveBookmark`). `button_createCopy` with "add to existing" and no selected collection returned a `NullReferenceException`; now it does nothing. `TextBox_value_TextChanged` ignores folders (original cast threw).
* `FormBookmarks` is **non-modal** like in the original (`Show()`); `FormBookmarks(true)` is used with `ShowDialogSync`.
* `FormScriptOutput`: a script that cannot be started is reported in the output box as a failure (the original let the exception escape the `async void`).
* The `Version.ProjectConfig` pages and `PageOverview` only show project data when `Version.project != None`; the project dialog itself (`FormOption("...", PageLists.ProjectOptionsPages)`) is opened by WP-Main.
* `ThemeSwitcher.ChangeTheme/InjectPaintOverrides` calls were dropped; `Properties.Resources` icons come from `Icons.Get` / `{ui:Icon}`. The tree icons of `FormBookmarks` are vector paths (`MageAccentBrush` folder, `MageForegroundBrush` bookmark) because the original ImageList is not available as files.

### Tests (`tests/Mage.Desktop.Tests/WP-Options/`, namespace `mage.Desktop.Tests.WpOptions`)
* `FormOptionTests`: every application page renders light + dark (screenshots in `/tmp/mage-screens/WP-Options/`, looked at), pages that require a ROM are disabled without one, project pages (overview with real resource counts, sprites / compiling / backups write `Version.ProjectConfig`, invalid format string rejected), Updates / Advanced / Tools (emulator add / remove via the file-dialog hook, paths, symbol option) / Warnings (rule toggles -> `Config.DisabledRules`) / Soundpacks + Musiclists (folder hook, `pack.info`, list text saved when switching pages) / Appearance (add theme, edit accent, rename, live `ThemeManager` update, `.mtf` export + import round trip).
* `FormTweaksTests`: imports an `.mtw`, fills value / selection / toggle controls like a user, Apply writes exactly the bytes the Core `Tweak.Apply` writes (compared on the same ROM copy), Revert restores, Delete.
* `FormBookmarksTests`: internal collections + tree (compared with the Core data), search, add / rename / edit / create folder + bookmarks / drag moves (all four drop cases incl. same-folder reorder) / delete (with confirmation) / remove collection, export / import (global, duplicate names), folder export, copy dialog, chooser dialog result, `RecentOffsetsMenu`.
* `UpdateAndScriptOutputTests`: update dialog (URLs, skip -> settings), script output streaming (shell scripts, Linux / macOS), failure panel, ignore-errors, cancel kills the script, `ScriptOutputHook` reaches the dialog.
* Test hooks (public, null by default): `*Override` file-dialog replacements on the pages / `FormBookmarks` / `FormTweaks`, `FormUpdateAvailable.OpenUrlOverride`, `RecentOffsetsMenu.ChooseBookmarkOverride`, `FormScriptOutput.ScriptTask`; internal members of `FormBookmarks` are visible to the test assembly through `Bookmarks/AssemblyInfo.cs` (`InternalsVisibleTo("Mage.Desktop.Tests")`).

### Not verified
* Real file / folder dialogs, real browser launch, the macOS `.app` emulator picker, real pointer drag & drop in the bookmark tree (the drag start / drop target hit testing is exercised only through `DropNode`), `Launcher` on all platforms.
* The macOS-only parts of the options (`.app` emulator picker). `FormOption` hosted by the real `FormMain` and `Test.ShowEmulatorPreferences` are covered by the audit tests.
* Fusion-specific options (`PageRules` MF group, MF bookmark collections) cannot be exercised (no Fusion ROM).

## WP-Editors-Tiles

**Status: done.** Branch `t3/wp-editors-tiles-port`. Ported: `Editors/NewEditors/FormTileTableNew`, `Controls/TileTableTooltip`, `Editors/FormTileset`,
`Dialogs/TilesetDialog`, `Tools/FormTileBuilder`, `Tools/FormExportTileset`, `Tools/FormImportTileset` (stubs replaced; all public members of
`docs/UI-API.md` kept). Tests: `tests/Mage.Desktop.Tests/WP-Editors-Tiles/EditorsTilesTests.cs` (10 tests, ROM based; they do nothing without
`MAGE_TEST_ROM_ZM`), screenshots in `/tmp/mage-screens/WP-Editors-Tiles/` (light + dark of `FormTileTableNew` with the Brinstar tileset, background tab,
tooltip, tileset editor, tile builder, import dialog, tileset chooser).

### Port notes
* **FormTileTableNew**: the three `TileDisplay`s are `PixelCanvas`es (`paletteView`, `gfxView`, `tableView`); the WinForms `Drawable`s (cursor / selection
  rectangles) are the canvas `CursorRect` (red) / `SelectionRect` (marching ants instead of the static dashed pen). Zoom 100 %..1600 % as before (canvas
  `Zoom = 1 << shift`). Mouse: `PixelPointerPressed/Moved/Released`; dragging is detected with `e.Properties.Is*ButtonPressed` (`PixelPointerMoved` carries
  `Button = None`). Keys H/X, V/Y, W/I, S/D, G, P, Ctrl+Z / Ctrl+Shift+Z / Ctrl+A on the gfx and table canvases (Ctrl = `HotKeys.Primary`). Undo/redo are
  `SplitButton`s with a `MenuFlyout` history (same 16 entries). Tab/tileset/area/room/size/BG switching asks to save unsaved changes like the original
  (`MessageBox.Show` sync). `Closing` asks "Do you want to save changes to Tile Table?". All load/save/draw code is a 1:1 copy (incl. `DrawTileTable` unsafe loop).
  Public extras: `ShowTableTooltip()`, `TileTooltipContent`, and test hooks `OpenFileOverride` / `SaveFileOverride` that replace the native file dialogs
  (also on `FormExportTileset.SaveFileOverride`).
* **TileTableTooltip**: no longer a `ToolTip` subclass; plain class (same data members `TileGFX`, `PositionOnImage`, `TileVal`, `Shift`, + `TileID/TilePal/FlipH/FlipV`)
  that shows an Avalonia `ToolTip` (attached properties, `PlacementMode.Pointer`) with real controls: "Tile Info", ID, Pal, flip icons and the 56x56 tile preview.
  `Show(Control)`, `RemoveAll()`, `BuildContent()`.
* The window icons for palette +/-, set palette, grid, import, export were resx-embedded in the original: added as
  `src/Mage.Desktop/Assets/Icons/tiletable_{palette_increase,palette_decrease,set_palette,grid,import,export}.png` (new files only).
* The windows that take constructor arguments got an additional public parameterless constructor (`InitializeComponent()` only, "XAML loader / previewer")
  – otherwise Avalonia warns AVLN3001 for every such window.

### Deviations / PORT-NOTEs (original bugs, small fixes)
* `oldSelectedTileset` starts at -1 (original 0): opening the editor for tileset 0 never loaded the tile table in the original.
* Click on the table with no tile selection pushed an *empty* action group on the undo stack (undo history popup then threw in `ActionText`): empty groups are not pushed.
* Palette view click on the grid line below the 16th row selected the non existing index 16: clamped to 15.
* The tooltip preview copies a 7x7 source rectangle (original, kept) – the last row/column of the tile is cut off.
* `numericUpDown_shift` has no ValueChanged handler in the original (only used when placing tiles / redrawing): kept.
* `TilesetDialog.TilesetImages` is never assigned in the original (stays null): kept. `SelectedTileset` has a private setter (UI-API).
* `FormTileset.button_apply_Click`: `main.Room` may be null (nothing loaded) – guarded (original dereferenced it).

### TODO-PORT
* None for the ported windows. Not verifiable here: Fusion paths (`Version.IsMF`) of the tile builder, native file dialogs / real pointer tooltip placement
  (the tooltip content and the open state are tested, its screen placement is not), macOS shortcuts.

### Infrastructure / other
* Headless note for test authors: `window.MouseMove` during a drag needs `RawInputModifiers.LeftMouseButton` (else the move event reports no pressed button).
* Core: no changes.

## WP-Editors-GfxPal

**Status: done.** Branch `t3/gfx-palette-editors-port` (merge of the interrupted `t3/port-gfx-palette-editors-2`, then verified/finished). Six windows are real `.axaml` + code-behind ports, public members of `docs/UI-API.md` kept
(`FormGraphicsNew(FormMain, int gfxOffset, int width, int height, int palOffset)` + static `Show...` helpers, `FormPaletteNew(bool tileset, byte value)` / `(int offset, int rows)`, `PaletteDialog(Palette, int)` + `SelectedIndex`,
`PaletteTransformationDialog(ushort[,], Color)` + `TransformedColors`/`ActionText`/`PreviewChanged`, `TransparencyDialog(byte)` + `Value`, `FormColorPicker(ushort)` + `SelectedArgb`).
Every code-behind was diffed against the original method by method (`diff -w`): the only differences are the toolkit ones listed below. No Core / Drawing / infrastructure change.

| Window | Notes |
|---|---|
| `FormGraphicsNew` | Pen / select (Shift = tile aligned) / fill (neighbouring, grid restrictions) / shape (rectangle, ellipse, line, fill, thickness, Shift/Ctrl modifiers) / eyedropper (and Alt-click), copy/cut/paste/delete, flip H/V, rotate CW/CCW, undo/redo split buttons with history, grid (pixel / tile), zoom (buttons + Ctrl+wheel), compressed + raw GFX load, palette strip (left/right colour pick), `FormPaletteNew` hand-off (Edit), import/export GFX raw + PNG (4/24/32 bit via `PortImage`), import/export palette (Raw/TLP/YY-CHR), repoint + bookmark prompt. Image and palette strip are `PixelCanvas`es. |
| `FormPaletteNew` | Pen / select / eyedropper, copy/cut/paste/delete (JSON clipboard format shared by instances), transform dialog, undo/redo, grid, zoom, `DualColorSwatch`, `ColorBar`s, `HsvColorPicker`, `RecentColorDisplay`, hex box, offset +/- (0x20), rows, load/apply, import/export palette. |
| `PaletteTransformationDialog` | Shift (Oklch hue/chroma/lightness), gradient, invert, channel swap, posterize, tint tabs with live preview event; colour picker for the tint. |
| `PaletteDialog`, `TransparencyDialog`, `FormColorPicker` | 1:1 ports (row pick by click or combo box / BG0 position + BLDALPHA group buttons + hex box / HSV picker + RGB + hex). |

### Deviations
* WinForms `TileDisplay` + `Drawable` -> `PixelCanvas` (`SelectionRect` marching ants, `CursorRect`, `Overlay` event for the dashed shape preview of the graphics editor). The original `TileDisplayArgs` (tile index / tile pixel position) are recomputed from the image pixel position.
* `Clipboard.SetDataAsJson/TryGetData` -> `EditorClipboard` (JSON in a custom byte clipboard format, `Editors/NewEditors/EditorClipboard.cs`); the original has no image clipboard either.
* `ToolStripControlHost` extras (fill checkbox, thickness box, palette strip) are normal controls in the toolbar. Group boxes use `Editors/NewEditors/GroupBoxStyles.axaml`.
* Paste placement: `Cursor.Position` is replaced by the last pointer position over the canvas (`lastPointerPixel`).
* Shortcuts are ignored while a text box has the focus (WinForms KeyPreview also reacted to letters typed into the text boxes) - `PORT-NOTE`.
* `FormPaletteNew.label_15bitVal` / `label_24bitVal` are updated with the selected colour (the original never changed them from `0x0000` / `0, 0, 0`) - `PORT-NOTE`.
* `FormPaletteNew` cursor skip check compared a tile index with a pixel position in the original (never skipped) - the port compares cell with cell - `PORT-NOTE`.
* `FormPaletteNew()` is public (Avalonia runtime loader / previewer requirement, AVLN3001); it is not part of the UI API.
* Window titles of the dialogs follow the original `Text` (`Pick a Color`, `Transform Selection`).

### Tests (`tests/Mage.Desktop.Tests/WP-Editors-GfxPal/`, namespace `mage.Desktop.Tests.GfxPal`, 17 tests)
Graphics editor: pen with both buttons + apply -> GFX bytes equal Core `GFX`, undo; fill / rectangle / ellipse / line; selection flip / cut / paste; compressed graphics load + screenshots (light/dark).
Palette editor: pen + apply -> ROM palette bytes, selection copy/paste/flip, transformation round trip through the dialog, screenshots (light/dark). Dialogs: colour picker (numeric/hex/cancel), transformation (invert, swap, posterize, gradient, tint, cancel),
palette dialog (click / combo box), transparency dialog (combine / parse). Screenshots in `/tmp/mage-screens/WP-Editors-GfxPal/` were looked at with real Brinstar graphics + palette.

### Not verified / remarks
* File dialogs (import / export of GFX, PNG, palettes) cannot be driven headless (the Core `Palette.Import/Export` / `PortImage` code they call is not covered by a UI test here). The Fusion paths cannot be exercised (no Fusion ROM).
* The "repoint + bookmark" prompt after saving relocated graphics is a message box -> not exercised.
* Real-display checks (focus / key handling after clicking the canvas, flyout look) were done headless only.

## WP-Editors-Samus

**Status: done.** Branch `t3/samus-animation-weapon-editors-2` (continues the interrupted `t3/samus-animation-weapon-editors`, merged in first). `FormSamus`, `FormAnimation`
and `FormWeapon` are real `.axaml` + code-behind ports (stubs removed); the public members of `docs/UI-API.md` are kept (`FormSamus(FormMain)`, `FormWeapon(FormMain)`,
`FormAnimation(FormMain, int window = 0, int number = 0)` + `Editor.UpdateEditor()`). Each window also has a parameterless constructor (runtime XAML loader, no AVLN3001).
`dotnet build MAGE.Crossplatform.sln`: 0 errors; `dotnet test tests/Mage.Desktop.Tests`: 201 passed (24 of them in `WP-Editors-Samus/`). No Core / Drawing change.

| Window | Notes |
|---|---|
| `FormSamus` | Port of the 2.7k-line editor 1:1 (same method names): animation / palette presets, frame control (add / duplicate / remove / reorder, duration, **play** with a `DispatcherTimer`), frame data (top / bottom / OAM offsets, row tile counts, "Make Unique", shared counters), part editing (select / multi-select rectangle / drag with snapping, Shift = 8 px grid, Alt = no snap, arrow keys with the 600 ms undo-grouping debounce, X/Y/tile/palette/size/flip boxes, z-order, add / delete, copy / cut / paste with the `MageOamEditor_Parts` JSON), pencil tool (right click picks a colour, Bresenham strokes, one `SamusDrawAction` per stroke), VRAM / frame views with region overlays, per-frame undo / redo (split buttons with history), GIF export, frame-graphics PNG export / import, unsaved-changes prompt. Core `Actions/SamusEditor/*`, `SamusAnimation`, `OamActionGroup` etc. are used as is. |
| `FormAnimation` | Three tabs (tileset slots, animated graphics, animated palettes), per-tab `Status`, graphics / palette previews with a 33 ms `DispatcherTimer` (same frame arithmetic as the original), `UpdateEditor()` reloads tabs without unsaved changes, Edit buttons call `FormGraphicsNew.OpenGraphicsEditor` / `FormPaletteNew.OpenPaletteEditor`. |
| `FormWeapon` | `TreeView` filled from `Version.WeaponData` (inherited graphics / palette / size / value of the parent nodes), Edit GFX / Edit palette through the stub API, one byte value + Apply. |

### Deviations / PORT-NOTEs
* **Drawables**: `Drawable`/`Pen`/`TileDisplay` are gone. `PixelCanvas` shows the images; cursor / selection rectangles use `CursorRect` / `SelectionRect` (selection = marching ants instead of the static dashes);
  region rectangles, part outlines (aqua / orange hover / red selection, width 2-4 by zoom), the origin cross and the multi-select rectangle are painted in the canvas `Overlay` event with tiny private `PenSpec`/`Outline` helpers. The dark `(32,32,32)` canvas background of the original ("unthemed") is kept as a constant.
* **Zoom** values stay shifts (0..4 = 100..1600 %, `Program.Config.SamusEditor*` unchanged), `PixelCanvas.Zoom = 1 << shift`. `CenterOamView` posts at `Loaded` priority (the scroll extent only exists after layout).
* **`TextChanged` is asynchronous in Avalonia** (see WP-Editors-Misc): all `loading` / `loadingPart` guarded text boxes (Samus part / duration, Animation delay / states / palette, Weapon value) observe `TextBox.TextProperty` instead of the event. Without it, loading a part would have created undo entries.
* **Context menu**: WinForms had two menus (`contextMenu_oam` for a selection, `contextMenu_oamNoSelection`) assigned on mouse down. There is one `ContextMenu` on the OAM canvas that contains the items of both; the matching ones are shown when it opens (`contextMenu_oam_Opening` / `PrepareContextMenu`). No menu in pencil mode, like before.
* **Infra fixups (resolved)**: the `PixelCanvas` context-menu workaround and the indexed PNG limitation are gone, see "Infra fixups". Export / import of frame graphics keeps the palette indices (palette PNG, 4bpp), duplicate palette colours included; the "closest colour" branch of `GetPaletteIndices` is only used for non-indexed images (as in the original).
* **Clipboard**: `Clipboard.SetDataAsJson("MageOamEditor_Parts", ...)` -> the same JSON (UTF-8 bytes) in a custom platform format of that name, via `IClipboard.SetDataAsync`. Cross-window paste with the FormOam port works only if that port uses the same encoding.
* **Paste location**: the original asked `Cursor.Position`; the port remembers the last mouse pixel over the OAM canvas (cleared on exit), otherwise it centres in the visible area as before.
* **Import / export dialogs**: the file dialog part of the handlers is split from the work: `FormSamus.ExportAnimation(path)` / `ImportFrameGfx(path)` are public so tests can run them.
* `FormWeapon`: the weapon list resource has LF line endings on Linux, the original split on `"\r\n"` only (empty tree) -> splits on `\r\n`, `\n`, `\r` (PORT-NOTE).
* `FormAnimation`: the `SelectionChanged` of the combo boxes bubbles to the `TabControl`; its handler ignores events not coming from the tab control. 2x2 / 4x1 previews are zoom 4 (original: a 75 x 37 px picture box).
* Toggle tool buttons (`ToggleButton`, `Classes="tool"` from the Misc package style) toggle themselves before `Click` fires, so the handlers read `IsChecked` instead of negating `Checked`.

### Tests (`tests/Mage.Desktop.Tests/WP-Editors-Samus/`, namespace `mage.Desktop.Tests.WpEditorsSamus`; they need `MAGE_TEST_ROM_ZM`)
Screenshots (light + dark, looked at) in `/tmp/mage-screens/WP-Editors-Samus/`: `FormSamus-{light,dark}`, `FormSamus-part-{light,dark}` (selected part + outlines), `FormAnimation-{tileset,graphics}-{light,dark}`, `FormAnimation-palette-light`, `FormWeapon-{light,dark}`.
Every edit test drives the UI and compares the **complete ROM image** with the same edit done through Core in a second ROM copy: Samus frame duration (text box + Apply), pencil pixel on the graphics view (palette click, mouse down / up on the canvas), part X + "send to back",
tile-count spin box, part drag with the real mouse (snapping off), imported PNG (pixel check), animation tileset slot, animated graphics type / delay / states, animated palette type / delay / rows, weapon value. Also: undo / redo of a stroke, add / remove part and frame,
Ctrl+C / V / X / Z / Shift+Z, H, Delete, arrow keys, context menu content per selection state incl. a real right click + "Add new Part" position, the unsaved-changes prompt (Cancel keeps the window, Yes saves + closes), GIF export header, previews advancing (Samus frames, animated graphics + palette frames, pause stops them), invalid value error box writes nothing.

### Not verified / remarks
* Native file dialogs (Export / Import menu items) and the real clipboard of a desktop session (headless clipboard only); focus / cursor shapes on a real display; Fusion (the Samus editor is ZM-only in the original, the Animation / Weapon editors follow `Version`).
* (resolved) the Edit buttons open the real `FormGraphicsNew` / `FormPaletteNew` (covered by `CrossEditorTests`).

## Infra fixups

**Status: done** (branch `t3/infra-fixups-indexed-png`).

### Indexed PNG / GIF fidelity (`Mage.Drawing`, like GDI+)
* `Save(..., ImageFormat.Png)` of a `Format4bppIndexed` / `Format8bppIndexed` bitmap writes a **palette PNG** (`PngIndexed.Write`: colour type 3,
  bit depth 4 / 8, `PLTE` with all 16 / 256 entries, `tRNS` (trimmed after the last entry with alpha < 255) only when needed, per-row adaptive filter,
  `IDAT` through `ZLibStream`, own CRC32). Other formats / BMP / GIF / JPEG saves are unchanged.
* `Bitmap.Decode` / `Image.FromFile` / `FromStream` / `new Bitmap(path|stream)`: **non-interlaced palette PNGs** (bit depth 1, 2, 4, 8) are decoded by
  `PngIndexed.TryDecode` (inflate, all 5 unfilters, unpack) to `Format4bppIndexed` (bit depth <= 4) or `Format8bppIndexed` (8) keeping the exact indices;
  palette = PLTE (+ tRNS alpha), padded to 16 / 256 entries with opaque black (our `ColorPalette` rule). Everything else (RGB(A), grey, 16 bit, interlaced
  palette PNG, corrupt data) takes the old StbImageSharp -> Format32bppArgb path.
* **GIF** (`GifDecoder`): first frame, global or local colour table, interlaced or not, transparent index (alpha 0 in the palette) -> `Format8bppIndexed`
  with the 256 entry palette. Only when the first frame covers the whole logical screen at 0,0 (that is what `GifEncoder` / MAGE's GIFs look like); a
  partial frame, a missing colour table or any parse problem falls back to Stb (32bpp, composited). **Not done**: 8bpp indexed *BMP* decoding stays 32bpp
  (StbImageSharp); GDI+ would give `Format8bppIndexed`. 1bpp has no `PixelFormat` here, so 1 / 2 bit PNGs become 4bpp.
* Callers checked (`grep FromFile|FromStream|new Bitmap(path)|Bitmap.Decode`): `Draw.BitmapFromFile` users (`PortImage`, `Quantize`, the Import tools,
  `FormGraphicsNew`) use `GetPixel` / `Width` / `PixelFormat` only (the original code had the same indexed input; `FormImportRLEBG` still rejects non-32bpp
  as the original does); `Properties.Resources` bitmaps `test_play`, `test_cancel`, `item_*`, `magePNG` are palette PNGs and now indexed, which only
  `BitmapConversion.ToAvalonia` (`CopyToBgra32`, any format) consumes; `ClipboardService` decodes PNGs written by `Save` (RGB(A) unless the source was
  indexed, converted by `ToBgra32`). FormSamus frame-graphics export -> import now keeps the indices (test `ExportGifAndImportFrameGraphicsRoundTrip`).
* Tests: `tests/Mage.Drawing.Tests/IndexedCodecTests.cs` (round trip 4 / 8 bpp incl. odd widths, palette + transparency, chunk layout, tRNS trimming,
  decoding with an independent test PNG writer for bit depth 1/2/4/8 x filter 0..4, split IDAT, short PLTE, fallbacks, GIF with global / local table, interlace,
  transparency, 256 colours, our `GifEncoder` output incl. code size growth), `tests/Mage.Core.Tests/IndexedImageTests.cs` (indexed resources / `Draw.BitmapFromFile` / `PortImage`).

### PixelCanvas context menu
* `ContextMenu` / `ContextFlyout` on a `PixelCanvas` open on right-click release (Avalonia's `Control` raises `ContextRequested` from its pointer-released handling). In
  the headless tests the menu **did already open** with the old code (the WP-Editors-Samus note could not be reproduced); what was wrong is that a
  `PixelPointerReleased` handler could not suppress it, because `base.OnPointerReleased` ran before the Pixel event. Now the Pixel event runs first and
  `args.Handled` marks the pointer event handled before `base` runs, so setting `Handled` on the release suppresses the menu (the Pixel* events themselves are
  unchanged and still raised for every button). Tests: `tests/Mage.Desktop.Tests/PixelCanvasContextMenuTests.cs`.
* `FormSamus` no longer opens its menu manually from the right-button release (the workaround block was removed; `RightClickOpensTheContextMenuAndAddsAPartAtThatPosition` passes without it).
  `FormOam` registers its own `ContextRequested` handler and was not touched.

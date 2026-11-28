# MAGE Themes – Cross-platform port: architecture & rules

This document is the **single source of truth** for everybody (human or agent) working on the port.
Read it completely before touching code.

## 1. Goal

`mage/` contains the original Windows-only WinForms application (net10.0-windows, System.Drawing/GDI+).
We are producing a cross-platform (Windows / Linux / macOS) application with identical features
and on-disk formats (ROM edits, `.proj` project files, bookmarks, themes, config JSON).

`mage/` stays in the repository **read-only as the reference implementation** until the port is
finished. Never edit files below `mage/`.

## 2. Solution layout

```
MAGE.Crossplatform.sln
src/
  Mage.Drawing/      net10.0   managed replacement for System.Drawing.Common (Bitmap, Graphics, LockBits, Pen ...)
  Mage.Core/         net10.0   everything that is not UI: ROM, Version, Data, Room, Utility, Actions, Warnings,
                               Tweaks (model), Bookmarks (model), Options (Config model), Compiling, Updates (checker)
  Mage.Desktop/      net10.0   Avalonia 11.3 UI (all windows, dialogs, custom controls, theming)
tests/
  Mage.Drawing.Tests/          xunit
  Mage.Core.Tests/             xunit (ROM based tests skip when no ROM is configured)
  Mage.Desktop.Tests/          xunit + Avalonia.Headless (smoke tests + screenshots)
tools/
  Mage.Cli/                    small console tool: load ROM, render a room to PNG, etc. (for verification)
docs/PORTING.md                this file
```

Dependency direction: `Desktop -> Core -> Drawing`. Core and Drawing must **never** reference Avalonia,
System.Windows.Forms, System.Drawing.Common, WPF or any P/Invoke into Windows-only libraries.
Build-time check: `dotnet build` of Core must succeed on Linux with no `-windows` TFM.

Toolchain on the build server: `~/.dotnet/dotnet` (SDK 10.0.404). Use `export PATH=$HOME/.dotnet:$PATH`
and `DOTNET_CLI_TELEMETRY_OPTOUT=1`. There is no display: UI is verified with Avalonia.Headless.

Test ROM (Zero Mission U): `/mnt/WinMount/ROMHacking/Zero Mission/Metroid - Zero Mission (USA).gba`.
It is **read only** – always copy it to a temp dir before opening it (MAGE writes `.proj` / backups next
to the ROM). Tests find it via env var `MAGE_TEST_ROM_ZM` and must `Skip` when it is not set / missing.
**Never commit ROMs, savestates or anything derived from a ROM (screenshots of game graphics are fine
only in /tmp, not in git).** No Fusion ROM is available.

## 3. Code conventions

* Keep the original **namespaces** (`mage`, `mage.Data`, `mage.Editors`, ...) and **class names**
  (`FormMain`, `FormGraphicsNew`, `RoomView` ...). File locations mirror the original tree:
  `mage/Data/GFX.cs` -> `src/Mage.Core/Data/GFX.cs`, `mage/Editors/FormHeader.cs` ->
  `src/Mage.Desktop/Editors/FormHeader.axaml(.cs)`. This keeps the port reviewable side by side.
* Port logic **faithfully**. Do not "improve" algorithms, rename public members or change file formats.
  Bug-for-bug compatibility with the original is the default. If you find a real bug, leave a
  `// PORT-NOTE:` comment instead of silently changing behaviour.
* `Nullable` is disabled, `ImplicitUsings` disabled (same as original). Unsafe code allowed.
* Mark anything not yet ported with `// TODO-PORT: <what>` so it can be grepped.
* Line endings: LF for new files. UTF-8 without BOM.

## 4. Mage.Drawing (System.Drawing replacement)

Namespace `mage.Drawing`. Public API is fixed by the contract files `Imaging.cs`, `Bitmap.cs`,
`Graphics.cs` (read their doc comments, they define the semantics). Porting rule for core code:

```
using System.Drawing;            // KEEP  - Color, Point, Rectangle, Size(F) come from System.Drawing.Primitives (cross-platform)
using System.Drawing.Imaging;    // REPLACE with: using mage.Drawing;
using System.Drawing.Drawing2D;  // REPLACE with: using mage.Drawing;
```
and add `using mage.Drawing;` wherever `Bitmap`, `Image`, `Graphics`, `Pen`, `Brush`, `BitmapData` ... are used.
`SystemColors`, `Font`, `Icon`, `TextRenderer`, `StringFormat` do not exist in Mage.Drawing – those are UI concerns.

## 5. Mage.Core porting rules

* Copy each non-UI file from `mage/` to the mirrored path in `src/Mage.Core/` and make it compile.
* **Message boxes**: `using mage.Platform;` gives a drop-in `MessageBox.Show(...)`, `MessageBoxButtons`,
  `MessageBoxIcon`, `DialogResult` (see `src/Mage.Core/Platform/Ui.cs`). The desktop app installs the
  implementation. Use `Ui.Services.Post(...)` instead of `Control.Invoke`.
* **Settings** (`Properties.Settings.Default`): reimplement as `mage.Properties.Settings` in
  `src/Mage.Core/Properties/Settings.cs` with **exactly the same property names, types and default values**
  as `mage/Properties/Settings.settings` (`StringCollection` stays `System.Collections.Specialized.StringCollection`).
  API: `Settings.Default`, `Save()`, `Reload()`, `Upgrade()` (no-op), `UpgradeRequired`.
  Storage: JSON at `Path.Combine(Environment.GetFolderPath(SpecialFolder.ApplicationData), "MAGE-Themes", "settings.json")`;
  missing/corrupt file -> defaults. Tests can redirect the folder with env var `MAGE_CONFIG_DIR`.
* **Resources** (`Properties.Resources`): reimplement as `mage.Properties.Resources` in Core with the
  **same property names and types** as `mage/Properties/Resources.Designer.cs` (string / byte[] /
  `mage.Drawing.Bitmap`; icons (`.ico`) become `byte[]`; audio becomes `byte[]`). The underlying files are
  copied from `mage/Resources/**` to `src/Mage.Core/Resources/**` and embedded with `<EmbeddedResource>`;
  text resources are decoded exactly like the resx did (UTF-8 / check the resx `type` attribute and encoding).
  Bitmaps are decoded lazily and cached; each property getter returns the cached instance (WinForms returned a
  new instance every time – return a `Clone()` if callers mutate it). The `Docs/*.html` embedded resources
  and the bookmark `.mbc` files are also embedded in Core with the same logical names as before
  (`mage.Docs.doc.html` etc. – check how the original code loads them).
* **Status** (`Utility/Status.cs`): make it toolkit-free: constructor takes `Action<string> setStatusText`
  and `Action<bool> setApplyEnabled` (null allowed). Same public methods.
* Classes that are *mixed* (logic + WinForms) are split: the logic goes to Core, the WinForms part is left
  for the UI with a `// TODO-PORT(UI): ...` note in `docs/PORT-STATUS.md`. Known cases:
  `Bookmarks/RecentOffsets.cs` (menu building), `Updates/UpdateChecker.cs` (shows FormUpdateAvailable –
  Core version must return the result / raise an event), `Utility/Extensions.cs` (Suspend/ResumeDrawing ->
  drop), `Warnings/ErrorListPanel.cs` (UI only), `Utility/Test.cs` (emulator launch must work on all OSes:
  `Process.Start` with `UseShellExecute=false` for an executable path; on macOS `.app` bundles use `open -a`).
* `Program` static members used by core code (`Program.Version`, `Program.Config`, `Program.ExperimentalFeaturesEnabled`,
  `Program.VibecodedFeatures`, `Program.Services`, ...) move to a Core class `mage.AppState` **and** a thin
  `mage.Program` facade stays in Desktop. Core code calls `AppState.*`. Side effects that touched the UI
  (`FormMain.Instance?.UpdateVibecodedFeatures()`, restart message box) become events on `AppState`
  (`VibecodedFeaturesChanged`, `ExperimentalFeaturesChanged`).
  The dependency injection for `IClipdataRule` (`Program.ConfigureServices`) moves to Core
  (`AppState.Services`, scanning the Core assembly).
* **Sound** (`Utility/Sound.cs`): no `System.Media`. Windows: P/Invoke `winmm.dll PlaySound` (guarded by
  `OperatingSystem.IsWindows()`); Linux: spawn `paplay`, fall back to `aplay` (fire-and-forget, ignore errors);
  macOS: `afplay`.
* Everything else in Core: file paths must use `Path.Combine`, no hard-coded `\\`; case-sensitive file
  systems must work (resource names, `File.Exists` checks).

## 6. Mage.Desktop (Avalonia) rules

* Avalonia **11.3.23**, `FluentTheme`, Inter font, `Avalonia.Controls.DataGrid`, `Avalonia.Controls.ColorPicker`.
  No other UI packages without the architect's approval.
* Every WinForms `Form`/`UserControl` becomes an Avalonia `Window`/`UserControl` with `.axaml` + `.axaml.cs`
  **code-behind** (no MVVM framework – port event handlers 1:1 so the logic can be compared with the original).
  `x:Name` the controls with the original field names (`button_apply`, `comboBox_area`, ...).
* Layout: do **not** reproduce WinForms absolute pixel positions. Use Grid / StackPanel / DockPanel so windows
  resize and look right with different fonts on each OS. Keep the same grouping, labels, order and tab structure.
* Never block the UI thread with `.Result`/`.Wait()` on a Task. Prefer `async void` event handlers with `await`.
  When synchronous modal behaviour is unavoidable (ported code that needs a return value deep in a call stack),
  use the infrastructure helper `ShowDialogSync` (nested dispatcher frame) – see §7.
* Bitmaps produced by Core (`mage.Drawing.Bitmap`) are displayed via the helpers in §7, never by
  re-implementing pixel copies in every window.
* Keyboard shortcuts: use `KeyGesture` with `KeyModifiers.Control`; on macOS the infrastructure maps
  Control→Meta automatically through `HotKeys` helper (see §7). Menus: `NativeMenu` is used on macOS by the
  main window, regular `Menu` elsewhere (the infra provides this).
* Windows that the original opened non-modally (`Show()`) stay non-modal; `ShowDialog()` stays modal.

## 7. Desktop infrastructure API (provided by the UI-foundation work package)

All under `src/Mage.Desktop/`. Editors depend on these exact names:

| Name | Purpose |
|---|---|
| `mage.UI.AvaloniaUiServices : IUiServices` | message boxes (themed Avalonia window), `Post` via `Dispatcher.UIThread.Post`. Installed in `App`. |
| `mage.UI.DialogExtensions.ShowDialogSync(this Window dlg, Window owner)` / `ShowDialogSync<T>` | modal dialog that blocks the caller in a nested dispatcher loop and returns the result. Returns `mage.Platform.DialogResult` for windows deriving from `MageDialog`. |
| `mage.UI.MageDialog : Window` | base class for dialogs: `DialogResult` property, setting it closes the window, `AcceptButton`/`CancelButton` behaviour (Enter/Escape). |
| `mage.UI.FileDialogs` | `OpenFileAsync(owner, title, filter)`, `OpenFilesAsync`, `SaveFileAsync(owner, title, filter, defaultName)`, `PickFolderAsync(owner, title)` and **sync** variants `OpenFile/SaveFile/PickFolder` (nested loop). `filter` uses the WinForms format `"GBA ROM (*.gba)|*.gba|All files (*.*)|*.*"`. Return local path string or `null`. |
| `mage.UI.ClipboardService` | `SetText/GetText(Async)`, `SetImage(mage.Drawing.Bitmap)`, `GetImage()`. |
| `mage.UI.BitmapConversion` | `ToAvalonia(this mage.Drawing.Bitmap)` → `WriteableBitmap` (Bgra8888, Unpremul), `UpdateAvalonia(this Bitmap, ref WriteableBitmap)` reusing the target when sizes match, `FromAvalonia(Avalonia.Media.Imaging.Bitmap)` → `mage.Drawing.Bitmap`. |
| `mage.UI.Colors` | conversions `System.Drawing.Color` ⇄ `Avalonia.Media.Color`, `ToBrush()`. |
| `mage.Controls.PixelCanvas : Control` | zoomable nearest-neighbour view of a `mage.Drawing.Bitmap`. Properties: `Image`, `Zoom` (integer scale factor ≥1, or `ZoomShift` = log2), `ShowGrid`/`GridSize`/`GridColor`, `SelectionRect` (animated marching-ants, image pixel coords, `Rectangle.Empty`/X=-1 = none), `CursorRect` (red outline), `BackgroundColor`/checkerboard for transparency. Events: `PixelPointerPressed/Moved/Released/Exited/WheelChanged` with `PixelPointerEventArgs { int X, int Y (image px, may be out of range), PointerUpdateKind/MouseButton Button, KeyModifiers Modifiers, Handled }`. Virtual/override `RenderOverlay(DrawingContext ctx, double scale)` and an `Overlay` event for extra drawing. `Refresh()` re-uploads when `Image.Version` changed (also checked on every render). Desired size = image size × zoom, so it scrolls inside a `ScrollViewer`. Replaces `GfxView`, `TileView`, `TileDisplay`, `InterpolatedPictureBox`, plain `PictureBox`es showing ROM graphics. |
| `mage.Controls.HexNumericUpDown` | numeric up/down that displays and parses hex when `Hexadecimal` = true (default bound to `Settings.Default.hexadecimal`), `Minimum`/`Maximum`/`Value` as `decimal`, `ValueChanged` event. |
| `mage.Controls.HexTextBox` | TextBox accepting hex/decimal according to settings; `Value` (int / long) + `IsValid`. Mirrors `Hex.cs` helpers. |
| `mage.Controls.ColorSwatch`, `DualColorSwatch`, `ColorBar`, `HsvColorPicker`, `RecentColorDisplay` | ports of `mage/Controls/*` used by the palette / graphics editors. |
| `mage.Theming.ThemeManager` | applies a `mage.Theming.ColorTheme` (from Core) to Avalonia resources (accent, background, foreground, light/dark variant), `ThemeManager.Current`. Windows inherit automatically – editors **must not** hard-code colours; use `{DynamicResource ...}` keys documented in `Theming/ThemeKeys.cs`. |
| `mage.UI.HotKeys` | `HotKeys.Primary` = `KeyModifiers.Meta` on macOS else `Control`; helpers to create `KeyGesture`s from WinForms `Keys` style strings. |
| `mage.UI.WindowManager` | `Show<T>(owner)` / `ShowSingle<T>(owner, factory)` (bring existing instance to front), `OpenWindows`, `CloseAll()` – replaces `Application.OpenForms`. |
| `mage.UI.StatusAdapter` | creates a Core `Status` bound to a `TextBlock` + `Button`. |
| `tests/Mage.Desktop.Tests/HeadlessTestHelper` | `[AvaloniaFact]` setup + `Screenshot(Window w, string path)` writing a PNG via `Window.CaptureRenderedFrame()`; `WithRom(Action)` loads the test ROM copy into `ROM`/`Version`. |

## 8. Work packages & ownership

Each package works on its own git branch / worktree and **only creates/edits files in its owned paths**.
Shared files (`MAGE.Crossplatform.sln`, `docs/PORTING.md`) are edited by the architect only; if you need a
change, write it in your final report. `docs/PORT-STATUS.md` is the per-package progress file: each package
appends to **its own section** only.

| WP | Owns |
|---|---|
| WP-Drawing | `src/Mage.Drawing/**` (implementation only), `tests/Mage.Drawing.Tests/**` |
| WP-Core | `src/Mage.Core/**` (except `Platform/Ui.cs` which is fixed), `tests/Mage.Core.Tests/**`, `tools/Mage.Cli/**` |
| WP-UIFoundation | `src/Mage.Desktop/{App*,Program.cs,app.manifest,Assets/**,UI/**,Controls/**,Theming/**}`, `tests/Mage.Desktop.Tests/**` (helper + own tests) |
| WP-Main | `src/Mage.Desktop/{FormMain*,RoomView*,FormEdit*,FormClipboard*,FormShortcuts*,FormAbout*,Warnings/**}` |
| WP-Editors-* / WP-Tools / WP-Options | assigned folders under `src/Mage.Desktop/` (see their briefs) |

## 9. Definition of done (per package)

1. `dotnet build MAGE.Crossplatform.sln -c Debug` succeeds on Linux with **0 errors**; no new warnings about
   platform compatibility (CA1416).
2. Package tests pass: `dotnet test` for the package's test project.
3. No `System.Windows.Forms`, `System.Drawing.Common`, `Microsoft.WindowsAPICodePack`, `user32`/`gdi32`
   references anywhere under `src/` (winmm in Sound.cs guarded by `OperatingSystem.IsWindows()` is the only exception).
4. `docs/PORT-STATUS.md` section updated: what was ported, what is missing (`TODO-PORT` list), known deviations.
5. Work committed on the package branch with a descriptive message.

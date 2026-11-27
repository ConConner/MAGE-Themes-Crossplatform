# Port status

Each work package maintains its own section. Use `TODO-PORT` items for anything missing.

## WP-Drawing

## WP-Core

## WP-UIFoundation

**Status: done.** Everything of PORTING.md §7 is in `src/Mage.Desktop` (builds with 0 warnings on Linux) and covered by
`tests/Mage.Desktop.Tests` (116 passing, 6 skipped with `HeadlessTestHelper.NeedsDrawing` until Mage.Drawing is merged).
Screenshots (never in git): `/tmp/mage-screens/*.png` (`control-gallery.png` shows every control in light + dark).

Run the tests: `dotnet test tests/Mage.Desktop.Tests` (headless Skia, no display needed). Open the gallery in the real app:
*Debug → Control gallery* in the placeholder main window (`WindowManager.ShowSingle<ControlGallery>()`).

### Quick reference (final public API)

All types are public; namespaces as in §7. Conventions used everywhere: Avalonia **11.3.23**, `System.Drawing.Color/Point/Rectangle`
in the API of the ported WinForms controls (conversion via `mage.UI.Colors`), `mage.Platform.DialogResult/MessageBox*` from Core.

#### App shell (`App.axaml(.cs)`, `Program.cs`, `app.manifest`)
* `Program.BuildAvaloniaApp()` = `UsePlatformDetect().WithInterFont().LogToTrace()`; `Program.Main` starts the classic desktop lifetime.
  The old `mage.Program` statics (`Version`, `Config`, ...) are **not** here yet → `TODO-PORT` for WP-Main (they live in Core `AppState`).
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
`MAGE_SCREENSHOT_DIR`), `HeadlessTestHelper.Pump()`, `HeadlessTestHelper.NeedsDrawing` skip reason, `HeadlessTestHelper.WithRom(Action)` (**TODO-PORT**: stub, returns false until Core exists),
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

### TODO-PORT
* `StatusAdapter` (Core `Status` ↔ `TextBlock` + `Button`).
* `ThemeManager.Apply(ColorTheme)` + `ThemeSwitcher`-like facade, `HexNumericUpDown.DefaultHexadecimal` / `HexTextBox.DefaultHexadecimal` wiring to `Settings.Default.hexadecimal` (app start + options page).
* `mage.Program` facade members (`Version`, `Config`, ...) and command line handling in `App` (WP-Main).
* `HeadlessTestHelper.WithRom` once Core can load a ROM; un-skip `NeedsDrawing` tests after WP-Drawing is merged.
* Replace placeholder `FormMain` (WP-Main).
* Verify `NativeMenuHelper` on macOS; verify the "ghost owner" start-up dialog on a real display (Windows/Linux/macOS).

## WP-Main

## WP-Editors-Graphics

## WP-Editors-Sprites

## WP-Editors-Misc

## WP-Tools

## WP-Options

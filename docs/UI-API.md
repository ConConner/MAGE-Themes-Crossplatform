# UI API contract between the windows (stubs created by WP-Integration)

The ~80 WinForms windows of `mage/` are ported **in parallel on separate branches**. For every branch to compile, each window that is
not ported yet exists as a **code-only stub** in `src/Mage.Desktop/<original path>.cs` (same namespace, same class name,
`[mage.UI.Stub("<owner>")]`, header comment `// STUB (WP-Integration): replaced by ...`).

**Rules for the owning work package**

1. Replace the stub: delete `<Name>.cs` (the stub) and add `<Name>.axaml` + `<Name>.axaml.cs` (`x:Class="<namespace>.<Name>"`). Remove the
   `[Stub]` attribute (the file is gone anyway).
2. **Keep every public member listed below** (same name, same parameters / types as the stub – these are the *translated* signatures; the
   original WinForms types are noted in the member comment) – other windows call them. Behaviour must match the original.
   New public members are fine; changing or removing listed ones requires a note in `docs/PORT-STATUS.md` and a heads-up to the callers' owners.
3. Windows opened with `ShowDialog()` in the original derive from `mage.UI.MageDialog` (`Dialog` kind) and are shown with
   `ShowDialogSync(owner)`; the rest derive from `Avalonia.Controls.Window` and are shown with `WindowManager.Show/ShowSingle`.
   `MageDialog.IsDisposed` / `Abort()` replace `Form.IsDisposed` (`if (!form.IsDisposed) form.ShowDialogSync(this)`).
4. Windows that implemented `mage.Editor` (`UpdateEditor()`) must keep doing so – `FormMain.UpdateEditors()` iterates the open windows.
5. Windows must not be created through `Application.OpenForms`; use `WindowManager.GetOpen<T>()`, `FormMain.FindOpenForm(Type, close)`.
6. `ThemeSwitcher.ChangeTheme(...)` / `InjectPaintOverrides(...)` calls are no-ops in Avalonia (`mage.Theming.ThemeSwitcher`) – delete them while porting.

Translation conventions used in the stubs: WinForms `Form` → `Window` / `MageDialog`; `UserControl` → Avalonia `UserControl`;
`System.Drawing.Bitmap/Image` → `mage.Drawing.Bitmap/Image`; `Color/Point/Size/Rectangle` stay `System.Drawing`;
`ListBox/TreeNode/ToolStripMenuItem/StatusStrip` → Avalonia `ListBox/TreeViewItem/MenuItem/Control`; `Font` → `FontFamily`;
`MouseEventArgs` → `PointerWheelEventArgs` where applicable.

Owners: **WP-Main** (FormMain, RoomView, FormEdit*, FormClipboard, FormShortcuts, FormAbout, Warnings/ErrorListPanel, Tools/RoomViewSettings,
Tools/FormRoomOptions, Dialogs/{FormEditDoorPresets, AreaImageExportDialog, RoomPixelImageExportDialog, BackgroundPropertyDialog, BG3ScrollDialog}),
**WP-Editors-GfxPal**, **WP-Editors-Tiles**, **WP-Editors-Sprites**, **WP-Editors-Samus**, **WP-Editors-Misc**, **WP-Tools**, **WP-Options** as in the brief.

## Overview

| Class | Namespace | Kind | Owner | Stub / original file | Used by (original callers outside the class) |
|---|---|---|---|---|---|
| `FormColorPicker` | `mage.Editors.NewEditors` | Dialog | WP-Editors-GfxPal | `src/Mage.Desktop/Dialogs/FormColorPicker.cs` (orig. `mage/Dialogs/FormColorPicker.cs`) | Dialogs/PaletteTransformationDialog.cs |
| `PaletteDialog` | `mage.Dialogs` | Dialog | WP-Editors-GfxPal | `src/Mage.Desktop/Dialogs/PaletteDialog.cs` (orig. `mage/Dialogs/PaletteDialog.cs`) | Editors/NewEditors/FormTileTableNew.cs |
| `PaletteTransformationDialog` | `mage.Dialogs` | Dialog | WP-Editors-GfxPal | `src/Mage.Desktop/Dialogs/PaletteTransformationDialog.cs` (orig. `mage/Dialogs/PaletteTransformationDialog.cs`) | Editors/NewEditors/FormPaletteNew.cs |
| `TransparencyDialog` | `mage.Dialogs` | Dialog | WP-Editors-GfxPal | `src/Mage.Desktop/Dialogs/TransparencyDialog.cs` (orig. `mage/Dialogs/TransparencyDialog.cs`) | Editors/FormHeader.cs |
| `FormGraphicsNew` | `mage.Editors.NewEditors` | Window | WP-Editors-GfxPal | `src/Mage.Desktop/Editors/NewEditors/FormGraphicsNew.cs` (orig. `mage/Editors/NewEditors/FormGraphicsNew.cs`) | FormMain.cs, Editors/FormTileset.cs, Editors/FormWeapon.cs, Editors/FormAnimation.cs, Editors/FormSprite.cs, Editors/FormText.cs, Editors/NewEditors/FormTileTableNew.cs, Editors/NewEditors/FormMinimapNew.cs |
| `FormPaletteNew` | `mage.Editors.NewEditors` | Window | WP-Editors-GfxPal | `src/Mage.Desktop/Editors/NewEditors/FormPaletteNew.cs` (orig. `mage/Editors/NewEditors/FormPaletteNew.cs`) | FormMain.cs, Editors/FormTileset.cs, Editors/FormSamus.cs, Editors/FormWeapon.cs, Editors/FormAnimation.cs, Editors/FormOam.cs, Editors/FormSprite.cs, Editors/FormText.cs, Editors/NewEditors/FormGraphicsNew.cs |
| `FormMinimapDialog` | `mage.Tools` | Dialog | WP-Editors-Misc | `src/Mage.Desktop/Dialogs/FormMinimapDialog.cs` (orig. `mage/Dialogs/FormMinimapDialog.cs`) | Editors/FormHeader.cs |
| `FormConnection` | `mage` | Window | WP-Editors-Misc | `src/Mage.Desktop/Editors/FormConnection.cs` (orig. `mage/Editors/FormConnection.cs`) | FormEditDoor.cs, FormMain.cs |
| `FormCredits` | `mage` | Window | WP-Editors-Misc | `src/Mage.Desktop/Editors/FormCredits.cs` (orig. `mage/Editors/FormCredits.cs`) | FormMain.cs |
| `FormDemo` | `mage` | Window | WP-Editors-Misc | `src/Mage.Desktop/Editors/FormDemo.cs` (orig. `mage/Editors/FormDemo.cs`) | FormMain.cs |
| `FormHeader` | `mage` | Window | WP-Editors-Misc | `src/Mage.Desktop/Editors/FormHeader.cs` (orig. `mage/Editors/FormHeader.cs`) | FormMain.cs |
| `FormPhysics` | `mage` | Window | WP-Editors-Misc | `src/Mage.Desktop/Editors/FormPhysics.cs` (orig. `mage/Editors/FormPhysics.cs`) | FormMain.cs |
| `FormText` | `mage` | Window | WP-Editors-Misc | `src/Mage.Desktop/Editors/FormText.cs` (orig. `mage/Editors/FormText.cs`) | FormMain.cs |
| `FormMinimapNew` | `mage.Editors.NewEditors` | Window | WP-Editors-Misc | `src/Mage.Desktop/Editors/NewEditors/FormMinimapNew.cs` (orig. `mage/Editors/NewEditors/FormMinimapNew.cs`) | FormMain.cs |
| `FormAnimation` | `mage` | Window | WP-Editors-Samus | `src/Mage.Desktop/Editors/FormAnimation.cs` (orig. `mage/Editors/FormAnimation.cs`) | FormMain.cs, Tools/FormAdd.cs, Editors/FormTileset.cs |
| `FormSamus` | `mage` | Window | WP-Editors-Samus | `src/Mage.Desktop/Editors/FormSamus.cs` (orig. `mage/Editors/FormSamus.cs`) | FormMain.cs |
| `FormWeapon` | `mage` | Window | WP-Editors-Samus | `src/Mage.Desktop/Editors/FormWeapon.cs` (orig. `mage/Editors/FormWeapon.cs`) | FormMain.cs |
| `FormOam` | `mage` | Window | WP-Editors-Sprites | `src/Mage.Desktop/Editors/FormOam.cs` (orig. `mage/Editors/FormOam.cs`) | FormMain.cs, Editors/FormSamus.Designer.cs |
| `FormSprite` | `mage` | Window | WP-Editors-Sprites | `src/Mage.Desktop/Editors/FormSprite.cs` (orig. `mage/Editors/FormSprite.cs`) | FormMain.cs, FormEditEnemy.cs, Editors/FormSpriteset.cs |
| `FormSpriteset` | `mage` | Window | WP-Editors-Sprites | `src/Mage.Desktop/Editors/FormSpriteset.cs` (orig. `mage/Editors/FormSpriteset.cs`) | FormMain.cs, Tools/FormAdd.cs |
| `TileTableTooltip` | `mage.Controls` | Class | WP-Editors-Tiles | `src/Mage.Desktop/Controls/TileTableTooltip.cs` (orig. `mage/Controls/TileTableTooltip.cs`) | Editors/NewEditors/FormTileTableNew.cs |
| `TilesetDialog` | `mage.Dialogs` | Dialog | WP-Editors-Tiles | `src/Mage.Desktop/Dialogs/TilesetDialog.cs` (orig. `mage/Dialogs/TilesetDialog.cs`) | Editors/FormHeader.cs |
| `FormTileset` | `mage` | Window | WP-Editors-Tiles | `src/Mage.Desktop/Editors/FormTileset.cs` (orig. `mage/Editors/FormTileset.cs`) | FormMain.cs, Tools/FormAdd.cs |
| `FormTileTableNew` | `mage.Editors` | Window | WP-Editors-Tiles | `src/Mage.Desktop/Editors/NewEditors/FormTileTableNew.cs` (orig. `mage/Editors/NewEditors/FormTileTableNew.cs`) | FormMain.cs, Editors/FormTileset.cs |
| `FormExportTileset` | `mage` | Dialog | WP-Editors-Tiles | `src/Mage.Desktop/Tools/FormExportTileset.cs` (orig. `mage/Tools/FormExportTileset.cs`) | FormMain.cs |
| `FormImportTileset` | `mage` | Dialog | WP-Editors-Tiles | `src/Mage.Desktop/Tools/FormImportTileset.cs` (orig. `mage/Tools/FormImportTileset.cs`) | FormMain.cs |
| `FormTileBuilder` | `mage` | Window | WP-Editors-Tiles | `src/Mage.Desktop/Tools/FormTileBuilder.cs` (orig. `mage/Tools/FormTileBuilder.cs`) | FormMain.cs |
| `AreaImageExportDialog` | `mage.Dialogs` | Dialog | WP-Main | `src/Mage.Desktop/Dialogs/AreaImageExportDialog.cs` (orig. `mage/Dialogs/AreaImageExportDialog.cs`) | FormMain.cs |
| `BG3ScrollDialog` | `mage.Dialogs` | Dialog | WP-Main | `src/Mage.Desktop/Dialogs/BG3ScrollDialog.cs` (orig. `mage/Dialogs/BG3ScrollDialog.cs`) | Editors/FormHeader.cs |
| `BackgroundPropertyDialog` | `mage.Tools` | Dialog | WP-Main | `src/Mage.Desktop/Dialogs/BackgroundPropertyDialog.cs` (orig. `mage/Dialogs/BackgroundPropertyDialog.cs`) | Editors/FormHeader.cs |
| `FormEditDoorPresets` | `mage` | Dialog | WP-Main | `src/Mage.Desktop/Dialogs/FormEditDoorPresets.cs` (orig. `mage/Dialogs/FormEditDoorPresets.cs`) | FormEditDoor.cs |
| `RoomPixelImageExportDialog` | `mage.Dialogs` | Dialog | WP-Main | `src/Mage.Desktop/Dialogs/RoomPixelImageExportDialog.cs` (orig. `mage/Dialogs/RoomPixelImageExportDialog.cs`) | FormMain.cs, Dialogs/AreaImageExportDialog.cs |
| `FormAbout` | `mage` | Window | WP-Main | `src/Mage.Desktop/FormAbout.cs` (orig. `mage/FormAbout.cs`) | FormMain.cs |
| `FormClipboard` | `mage` | Window | WP-Main | `src/Mage.Desktop/FormClipboard.cs` (orig. `mage/FormClipboard.cs`) | FormMain.cs |
| `FormEditDoor` | `mage` | Window | WP-Main | `src/Mage.Desktop/FormEditDoor.cs` (orig. `mage/FormEditDoor.cs`) | FormMain.cs |
| `FormEditEnemy` | `mage` | Window | WP-Main | `src/Mage.Desktop/FormEditEnemy.cs` (orig. `mage/FormEditEnemy.cs`) | FormMain.cs |
| `FormEditScroll` | `mage` | Window | WP-Main | `src/Mage.Desktop/FormEditScroll.cs` (orig. `mage/FormEditScroll.cs`) | FormMain.cs |
| `FormMain` | `mage` | Window | WP-Main | `src/Mage.Desktop/FormMain.cs` (orig. `mage/FormMain.cs`) | FormEditScroll.cs, Program.cs, FormShortcuts.cs, FormEditDoor.cs, RoomView.cs, FormEditEnemy.cs, Dialogs/AreaImageExportDialog.cs, Tools/HelpViewer.cs, Tools/FormTestRoomFusion.cs, Tools/FormTileBuilder.cs, Tools/RoomViewSettings.cs, Tools/FormRoomOptions.cs, Tools/FormImportRoom.cs, Tools/FormAdd.cs, Tools/FormPortBG.cs, Tools/FormImportRLEBG.cs, Tools/FormTestRoom.cs, Tools/FormImportLZ77BG.cs, Tools/FormExportTileset.cs, Tools/FormImportTileset.cs, Editors/FormTileset.cs, Editors/FormSamus.cs, Editors/FormWeapon.cs, Editors/FormAnimation.cs, Editors/FormConnection.cs, Editors/FormOam.cs, Editors/FormSprite.cs, Editors/FormText.cs, Editors/FormSpriteset.cs, Editors/FormHeader.cs, Options/PagesApplication/PageAppearance.cs, Options/PagesApplication/PageRom.cs, Options/PagesApplication/PageDefaults.cs, Options/PagesApplication/PageRules.cs, Options/PagesProject/PageOverview.cs, Options/PagesProject/PageCompiling.cs, Editors/NewEditors/FormPaletteNew.cs, Editors/NewEditors/FormTileTableNew.cs, Editors/NewEditors/FormGraphicsNew.cs, Editors/NewEditors/FormMinimapNew.cs, Utility/BackupService.cs, Actions/RoomEditor/EditBlocks.cs, Utility/Test.cs, Utility/Draw.cs, Program.cs (now Core hooks: IRoomViewOptions/IRoomTestHost, AppState.RoomRuleValidator, BackupService.BackupRequested, AppState.VibecodedFeaturesChanged) |
| `FormShortcuts` | `mage` | Window | WP-Main | `src/Mage.Desktop/FormShortcuts.cs` (orig. `mage/FormShortcuts.cs`) | FormMain.cs |
| `RoomView` | `mage` | UserControl | WP-Main | `src/Mage.Desktop/RoomView.cs` (orig. `mage/RoomView.cs`) | FormMain.Designer.cs, FormMain.cs |
| `FormRoomOptions` | `mage` | Dialog | WP-Main | `src/Mage.Desktop/Tools/FormRoomOptions.cs` (orig. `mage/Tools/FormRoomOptions.cs`) | FormMain.cs |
| `RoomViewSettings` | `mage.Tools` | Dialog | WP-Main | `src/Mage.Desktop/Tools/RoomViewSettings.cs` (orig. `mage/Tools/RoomViewSettings.cs`) | nothing in the original except the window opening itself (constructor kept for completeness) |
| `ErrorListPanel` | `mage.Warnings` | UserControl | WP-Main | `src/Mage.Desktop/Warnings/ErrorListPanel.cs` (orig. `mage/Warnings/ErrorListPanel.cs`) | FormMain.Designer.cs, FormMain.cs |
| `BookmarkCopyDialog` | `mage.Bookmarks` | Dialog | WP-Options | `src/Mage.Desktop/Bookmarks/BookmarkCopyDialog.cs` (orig. `mage/Bookmarks/BookmarkCopyDialog.cs`) | Bookmarks/FormBookmarks.cs |
| `FormBookmarks` | `mage.Bookmarks` | Dialog | WP-Options | `src/Mage.Desktop/Bookmarks/FormBookmarks.cs` (orig. `mage/Bookmarks/FormBookmarks.cs`) | FormMain.cs, Bookmarks/BookmarkCopyDialog.cs, Bookmarks/BookmarkManager.cs (now Core: BookmarkManager.BookmarksChanged -> mage.UI.CoreHooks -> UpdateBookmarkEditor) |
| `RecentOffsetsMenu` | `mage.Bookmarks` | Class | WP-Options | `src/Mage.Desktop/Bookmarks/RecentOffsetsMenu.cs` (orig. `mage/Bookmarks/RecentOffsetsMenu.cs`) | nothing in the original except the window opening itself (constructor kept for completeness) |
| `FormScriptOutput` | `mage.Compiling` | Dialog | WP-Options | `src/Mage.Desktop/Compiling/FormScriptOutput.cs` (orig. `mage/Compiling/FormScriptOutput.cs`) | FormMain.cs, Utility/Test.cs + FormMain.cs (now Core: ScriptOutputHook -> mage.UI.CoreHooks) |
| `FormOption` | `mage.Options` | Dialog | WP-Options | `src/Mage.Desktop/Options/FormOption.cs` (orig. `mage/Options/FormOption.cs`) | FormMain.cs, Utility/Test.cs (now Core: Test.ShowEmulatorPreferences -> mage.UI.CoreHooks) |
| `IClosablePage` | `mage.Options` | Interface | WP-Options | `src/Mage.Desktop/Options/IClosablePage.cs` (orig. `mage/Options/IClosablePage.cs`) | Options/FormOption.cs, Options/PagesApplication/PageMusiclists.cs |
| `IReloadablePage` | `mage.Options` | Interface | WP-Options | `src/Mage.Desktop/Options/IReloadablePage.cs` (orig. `mage/Options/IReloadablePage.cs`) | Options/FormOption.cs, Options/PagesApplication/PageAdvanced.cs, Options/PagesApplication/PageUpdates.cs, Options/PagesApplication/PageAppearance.cs, Options/PagesApplication/PageRom.cs, Options/PagesApplication/PageDefaults.cs, Options/PagesApplication/PageRules.cs, Options/PagesProject/PageOverview.cs, Options/PagesProject/PageCompiling.cs, Options/PagesProject/PageSprites.cs, Options/PagesProject/PageBackups.cs |
| `OptionsPage` | `mage.Options` | Struct | WP-Options | `src/Mage.Desktop/Options/OptionsPage.cs` (orig. `mage/Options/OptionsPage.cs`) | Options/PageLists.cs, Options/FormOption.cs |
| `PageLists` | `mage.Options` | Class | WP-Options | `src/Mage.Desktop/Options/PageLists.cs` (orig. `mage/Options/PageLists.cs`) | FormMain.cs |
| `PageAdvanced` | `mage.Options.Pages` | UserControl | WP-Options | `src/Mage.Desktop/Options/PagesApplication/PageAdvanced.cs` (orig. `mage/Options/PagesApplication/PageAdvanced.cs`) | Options/PageLists.cs |
| `PageAppearance` | `mage.Options.Pages` | UserControl | WP-Options | `src/Mage.Desktop/Options/PagesApplication/PageAppearance.cs` (orig. `mage/Options/PagesApplication/PageAppearance.cs`) | Options/PageLists.cs |
| `PageDefaults` | `mage.Options.Pages` | UserControl | WP-Options | `src/Mage.Desktop/Options/PagesApplication/PageDefaults.cs` (orig. `mage/Options/PagesApplication/PageDefaults.cs`) | Options/PageLists.cs |
| `PageMusiclists` | `mage.Options.Pages` | UserControl | WP-Options | `src/Mage.Desktop/Options/PagesApplication/PageMusiclists.cs` (orig. `mage/Options/PagesApplication/PageMusiclists.cs`) | Options/PageLists.cs |
| `PageRom` | `mage.Options.Pages` | UserControl | WP-Options | `src/Mage.Desktop/Options/PagesApplication/PageRom.cs` (orig. `mage/Options/PagesApplication/PageRom.cs`) | Options/PageLists.cs |
| `PageRules` | `mage.Options.Pages` | UserControl | WP-Options | `src/Mage.Desktop/Options/PagesApplication/PageRules.cs` (orig. `mage/Options/PagesApplication/PageRules.cs`) | Options/PageLists.cs |
| `PageSoundpacks` | `mage.Options.Pages` | UserControl | WP-Options | `src/Mage.Desktop/Options/PagesApplication/PageSoundpacks.cs` (orig. `mage/Options/PagesApplication/PageSoundpacks.cs`) | Options/PageLists.cs |
| `PageUpdates` | `mage.Options.Pages` | UserControl | WP-Options | `src/Mage.Desktop/Options/PagesApplication/PageUpdates.cs` (orig. `mage/Options/PagesApplication/PageUpdates.cs`) | Options/PageLists.cs |
| `PageBackups` | `mage.Options.Pages` | UserControl | WP-Options | `src/Mage.Desktop/Options/PagesProject/PageBackups.cs` (orig. `mage/Options/PagesProject/PageBackups.cs`) | Options/PageLists.cs |
| `PageCompiling` | `mage.Options.Pages` | UserControl | WP-Options | `src/Mage.Desktop/Options/PagesProject/PageCompiling.cs` (orig. `mage/Options/PagesProject/PageCompiling.cs`) | Options/PageLists.cs |
| `PageOverview` | `mage.Options.Pages` | UserControl | WP-Options | `src/Mage.Desktop/Options/PagesProject/PageOverview.cs` (orig. `mage/Options/PagesProject/PageOverview.cs`) | Options/PageLists.cs |
| `PageSprites` | `mage.Options.Pages` | UserControl | WP-Options | `src/Mage.Desktop/Options/PagesProject/PageSprites.cs` (orig. `mage/Options/PagesProject/PageSprites.cs`) | Options/PageLists.cs |
| `FormTweaks` | `mage.Tweaks` | Window | WP-Options | `src/Mage.Desktop/Tweaks/FormTweaks.cs` (orig. `mage/Tweaks/FormTweaks.cs`) | FormMain.cs |
| `ITweakParameterControl` | `mage.Tweaks.ParameterControls` | Interface | WP-Options | `src/Mage.Desktop/Tweaks/ParameterControls/ITweakParameterControl.cs` (orig. `mage/Tweaks/ParameterControls/ITweakParameterControl.cs`) | nothing in the original except the window opening itself (constructor kept for completeness) |
| `TweakParameterSelection` | `mage.Tweaks.ParameterControls` | UserControl | WP-Options | `src/Mage.Desktop/Tweaks/ParameterControls/TweakParameterSelection.cs` (orig. `mage/Tweaks/ParameterControls/TweakParameterSelection.cs`) | Tweaks/FormTweaks.cs |
| `TweakParameterToggle` | `mage.Tweaks.ParameterControls` | UserControl | WP-Options | `src/Mage.Desktop/Tweaks/ParameterControls/TweakParameterToggle.cs` (orig. `mage/Tweaks/ParameterControls/TweakParameterToggle.cs`) | Tweaks/FormTweaks.cs |
| `TweakParameterValue` | `mage.Tweaks.ParameterControls` | UserControl | WP-Options | `src/Mage.Desktop/Tweaks/ParameterControls/TweakParameterValue.cs` (orig. `mage/Tweaks/ParameterControls/TweakParameterValue.cs`) | Tweaks/FormTweaks.cs |
| `FormUpdateAvailable` | `mage.Updates` | Dialog | WP-Options | `src/Mage.Desktop/Updates/FormUpdateAvailable.cs` (orig. `mage/Updates/FormUpdateAvailable.cs`) | Updates/UpdateChecker.cs (now Core: UpdateChecker.UpdateAvailable event -> mage.UI.CoreHooks) |
| `FormAdd` | `mage` | Window | WP-Tools | `src/Mage.Desktop/Tools/FormAdd.cs` (orig. `mage/Tools/FormAdd.cs`) | FormMain.cs, Tools/FormClearRom.Designer.cs |
| `FormClearRom` | `mage` | Dialog | WP-Tools | `src/Mage.Desktop/Tools/FormClearRom.cs` (orig. `mage/Tools/FormClearRom.cs`) | FormMain.cs |
| `FormImportEnding` | `mage` | Window | WP-Tools | `src/Mage.Desktop/Tools/FormImportEnding.cs` (orig. `mage/Tools/FormImportEnding.cs`) | FormMain.cs |
| `FormImportLZ77BG` | `mage` | Dialog | WP-Tools | `src/Mage.Desktop/Tools/FormImportLZ77BG.cs` (orig. `mage/Tools/FormImportLZ77BG.cs`) | FormMain.cs |
| `FormImportRLEBG` | `mage` | Dialog | WP-Tools | `src/Mage.Desktop/Tools/FormImportRLEBG.cs` (orig. `mage/Tools/FormImportRLEBG.cs`) | FormMain.cs |
| `FormImportRoom` | `mage` | Dialog | WP-Tools | `src/Mage.Desktop/Tools/FormImportRoom.cs` (orig. `mage/Tools/FormImportRoom.cs`) | FormMain.cs |
| `FormPatches` | `mage` | Window | WP-Tools | `src/Mage.Desktop/Tools/FormPatches.cs` (orig. `mage/Tools/FormPatches.cs`) | FormMain.cs |
| `FormPortBG` | `mage` | Dialog | WP-Tools | `src/Mage.Desktop/Tools/FormPortBG.cs` (orig. `mage/Tools/FormPortBG.cs`) | FormMain.cs |
| `FormTestRoom` | `mage` | Dialog | WP-Tools | `src/Mage.Desktop/Tools/FormTestRoom.cs` (orig. `mage/Tools/FormTestRoom.cs`) | FormMain.cs |
| `FormTestRoomFusion` | `mage` | Dialog | WP-Tools | `src/Mage.Desktop/Tools/FormTestRoomFusion.cs` (orig. `mage/Tools/FormTestRoomFusion.cs`) | FormMain.cs |
| `HelpViewer` | `mage.Tools` | Window | WP-Tools | `src/Mage.Desktop/Tools/HelpViewer.cs` (orig. `mage/Tools/HelpViewer.cs`) | FormMain.cs |

Classes the brief did not assign (assigned by WP-Integration): `Controls/TileTableTooltip` → WP-Editors-Tiles (only used by FormTileTableNew),
`PictureBoxInterpolation` (declared in `Tools/FormTestRoom.cs`) → WP-Tools, `Tweaks/ParameterControls/*` and `ITweakParameterControl` → WP-Options (used by FormTweaks),
`Options/PageLists`, `OptionsPage`, `IClosablePage`, `IReloadablePage` → WP-Options, `Bookmarks/RecentOffsetsMenu` (**new**, the UI half of `RecentOffsets`) → WP-Options,
`Tools/RoomViewSettings`, `Tools/FormRoomOptions` → WP-Main (as listed in the brief).

Not stubbed on purpose: legacy editors `Editors/{FormGraphics,FormPalette,FormTileTable,FormMinimap}` (only the *New* editors are ported – callers use the New ones, `LegacyEditors` branches are dropped),
`GfxView`, `TileView`, `Controls/{TileDisplay,Records}` (→ `mage.Controls.PixelCanvas`), `Theming/CustomControls/*` and the WinForms theming renderers (→ Avalonia controls / `ThemeManager`),
`Controls/*` colour controls (already ported by UIFoundation). `mage.Theming.ThemeSwitcher` is a real facade, not a stub (see below).

## Facades and glue that are *not* stubs (real code in `src/Mage.Desktop`)

| API | Notes |
|---|---|
| `mage.Program` (`Program.cs`) | `Version`, `ShortVersion`, `Config`, `ExperimentalFeaturesEnabled`, `LegacyEditors`, `VibecodedFeatures`, `Services`, `CommandLineArgs`; forwards to `mage.AppState` |
| `mage.Theming.ThemeSwitcher` | `Themes`, `StandardTheme(Name)`, `StandardDarkTheme(Name)`, `ProjectThemeName`, `ProjectTheme`, `ThemeChanged`, `Serialize/Deserialize`, `LoadFromSettings/SaveToSettings`, no-op `ChangeTheme(Control[, Window])`, `InjectPaintOverrides(Control)` |
| `mage.Theming.ThemeManager.Apply(ColorTheme)` | maps a Core `ColorTheme` to `ThemeColors` |
| `mage.UI.StatusAdapter.Create(TextBlock, params Control[])` | Core `Status` ↔ label + apply button(s) |
| `mage.UI.CoreHooks.Install()` | wires BackupService / UpdateChecker / ScriptOutputHook / Test.ShowEmulatorPreferences / AppState events / BookmarkManager.BookmarksChanged |
| `mage.UI.AppStartup` | application wide start-up (settings → Config, themes, `Hex.ToHex`, Hex control defaults, sound paths ...). **`FormMain.InitializeSettings` of WP-Main only has to do the window-bound part** (menu check states, zoom, Bg3Color, test-room SRAM settings, global bookmarks) |
| `mage.UI.StubAttribute`, `mage.UI.StubInfo` | marker + placeholder content of the stubs |
| `mage.UI.MageDialog.IsDisposed`, `Abort()` | WinForms `Form.IsDisposed` replacement |
| `HeadlessTestHelper.WithRom(...)` (tests) | opens the test ROM copy with the Core APIs |

## Members per class

Signatures are the stub's (translated) ones; "callers" are the files of the original code that use the member. Constructors are always listed.

### `FormColorPicker` — Dialog, WP-Editors-GfxPal

`mage.Editors.NewEditors.FormColorPicker` : MageDialog — stub `src/Mage.Desktop/Dialogs/FormColorPicker.cs`

| Member | Kind | Callers (original files) |
|---|---|---|
| `FormColorPicker(ushort initialArgb)` | constructor | Dialogs/PaletteTransformationDialog.cs |
| `public ushort SelectedArgb { get; private set; }` | member | Dialogs/PaletteTransformationDialog.cs |

### `PaletteDialog` — Dialog, WP-Editors-GfxPal

`mage.Dialogs.PaletteDialog` : MageDialog — stub `src/Mage.Desktop/Dialogs/PaletteDialog.cs`

| Member | Kind | Callers (original files) |
|---|---|---|
| `PaletteDialog(Palette palette, int len)` | constructor | Editors/NewEditors/FormTileTableNew.cs |
| `public int SelectedIndex` | member | Editors/NewEditors/FormTileTableNew.cs |

### `PaletteTransformationDialog` — Dialog, WP-Editors-GfxPal

`mage.Dialogs.PaletteTransformationDialog` : MageDialog — stub `src/Mage.Desktop/Dialogs/PaletteTransformationDialog.cs`

| Member | Kind | Callers (original files) |
|---|---|---|
| `PaletteTransformationDialog(ushort[,] selectedColors, Color targetTint)` | constructor | Editors/NewEditors/FormPaletteNew.cs |
| `public string ActionText` | member | Editors/NewEditors/FormPaletteNew.cs |
| `public ushort[,] TransformedColors { get; private set; }` | member | Editors/NewEditors/FormPaletteNew.cs |
| `public event Action<ushort[,], bool> PreviewChanged { add { } remove { } }` | member | Editors/NewEditors/FormPaletteNew.cs |

### `TransparencyDialog` — Dialog, WP-Editors-GfxPal

`mage.Dialogs.TransparencyDialog` : MageDialog — stub `src/Mage.Desktop/Dialogs/TransparencyDialog.cs`

| Member | Kind | Callers (original files) |
|---|---|---|
| `TransparencyDialog(byte initialValue)` | constructor | Editors/FormHeader.cs |
| `public byte Value` | member | Editors/FormHeader.cs |

### `FormGraphicsNew` — Window, WP-Editors-GfxPal

`mage.Editors.NewEditors.FormGraphicsNew` : Window — stub `src/Mage.Desktop/Editors/NewEditors/FormGraphicsNew.cs`

| Member | Kind | Callers (original files) |
|---|---|---|
| `FormGraphicsNew(FormMain main, int gfxOffset, int width, int height, int palOffset)` | constructor | FormMain.cs |
| `public static void OpenGraphicsEditor(int gfxOffset, int width, int height, int palOffset)` | member | Editors/FormTileset.cs, Editors/FormWeapon.cs, Editors/FormAnimation.cs, Editors/FormSprite.cs, Editors/FormText.cs, Editors/NewEditors/FormTileTableNew.cs, Editors/NewEditors/FormMinimapNew.cs |

### `FormPaletteNew` — Window, WP-Editors-GfxPal

`mage.Editors.NewEditors.FormPaletteNew` : Window — stub `src/Mage.Desktop/Editors/NewEditors/FormPaletteNew.cs`

| Member | Kind | Callers (original files) |
|---|---|---|
| `FormPaletteNew(bool tileset, byte value)` | constructor | FormMain.cs |
| `FormPaletteNew(int offset, int rows)` | constructor | FormMain.cs |
| `public static void OpenPaletteEditor(bool tileset, byte value)` | member | Editors/FormTileset.cs, Editors/FormSprite.cs, Editors/FormSamus.cs, Editors/FormWeapon.cs, Editors/FormAnimation.cs, Editors/FormOam.cs, Editors/FormText.cs, Editors/NewEditors/FormGraphicsNew.cs |
| `public static void OpenPaletteEditor(int offset, int rows)` | member | Editors/FormTileset.cs, Editors/FormSprite.cs, Editors/FormSamus.cs, Editors/FormWeapon.cs, Editors/FormAnimation.cs, Editors/FormOam.cs, Editors/FormText.cs, Editors/NewEditors/FormGraphicsNew.cs |

### `FormMinimapDialog` — Dialog, WP-Editors-Misc

`mage.Tools.FormMinimapDialog` : MageDialog — stub `src/Mage.Desktop/Dialogs/FormMinimapDialog.cs`

| Member | Kind | Callers (original files) |
|---|---|---|
| `FormMinimapDialog(byte areaID, Size roomSize)` | constructor | Editors/FormHeader.cs |
| `public Point SelectedPoint { get; private set; }` | member | Editors/FormHeader.cs |

### `FormConnection` — Window, WP-Editors-Misc

`mage.FormConnection` : Window — stub `src/Mage.Desktop/Editors/FormConnection.cs`

| Member | Kind | Callers (original files) |
|---|---|---|
| `FormConnection(FormMain main, int tab)` | constructor | FormEditDoor.cs, FormMain.cs |

### `FormCredits` — Window, WP-Editors-Misc

`mage.FormCredits` : Window — stub `src/Mage.Desktop/Editors/FormCredits.cs`

| Member | Kind | Callers (original files) |
|---|---|---|
| `FormCredits()` | constructor | FormMain.cs |

### `FormDemo` — Window, WP-Editors-Misc

`mage.FormDemo` : Window — stub `src/Mage.Desktop/Editors/FormDemo.cs`

| Member | Kind | Callers (original files) |
|---|---|---|
| `FormDemo()` | constructor | FormMain.cs |

### `FormHeader` — Window, WP-Editors-Misc

`mage.FormHeader` : Window — stub `src/Mage.Desktop/Editors/FormHeader.cs`

| Member | Kind | Callers (original files) |
|---|---|---|
| `FormHeader(FormMain main)` | constructor | FormMain.cs |

### `FormPhysics` — Window, WP-Editors-Misc

`mage.FormPhysics` : Window — stub `src/Mage.Desktop/Editors/FormPhysics.cs`

| Member | Kind | Callers (original files) |
|---|---|---|
| `FormPhysics()` | constructor | FormMain.cs |

### `FormText` — Window, WP-Editors-Misc

`mage.FormText` : Window, Editor — stub `src/Mage.Desktop/Editors/FormText.cs`

| Member | Kind | Callers (original files) |
|---|---|---|
| `FormText(FormMain main)` | constructor | FormMain.cs |
| `public void UpdateEditor()` | member | FormMain.UpdateEditors() (Application.OpenForms loop in the original) |

### `FormMinimapNew` — Window, WP-Editors-Misc

`mage.Editors.NewEditors.FormMinimapNew` : Window, Editor — stub `src/Mage.Desktop/Editors/NewEditors/FormMinimapNew.cs`

| Member | Kind | Callers (original files) |
|---|---|---|
| `FormMinimapNew(FormMain main)` | constructor | FormMain.cs |
| `public void UpdateEditor()` | member | FormMain.UpdateEditors() (Application.OpenForms loop in the original) |

### `FormAnimation` — Window, WP-Editors-Samus

`mage.FormAnimation` : Window, Editor — stub `src/Mage.Desktop/Editors/FormAnimation.cs`

| Member | Kind | Callers (original files) |
|---|---|---|
| `FormAnimation(FormMain main, int window = 0, int number = 0)` | constructor | FormMain.cs, Tools/FormAdd.cs, Editors/FormTileset.cs |
| `public void UpdateEditor()` | member | FormMain.UpdateEditors() (Application.OpenForms loop in the original) |

### `FormSamus` — Window, WP-Editors-Samus

`mage.FormSamus` : Window — stub `src/Mage.Desktop/Editors/FormSamus.cs`

| Member | Kind | Callers (original files) |
|---|---|---|
| `FormSamus(FormMain main)` | constructor | FormMain.cs |

### `FormWeapon` — Window, WP-Editors-Samus

`mage.FormWeapon` : Window — stub `src/Mage.Desktop/Editors/FormWeapon.cs`

| Member | Kind | Callers (original files) |
|---|---|---|
| `FormWeapon(FormMain main)` | constructor | FormMain.cs |

### `FormOam` — Window, WP-Editors-Sprites

`mage.FormOam` : Window — stub `src/Mage.Desktop/Editors/FormOam.cs`

| Member | Kind | Callers (original files) |
|---|---|---|
| `FormOam(FormMain main, int? gfxOffset, int? palOffset, int? oamOffset, bool compressed = true)` | constructor | FormMain.cs |

### `FormSprite` — Window, WP-Editors-Sprites

`mage.FormSprite` : Window, Editor — stub `src/Mage.Desktop/Editors/FormSprite.cs`

| Member | Kind | Callers (original files) |
|---|---|---|
| `FormSprite(FormMain main, byte spriteID)` | constructor | FormMain.cs, FormEditEnemy.cs, Editors/FormSpriteset.cs |
| `public void UpdateEditor()` | member | FormMain.UpdateEditors() (Application.OpenForms loop in the original) |

### `FormSpriteset` — Window, WP-Editors-Sprites

`mage.FormSpriteset` : Window, Editor — stub `src/Mage.Desktop/Editors/FormSpriteset.cs`

| Member | Kind | Callers (original files) |
|---|---|---|
| `FormSpriteset(FormMain main, byte spritesetNum)` | constructor | FormMain.cs, Tools/FormAdd.cs |
| `public void UpdateEditor()` | member | FormMain.UpdateEditors() (Application.OpenForms loop in the original) |

### `TileTableTooltip` — Class, WP-Editors-Tiles

`mage.Controls.TileTableTooltip` — stub `src/Mage.Desktop/Controls/TileTableTooltip.cs`

| Member | Kind | Callers (original files) |
|---|---|---|
| `TileTableTooltip()` | constructor | Editors/NewEditors/FormTileTableNew.cs |
| `public Point PositionOnImage` | member | Editors/NewEditors/FormTileTableNew.cs |
| `public int Shift` | member | Editors/NewEditors/FormTileTableNew.cs |
| `public mage.Drawing.Image TileGFX { get; set; }` | member | Editors/NewEditors/FormTileTableNew.cs |
| `public ushort TileVal` | member | Editors/NewEditors/FormTileTableNew.cs |

### `TilesetDialog` — Dialog, WP-Editors-Tiles

`mage.Dialogs.TilesetDialog` : MageDialog — stub `src/Mage.Desktop/Dialogs/TilesetDialog.cs`

| Member | Kind | Callers (original files) |
|---|---|---|
| `TilesetDialog()` | constructor | Editors/FormHeader.cs |
| `public byte SelectedTileset { get; private set; }` | member | Editors/FormHeader.cs |

### `FormTileset` — Window, WP-Editors-Tiles

`mage.FormTileset` : Window — stub `src/Mage.Desktop/Editors/FormTileset.cs`

| Member | Kind | Callers (original files) |
|---|---|---|
| `FormTileset(FormMain main, byte tsNum)` | constructor | FormMain.cs, Tools/FormAdd.cs |

### `FormTileTableNew` — Window, WP-Editors-Tiles

`mage.Editors.FormTileTableNew` : Window, Editor — stub `src/Mage.Desktop/Editors/NewEditors/FormTileTableNew.cs`

| Member | Kind | Callers (original files) |
|---|---|---|
| `FormTileTableNew()` | constructor | Editors/FormTileset.cs, FormMain.cs |
| `FormTileTableNew(Room room)` | constructor | Editors/FormTileset.cs, FormMain.cs |
| `FormTileTableNew(int tileset)` | constructor | Editors/FormTileset.cs, FormMain.cs |
| `public void UpdateEditor()` | member | FormMain.UpdateEditors() (Application.OpenForms loop in the original) |

### `FormExportTileset` — Dialog, WP-Editors-Tiles

`mage.FormExportTileset` : MageDialog — stub `src/Mage.Desktop/Tools/FormExportTileset.cs`

| Member | Kind | Callers (original files) |
|---|---|---|
| `FormExportTileset(FormMain main)` | constructor | FormMain.cs |

### `FormImportTileset` — Dialog, WP-Editors-Tiles

`mage.FormImportTileset` : MageDialog — stub `src/Mage.Desktop/Tools/FormImportTileset.cs`

| Member | Kind | Callers (original files) |
|---|---|---|
| `FormImportTileset(FormMain main, string filename)` | constructor | FormMain.cs |

### `FormTileBuilder` — Window, WP-Editors-Tiles

`mage.FormTileBuilder` : Window — stub `src/Mage.Desktop/Tools/FormTileBuilder.cs`

| Member | Kind | Callers (original files) |
|---|---|---|
| `FormTileBuilder(FormMain main, int number = 0)` | constructor | FormMain.cs |

### `AreaImageExportDialog` — Dialog, WP-Main

`mage.Dialogs.AreaImageExportDialog` : MageDialog — stub `src/Mage.Desktop/Dialogs/AreaImageExportDialog.cs`

| Member | Kind | Callers (original files) |
|---|---|---|
| `AreaImageExportDialog(FormMain main, byte[] roomsPerArea, int area, bool pixelMode = false)` | constructor | FormMain.cs |

### `BG3ScrollDialog` — Dialog, WP-Main

`mage.Dialogs.BG3ScrollDialog` : MageDialog — stub `src/Mage.Desktop/Dialogs/BG3ScrollDialog.cs`

| Member | Kind | Callers (original files) |
|---|---|---|
| `BG3ScrollDialog()` | constructor | Editors/FormHeader.cs |
| `public byte Value` | member | Editors/FormHeader.cs |

### `BackgroundPropertyDialog` — Dialog, WP-Main

`mage.Tools.BackgroundPropertyDialog` : MageDialog — stub `src/Mage.Desktop/Dialogs/BackgroundPropertyDialog.cs`

| Member | Kind | Callers (original files) |
|---|---|---|
| `BackgroundPropertyDialog()` | constructor | Editors/FormHeader.cs |
| `public byte Value` | member | Editors/FormHeader.cs |

### `FormEditDoorPresets` — Dialog, WP-Main

`mage.FormEditDoorPresets` : MageDialog — stub `src/Mage.Desktop/Dialogs/FormEditDoorPresets.cs`

| Member | Kind | Callers (original files) |
|---|---|---|
| `FormEditDoorPresets(bool isX)` | constructor | FormEditDoor.cs |
| `public byte Result { get; private set; }` | member | FormEditDoor.cs |

### `RoomPixelImageExportDialog` — Dialog, WP-Main

`mage.Dialogs.RoomPixelImageExportDialog` : MageDialog — stub `src/Mage.Desktop/Dialogs/RoomPixelImageExportDialog.cs`

| Member | Kind | Callers (original files) |
|---|---|---|
| `RoomPixelImageExportDialog()` | constructor | FormMain.cs, Dialogs/AreaImageExportDialog.cs |
| `public PixelImageColors Colors` | member | FormMain.cs, Dialogs/AreaImageExportDialog.cs |

### `FormAbout` — Window, WP-Main

`mage.FormAbout` : Window — stub `src/Mage.Desktop/FormAbout.cs`

| Member | Kind | Callers (original files) |
|---|---|---|
| `FormAbout()` | constructor | FormMain.cs |

### `FormClipboard` — Window, WP-Main

`mage.FormClipboard` : Window — stub `src/Mage.Desktop/FormClipboard.cs`

| Member | Kind | Callers (original files) |
|---|---|---|
| `FormClipboard()` | constructor | FormMain.cs |
| `public void Clear()` | member | FormMain.cs |
| `public void UpdateImage(mage.Drawing.Bitmap src, Rectangle selection)` | member | FormMain.cs |

### `FormEditDoor` — Window, WP-Main

`mage.FormEditDoor` : Window — stub `src/Mage.Desktop/FormEditDoor.cs`

| Member | Kind | Callers (original files) |
|---|---|---|
| `FormEditDoor(FormMain main, int doorNum)` | constructor | FormMain.cs |

### `FormEditEnemy` — Window, WP-Main

`mage.FormEditEnemy` : Window — stub `src/Mage.Desktop/FormEditEnemy.cs`

| Member | Kind | Callers (original files) |
|---|---|---|
| `FormEditEnemy(FormMain main, int enemyNum)` | constructor | FormMain.cs |

### `FormEditScroll` — Window, WP-Main

`mage.FormEditScroll` : Window — stub `src/Mage.Desktop/FormEditScroll.cs`

| Member | Kind | Callers (original files) |
|---|---|---|
| `FormEditScroll(FormMain main, int scrollNum)` | constructor | FormMain.cs |

### `FormMain` — Window, WP-Main

`mage.FormMain` : Window, Editor, IRoomTestHost — stub `src/Mage.Desktop/FormMain.cs`

| Member | Kind | Callers (original files) |
|---|---|---|
| `FormMain()  (in FormMain.axaml.cs)` | constructor | Program.cs / App |
| `public static FormMain Instance { get; private set; }` | member | Program.cs, Options/PagesApplication/PageAppearance.cs, Options/PagesApplication/PageRom.cs, Options/PagesApplication/PageDefaults.cs, Options/PagesApplication/PageRules.cs, Options/PagesProject/PageOverview.cs, Options/PagesProject/PageCompiling.cs, Editors/NewEditors/FormPaletteNew.cs, Editors/NewEditors/FormGraphicsNew.cs |
| `public Room Room { get; private set; }` | member | FormEditScroll.cs, FormEditDoor.cs, FormEditEnemy.cs, Tools/RoomViewSettings.cs, Tools/FormRoomOptions.cs, Tools/FormImportRoom.cs, Tools/FormAdd.cs, Tools/FormPortBG.cs, Tools/FormImportRLEBG.cs, Tools/FormImportLZ77BG.cs, Tools/FormExportTileset.cs, Tools/FormImportTileset.cs, Editors/FormTileset.cs, Editors/FormHeader.cs, Options/PagesApplication/PageAppearance.cs, Editors/NewEditors/FormMinimapNew.cs |
| `public string filename { get; private set; }` | member | Utility/Test.cs (now Core: IRoomTestHost.filename) |
| `public int EnemySet` | member | RoomView.cs, FormEditEnemy.cs |
| `public int SpritesetNum` | member | Editors/FormSpriteset.cs |
| `public bool ViewSprites` | member | RoomView.cs |
| `public bool OutlineSprites` | member | RoomView.cs |
| `public bool OutlineDoors` | member | RoomView.cs |
| `public bool OutlineScrolls` | member | RoomView.cs |
| `public bool OutlineScreens` | member | RoomView.cs |
| `public bool OutlineEffect` | member | RoomView.cs |
| `public bool ViewCollision` | member | RoomView.cs |
| `public bool ViewBreakable` | member | RoomView.cs |
| `public bool ViewValues` | member | RoomView.cs |
| `public ushort Clipdata { get; set; }` | member | FormShortcuts.cs |
| `public ushort Bg3Color` | member | RoomView.cs, Tools/RoomViewSettings.cs, Options/PagesApplication/PageAppearance.cs |
| `public EventHandler NewRomLoaded` | member | Options/PagesProject/PageOverview.cs |
| `public Avalonia.Media.FontFamily pfc { get; set; }` | member | Tools/FormTestRoomFusion.cs, Tools/FormTestRoom.cs |
| `public Avalonia.Media.FontFamily MonoFont(float size)` | member | Editors/FormConnection.cs |
| `public void OpenROM(string path)` | member | Program.cs |
| `public void CreateBackup()` | member | Utility/BackupService.cs (now Core: BackupService.BackupRequested -> CoreHooks) |
| `public void UpdateVibecodedFeatures()` | member | Program.cs, Program.cs (now Core: AppState.VibecodedFeaturesChanged -> CoreHooks) |
| `public void ReloadRoom(bool reset)` | member | Tools/RoomViewSettings.cs, Tools/FormRoomOptions.cs, Tools/FormImportRoom.cs, Tools/FormAdd.cs, Editors/FormTileset.cs, Editors/FormSpriteset.cs, Editors/FormHeader.cs, Options/PagesApplication/PageAppearance.cs |
| `public void JumpToRoom(int a, int r)` | member | Editors/NewEditors/FormMinimapNew.cs |
| `public void LoadAddedRoom(int a)` | member | Tools/FormAdd.cs |
| `public void PerformAction(RoomAction a)` | member | FormEditScroll.cs, FormEditDoor.cs, FormEditEnemy.cs |
| `public void HideTooltips(bool hide)` | member | Options/PagesApplication/PageDefaults.cs |
| `public void PopulateEmulatorList()` | member | Options/PagesApplication/PageRom.cs |
| `public void PopulateThemeList(object sender, EventArgs e)` | member | Options/PagesApplication/PageAppearance.cs |
| `public void RoomRuleValidationSettingsChanged()` | member | Options/PagesApplication/PageRules.cs |
| `public void UpdateCompilationButton()` | member | Options/PagesProject/PageCompiling.cs |
| `public void UpdateRoomNumbers()` | member | Options/PagesApplication/PageDefaults.cs |
| `public void UpdateUiAfterClear()` | member | Tools/FormRoomOptions.cs |
| `public void UpdateEditor()` | member | FormMain.UpdateEditors() (Application.OpenForms loop in the original) |
| `public static void UpdateEditors()` | member | Tools/FormTileBuilder.cs, Tools/FormPortBG.cs, Tools/FormImportRLEBG.cs, Tools/FormImportLZ77BG.cs, Tools/FormImportTileset.cs, Editors/FormTileset.cs, Editors/FormAnimation.cs, Editors/FormSprite.cs, Editors/NewEditors/FormPaletteNew.cs, Editors/NewEditors/FormTileTableNew.cs, Editors/NewEditors/FormGraphicsNew.cs |
| `public static bool FindOpenForm(Type t, bool close)` | member | Tools/FormAdd.cs |
| `public static string LoadAssemblyResourceAsString(string resourceName)` | member | Tools/HelpViewer.cs |
| `public Avalonia.Controls.MenuItem menuItem_defaultBG0` | member | Options/PagesApplication/PageDefaults.cs |
| `public Avalonia.Controls.MenuItem menuItem_defaultBG1` | member | Options/PagesApplication/PageDefaults.cs |
| `public Avalonia.Controls.MenuItem menuItem_defaultBG2` | member | Options/PagesApplication/PageDefaults.cs |
| `public Avalonia.Controls.MenuItem menuItem_defaultBG3` | member | Options/PagesApplication/PageDefaults.cs |
| `public Avalonia.Controls.MenuItem menuItem_defaultClipBreakable` | member | Options/PagesApplication/PageDefaults.cs |
| `public Avalonia.Controls.MenuItem menuItem_defaultClipCollision` | member | Options/PagesApplication/PageDefaults.cs |
| `public Avalonia.Controls.MenuItem menuItem_defaultClipValues` | member | Options/PagesApplication/PageDefaults.cs |
| `public Avalonia.Controls.MenuItem menuItem_defaultDoors` | member | Options/PagesApplication/PageDefaults.cs |
| `public Avalonia.Controls.MenuItem menuItem_defaultScreens` | member | Options/PagesApplication/PageDefaults.cs |
| `public Avalonia.Controls.MenuItem menuItem_defaultScrolls` | member | Options/PagesApplication/PageDefaults.cs |
| `public Avalonia.Controls.MenuItem menuItem_defaultSpriteOutlines` | member | Options/PagesApplication/PageDefaults.cs |
| `public Avalonia.Controls.MenuItem menuItem_defaultSprites` | member | Options/PagesApplication/PageDefaults.cs |
| `public Avalonia.Controls.MenuItem menuItem_tooltips` | member | Options/PagesApplication/PageDefaults.cs |

### `FormShortcuts` — Window, WP-Main

`mage.FormShortcuts` : Window — stub `src/Mage.Desktop/FormShortcuts.cs`

| Member | Kind | Callers (original files) |
|---|---|---|
| `FormShortcuts(FormMain main)` | constructor | FormMain.cs |

### `RoomView` — UserControl, WP-Main

`mage.RoomView` : UserControl — stub `src/Mage.Desktop/RoomView.cs`

| Member | Kind | Callers (original files) |
|---|---|---|
| `RoomView()` | constructor | FormMain.Designer.cs |
| `public bool HasSelection` | member | FormMain.cs |
| `public FormMain Main { get; set; }` | member | FormMain.cs |
| `public Room Room { get; set; }` | member | FormMain.cs |
| `public Rectangle redRect` | member | FormMain.cs |
| `public Rectangle selRect` | member | FormMain.cs |
| `public Point? HighlightedWarning` | member | FormMain.cs |
| `public void MoveRed(int x, int y)` | member | FormMain.cs |
| `public void ResizeRed(int w, int h)` | member | FormMain.cs |
| `public void ResizeSelection(Rectangle rect)` | member | FormMain.cs |
| `public void RedrawAll()` | member | FormMain.cs |
| `public void Reset()` | member | FormMain.cs |
| `public bool UpdateZoom(int newZoom, bool resize)` | member | FormMain.cs |
| `public void OnErrorsChanged(RuleValidator rv)` | member | FormMain.cs |
| `public event EventHandler<Avalonia.Input.PointerWheelEventArgs> Scrolled { add { } remove { } }` | member | FormMain.cs |

### `FormRoomOptions` — Dialog, WP-Main

`mage.FormRoomOptions` : MageDialog — stub `src/Mage.Desktop/Tools/FormRoomOptions.cs`

| Member | Kind | Callers (original files) |
|---|---|---|
| `FormRoomOptions(FormMain main)` | constructor | FormMain.cs |

### `RoomViewSettings` — Dialog, WP-Main

`mage.Tools.RoomViewSettings` : MageDialog — stub `src/Mage.Desktop/Tools/RoomViewSettings.cs`

| Member | Kind | Callers (original files) |
|---|---|---|
| `RoomViewSettings(FormMain main)` | constructor | — |

### `ErrorListPanel` — UserControl, WP-Main

`mage.Warnings.ErrorListPanel` : UserControl — stub `src/Mage.Desktop/Warnings/ErrorListPanel.cs`

| Member | Kind | Callers (original files) |
|---|---|---|
| `ErrorListPanel()` | constructor | FormMain.Designer.cs |
| `public void SetSource(RuleValidator validator)` | member | FormMain.cs |
| `public event Action<ClipdataError> ErrorActivated { add { } remove { } }` | member | FormMain.Designer.cs |
| `public bool Collapsed { get; set; }` | member | FormMain.Designer.cs |
| `public mage.Drawing.Image WarningIcon { get; set; }` | member | FormMain.Designer.cs |
| `public Color AlternateRowBackColor { get; set; }` | member | FormMain.Designer.cs |
| `public Color GridLineColor { get; set; }` | member | FormMain.Designer.cs |
| `public Color HeaderBackColor { get; set; }` | member | FormMain.Designer.cs |
| `public Color HeaderForeColor { get; set; }` | member | FormMain.Designer.cs |
| `public Color HoverRowBackColor { get; set; }` | member | FormMain.Designer.cs |
| `public Color ListBackColor { get; set; }` | member | FormMain.Designer.cs |
| `public Color OutlineColor { get; set; }` | member | FormMain.Designer.cs |
| `public Color RowForeColor { get; set; }` | member | FormMain.Designer.cs |
| `public Color SelectedRowBackColor { get; set; }` | member | FormMain.Designer.cs |
| `public Color SelectedRowForeColor { get; set; }` | member | FormMain.Designer.cs |

### `BookmarkCopyDialog` — Dialog, WP-Options

`mage.Bookmarks.BookmarkCopyDialog` : MageDialog — stub `src/Mage.Desktop/Bookmarks/BookmarkCopyDialog.cs`

| Member | Kind | Callers (original files) |
|---|---|---|
| `BookmarkCopyDialog(BookmarkItem sourceItem, FormBookmarks parent)` | constructor | Bookmarks/FormBookmarks.cs |
| `public BookmarkCopyDialogResult CopyDialogResult` | member | Bookmarks/FormBookmarks.cs |

### `FormBookmarks` — Dialog, WP-Options

`mage.Bookmarks.FormBookmarks` : MageDialog, Editor — stub `src/Mage.Desktop/Bookmarks/FormBookmarks.cs`

| Member | Kind | Callers (original files) |
|---|---|---|
| `FormBookmarks(bool isDialog = false)` | constructor | FormMain.cs |
| `public void UpdateEditor()` | member | FormMain.UpdateEditors() (Application.OpenForms loop in the original) |
| `public static void UpdateBookmarkEditor()` | member | Bookmarks/BookmarkManager.cs (now Core: BookmarkManager.BookmarksChanged -> CoreHooks) |
| `public CollectionBox LastCollectionUsed { get; set; }` | member | Bookmarks/BookmarkCopyDialog.cs |
| `public Avalonia.Controls.ListBox listbox_globalCollections` | member | Bookmarks/BookmarkCopyDialog.cs |
| `public Avalonia.Controls.ListBox listbox_projectCollections` | member | Bookmarks/BookmarkCopyDialog.cs |
| `public Avalonia.Controls.TreeViewItem ResultValue` | member | Bookmarks/RecentOffsets.cs (the "Choose Bookmark..." menu -> RecentOffsetsMenu) |

### `RecentOffsetsMenu` — Class, WP-Options

`mage.Bookmarks.RecentOffsetsMenu` — stub `src/Mage.Desktop/Bookmarks/RecentOffsetsMenu.cs`

| Member | Kind | Callers (original files) |
|---|---|---|
| `public static void Show(Avalonia.Controls.Control anchor, Avalonia.Controls.TextBox target)` | member | new – replaces RecentOffsets.Context (FlatTextBox) |

### `FormScriptOutput` — Dialog, WP-Options

`mage.Compiling.FormScriptOutput` : MageDialog — stub `src/Mage.Desktop/Compiling/FormScriptOutput.cs`

| Member | Kind | Callers (original files) |
|---|---|---|
| `FormScriptOutput(string scriptPath, string tempRomPath)` | constructor | FormMain.cs |
| `public string NewOutputPath { get; private set; }` | member | FormMain.cs |

### `FormOption` — Dialog, WP-Options

`mage.Options.FormOption` : MageDialog — stub `src/Mage.Desktop/Options/FormOption.cs`

| Member | Kind | Callers (original files) |
|---|---|---|
| `FormOption(string optionTitle, List<OptionsPage> pages, string pageName = "")` | constructor | FormMain.cs |

### `IClosablePage` — Interface, WP-Options

`mage.Options.IClosablePage` — stub `src/Mage.Desktop/Options/IClosablePage.cs`

| Member | Kind | Callers (original files) |
|---|---|---|
| `void ClosedPage()` | member | Options/FormOption.cs |

### `IReloadablePage` — Interface, WP-Options

`mage.Options.IReloadablePage` — stub `src/Mage.Desktop/Options/IReloadablePage.cs`

| Member | Kind | Callers (original files) |
|---|---|---|
| `void LoadPage()` | member | Options/FormOption.cs |

### `OptionsPage` — Struct, WP-Options

`mage.Options.OptionsPage` — stub `src/Mage.Desktop/Options/OptionsPage.cs`

| Member | Kind | Callers (original files) |
|---|---|---|
| `OptionsPage()` | constructor | Options/PageLists.cs |
| `public string Name` | member | Options/PageLists.cs, Options/FormOption.cs |
| `public Avalonia.Controls.UserControl Page` | member | Options/PageLists.cs, Options/FormOption.cs |
| `public bool RequiresROM` | member | Options/PageLists.cs, Options/FormOption.cs |
| `public bool RequiresProject` | member | Options/FormOption.cs |
| `public Avalonia.Controls.Control CustomStatusStrip` | member | Options/PageLists.cs, Options/FormOption.cs |

### `PageLists` — Class, WP-Options

`mage.Options.PageLists` — stub `src/Mage.Desktop/Options/PageLists.cs`

| Member | Kind | Callers (original files) |
|---|---|---|
| `public static List<OptionsPage> ApplicationOptionPages` | member | FormMain.cs |
| `public static List<OptionsPage> ProjectOptionsPages` | member | FormMain.cs |

### `PageAdvanced` — UserControl, WP-Options

`mage.Options.Pages.PageAdvanced` : UserControl, IReloadablePage — stub `src/Mage.Desktop/Options/PagesApplication/PageAdvanced.cs`

| Member | Kind | Callers (original files) |
|---|---|---|
| `PageAdvanced()` | constructor | Options/PageLists.cs |
| `public void LoadPage()` | member | interface member / used by the owning WP |

### `PageAppearance` — UserControl, WP-Options

`mage.Options.Pages.PageAppearance` : UserControl, IReloadablePage — stub `src/Mage.Desktop/Options/PagesApplication/PageAppearance.cs`

| Member | Kind | Callers (original files) |
|---|---|---|
| `PageAppearance()` | constructor | Options/PageLists.cs |
| `public void LoadPage()` | member | interface member / used by the owning WP |
| `public Avalonia.Controls.Control CustomStrip` | member | Options/PageLists.cs |

### `PageDefaults` — UserControl, WP-Options

`mage.Options.Pages.PageDefaults` : UserControl, IReloadablePage — stub `src/Mage.Desktop/Options/PagesApplication/PageDefaults.cs`

| Member | Kind | Callers (original files) |
|---|---|---|
| `PageDefaults()` | constructor | Options/PageLists.cs |
| `public void LoadPage()` | member | interface member / used by the owning WP |

### `PageMusiclists` — UserControl, WP-Options

`mage.Options.Pages.PageMusiclists` : UserControl, IClosablePage — stub `src/Mage.Desktop/Options/PagesApplication/PageMusiclists.cs`

| Member | Kind | Callers (original files) |
|---|---|---|
| `PageMusiclists()` | constructor | Options/PageLists.cs |
| `public void ClosedPage()` | member | interface member / used by the owning WP |

### `PageRom` — UserControl, WP-Options

`mage.Options.Pages.PageRom` : UserControl, IReloadablePage — stub `src/Mage.Desktop/Options/PagesApplication/PageRom.cs`

| Member | Kind | Callers (original files) |
|---|---|---|
| `PageRom()` | constructor | Options/PageLists.cs |
| `public void LoadPage()` | member | interface member / used by the owning WP |

### `PageRules` — UserControl, WP-Options

`mage.Options.Pages.PageRules` : UserControl, IReloadablePage — stub `src/Mage.Desktop/Options/PagesApplication/PageRules.cs`

| Member | Kind | Callers (original files) |
|---|---|---|
| `PageRules()` | constructor | Options/PageLists.cs |
| `public void LoadPage()` | member | interface member / used by the owning WP |

### `PageSoundpacks` — UserControl, WP-Options

`mage.Options.Pages.PageSoundpacks` : UserControl — stub `src/Mage.Desktop/Options/PagesApplication/PageSoundpacks.cs`

| Member | Kind | Callers (original files) |
|---|---|---|
| `PageSoundpacks()` | constructor | Options/PageLists.cs |

### `PageUpdates` — UserControl, WP-Options

`mage.Options.Pages.PageUpdates` : UserControl, IReloadablePage — stub `src/Mage.Desktop/Options/PagesApplication/PageUpdates.cs`

| Member | Kind | Callers (original files) |
|---|---|---|
| `PageUpdates()` | constructor | Options/PageLists.cs |
| `public void LoadPage()` | member | interface member / used by the owning WP |

### `PageBackups` — UserControl, WP-Options

`mage.Options.Pages.PageBackups` : UserControl — stub `src/Mage.Desktop/Options/PagesProject/PageBackups.cs`

| Member | Kind | Callers (original files) |
|---|---|---|
| `PageBackups()` | constructor | Options/PageLists.cs |

### `PageCompiling` — UserControl, WP-Options

`mage.Options.Pages.PageCompiling` : UserControl — stub `src/Mage.Desktop/Options/PagesProject/PageCompiling.cs`

| Member | Kind | Callers (original files) |
|---|---|---|
| `PageCompiling()` | constructor | Options/PageLists.cs |

### `PageOverview` — UserControl, WP-Options

`mage.Options.Pages.PageOverview` : UserControl — stub `src/Mage.Desktop/Options/PagesProject/PageOverview.cs`

| Member | Kind | Callers (original files) |
|---|---|---|
| `PageOverview()` | constructor | Options/PageLists.cs |

### `PageSprites` — UserControl, WP-Options

`mage.Options.Pages.PageSprites` : UserControl — stub `src/Mage.Desktop/Options/PagesProject/PageSprites.cs`

| Member | Kind | Callers (original files) |
|---|---|---|
| `PageSprites()` | constructor | Options/PageLists.cs |

### `FormTweaks` — Window, WP-Options

`mage.Tweaks.FormTweaks` : Window — stub `src/Mage.Desktop/Tweaks/FormTweaks.cs`

| Member | Kind | Callers (original files) |
|---|---|---|
| `FormTweaks()` | constructor | FormMain.cs |

### `ITweakParameterControl` — Interface, WP-Options

`mage.Tweaks.ParameterControls.ITweakParameterControl` — stub `src/Mage.Desktop/Tweaks/ParameterControls/ITweakParameterControl.cs`

| Member | Kind | Callers (original files) |
|---|---|---|
| `long? Value { get; set; }` | member | interface member / used by the owning WP |

### `TweakParameterSelection` — UserControl, WP-Options

`mage.Tweaks.ParameterControls.TweakParameterSelection` : UserControl, ITweakParameterControl — stub `src/Mage.Desktop/Tweaks/ParameterControls/TweakParameterSelection.cs`

| Member | Kind | Callers (original files) |
|---|---|---|
| `TweakParameterSelection(TweakParameter param)` | constructor | Tweaks/FormTweaks.cs |
| `public long? Value { get; set; }` | member | interface member / used by the owning WP |

### `TweakParameterToggle` — UserControl, WP-Options

`mage.Tweaks.ParameterControls.TweakParameterToggle` : UserControl, ITweakParameterControl — stub `src/Mage.Desktop/Tweaks/ParameterControls/TweakParameterToggle.cs`

| Member | Kind | Callers (original files) |
|---|---|---|
| `TweakParameterToggle(TweakParameter param)` | constructor | Tweaks/FormTweaks.cs |
| `public long? Value { get; set; }` | member | interface member / used by the owning WP |

### `TweakParameterValue` — UserControl, WP-Options

`mage.Tweaks.ParameterControls.TweakParameterValue` : UserControl, ITweakParameterControl — stub `src/Mage.Desktop/Tweaks/ParameterControls/TweakParameterValue.cs`

| Member | Kind | Callers (original files) |
|---|---|---|
| `TweakParameterValue(TweakParameter param)` | constructor | Tweaks/FormTweaks.cs |
| `public long? Value { get; set; }` | member | interface member / used by the owning WP |

### `FormUpdateAvailable` — Dialog, WP-Options

`mage.Updates.FormUpdateAvailable` : MageDialog — stub `src/Mage.Desktop/Updates/FormUpdateAvailable.cs`

| Member | Kind | Callers (original files) |
|---|---|---|
| `FormUpdateAvailable(string version_tag, string version_url, bool hideSkip = false)` | constructor | — |

### `FormAdd` — Window, WP-Tools

`mage.FormAdd` : Window — stub `src/Mage.Desktop/Tools/FormAdd.cs`

| Member | Kind | Callers (original files) |
|---|---|---|
| `FormAdd(FormMain main, int tab)` | constructor | FormMain.cs |

### `FormClearRom` — Dialog, WP-Tools

`mage.FormClearRom` : MageDialog — stub `src/Mage.Desktop/Tools/FormClearRom.cs`

| Member | Kind | Callers (original files) |
|---|---|---|
| `FormClearRom()` | constructor | FormMain.cs |
| `public bool CreateBackup { get; private set; }` | member | FormMain.cs |
| `public RomClearer.Asset Selection { get; private set; }` | member | FormMain.cs |

### `FormImportEnding` — Window, WP-Tools

`mage.FormImportEnding` : Window — stub `src/Mage.Desktop/Tools/FormImportEnding.cs`

| Member | Kind | Callers (original files) |
|---|---|---|
| `FormImportEnding()` | constructor | FormMain.cs |

### `FormImportLZ77BG` — Dialog, WP-Tools

`mage.FormImportLZ77BG` : MageDialog — stub `src/Mage.Desktop/Tools/FormImportLZ77BG.cs`

| Member | Kind | Callers (original files) |
|---|---|---|
| `FormImportLZ77BG(FormMain main)` | constructor | FormMain.cs |

### `FormImportRLEBG` — Dialog, WP-Tools

`mage.FormImportRLEBG` : MageDialog — stub `src/Mage.Desktop/Tools/FormImportRLEBG.cs`

| Member | Kind | Callers (original files) |
|---|---|---|
| `FormImportRLEBG(FormMain main, string file = "")` | constructor | FormMain.cs |

### `FormImportRoom` — Dialog, WP-Tools

`mage.FormImportRoom` : MageDialog — stub `src/Mage.Desktop/Tools/FormImportRoom.cs`

| Member | Kind | Callers (original files) |
|---|---|---|
| `FormImportRoom(FormMain main, string filename)` | constructor | FormMain.cs |

### `FormPatches` — Window, WP-Tools

`mage.FormPatches` : Window — stub `src/Mage.Desktop/Tools/FormPatches.cs`

| Member | Kind | Callers (original files) |
|---|---|---|
| `FormPatches()` | constructor | FormMain.cs |

### `FormPortBG` — Dialog, WP-Tools

`mage.FormPortBG` : MageDialog — stub `src/Mage.Desktop/Tools/FormPortBG.cs`

| Member | Kind | Callers (original files) |
|---|---|---|
| `FormPortBG(FormMain main, int action, string file = "")` | constructor | FormMain.cs |

### `FormTestRoom` — Dialog, WP-Tools

`mage.FormTestRoom` : MageDialog — stub `src/Mage.Desktop/Tools/FormTestRoom.cs`

| Member | Kind | Callers (original files) |
|---|---|---|
| `FormTestRoom(FormMain main, sRamZm save = null)` | constructor | FormMain.cs |

### `FormTestRoomFusion` — Dialog, WP-Tools

`mage.FormTestRoomFusion` : MageDialog — stub `src/Mage.Desktop/Tools/FormTestRoomFusion.cs`

| Member | Kind | Callers (original files) |
|---|---|---|
| `FormTestRoomFusion(FormMain main, sRamMf save = null)` | constructor | FormMain.cs |

### `HelpViewer` — Window, WP-Tools

`mage.Tools.HelpViewer` : Window — stub `src/Mage.Desktop/Tools/HelpViewer.cs`

| Member | Kind | Callers (original files) |
|---|---|---|
| `HelpViewer(string page = null, string fragment = null)` | constructor | FormMain.cs |


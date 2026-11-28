# UI API: how the windows call each other

**Status: the compile-only window stubs this document was written for are gone** – every window of the original is now a real Avalonia window
(`.axaml` + code-behind, ported 1:1 from `mage/`; the final cross-window audit in `tests/Mage.Desktop.Tests/Audit/` drives them through the real `FormMain`).
The document stays as the **reference for the cross-window API**: the public members of every window that other windows (or Core hooks) call, with the original callers.
The signatures below are the *translated* ones that exist in the code; the "File / original" column points to the real file
(`src/Mage.Desktop/<original path>.axaml(.cs)`, original in `mage/`).

**Rules that still apply when you change a window**

1. Keep the public members listed below (same name and parameter types) – other windows call them. New public members are fine; changing or removing listed ones
   needs a note in `docs/PORT-STATUS.md`.
2. Windows the original opened with `ShowDialog()` derive from `mage.UI.MageDialog` (kind *Dialog*) and are shown with `ShowDialogSync(owner)`; the others derive from
   `Avalonia.Controls.Window` and are shown with `Show(owner)` / `WindowManager`. `MageDialog.IsDisposed` / `Abort()` replace `Form.IsDisposed` (`if (!form.IsDisposed) form.ShowDialogSync(this)`).
3. Windows that implemented `mage.Editor` (`UpdateEditor()`) keep doing so – `FormMain.UpdateEditors()` iterates the open windows (`WindowManager.OpenWindows`, which replaces
   `Application.OpenForms`; every window registers itself through the global window-opened event, nothing to do per window). Use `WindowManager.GetOpen<T>()` / `FormMain.FindOpenForm(Type, close)`.
4. No hard-coded colours (theme resources), no `ThemeSwitcher.ChangeTheme` calls (no-ops), offset boxes that had `ValueBox = true` in the original carry `rom:RecentOffsetsMenu.ValueBox="True"`.

Translation conventions (also in the code comments): WinForms `Form` → `Window` / `MageDialog`; `UserControl` → Avalonia `UserControl`;
`System.Drawing.Bitmap/Image` → `mage.Drawing.*`; `Color/Point/Size/Rectangle` stay `System.Drawing`;
`ListBox/TreeNode/ToolStripMenuItem/StatusStrip` → Avalonia `ListBox/TreeViewItem/MenuItem/Control`; `Font` → `FontFamily`; `MouseEventArgs` → `PointerWheelEventArgs` where applicable.
`FormMain.Room` has a public setter like the original.

Owners (who ported them): **WP-Main** (FormMain, RoomView, FormEdit*, FormClipboard, FormShortcuts, FormAbout, Warnings/ErrorListPanel, Tools/RoomViewSettings,
Tools/FormRoomOptions, Dialogs/{FormEditDoorPresets, AreaImageExportDialog, RoomPixelImageExportDialog, BackgroundPropertyDialog, BG3ScrollDialog}),
**WP-Editors-GfxPal**, **WP-Editors-Tiles**, **WP-Editors-Sprites**, **WP-Editors-Samus**, **WP-Editors-Misc**, **WP-Tools**, **WP-Options** (see `docs/PORT-STATUS.md`).

## Overview

| Class | Namespace | Kind | Owner | File / original | Used by (original callers outside the class) |
|---|---|---|---|---|---|
| `FormColorPicker` | `mage.Editors.NewEditors` | Dialog | WP-Editors-GfxPal | `src/Mage.Desktop/Dialogs/FormColorPicker.axaml(.cs)` (orig. `mage/Dialogs/FormColorPicker.cs`) | Dialogs/PaletteTransformationDialog.cs |
| `PaletteDialog` | `mage.Dialogs` | Dialog | WP-Editors-GfxPal | `src/Mage.Desktop/Dialogs/PaletteDialog.axaml(.cs)` (orig. `mage/Dialogs/PaletteDialog.cs`) | Editors/NewEditors/FormTileTableNew.cs |
| `PaletteTransformationDialog` | `mage.Dialogs` | Dialog | WP-Editors-GfxPal | `src/Mage.Desktop/Dialogs/PaletteTransformationDialog.axaml(.cs)` (orig. `mage/Dialogs/PaletteTransformationDialog.cs`) | Editors/NewEditors/FormPaletteNew.cs |
| `TransparencyDialog` | `mage.Dialogs` | Dialog | WP-Editors-GfxPal | `src/Mage.Desktop/Dialogs/TransparencyDialog.axaml(.cs)` (orig. `mage/Dialogs/TransparencyDialog.cs`) | Editors/FormHeader.cs |
| `FormGraphicsNew` | `mage.Editors.NewEditors` | Window | WP-Editors-GfxPal | `src/Mage.Desktop/Editors/NewEditors/FormGraphicsNew.axaml(.cs)` (orig. `mage/Editors/NewEditors/FormGraphicsNew.cs`) | FormMain.cs, Editors/FormTileset.cs, Editors/FormWeapon.cs, Editors/FormAnimation.cs, Editors/FormSprite.cs, Editors/FormText.cs, Editors/NewEditors/FormTileTableNew.cs, Editors/NewEditors/FormMinimapNew.cs |
| `FormPaletteNew` | `mage.Editors.NewEditors` | Window | WP-Editors-GfxPal | `src/Mage.Desktop/Editors/NewEditors/FormPaletteNew.axaml(.cs)` (orig. `mage/Editors/NewEditors/FormPaletteNew.cs`) | FormMain.cs, Editors/FormTileset.cs, Editors/FormSamus.cs, Editors/FormWeapon.cs, Editors/FormAnimation.cs, Editors/FormOam.cs, Editors/FormSprite.cs, Editors/FormText.cs, Editors/NewEditors/FormGraphicsNew.cs |
| `FormMinimapDialog` | `mage.Tools` | Dialog | WP-Editors-Misc | `src/Mage.Desktop/Dialogs/FormMinimapDialog.axaml(.cs)` (orig. `mage/Dialogs/FormMinimapDialog.cs`) | Editors/FormHeader.cs |
| `FormConnection` | `mage` | Window | WP-Editors-Misc | `src/Mage.Desktop/Editors/FormConnection.axaml(.cs)` (orig. `mage/Editors/FormConnection.cs`) | FormEditDoor.cs, FormMain.cs |
| `FormCredits` | `mage` | Window | WP-Editors-Misc | `src/Mage.Desktop/Editors/FormCredits.axaml(.cs)` (orig. `mage/Editors/FormCredits.cs`) | FormMain.cs |
| `FormDemo` | `mage` | Window | WP-Editors-Misc | `src/Mage.Desktop/Editors/FormDemo.axaml(.cs)` (orig. `mage/Editors/FormDemo.cs`) | FormMain.cs |
| `FormHeader` | `mage` | Window | WP-Editors-Misc | `src/Mage.Desktop/Editors/FormHeader.axaml(.cs)` (orig. `mage/Editors/FormHeader.cs`) | FormMain.cs |
| `FormPhysics` | `mage` | Window | WP-Editors-Misc | `src/Mage.Desktop/Editors/FormPhysics.axaml(.cs)` (orig. `mage/Editors/FormPhysics.cs`) | FormMain.cs |
| `FormText` | `mage` | Window | WP-Editors-Misc | `src/Mage.Desktop/Editors/FormText.axaml(.cs)` (orig. `mage/Editors/FormText.cs`) | FormMain.cs |
| `FormMinimapNew` | `mage.Editors.NewEditors` | Window | WP-Editors-Misc | `src/Mage.Desktop/Editors/NewEditors/FormMinimapNew.axaml(.cs)` (orig. `mage/Editors/NewEditors/FormMinimapNew.cs`) | FormMain.cs |
| `FormAnimation` | `mage` | Window | WP-Editors-Samus | `src/Mage.Desktop/Editors/FormAnimation.axaml(.cs)` (orig. `mage/Editors/FormAnimation.cs`) | FormMain.cs, Tools/FormAdd.cs, Editors/FormTileset.cs |
| `FormSamus` | `mage` | Window | WP-Editors-Samus | `src/Mage.Desktop/Editors/FormSamus.axaml(.cs)` (orig. `mage/Editors/FormSamus.cs`) | FormMain.cs |
| `FormWeapon` | `mage` | Window | WP-Editors-Samus | `src/Mage.Desktop/Editors/FormWeapon.axaml(.cs)` (orig. `mage/Editors/FormWeapon.cs`) | FormMain.cs |
| `FormOam` | `mage` | Window | WP-Editors-Sprites | `src/Mage.Desktop/Editors/FormOam.axaml(.cs)` (orig. `mage/Editors/FormOam.cs`) | FormMain.cs, Editors/FormSamus.Designer.cs |
| `FormSprite` | `mage` | Window | WP-Editors-Sprites | `src/Mage.Desktop/Editors/FormSprite.axaml(.cs)` (orig. `mage/Editors/FormSprite.cs`) | FormMain.cs, FormEditEnemy.cs, Editors/FormSpriteset.cs |
| `FormSpriteset` | `mage` | Window | WP-Editors-Sprites | `src/Mage.Desktop/Editors/FormSpriteset.axaml(.cs)` (orig. `mage/Editors/FormSpriteset.cs`) | FormMain.cs, Tools/FormAdd.cs |
| `TileTableTooltip` | `mage.Controls` | Class | WP-Editors-Tiles | `src/Mage.Desktop/Controls/TileTableTooltip.cs` (orig. `mage/Controls/TileTableTooltip.cs`) | Editors/NewEditors/FormTileTableNew.cs |
| `TilesetDialog` | `mage.Dialogs` | Dialog | WP-Editors-Tiles | `src/Mage.Desktop/Dialogs/TilesetDialog.axaml(.cs)` (orig. `mage/Dialogs/TilesetDialog.cs`) | Editors/FormHeader.cs |
| `FormTileset` | `mage` | Window | WP-Editors-Tiles | `src/Mage.Desktop/Editors/FormTileset.axaml(.cs)` (orig. `mage/Editors/FormTileset.cs`) | FormMain.cs, Tools/FormAdd.cs |
| `FormTileTableNew` | `mage.Editors` | Window | WP-Editors-Tiles | `src/Mage.Desktop/Editors/NewEditors/FormTileTableNew.axaml(.cs)` (orig. `mage/Editors/NewEditors/FormTileTableNew.cs`) | FormMain.cs, Editors/FormTileset.cs |
| `FormExportTileset` | `mage` | Dialog | WP-Editors-Tiles | `src/Mage.Desktop/Tools/FormExportTileset.axaml(.cs)` (orig. `mage/Tools/FormExportTileset.cs`) | FormMain.cs |
| `FormImportTileset` | `mage` | Dialog | WP-Editors-Tiles | `src/Mage.Desktop/Tools/FormImportTileset.axaml(.cs)` (orig. `mage/Tools/FormImportTileset.cs`) | FormMain.cs |
| `FormTileBuilder` | `mage` | Window | WP-Editors-Tiles | `src/Mage.Desktop/Tools/FormTileBuilder.axaml(.cs)` (orig. `mage/Tools/FormTileBuilder.cs`) | FormMain.cs |
| `AreaImageExportDialog` | `mage.Dialogs` | Dialog | WP-Main | `src/Mage.Desktop/Dialogs/AreaImageExportDialog.axaml(.cs)` (orig. `mage/Dialogs/AreaImageExportDialog.cs`) | FormMain.cs |
| `BG3ScrollDialog` | `mage.Dialogs` | Dialog | WP-Main | `src/Mage.Desktop/Dialogs/BG3ScrollDialog.axaml(.cs)` (orig. `mage/Dialogs/BG3ScrollDialog.cs`) | Editors/FormHeader.cs |
| `BackgroundPropertyDialog` | `mage.Tools` | Dialog | WP-Main | `src/Mage.Desktop/Dialogs/BackgroundPropertyDialog.axaml(.cs)` (orig. `mage/Dialogs/BackgroundPropertyDialog.cs`) | Editors/FormHeader.cs |
| `FormEditDoorPresets` | `mage` | Dialog | WP-Main | `src/Mage.Desktop/Dialogs/FormEditDoorPresets.axaml(.cs)` (orig. `mage/Dialogs/FormEditDoorPresets.cs`) | FormEditDoor.cs |
| `RoomPixelImageExportDialog` | `mage.Dialogs` | Dialog | WP-Main | `src/Mage.Desktop/Dialogs/RoomPixelImageExportDialog.axaml(.cs)` (orig. `mage/Dialogs/RoomPixelImageExportDialog.cs`) | FormMain.cs, Dialogs/AreaImageExportDialog.cs |
| `FormAbout` | `mage` | Window | WP-Main | `src/Mage.Desktop/FormAbout.axaml(.cs)` (orig. `mage/FormAbout.cs`) | FormMain.cs |
| `FormClipboard` | `mage` | Window | WP-Main | `src/Mage.Desktop/FormClipboard.axaml(.cs)` (orig. `mage/FormClipboard.cs`) | FormMain.cs |
| `FormEditDoor` | `mage` | Window | WP-Main | `src/Mage.Desktop/FormEditDoor.axaml(.cs)` (orig. `mage/FormEditDoor.cs`) | FormMain.cs |
| `FormEditEnemy` | `mage` | Window | WP-Main | `src/Mage.Desktop/FormEditEnemy.axaml(.cs)` (orig. `mage/FormEditEnemy.cs`) | FormMain.cs |
| `FormEditScroll` | `mage` | Window | WP-Main | `src/Mage.Desktop/FormEditScroll.axaml(.cs)` (orig. `mage/FormEditScroll.cs`) | FormMain.cs |
| `FormMain` | `mage` | Window | WP-Main | `src/Mage.Desktop/FormMain.axaml(.cs)` (orig. `mage/FormMain.cs`) | FormEditScroll.cs, Program.cs, FormShortcuts.cs, FormEditDoor.cs, RoomView.cs, FormEditEnemy.cs, Dialogs/AreaImageExportDialog.cs, Tools/HelpViewer.cs, Tools/FormTestRoomFusion.cs, Tools/FormTileBuilder.cs, Tools/RoomViewSettings.cs, Tools/FormRoomOptions.cs, Tools/FormImportRoom.cs, Tools/FormAdd.cs, Tools/FormPortBG.cs, Tools/FormImportRLEBG.cs, Tools/FormTestRoom.cs, Tools/FormImportLZ77BG.cs, Tools/FormExportTileset.cs, Tools/FormImportTileset.cs, Editors/FormTileset.cs, Editors/FormSamus.cs, Editors/FormWeapon.cs, Editors/FormAnimation.cs, Editors/FormConnection.cs, Editors/FormOam.cs, Editors/FormSprite.cs, Editors/FormText.cs, Editors/FormSpriteset.cs, Editors/FormHeader.cs, Options/PagesApplication/PageAppearance.cs, Options/PagesApplication/PageRom.cs, Options/PagesApplication/PageDefaults.cs, Options/PagesApplication/PageRules.cs, Options/PagesProject/PageOverview.cs, Options/PagesProject/PageCompiling.cs, Editors/NewEditors/FormPaletteNew.cs, Editors/NewEditors/FormTileTableNew.cs, Editors/NewEditors/FormGraphicsNew.cs, Editors/NewEditors/FormMinimapNew.cs, Utility/BackupService.cs, Actions/RoomEditor/EditBlocks.cs, Utility/Test.cs, Utility/Draw.cs, Program.cs (now Core hooks: IRoomViewOptions/IRoomTestHost, AppState.RoomRuleValidator, BackupService.BackupRequested, AppState.VibecodedFeaturesChanged) |
| `FormShortcuts` | `mage` | Window | WP-Main | `src/Mage.Desktop/FormShortcuts.axaml(.cs)` (orig. `mage/FormShortcuts.cs`) | FormMain.cs |
| `RoomView` | `mage` | UserControl | WP-Main | `src/Mage.Desktop/RoomView.cs` (orig. `mage/RoomView.cs`) | FormMain.Designer.cs, FormMain.cs |
| `FormRoomOptions` | `mage` | Dialog | WP-Main | `src/Mage.Desktop/Tools/FormRoomOptions.axaml(.cs)` (orig. `mage/Tools/FormRoomOptions.cs`) | FormMain.cs |
| `RoomViewSettings` | `mage.Tools` | Dialog | WP-Main | `src/Mage.Desktop/Tools/RoomViewSettings.axaml(.cs)` (orig. `mage/Tools/RoomViewSettings.cs`) | nothing in the original except the window opening itself (constructor kept for completeness) |
| `ErrorListPanel` | `mage.Warnings` | UserControl | WP-Main | `src/Mage.Desktop/Warnings/ErrorListPanel.axaml(.cs)` (orig. `mage/Warnings/ErrorListPanel.cs`) | FormMain.Designer.cs, FormMain.cs |
| `BookmarkCopyDialog` | `mage.Bookmarks` | Dialog | WP-Options | `src/Mage.Desktop/Bookmarks/BookmarkCopyDialog.axaml(.cs)` (orig. `mage/Bookmarks/BookmarkCopyDialog.cs`) | Bookmarks/FormBookmarks.cs |
| `FormBookmarks` | `mage.Bookmarks` | Dialog | WP-Options | `src/Mage.Desktop/Bookmarks/FormBookmarks.axaml(.cs)` (orig. `mage/Bookmarks/FormBookmarks.cs`) | FormMain.cs, Bookmarks/BookmarkCopyDialog.cs, Bookmarks/BookmarkManager.cs (now Core: BookmarkManager.BookmarksChanged -> mage.UI.CoreHooks -> UpdateBookmarkEditor) |
| `RecentOffsetsMenu` | `mage.Bookmarks` | Class | WP-Options | `src/Mage.Desktop/Bookmarks/RecentOffsetsMenu.cs` (UI half of `mage/Bookmarks/RecentOffsets.cs`) | `FlatTextBox` (`ValueBox = true`) in the original; now the attached property `RecentOffsetsMenu.ValueBox` on the offset boxes of the editors |
| `FormScriptOutput` | `mage.Compiling` | Dialog | WP-Options | `src/Mage.Desktop/Compiling/FormScriptOutput.axaml(.cs)` (orig. `mage/Compiling/FormScriptOutput.cs`) | FormMain.cs, Utility/Test.cs + FormMain.cs (now Core: ScriptOutputHook -> mage.UI.CoreHooks) |
| `FormOption` | `mage.Options` | Dialog | WP-Options | `src/Mage.Desktop/Options/FormOption.axaml(.cs)` (orig. `mage/Options/FormOption.cs`) | FormMain.cs, Utility/Test.cs (now Core: Test.ShowEmulatorPreferences -> mage.UI.CoreHooks) |
| `IClosablePage` | `mage.Options` | Interface | WP-Options | `src/Mage.Desktop/Options/IClosablePage.cs` (orig. `mage/Options/IClosablePage.cs`) | Options/FormOption.cs, Options/PagesApplication/PageMusiclists.cs |
| `IReloadablePage` | `mage.Options` | Interface | WP-Options | `src/Mage.Desktop/Options/IReloadablePage.cs` (orig. `mage/Options/IReloadablePage.cs`) | Options/FormOption.cs, Options/PagesApplication/PageAdvanced.cs, Options/PagesApplication/PageUpdates.cs, Options/PagesApplication/PageAppearance.cs, Options/PagesApplication/PageRom.cs, Options/PagesApplication/PageDefaults.cs, Options/PagesApplication/PageRules.cs, Options/PagesProject/PageOverview.cs, Options/PagesProject/PageCompiling.cs, Options/PagesProject/PageSprites.cs, Options/PagesProject/PageBackups.cs |
| `OptionsPage` | `mage.Options` | Struct | WP-Options | `src/Mage.Desktop/Options/OptionsPage.cs` (orig. `mage/Options/OptionsPage.cs`) | Options/PageLists.cs, Options/FormOption.cs |
| `PageLists` | `mage.Options` | Class | WP-Options | `src/Mage.Desktop/Options/PageLists.cs` (orig. `mage/Options/PageLists.cs`) | FormMain.cs |
| `PageAdvanced` | `mage.Options.Pages` | UserControl | WP-Options | `src/Mage.Desktop/Options/PagesApplication/PageAdvanced.axaml(.cs)` (orig. `mage/Options/PagesApplication/PageAdvanced.cs`) | Options/PageLists.cs |
| `PageAppearance` | `mage.Options.Pages` | UserControl | WP-Options | `src/Mage.Desktop/Options/PagesApplication/PageAppearance.axaml(.cs)` (orig. `mage/Options/PagesApplication/PageAppearance.cs`) | Options/PageLists.cs |
| `PageDefaults` | `mage.Options.Pages` | UserControl | WP-Options | `src/Mage.Desktop/Options/PagesApplication/PageDefaults.axaml(.cs)` (orig. `mage/Options/PagesApplication/PageDefaults.cs`) | Options/PageLists.cs |
| `PageMusiclists` | `mage.Options.Pages` | UserControl | WP-Options | `src/Mage.Desktop/Options/PagesApplication/PageMusiclists.axaml(.cs)` (orig. `mage/Options/PagesApplication/PageMusiclists.cs`) | Options/PageLists.cs |
| `PageRom` | `mage.Options.Pages` | UserControl | WP-Options | `src/Mage.Desktop/Options/PagesApplication/PageRom.axaml(.cs)` (orig. `mage/Options/PagesApplication/PageRom.cs`) | Options/PageLists.cs |
| `PageRules` | `mage.Options.Pages` | UserControl | WP-Options | `src/Mage.Desktop/Options/PagesApplication/PageRules.axaml(.cs)` (orig. `mage/Options/PagesApplication/PageRules.cs`) | Options/PageLists.cs |
| `PageSoundpacks` | `mage.Options.Pages` | UserControl | WP-Options | `src/Mage.Desktop/Options/PagesApplication/PageSoundpacks.axaml(.cs)` (orig. `mage/Options/PagesApplication/PageSoundpacks.cs`) | Options/PageLists.cs |
| `PageUpdates` | `mage.Options.Pages` | UserControl | WP-Options | `src/Mage.Desktop/Options/PagesApplication/PageUpdates.axaml(.cs)` (orig. `mage/Options/PagesApplication/PageUpdates.cs`) | Options/PageLists.cs |
| `PageBackups` | `mage.Options.Pages` | UserControl | WP-Options | `src/Mage.Desktop/Options/PagesProject/PageBackups.axaml(.cs)` (orig. `mage/Options/PagesProject/PageBackups.cs`) | Options/PageLists.cs |
| `PageCompiling` | `mage.Options.Pages` | UserControl | WP-Options | `src/Mage.Desktop/Options/PagesProject/PageCompiling.axaml(.cs)` (orig. `mage/Options/PagesProject/PageCompiling.cs`) | Options/PageLists.cs |
| `PageOverview` | `mage.Options.Pages` | UserControl | WP-Options | `src/Mage.Desktop/Options/PagesProject/PageOverview.axaml(.cs)` (orig. `mage/Options/PagesProject/PageOverview.cs`) | Options/PageLists.cs |
| `PageSprites` | `mage.Options.Pages` | UserControl | WP-Options | `src/Mage.Desktop/Options/PagesProject/PageSprites.axaml(.cs)` (orig. `mage/Options/PagesProject/PageSprites.cs`) | Options/PageLists.cs |
| `FormTweaks` | `mage.Tweaks` | Window | WP-Options | `src/Mage.Desktop/Tweaks/FormTweaks.axaml(.cs)` (orig. `mage/Tweaks/FormTweaks.cs`) | FormMain.cs |
| `ITweakParameterControl` | `mage.Tweaks.ParameterControls` | Interface | WP-Options | `src/Mage.Desktop/Tweaks/ParameterControls/ITweakParameterControl.cs` (orig. `mage/Tweaks/ParameterControls/ITweakParameterControl.cs`) | nothing in the original except the window opening itself (constructor kept for completeness) |
| `TweakParameterSelection` | `mage.Tweaks.ParameterControls` | UserControl | WP-Options | `src/Mage.Desktop/Tweaks/ParameterControls/TweakParameterSelection.axaml(.cs)` (orig. `mage/Tweaks/ParameterControls/TweakParameterSelection.cs`) | Tweaks/FormTweaks.cs |
| `TweakParameterToggle` | `mage.Tweaks.ParameterControls` | UserControl | WP-Options | `src/Mage.Desktop/Tweaks/ParameterControls/TweakParameterToggle.axaml(.cs)` (orig. `mage/Tweaks/ParameterControls/TweakParameterToggle.cs`) | Tweaks/FormTweaks.cs |
| `TweakParameterValue` | `mage.Tweaks.ParameterControls` | UserControl | WP-Options | `src/Mage.Desktop/Tweaks/ParameterControls/TweakParameterValue.axaml(.cs)` (orig. `mage/Tweaks/ParameterControls/TweakParameterValue.cs`) | Tweaks/FormTweaks.cs |
| `FormUpdateAvailable` | `mage.Updates` | Dialog | WP-Options | `src/Mage.Desktop/Updates/FormUpdateAvailable.axaml(.cs)` (orig. `mage/Updates/FormUpdateAvailable.cs`) | Updates/UpdateChecker.cs (now Core: UpdateChecker.UpdateAvailable event -> mage.UI.CoreHooks) |
| `FormAdd` | `mage` | Window | WP-Tools | `src/Mage.Desktop/Tools/FormAdd.axaml(.cs)` (orig. `mage/Tools/FormAdd.cs`) | FormMain.cs, Tools/FormClearRom.Designer.cs |
| `FormClearRom` | `mage` | Dialog | WP-Tools | `src/Mage.Desktop/Tools/FormClearRom.axaml(.cs)` (orig. `mage/Tools/FormClearRom.cs`) | FormMain.cs |
| `FormImportEnding` | `mage` | Window | WP-Tools | `src/Mage.Desktop/Tools/FormImportEnding.axaml(.cs)` (orig. `mage/Tools/FormImportEnding.cs`) | FormMain.cs |
| `FormImportLZ77BG` | `mage` | Dialog | WP-Tools | `src/Mage.Desktop/Tools/FormImportLZ77BG.axaml(.cs)` (orig. `mage/Tools/FormImportLZ77BG.cs`) | FormMain.cs |
| `FormImportRLEBG` | `mage` | Dialog | WP-Tools | `src/Mage.Desktop/Tools/FormImportRLEBG.axaml(.cs)` (orig. `mage/Tools/FormImportRLEBG.cs`) | FormMain.cs |
| `FormImportRoom` | `mage` | Dialog | WP-Tools | `src/Mage.Desktop/Tools/FormImportRoom.axaml(.cs)` (orig. `mage/Tools/FormImportRoom.cs`) | FormMain.cs |
| `FormPatches` | `mage` | Window | WP-Tools | `src/Mage.Desktop/Tools/FormPatches.axaml(.cs)` (orig. `mage/Tools/FormPatches.cs`) | FormMain.cs |
| `FormPortBG` | `mage` | Dialog | WP-Tools | `src/Mage.Desktop/Tools/FormPortBG.axaml(.cs)` (orig. `mage/Tools/FormPortBG.cs`) | FormMain.cs |
| `FormTestRoom` | `mage` | Dialog | WP-Tools | `src/Mage.Desktop/Tools/FormTestRoom.axaml(.cs)` (orig. `mage/Tools/FormTestRoom.cs`) | FormMain.cs |
| `FormTestRoomFusion` | `mage` | Dialog | WP-Tools | `src/Mage.Desktop/Tools/FormTestRoomFusion.axaml(.cs)` (orig. `mage/Tools/FormTestRoomFusion.cs`) | FormMain.cs |
| `HelpViewer` | `mage.Tools` | Window | WP-Tools | `src/Mage.Desktop/Tools/HelpViewer.axaml(.cs)` (orig. `mage/Tools/HelpViewer.cs`) | FormMain.cs |

Classes the brief did not assign (assigned by WP-Integration): `Controls/TileTableTooltip` → WP-Editors-Tiles (only used by FormTileTableNew),
`PictureBoxInterpolation` (declared in `Tools/FormTestRoom.cs`) → WP-Tools, `Tweaks/ParameterControls/*` and `ITweakParameterControl` → WP-Options (used by FormTweaks),
`Options/PageLists`, `OptionsPage`, `IClosablePage`, `IReloadablePage` → WP-Options, `Bookmarks/RecentOffsetsMenu` (**new**, the UI half of `RecentOffsets`) → WP-Options,
`Tools/RoomViewSettings`, `Tools/FormRoomOptions` → WP-Main (as listed in the brief).

Not ported on purpose: legacy editors `Editors/{FormGraphics,FormPalette,FormTileTable,FormMinimap}` (only the *New* editors are ported – callers use the New ones, `LegacyEditors` branches are dropped),
`GfxView`, `TileView`, `Controls/{TileDisplay,Records}` (→ `mage.Controls.PixelCanvas`), `Theming/CustomControls/*` and the WinForms theming renderers (→ Avalonia controls / `ThemeManager`),
`Controls/*` colour controls (already ported by UIFoundation). `mage.Theming.ThemeSwitcher` is a facade (see below).

## Facades and glue that are not window ports (real code in `src/Mage.Desktop`)

| API | Notes |
|---|---|
| `mage.Program` (`Program.cs`) | `Version`, `ShortVersion`, `Config`, `ExperimentalFeaturesEnabled`, `LegacyEditors`, `VibecodedFeatures`, `Services`, `CommandLineArgs`; forwards to `mage.AppState` |
| `mage.Theming.ThemeSwitcher` | `Themes`, `StandardTheme(Name)`, `StandardDarkTheme(Name)`, `ProjectThemeName`, `ProjectTheme`, `ThemeChanged`, `Serialize/Deserialize`, `LoadFromSettings/SaveToSettings`, no-op `ChangeTheme(Control[, Window])`, `InjectPaintOverrides(Control)` |
| `mage.Theming.ThemeManager.Apply(ColorTheme)` | maps a Core `ColorTheme` to `ThemeColors` |
| `mage.UI.StatusAdapter.Create(TextBlock, params Control[])` | Core `Status` ↔ label + apply button(s) |
| `mage.UI.CoreHooks.Install()` | wires BackupService / UpdateChecker / ScriptOutputHook / Test.ShowEmulatorPreferences / AppState events / BookmarkManager.BookmarksChanged |
| `mage.UI.AppStartup` | application wide start-up (settings → Config, themes, `Hex.ToHex`, Hex control defaults, sound paths ...). **`FormMain.InitializeSettings` of WP-Main only has to do the window-bound part** (menu check states, zoom, Bg3Color, test-room SRAM settings, global bookmarks) |
| `mage.UI.MageDialog.IsDisposed`, `Abort()` | WinForms `Form.IsDisposed` replacement |
| `HeadlessTestHelper.WithRom(...)` (tests) | opens the test ROM copy with the Core APIs |

## Members per class

Signatures are the translated ones; "callers" are the files of the original code that use the member. Constructors are always listed.

### `FormColorPicker` — Dialog, WP-Editors-GfxPal

`mage.Editors.NewEditors.FormColorPicker` : MageDialog — `src/Mage.Desktop/Dialogs/FormColorPicker.axaml(.cs)`

| Member | Kind | Callers (original files) |
|---|---|---|
| `FormColorPicker(ushort initialArgb)` | constructor | Dialogs/PaletteTransformationDialog.cs |
| `public ushort SelectedArgb { get; private set; }` | member | Dialogs/PaletteTransformationDialog.cs |

### `PaletteDialog` — Dialog, WP-Editors-GfxPal

`mage.Dialogs.PaletteDialog` : MageDialog — `src/Mage.Desktop/Dialogs/PaletteDialog.axaml(.cs)`

| Member | Kind | Callers (original files) |
|---|---|---|
| `PaletteDialog(Palette palette, int len)` | constructor | Editors/NewEditors/FormTileTableNew.cs |
| `public int SelectedIndex` | member | Editors/NewEditors/FormTileTableNew.cs |

### `PaletteTransformationDialog` — Dialog, WP-Editors-GfxPal

`mage.Dialogs.PaletteTransformationDialog` : MageDialog — `src/Mage.Desktop/Dialogs/PaletteTransformationDialog.axaml(.cs)`

| Member | Kind | Callers (original files) |
|---|---|---|
| `PaletteTransformationDialog(ushort[,] selectedColors, Color targetTint)` | constructor | Editors/NewEditors/FormPaletteNew.cs |
| `public string ActionText` | member | Editors/NewEditors/FormPaletteNew.cs |
| `public ushort[,] TransformedColors { get; private set; }` | member | Editors/NewEditors/FormPaletteNew.cs |
| `public event Action<ushort[,], bool> PreviewChanged { add { } remove { } }` | member | Editors/NewEditors/FormPaletteNew.cs |

### `TransparencyDialog` — Dialog, WP-Editors-GfxPal

`mage.Dialogs.TransparencyDialog` : MageDialog — `src/Mage.Desktop/Dialogs/TransparencyDialog.axaml(.cs)`

| Member | Kind | Callers (original files) |
|---|---|---|
| `TransparencyDialog(byte initialValue)` | constructor | Editors/FormHeader.cs |
| `public byte Value` | member | Editors/FormHeader.cs |

### `FormGraphicsNew` — Window, WP-Editors-GfxPal

`mage.Editors.NewEditors.FormGraphicsNew` : Window — `src/Mage.Desktop/Editors/NewEditors/FormGraphicsNew.axaml(.cs)`

| Member | Kind | Callers (original files) |
|---|---|---|
| `FormGraphicsNew(FormMain main, int gfxOffset, int width, int height, int palOffset)` | constructor | FormMain.cs |
| `public static void OpenGraphicsEditor(int gfxOffset, int width, int height, int palOffset)` | member | Editors/FormTileset.cs, Editors/FormWeapon.cs, Editors/FormAnimation.cs, Editors/FormSprite.cs, Editors/FormText.cs, Editors/NewEditors/FormTileTableNew.cs, Editors/NewEditors/FormMinimapNew.cs |

### `FormPaletteNew` — Window, WP-Editors-GfxPal

`mage.Editors.NewEditors.FormPaletteNew` : Window — `src/Mage.Desktop/Editors/NewEditors/FormPaletteNew.axaml(.cs)`

| Member | Kind | Callers (original files) |
|---|---|---|
| `FormPaletteNew(bool tileset, byte value)` | constructor | FormMain.cs |
| `FormPaletteNew(int offset, int rows)` | constructor | FormMain.cs |
| `public static void OpenPaletteEditor(bool tileset, byte value)` | member | Editors/FormTileset.cs, Editors/FormSprite.cs, Editors/FormSamus.cs, Editors/FormWeapon.cs, Editors/FormAnimation.cs, Editors/FormOam.cs, Editors/FormText.cs, Editors/NewEditors/FormGraphicsNew.cs |
| `public static void OpenPaletteEditor(int offset, int rows)` | member | Editors/FormTileset.cs, Editors/FormSprite.cs, Editors/FormSamus.cs, Editors/FormWeapon.cs, Editors/FormAnimation.cs, Editors/FormOam.cs, Editors/FormText.cs, Editors/NewEditors/FormGraphicsNew.cs |

### `FormMinimapDialog` — Dialog, WP-Editors-Misc

`mage.Tools.FormMinimapDialog` : MageDialog — `src/Mage.Desktop/Dialogs/FormMinimapDialog.axaml(.cs)`

| Member | Kind | Callers (original files) |
|---|---|---|
| `FormMinimapDialog(byte areaID, Size roomSize)` | constructor | Editors/FormHeader.cs |
| `public Point SelectedPoint { get; private set; }` | member | Editors/FormHeader.cs |

### `FormConnection` — Window, WP-Editors-Misc

`mage.FormConnection` : Window — `src/Mage.Desktop/Editors/FormConnection.axaml(.cs)`

| Member | Kind | Callers (original files) |
|---|---|---|
| `FormConnection(FormMain main, int tab)` | constructor | FormEditDoor.cs, FormMain.cs |

### `FormCredits` — Window, WP-Editors-Misc

`mage.FormCredits` : Window — `src/Mage.Desktop/Editors/FormCredits.axaml(.cs)`

| Member | Kind | Callers (original files) |
|---|---|---|
| `FormCredits()` | constructor | FormMain.cs |

### `FormDemo` — Window, WP-Editors-Misc

`mage.FormDemo` : Window — `src/Mage.Desktop/Editors/FormDemo.axaml(.cs)`

| Member | Kind | Callers (original files) |
|---|---|---|
| `FormDemo()` | constructor | FormMain.cs |

### `FormHeader` — Window, WP-Editors-Misc

`mage.FormHeader` : Window — `src/Mage.Desktop/Editors/FormHeader.axaml(.cs)`

| Member | Kind | Callers (original files) |
|---|---|---|
| `FormHeader(FormMain main)` | constructor | FormMain.cs |

### `FormPhysics` — Window, WP-Editors-Misc

`mage.FormPhysics` : Window — `src/Mage.Desktop/Editors/FormPhysics.axaml(.cs)`

| Member | Kind | Callers (original files) |
|---|---|---|
| `FormPhysics()` | constructor | FormMain.cs |

### `FormText` — Window, WP-Editors-Misc

`mage.FormText` : Window, Editor — `src/Mage.Desktop/Editors/FormText.axaml(.cs)`

| Member | Kind | Callers (original files) |
|---|---|---|
| `FormText(FormMain main)` | constructor | FormMain.cs |
| `public void UpdateEditor()` | member | FormMain.UpdateEditors() (Application.OpenForms loop in the original) |

### `FormMinimapNew` — Window, WP-Editors-Misc

`mage.Editors.NewEditors.FormMinimapNew` : Window, Editor — `src/Mage.Desktop/Editors/NewEditors/FormMinimapNew.axaml(.cs)`

| Member | Kind | Callers (original files) |
|---|---|---|
| `FormMinimapNew(FormMain main)` | constructor | FormMain.cs |
| `public void UpdateEditor()` | member | FormMain.UpdateEditors() (Application.OpenForms loop in the original) |

### `FormAnimation` — Window, WP-Editors-Samus

`mage.FormAnimation` : Window, Editor — `src/Mage.Desktop/Editors/FormAnimation.axaml(.cs)`

| Member | Kind | Callers (original files) |
|---|---|---|
| `FormAnimation(FormMain main, int window = 0, int number = 0)` | constructor | FormMain.cs, Tools/FormAdd.cs, Editors/FormTileset.cs |
| `public void UpdateEditor()` | member | FormMain.UpdateEditors() (Application.OpenForms loop in the original) |

### `FormSamus` — Window, WP-Editors-Samus

`mage.FormSamus` : Window — `src/Mage.Desktop/Editors/FormSamus.axaml(.cs)`

| Member | Kind | Callers (original files) |
|---|---|---|
| `FormSamus(FormMain main)` | constructor | FormMain.cs |

### `FormWeapon` — Window, WP-Editors-Samus

`mage.FormWeapon` : Window — `src/Mage.Desktop/Editors/FormWeapon.axaml(.cs)`

| Member | Kind | Callers (original files) |
|---|---|---|
| `FormWeapon(FormMain main)` | constructor | FormMain.cs |

### `FormOam` — Window, WP-Editors-Sprites

`mage.FormOam` : Window — `src/Mage.Desktop/Editors/FormOam.axaml(.cs)`

| Member | Kind | Callers (original files) |
|---|---|---|
| `FormOam(FormMain main, int? gfxOffset, int? palOffset, int? oamOffset, bool compressed = true)` | constructor | FormMain.cs |

### `FormSprite` — Window, WP-Editors-Sprites

`mage.FormSprite` : Window, Editor — `src/Mage.Desktop/Editors/FormSprite.axaml(.cs)`

| Member | Kind | Callers (original files) |
|---|---|---|
| `FormSprite(FormMain main, byte spriteID)` | constructor | FormMain.cs, FormEditEnemy.cs, Editors/FormSpriteset.cs |
| `public void UpdateEditor()` | member | FormMain.UpdateEditors() (Application.OpenForms loop in the original) |

### `FormSpriteset` — Window, WP-Editors-Sprites

`mage.FormSpriteset` : Window, Editor — `src/Mage.Desktop/Editors/FormSpriteset.axaml(.cs)`

| Member | Kind | Callers (original files) |
|---|---|---|
| `FormSpriteset(FormMain main, byte spritesetNum)` | constructor | FormMain.cs, Tools/FormAdd.cs |
| `public void UpdateEditor()` | member | FormMain.UpdateEditors() (Application.OpenForms loop in the original) |

### `TileTableTooltip` — Class, WP-Editors-Tiles

`mage.Controls.TileTableTooltip` — `src/Mage.Desktop/Controls/TileTableTooltip.cs`

| Member | Kind | Callers (original files) |
|---|---|---|
| `TileTableTooltip()` | constructor | Editors/NewEditors/FormTileTableNew.cs |
| `public Point PositionOnImage` | member | Editors/NewEditors/FormTileTableNew.cs |
| `public int Shift` | member | Editors/NewEditors/FormTileTableNew.cs |
| `public mage.Drawing.Image TileGFX { get; set; }` | member | Editors/NewEditors/FormTileTableNew.cs |
| `public ushort TileVal` | member | Editors/NewEditors/FormTileTableNew.cs |

### `TilesetDialog` — Dialog, WP-Editors-Tiles

`mage.Dialogs.TilesetDialog` : MageDialog — `src/Mage.Desktop/Dialogs/TilesetDialog.axaml(.cs)`

| Member | Kind | Callers (original files) |
|---|---|---|
| `TilesetDialog()` | constructor | Editors/FormHeader.cs |
| `public byte SelectedTileset { get; private set; }` | member | Editors/FormHeader.cs |

### `FormTileset` — Window, WP-Editors-Tiles

`mage.FormTileset` : Window — `src/Mage.Desktop/Editors/FormTileset.axaml(.cs)`

| Member | Kind | Callers (original files) |
|---|---|---|
| `FormTileset(FormMain main, byte tsNum)` | constructor | FormMain.cs, Tools/FormAdd.cs |

### `FormTileTableNew` — Window, WP-Editors-Tiles

`mage.Editors.FormTileTableNew` : Window, Editor — `src/Mage.Desktop/Editors/NewEditors/FormTileTableNew.axaml(.cs)`

| Member | Kind | Callers (original files) |
|---|---|---|
| `FormTileTableNew()` | constructor | Editors/FormTileset.cs, FormMain.cs |
| `FormTileTableNew(Room room)` | constructor | Editors/FormTileset.cs, FormMain.cs |
| `FormTileTableNew(int tileset)` | constructor | Editors/FormTileset.cs, FormMain.cs |
| `public void UpdateEditor()` | member | FormMain.UpdateEditors() (Application.OpenForms loop in the original) |

### `FormExportTileset` — Dialog, WP-Editors-Tiles

`mage.FormExportTileset` : MageDialog — `src/Mage.Desktop/Tools/FormExportTileset.axaml(.cs)`

| Member | Kind | Callers (original files) |
|---|---|---|
| `FormExportTileset(FormMain main)` | constructor | FormMain.cs |

### `FormImportTileset` — Dialog, WP-Editors-Tiles

`mage.FormImportTileset` : MageDialog — `src/Mage.Desktop/Tools/FormImportTileset.axaml(.cs)`

| Member | Kind | Callers (original files) |
|---|---|---|
| `FormImportTileset(FormMain main, string filename)` | constructor | FormMain.cs |

### `FormTileBuilder` — Window, WP-Editors-Tiles

`mage.FormTileBuilder` : Window — `src/Mage.Desktop/Tools/FormTileBuilder.axaml(.cs)`

| Member | Kind | Callers (original files) |
|---|---|---|
| `FormTileBuilder(FormMain main, int number = 0)` | constructor | FormMain.cs |

### `AreaImageExportDialog` — Dialog, WP-Main

`mage.Dialogs.AreaImageExportDialog` : MageDialog — `src/Mage.Desktop/Dialogs/AreaImageExportDialog.axaml(.cs)`

| Member | Kind | Callers (original files) |
|---|---|---|
| `AreaImageExportDialog(FormMain main, byte[] roomsPerArea, int area, bool pixelMode = false)` | constructor | FormMain.cs |

### `BG3ScrollDialog` — Dialog, WP-Main

`mage.Dialogs.BG3ScrollDialog` : MageDialog — `src/Mage.Desktop/Dialogs/BG3ScrollDialog.axaml(.cs)`

| Member | Kind | Callers (original files) |
|---|---|---|
| `BG3ScrollDialog()` | constructor | Editors/FormHeader.cs |
| `public byte Value` | member | Editors/FormHeader.cs |

### `BackgroundPropertyDialog` — Dialog, WP-Main

`mage.Tools.BackgroundPropertyDialog` : MageDialog — `src/Mage.Desktop/Dialogs/BackgroundPropertyDialog.axaml(.cs)`

| Member | Kind | Callers (original files) |
|---|---|---|
| `BackgroundPropertyDialog()` | constructor | Editors/FormHeader.cs |
| `public byte Value` | member | Editors/FormHeader.cs |

### `FormEditDoorPresets` — Dialog, WP-Main

`mage.FormEditDoorPresets` : MageDialog — `src/Mage.Desktop/Dialogs/FormEditDoorPresets.axaml(.cs)`

| Member | Kind | Callers (original files) |
|---|---|---|
| `FormEditDoorPresets(bool isX)` | constructor | FormEditDoor.cs |
| `public byte Result { get; private set; }` | member | FormEditDoor.cs |

### `RoomPixelImageExportDialog` — Dialog, WP-Main

`mage.Dialogs.RoomPixelImageExportDialog` : MageDialog — `src/Mage.Desktop/Dialogs/RoomPixelImageExportDialog.axaml(.cs)`

| Member | Kind | Callers (original files) |
|---|---|---|
| `RoomPixelImageExportDialog()` | constructor | FormMain.cs, Dialogs/AreaImageExportDialog.cs |
| `public PixelImageColors Colors` | member | FormMain.cs, Dialogs/AreaImageExportDialog.cs |

### `FormAbout` — Window, WP-Main

`mage.FormAbout` : Window — `src/Mage.Desktop/FormAbout.axaml(.cs)`

| Member | Kind | Callers (original files) |
|---|---|---|
| `FormAbout()` | constructor | FormMain.cs |

### `FormClipboard` — Window, WP-Main

`mage.FormClipboard` : Window — `src/Mage.Desktop/FormClipboard.axaml(.cs)`

| Member | Kind | Callers (original files) |
|---|---|---|
| `FormClipboard()` | constructor | FormMain.cs |
| `public void Clear()` | member | FormMain.cs |
| `public void UpdateImage(mage.Drawing.Bitmap src, Rectangle selection)` | member | FormMain.cs |

### `FormEditDoor` — Window, WP-Main

`mage.FormEditDoor` : Window — `src/Mage.Desktop/FormEditDoor.axaml(.cs)`

| Member | Kind | Callers (original files) |
|---|---|---|
| `FormEditDoor(FormMain main, int doorNum)` | constructor | FormMain.cs |

### `FormEditEnemy` — Window, WP-Main

`mage.FormEditEnemy` : Window — `src/Mage.Desktop/FormEditEnemy.axaml(.cs)`

| Member | Kind | Callers (original files) |
|---|---|---|
| `FormEditEnemy(FormMain main, int enemyNum)` | constructor | FormMain.cs |

### `FormEditScroll` — Window, WP-Main

`mage.FormEditScroll` : Window — `src/Mage.Desktop/FormEditScroll.axaml(.cs)`

| Member | Kind | Callers (original files) |
|---|---|---|
| `FormEditScroll(FormMain main, int scrollNum)` | constructor | FormMain.cs |

### `FormMain` — Window, WP-Main

`mage.FormMain` : Window, Editor, IRoomTestHost — `src/Mage.Desktop/FormMain.axaml(.cs)`

| Member | Kind | Callers (original files) |
|---|---|---|
| `FormMain()  (in FormMain.axaml.cs)` | constructor | Program.cs / App |
| `public static FormMain Instance { get; private set; }` | member | Program.cs, Options/PagesApplication/PageAppearance.cs, Options/PagesApplication/PageRom.cs, Options/PagesApplication/PageDefaults.cs, Options/PagesApplication/PageRules.cs, Options/PagesProject/PageOverview.cs, Options/PagesProject/PageCompiling.cs, Editors/NewEditors/FormPaletteNew.cs, Editors/NewEditors/FormGraphicsNew.cs |
| `public Room Room { get; set; }` | member | FormEditScroll.cs, FormEditDoor.cs, FormEditEnemy.cs, Tools/RoomViewSettings.cs, Tools/FormRoomOptions.cs, Tools/FormImportRoom.cs, Tools/FormAdd.cs, Tools/FormPortBG.cs, Tools/FormImportRLEBG.cs, Tools/FormImportLZ77BG.cs, Tools/FormExportTileset.cs, Tools/FormImportTileset.cs, Editors/FormTileset.cs, Editors/FormHeader.cs, Options/PagesApplication/PageAppearance.cs, Editors/NewEditors/FormMinimapNew.cs |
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

`mage.FormShortcuts` : Window — `src/Mage.Desktop/FormShortcuts.axaml(.cs)`

| Member | Kind | Callers (original files) |
|---|---|---|
| `FormShortcuts(FormMain main)` | constructor | FormMain.cs |

### `RoomView` — UserControl, WP-Main

`mage.RoomView` : UserControl — `src/Mage.Desktop/RoomView.cs`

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

`mage.FormRoomOptions` : MageDialog — `src/Mage.Desktop/Tools/FormRoomOptions.axaml(.cs)`

| Member | Kind | Callers (original files) |
|---|---|---|
| `FormRoomOptions(FormMain main)` | constructor | FormMain.cs |

### `RoomViewSettings` — Dialog, WP-Main

`mage.Tools.RoomViewSettings` : MageDialog — `src/Mage.Desktop/Tools/RoomViewSettings.axaml(.cs)`

| Member | Kind | Callers (original files) |
|---|---|---|
| `RoomViewSettings(FormMain main)` | constructor | — |

### `ErrorListPanel` — UserControl, WP-Main

`mage.Warnings.ErrorListPanel` : UserControl — `src/Mage.Desktop/Warnings/ErrorListPanel.axaml(.cs)`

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

`mage.Bookmarks.BookmarkCopyDialog` : MageDialog — `src/Mage.Desktop/Bookmarks/BookmarkCopyDialog.axaml(.cs)`

| Member | Kind | Callers (original files) |
|---|---|---|
| `BookmarkCopyDialog(BookmarkItem sourceItem, FormBookmarks parent)` | constructor | Bookmarks/FormBookmarks.cs |
| `public BookmarkCopyDialogResult CopyDialogResult` | member | Bookmarks/FormBookmarks.cs |

### `FormBookmarks` — Dialog, WP-Options

`mage.Bookmarks.FormBookmarks` : MageDialog, Editor — `src/Mage.Desktop/Bookmarks/FormBookmarks.axaml(.cs)`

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

`mage.Bookmarks.RecentOffsetsMenu` — `src/Mage.Desktop/Bookmarks/RecentOffsetsMenu.cs`

| Member | Kind | Callers (original files) |
|---|---|---|
| `public static void Show(Avalonia.Controls.Control anchor, Avalonia.Controls.TextBox target)` | member | new – replaces RecentOffsets.Context (FlatTextBox) |

### `FormScriptOutput` — Dialog, WP-Options

`mage.Compiling.FormScriptOutput` : MageDialog — `src/Mage.Desktop/Compiling/FormScriptOutput.axaml(.cs)`

| Member | Kind | Callers (original files) |
|---|---|---|
| `FormScriptOutput(string scriptPath, string tempRomPath)` | constructor | FormMain.cs |
| `public string NewOutputPath { get; private set; }` | member | FormMain.cs |

### `FormOption` — Dialog, WP-Options

`mage.Options.FormOption` : MageDialog — `src/Mage.Desktop/Options/FormOption.axaml(.cs)`

| Member | Kind | Callers (original files) |
|---|---|---|
| `FormOption(string optionTitle, List<OptionsPage> pages, string pageName = "")` | constructor | FormMain.cs |

### `IClosablePage` — Interface, WP-Options

`mage.Options.IClosablePage` — `src/Mage.Desktop/Options/IClosablePage.cs`

| Member | Kind | Callers (original files) |
|---|---|---|
| `void ClosedPage()` | member | Options/FormOption.cs |

### `IReloadablePage` — Interface, WP-Options

`mage.Options.IReloadablePage` — `src/Mage.Desktop/Options/IReloadablePage.cs`

| Member | Kind | Callers (original files) |
|---|---|---|
| `void LoadPage()` | member | Options/FormOption.cs |

### `OptionsPage` — Struct, WP-Options

`mage.Options.OptionsPage` — `src/Mage.Desktop/Options/OptionsPage.cs`

| Member | Kind | Callers (original files) |
|---|---|---|
| `OptionsPage()` | constructor | Options/PageLists.cs |
| `public string Name` | member | Options/PageLists.cs, Options/FormOption.cs |
| `public Avalonia.Controls.UserControl Page` | member | Options/PageLists.cs, Options/FormOption.cs |
| `public bool RequiresROM` | member | Options/PageLists.cs, Options/FormOption.cs |
| `public bool RequiresProject` | member | Options/FormOption.cs |
| `public Avalonia.Controls.Control CustomStatusStrip` | member | Options/PageLists.cs, Options/FormOption.cs |

### `PageLists` — Class, WP-Options

`mage.Options.PageLists` — `src/Mage.Desktop/Options/PageLists.cs`

| Member | Kind | Callers (original files) |
|---|---|---|
| `public static List<OptionsPage> ApplicationOptionPages` | member | FormMain.cs |
| `public static List<OptionsPage> ProjectOptionsPages` | member | FormMain.cs |

### `PageAdvanced` — UserControl, WP-Options

`mage.Options.Pages.PageAdvanced` : UserControl, IReloadablePage — `src/Mage.Desktop/Options/PagesApplication/PageAdvanced.axaml(.cs)`

| Member | Kind | Callers (original files) |
|---|---|---|
| `PageAdvanced()` | constructor | Options/PageLists.cs |
| `public void LoadPage()` | member | interface member / used by the owning WP |

### `PageAppearance` — UserControl, WP-Options

`mage.Options.Pages.PageAppearance` : UserControl, IReloadablePage — `src/Mage.Desktop/Options/PagesApplication/PageAppearance.axaml(.cs)`

| Member | Kind | Callers (original files) |
|---|---|---|
| `PageAppearance()` | constructor | Options/PageLists.cs |
| `public void LoadPage()` | member | interface member / used by the owning WP |
| `public Avalonia.Controls.Control CustomStrip` | member | Options/PageLists.cs |

### `PageDefaults` — UserControl, WP-Options

`mage.Options.Pages.PageDefaults` : UserControl, IReloadablePage — `src/Mage.Desktop/Options/PagesApplication/PageDefaults.axaml(.cs)`

| Member | Kind | Callers (original files) |
|---|---|---|
| `PageDefaults()` | constructor | Options/PageLists.cs |
| `public void LoadPage()` | member | interface member / used by the owning WP |

### `PageMusiclists` — UserControl, WP-Options

`mage.Options.Pages.PageMusiclists` : UserControl, IClosablePage — `src/Mage.Desktop/Options/PagesApplication/PageMusiclists.axaml(.cs)`

| Member | Kind | Callers (original files) |
|---|---|---|
| `PageMusiclists()` | constructor | Options/PageLists.cs |
| `public void ClosedPage()` | member | interface member / used by the owning WP |

### `PageRom` — UserControl, WP-Options

`mage.Options.Pages.PageRom` : UserControl, IReloadablePage — `src/Mage.Desktop/Options/PagesApplication/PageRom.axaml(.cs)`

| Member | Kind | Callers (original files) |
|---|---|---|
| `PageRom()` | constructor | Options/PageLists.cs |
| `public void LoadPage()` | member | interface member / used by the owning WP |

### `PageRules` — UserControl, WP-Options

`mage.Options.Pages.PageRules` : UserControl, IReloadablePage — `src/Mage.Desktop/Options/PagesApplication/PageRules.axaml(.cs)`

| Member | Kind | Callers (original files) |
|---|---|---|
| `PageRules()` | constructor | Options/PageLists.cs |
| `public void LoadPage()` | member | interface member / used by the owning WP |

### `PageSoundpacks` — UserControl, WP-Options

`mage.Options.Pages.PageSoundpacks` : UserControl — `src/Mage.Desktop/Options/PagesApplication/PageSoundpacks.axaml(.cs)`

| Member | Kind | Callers (original files) |
|---|---|---|
| `PageSoundpacks()` | constructor | Options/PageLists.cs |

### `PageUpdates` — UserControl, WP-Options

`mage.Options.Pages.PageUpdates` : UserControl, IReloadablePage — `src/Mage.Desktop/Options/PagesApplication/PageUpdates.axaml(.cs)`

| Member | Kind | Callers (original files) |
|---|---|---|
| `PageUpdates()` | constructor | Options/PageLists.cs |
| `public void LoadPage()` | member | interface member / used by the owning WP |

### `PageBackups` — UserControl, WP-Options

`mage.Options.Pages.PageBackups` : UserControl — `src/Mage.Desktop/Options/PagesProject/PageBackups.axaml(.cs)`

| Member | Kind | Callers (original files) |
|---|---|---|
| `PageBackups()` | constructor | Options/PageLists.cs |

### `PageCompiling` — UserControl, WP-Options

`mage.Options.Pages.PageCompiling` : UserControl — `src/Mage.Desktop/Options/PagesProject/PageCompiling.axaml(.cs)`

| Member | Kind | Callers (original files) |
|---|---|---|
| `PageCompiling()` | constructor | Options/PageLists.cs |

### `PageOverview` — UserControl, WP-Options

`mage.Options.Pages.PageOverview` : UserControl — `src/Mage.Desktop/Options/PagesProject/PageOverview.axaml(.cs)`

| Member | Kind | Callers (original files) |
|---|---|---|
| `PageOverview()` | constructor | Options/PageLists.cs |

### `PageSprites` — UserControl, WP-Options

`mage.Options.Pages.PageSprites` : UserControl — `src/Mage.Desktop/Options/PagesProject/PageSprites.axaml(.cs)`

| Member | Kind | Callers (original files) |
|---|---|---|
| `PageSprites()` | constructor | Options/PageLists.cs |

### `FormTweaks` — Window, WP-Options

`mage.Tweaks.FormTweaks` : Window — `src/Mage.Desktop/Tweaks/FormTweaks.axaml(.cs)`

| Member | Kind | Callers (original files) |
|---|---|---|
| `FormTweaks()` | constructor | FormMain.cs |

### `ITweakParameterControl` — Interface, WP-Options

`mage.Tweaks.ParameterControls.ITweakParameterControl` — `src/Mage.Desktop/Tweaks/ParameterControls/ITweakParameterControl.cs`

| Member | Kind | Callers (original files) |
|---|---|---|
| `long? Value { get; set; }` | member | interface member / used by the owning WP |

### `TweakParameterSelection` — UserControl, WP-Options

`mage.Tweaks.ParameterControls.TweakParameterSelection` : UserControl, ITweakParameterControl — `src/Mage.Desktop/Tweaks/ParameterControls/TweakParameterSelection.axaml(.cs)`

| Member | Kind | Callers (original files) |
|---|---|---|
| `TweakParameterSelection(TweakParameter param)` | constructor | Tweaks/FormTweaks.cs |
| `public long? Value { get; set; }` | member | interface member / used by the owning WP |

### `TweakParameterToggle` — UserControl, WP-Options

`mage.Tweaks.ParameterControls.TweakParameterToggle` : UserControl, ITweakParameterControl — `src/Mage.Desktop/Tweaks/ParameterControls/TweakParameterToggle.axaml(.cs)`

| Member | Kind | Callers (original files) |
|---|---|---|
| `TweakParameterToggle(TweakParameter param)` | constructor | Tweaks/FormTweaks.cs |
| `public long? Value { get; set; }` | member | interface member / used by the owning WP |

### `TweakParameterValue` — UserControl, WP-Options

`mage.Tweaks.ParameterControls.TweakParameterValue` : UserControl, ITweakParameterControl — `src/Mage.Desktop/Tweaks/ParameterControls/TweakParameterValue.axaml(.cs)`

| Member | Kind | Callers (original files) |
|---|---|---|
| `TweakParameterValue(TweakParameter param)` | constructor | Tweaks/FormTweaks.cs |
| `public long? Value { get; set; }` | member | interface member / used by the owning WP |

### `FormUpdateAvailable` — Dialog, WP-Options

`mage.Updates.FormUpdateAvailable` : MageDialog — `src/Mage.Desktop/Updates/FormUpdateAvailable.axaml(.cs)`

| Member | Kind | Callers (original files) |
|---|---|---|
| `FormUpdateAvailable(string version_tag, string version_url, bool hideSkip = false)` | constructor | — |

### `FormAdd` — Window, WP-Tools

`mage.FormAdd` : Window — `src/Mage.Desktop/Tools/FormAdd.axaml(.cs)`

| Member | Kind | Callers (original files) |
|---|---|---|
| `FormAdd(FormMain main, int tab)` | constructor | FormMain.cs |

### `FormClearRom` — Dialog, WP-Tools

`mage.FormClearRom` : MageDialog — `src/Mage.Desktop/Tools/FormClearRom.axaml(.cs)`

| Member | Kind | Callers (original files) |
|---|---|---|
| `FormClearRom()` | constructor | FormMain.cs |
| `public bool CreateBackup { get; private set; }` | member | FormMain.cs |
| `public RomClearer.Asset Selection { get; private set; }` | member | FormMain.cs |

### `FormImportEnding` — Window, WP-Tools

`mage.FormImportEnding` : Window — `src/Mage.Desktop/Tools/FormImportEnding.axaml(.cs)`

| Member | Kind | Callers (original files) |
|---|---|---|
| `FormImportEnding()` | constructor | FormMain.cs |

### `FormImportLZ77BG` — Dialog, WP-Tools

`mage.FormImportLZ77BG` : MageDialog — `src/Mage.Desktop/Tools/FormImportLZ77BG.axaml(.cs)`

| Member | Kind | Callers (original files) |
|---|---|---|
| `FormImportLZ77BG(FormMain main)` | constructor | FormMain.cs |

### `FormImportRLEBG` — Dialog, WP-Tools

`mage.FormImportRLEBG` : MageDialog — `src/Mage.Desktop/Tools/FormImportRLEBG.axaml(.cs)`

| Member | Kind | Callers (original files) |
|---|---|---|
| `FormImportRLEBG(FormMain main, string file = "")` | constructor | FormMain.cs |

### `FormImportRoom` — Dialog, WP-Tools

`mage.FormImportRoom` : MageDialog — `src/Mage.Desktop/Tools/FormImportRoom.axaml(.cs)`

| Member | Kind | Callers (original files) |
|---|---|---|
| `FormImportRoom(FormMain main, string filename)` | constructor | FormMain.cs |

### `FormPatches` — Window, WP-Tools

`mage.FormPatches` : Window — `src/Mage.Desktop/Tools/FormPatches.axaml(.cs)`

| Member | Kind | Callers (original files) |
|---|---|---|
| `FormPatches()` | constructor | FormMain.cs |

### `FormPortBG` — Dialog, WP-Tools

`mage.FormPortBG` : MageDialog — `src/Mage.Desktop/Tools/FormPortBG.axaml(.cs)`

| Member | Kind | Callers (original files) |
|---|---|---|
| `FormPortBG(FormMain main, int action, string file = "")` | constructor | FormMain.cs |

### `FormTestRoom` — Dialog, WP-Tools

`mage.FormTestRoom` : MageDialog — `src/Mage.Desktop/Tools/FormTestRoom.axaml(.cs)`

| Member | Kind | Callers (original files) |
|---|---|---|
| `FormTestRoom(FormMain main, sRamZm save = null)` | constructor | FormMain.cs |

### `FormTestRoomFusion` — Dialog, WP-Tools

`mage.FormTestRoomFusion` : MageDialog — `src/Mage.Desktop/Tools/FormTestRoomFusion.axaml(.cs)`

| Member | Kind | Callers (original files) |
|---|---|---|
| `FormTestRoomFusion(FormMain main, sRamMf save = null)` | constructor | FormMain.cs |

### `HelpViewer` — Window, WP-Tools

`mage.Tools.HelpViewer` : Window — `src/Mage.Desktop/Tools/HelpViewer.axaml(.cs)`

| Member | Kind | Callers (original files) |
|---|---|---|
| `HelpViewer(string page = null, string fragment = null)` | constructor | FormMain.cs |


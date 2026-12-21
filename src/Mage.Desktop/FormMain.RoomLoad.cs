using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using mage.Actions;
using mage.Actions.RoomEditor;
using mage.Data;
using mage.Platform;
using mage.UI;
using mage.Utility;
using mage.Warnings;
using Microsoft.Extensions.DependencyInjection;
using System;
using System.Drawing;
using Avalonia.Media.Imaging;
using DialogResult = mage.Platform.DialogResult;
using MessageBox = mage.Platform.MessageBox;
using Rectangle = System.Drawing.Rectangle;
using Point = System.Drawing.Point;

namespace mage;

// loading rooms, view/edit options, undo/redo
public partial class FormMain
{
    #region loading room methods

    public void ReloadRoom(bool reset)
    {
        LoadRoom(room.AreaID, room.RoomID, reset);
    }

    public void LoadAddedRoom(int a)
    {
        int r = Version.RoomsPerArea[a] - 1;
        if (comboBox_area.SelectedIndex == a)
        {
            string s = Hex.ToString(r);
            comboBox_room.Items.Add(s);
        }

        JumpToRoom(a, r);
    }

    public void JumpToRoom(int a, int r)
    {
        skipEvents = true;
        comboBox_area.SelectedIndex = a;
        comboBox_room.SelectedIndex = r;
        LoadRoom(a, r, true);
    }

    public void LoadRoom(int a, int r, bool reset)
    {
        skipEvents = true;

        try
        {
            if (room != null) { room.SaveObjects(); }
            room = new Room(a, r);
        }
        catch (CorruptDataException ex)
        {
            string fix;
            switch (ex.DataType)
            {
                case Corrupt.BG0:
                case Corrupt.BG1:
                case Corrupt.BG2:
                    fix = "Would you like to try disabling this background?";
                    break;
                default:
                    fix = "Would you like to try replacing it with blank data?";
                    break;
            }
            var result = MessageBox.Show("Room could not be loaded. " + ex.Message
                + "\n\n" + fix, "Error", MessageBoxButtons.YesNo, MessageBoxIcon.Error);
            if (result == DialogResult.Yes)
            {
                ex.TryHandle(a, r);
                LoadRoom(a, r, true);
            }

            skipEvents = false;
            return;
        }

        if (!groupBox_room.Enabled) { InitializePart2(); }

        if (reset)
        {
            SetStampMode(false);
            SetViewOptions();
            ResetValues();
            RoomRuleValidationSettingsChanged();
        }
        else
        {
            UpdateViewOptions();

            tileView.Image = room.vram.Image;
            tileView.Refresh();
            roomView.Room = room;
            UpdateBGs();
            RefreshStampPanel();
        }

        skipEvents = false;
    }

    private void ResetTileView()
    {
        tileCursorVisible = false;
        tileSelectionVisible = false;
        tileView.CursorRect = Rectangle.Empty;
        tileView.SelectionRect = Rectangle.Empty;
    }

    private void ResetValues()
    {
        // tile and map view
        pivot = new Point(-1, -1);
        selection = new Rectangle(-1, -1, 1, 1);

        ResetTileView();
        tileView.Image = room.vram.Image;
        tileView.Refresh();

        roomCursor = new Point(-1, -1);
        roomView.Reset();
        roomView.Room = room;

        ResetTileTip(false);
        ResetRoomTip(false);

        selEnemy = -1;
        selDoor = -1;
        selScroll = -1;

        if (clipboard != null) { clipboard.Clear(); }
        UpdateBGs();

        undoRedo = room.undoRedo;
        UpdateUndoRedo();

        enemySet = 0;

        statusLabel_coor.Text = "(0, 0)";
        statusLabel_sel.Text = "0 x 0";
        statusLabel_clip.Text = "";

        UpdateLayerMoveControls();
    }

    private void SetViewOptions()
    {
        bool[] exists = room.backgrounds.GetExists();

        // BG viewing
        menuItem_viewBG0.Enabled = checkBox_viewBG0.Enabled = exists[0];
        menuItem_editBG0.Enabled = checkBox_editBG0.Enabled = room.BG0.IsRLE;
        menuItem_viewBG1.Enabled = menuItem_editBG1.Enabled =
            checkBox_viewBG1.Enabled = checkBox_editBG1.Enabled = exists[1];
        menuItem_viewBG2.Enabled = menuItem_editBG2.Enabled =
            checkBox_viewBG2.Enabled = checkBox_editBG2.Enabled = exists[2];
        menuItem_viewBG3.Enabled = checkBox_viewBG3.Enabled = exists[3];

        menuItem_viewBG0.Checked = checkBox_viewBG0.Checked = exists[0] && menuItem_defaultBG0.IsChecked;
        menuItem_viewBG1.Checked = checkBox_viewBG1.Checked = exists[1] && menuItem_defaultBG1.IsChecked;
        menuItem_viewBG2.Checked = checkBox_viewBG2.Checked = exists[2] && menuItem_defaultBG2.IsChecked;
        menuItem_viewBG3.Checked = checkBox_viewBG3.Checked = exists[3] && menuItem_defaultBG3.IsChecked;
        menuItem_viewClipCollision.Checked = menuItem_defaultClipCollision.IsChecked;
        menuItem_viewClipBreakable.Checked = menuItem_defaultClipBreakable.IsChecked;
        menuItem_viewClipValues.Checked = menuItem_defaultClipValues.IsChecked;

        menuItem_exportBG0image.IsEnabled = room.BG0.IsLZ77;

        // BG editing
        menuItem_editBG0.Checked = checkBox_editBG0.Checked = false;
        menuItem_editBG1.Checked = checkBox_editBG1.Checked = false;
        menuItem_editBG2.Checked = checkBox_editBG2.Checked = false;
        menuItem_editCLP.Checked = checkBox_editCLP.Checked = false;

        // sprites
        menuItem_outlineSprites.Enabled = menuItem_viewSprites.Enabled =
            toolStrip_outlineSprites.Enabled = toolStrip_viewSprites.Enabled = room.enemyList.Count > 0;
        menuItem_viewSprites.Checked = toolStrip_viewSprites.Checked = toolStrip_viewSprites.Enabled && menuItem_defaultSprites.IsChecked;
        menuItem_outlineSprites.Checked = toolStrip_outlineSprites.Checked = toolStrip_outlineSprites.Enabled && menuItem_defaultSpriteOutlines.IsChecked;

        // doors
        menuItem_outlineDoors.Enabled = toolStrip_outlineDoors.Enabled = room.doorList.Count > 0;
        menuItem_outlineDoors.Checked = toolStrip_outlineDoors.Checked = toolStrip_outlineDoors.Enabled && menuItem_defaultDoors.IsChecked;

        // scrolls
        menuItem_outlineScrolls.Enabled = toolStrip_outlineScrolls.Enabled = room.scrollList.Count > 0;
        menuItem_outlineScrolls.Checked = toolStrip_outlineScrolls.Checked = toolStrip_outlineScrolls.Enabled && menuItem_defaultScrolls.IsChecked;

        // screens
        menuItem_outlineScreens.Checked = menuItem_defaultScreens.IsChecked;

        // enemy sets
        SetSpritesetOptions();

        UpdateLayerMoveControls();
    }

    private void UpdateViewOptions()
    {
        bool[] exists = room.backgrounds.GetExists();

        // BG viewing
        menuItem_viewBG0.Enabled = checkBox_viewBG0.Enabled = exists[0];
        menuItem_editBG0.Enabled = checkBox_editBG0.Enabled = room.BG0.IsRLE;
        menuItem_viewBG1.Enabled = menuItem_editBG1.Enabled =
            checkBox_viewBG1.Enabled = checkBox_editBG1.Enabled = exists[1];
        menuItem_viewBG2.Enabled = menuItem_editBG2.Enabled =
            checkBox_viewBG2.Enabled = checkBox_editBG2.Enabled = exists[2];
        menuItem_viewBG3.Enabled = checkBox_viewBG3.Enabled = exists[3];

        menuItem_viewBG0.Checked = checkBox_viewBG0.Checked &= exists[0];
        menuItem_viewBG1.Checked = checkBox_viewBG1.Checked &= exists[1];
        menuItem_viewBG2.Checked = checkBox_viewBG2.Checked &= exists[2];
        menuItem_viewBG3.Checked = checkBox_viewBG3.Checked &= exists[3];

        menuItem_exportBG0image.IsEnabled = room.BG0.IsLZ77;

        // sprites
        menuItem_outlineSprites.Enabled = menuItem_viewSprites.Enabled =
            toolStrip_outlineSprites.Enabled = toolStrip_viewSprites.Enabled = room.enemyList.Count > 0;
        menuItem_viewSprites.Checked = toolStrip_viewSprites.Checked &= toolStrip_viewSprites.Enabled;
        menuItem_outlineSprites.Checked = toolStrip_outlineSprites.Checked &= toolStrip_outlineSprites.Enabled;

        // doors
        menuItem_outlineDoors.Enabled = toolStrip_outlineDoors.Enabled = room.doorList.Count > 0;
        menuItem_outlineDoors.Checked = toolStrip_outlineDoors.Checked &= toolStrip_outlineDoors.Enabled;

        // scrolls
        menuItem_outlineScrolls.Enabled = toolStrip_outlineScrolls.Enabled = room.scrollList.Count > 0;
        menuItem_outlineScrolls.Checked = toolStrip_outlineScrolls.Checked &= toolStrip_outlineScrolls.Enabled;

        // enemy sets
        int index = comboBox_spriteset.SelectedIndex;
        comboBox_spriteset.Items.Clear();
        comboBox_spriteset.Items.Add("Default");
        if (room.header.spriteset1event > 0) { comboBox_spriteset.Items.Add("First"); }
        if (room.header.spriteset2event > 0) { comboBox_spriteset.Items.Add("Second"); }

        if (index >= 0 && index < comboBox_spriteset.Items.Count)
        {
            comboBox_spriteset.SelectedIndex = index;
            enemySet = index;
        }
        else
        {
            comboBox_spriteset.SelectedIndex = 0;
            enemySet = 0;
        }

        UpdateLayerMoveControls();
    }

    public void SetSpritesetOptions()
    {
        comboBox_spriteset.Items.Clear();
        comboBox_spriteset.Items.Add("Default");
        if (room.header.spriteset1event > 0) { comboBox_spriteset.Items.Add("First"); }
        if (room.header.spriteset2event > 0) { comboBox_spriteset.Items.Add("Second"); }
        comboBox_spriteset.SelectedIndex = 0;
    }

    private void comboBox_area_SelectedIndexChanged(object sender, SelectionChangedEventArgs e)
    {
        // update number of rooms in area
        int area = comboBox_area.SelectedIndex;
        if (area < 0 || roomsPerArea == null) return;
        if (room != null && area == room.AreaID) { return; }

        int numOfRooms = roomsPerArea[area];
        int currNum = comboBox_room.Items.Count;
        bool prevSkip = skipEvents;
        skipEvents = true;   // PORT-NOTE: Avalonia resets the selection when items are removed; the original relied on WinForms not raising events here
        if (numOfRooms > currNum)
        {
            for (int i = currNum; i < numOfRooms; i++)
            {
                comboBox_room.Items.Add(Hex.ToString(i));
            }
        }
        else if (numOfRooms < currNum)
        {
            for (int i = currNum - 1; i >= numOfRooms; i--)
            {
                comboBox_room.Items.RemoveAt(i);
            }
        }
        skipEvents = prevSkip;

        Sound.PlaySound("area.wav");

        if (skipEvents) { return; }
        if (comboBox_room.SelectedIndex == 0) { LoadRoom(area, 0, true); }
        else { comboBox_room.SelectedIndex = 0; }
    }

    private void comboBox_room_SelectedIndexChanged(object sender, SelectionChangedEventArgs e)
    {
        if (comboBox_room.SelectedIndex < 0) return;
        Sound.PlaySound("door.wav");
        if (skipEvents) { return; }
        int newRoom = comboBox_room.SelectedIndex;
        if (room != null && newRoom == room.RoomID && comboBox_area.SelectedIndex == room.AreaID) { return; }
        LoadRoom(comboBox_area.SelectedIndex, newRoom, true);
    }

    public void RoomRuleValidationSettingsChanged()
    {
        // no room loaded (e.g. settings changed before opening a ROM);
        // the validator is set up when a room is loaded
        if (room == null) { return; }

        errorList.IsVisible = Program.Config.WarningsEnabled;

        if (!Program.Config.WarningsEnabled)
        {
            roomRuleValidator = null;
            AppState.RoomRuleValidator = null;
            roomView.OnErrorsChanged(null);
        }
        else ResetRoomRuleValidator();

        roomView.Invalidate();
    }

    public void ResetRoomRuleValidator()
    {
        roomRuleValidator = ActivatorUtilities.CreateInstance<RuleValidator>(Program.Services, room);
        AppState.RoomRuleValidator = roomRuleValidator;
        roomRuleValidator.ErrorsChanged += roomView.OnErrorsChanged;
        roomRuleValidator.ValidateRoom();
        errorList.SetSource(roomRuleValidator);
        roomView.HighlightedWarning = null;
    }
    #endregion


    #region view/edit options

    public void ToggleEditMode()
    {
        SetDoorMode(false);
        SetStampMode(false);

        // update UI
        bool val = toolStrip_editBGs.Checked;
        menuItem_editObjects.Checked = val;
        toolStrip_editObjects.Checked = val;

        val = !val;
        groupBox_editBG.Enabled = val;
        menuItem_editBGs.Checked = val;
        toolStrip_editBGs.Checked = val;

        if (toolStrip_editBGs.Checked) Sound.PlaySound("bgmode.wav");
        else Sound.PlaySound("objmode.wav");

        // redraw cursor if necessary
        ResetRoomTip(false);
        Rectangle prev = roomView.redRect;
        ResizeRedCursor();
        roomView.Invalidate(Draw.Union(prev, roomView.redRect));
        UpdateLayerMoveControls();
    }

    private void UpdateRoomZoomControls()
    {
        button_roomZoomIn.Enabled = zoom < 3;
        button_roomZoomOut.Enabled = zoom > 0;
        label_roomZoom.Text = $"{1 << zoom}00%";
    }

    private void UpdateZoom(int newZoom)
    {
        if (newZoom < 0) { zoom = 0; }
        else if (newZoom > 3) { zoom = 3; }
        else { zoom = newZoom; }

        menuItem_zoom100.Checked = zoom == 0;
        menuItem_zoom200.Checked = zoom == 1;
        menuItem_zoom400.Checked = zoom == 2;
        menuItem_zoom800.Checked = zoom == 3;

        UpdateRoomZoomControls();

        if (!roomView.UpdateZoom(zoom, true)) { return; }

        if (roomCursor.X != -1)
        {
            roomView.MoveRed(roomCursor.X, roomCursor.Y);

            if (roomView.HasSelection)
            {
                roomView.ResizeSelection(selection);
            }
        }
        ResizeRedCursor();
    }

    private void UpdateBGs()
    {
        bool[] view = new bool[] { checkBox_viewBG0.Checked, checkBox_viewBG1.Checked,
            checkBox_viewBG2.Checked, checkBox_viewBG3.Checked };
        room.backgrounds.View = view;
        roomView.RedrawAll();
    }

    private void checkBox_viewBG0_CheckedChanged(object sender, RoutedEventArgs e)
    {
        if (skipEvents) { return; }
        menuItem_viewBG0.Checked = !menuItem_viewBG0.Checked;
        UpdateBGs();
    }
    private void checkBox_viewBG1_CheckedChanged(object sender, RoutedEventArgs e)
    {
        if (skipEvents) { return; }
        menuItem_viewBG1.Checked = !menuItem_viewBG1.Checked;
        UpdateBGs();
    }
    private void checkBox_viewBG2_CheckedChanged(object sender, RoutedEventArgs e)
    {
        if (skipEvents) { return; }
        menuItem_viewBG2.Checked = !menuItem_viewBG2.Checked;
        UpdateBGs();
    }
    private void checkBox_viewBG3_CheckedChanged(object sender, RoutedEventArgs e)
    {
        if (skipEvents) { return; }
        menuItem_viewBG3.Checked = !menuItem_viewBG3.Checked;
        UpdateBGs();
    }

    private void checkBox_editBG0_CheckedChanged(object sender, RoutedEventArgs e)
    {
        menuItem_editBG0.Checked = !menuItem_editBG0.Checked;
        if (checkBox_editBG0.Checked)
        {
            // stamp placing mode edits all backgrounds at once
            if (!settingStampLayers)
            {
                menuItem_editBG1.Checked = checkBox_editBG1.Checked = false;
                menuItem_editBG2.Checked = checkBox_editBG2.Checked = false;
            }
            menuItem_viewBG0.Checked = checkBox_viewBG0.Checked = true;
        }
        LeaveDoorModeOnLayerChange();
        LeaveStampModeOnLayerChange(checkBox_editBG0);
        UpdateLayerMoveControls();
    }
    private void checkBox_editBG1_CheckedChanged(object sender, RoutedEventArgs e)
    {
        menuItem_editBG1.Checked = !menuItem_editBG1.Checked;
        if (checkBox_editBG1.Checked)
        {
            // stamp placing mode edits all backgrounds at once
            if (!settingStampLayers)
            {
                menuItem_editBG0.Checked = checkBox_editBG0.Checked = false;
                menuItem_editBG2.Checked = checkBox_editBG2.Checked = false;
            }
            menuItem_viewBG1.Checked = checkBox_viewBG1.Checked = true;
        }
        LeaveDoorModeOnLayerChange();
        LeaveStampModeOnLayerChange(checkBox_editBG1);
        UpdateLayerMoveControls();
    }
    private void checkBox_editBG2_CheckedChanged(object sender, RoutedEventArgs e)
    {
        menuItem_editBG2.Checked = !menuItem_editBG2.Checked;
        if (checkBox_editBG2.Checked)
        {
            // stamp placing mode edits all backgrounds at once
            if (!settingStampLayers)
            {
                menuItem_editBG0.Checked = checkBox_editBG0.Checked = false;
                menuItem_editBG1.Checked = checkBox_editBG1.Checked = false;
            }
            menuItem_viewBG2.Checked = checkBox_viewBG2.Checked = true;
        }
        LeaveDoorModeOnLayerChange();
        LeaveStampModeOnLayerChange(checkBox_editBG2);
        UpdateLayerMoveControls();
    }
    private void checkBox_editCLP_CheckedChanged(object sender, RoutedEventArgs e)
    {
        menuItem_editCLP.Checked = !menuItem_editCLP.Checked;
        LeaveDoorModeOnLayerChange();
        LeaveStampModeOnLayerChange(checkBox_editCLP);
    }

    private void comboBox_spriteset_SelectedIndexChanged(object sender, SelectionChangedEventArgs e)
    {
        if (comboBox_spriteset.SelectedIndex < 0 || room == null) return;
        enemySet = comboBox_spriteset.SelectedIndex;
        room.SetEnemyList(enemySet);
        if (skipEvents) { return; }

        roomRuleValidator?.OnObjectsChanged();

        bool exists = (room.enemyList.Count > 0);
        menuItem_outlineSprites.Enabled = exists;
        menuItem_viewSprites.Enabled = exists;
        toolStrip_outlineSprites.Enabled = exists;
        toolStrip_viewSprites.Enabled = exists;
        menuItem_viewSprites.Checked = exists;
        toolStrip_viewSprites.Checked = exists;
        menuItem_outlineSprites.Checked = exists;
        toolStrip_outlineSprites.Checked = exists;
        room.vramObj = new VramObj(room.spritesets[enemySet]);
        roomView.RedrawAll();
    }

    public void RedrawRoom()
    {
        if (room == null) return;
        roomView.RedrawAll();
    }

    public void UpdateRoomNumbers()
    {
        // PORT-NOTE: replacing an item of an Avalonia ComboBox drops the selection (WinForms kept it) -> restore it without reloading the room
        int selected = comboBox_room.SelectedIndex;
        bool prevSkip = skipEvents;
        skipEvents = true;
        for (int i = 0; i < comboBox_room.Items.Count; i++)
        {
            comboBox_room.Items[i] = Hex.ToString(i);
        }
        comboBox_room.SelectedIndex = selected;
        skipEvents = prevSkip;
    }

    #endregion


    #region undo/redo actions

    public void PerformAction(RoomAction a)
    {
        undoRedo.Do(a, room);
        UpdateUI(a);
        UpdateUndoRedo();
    }

    private void Undo()
    {
        if (undoRedo == null) return;
        RoomAction a = undoRedo.Undo(room);
        UpdateUI(a);
        UpdateUndoRedo();

        Sound.PlaySound("undo.wav");
    }

    private void Redo()
    {
        if (undoRedo == null) return;
        RoomAction a = undoRedo.Redo(room);
        UpdateUI(a);
        UpdateUndoRedo();

        Sound.PlaySound("redo.wav");
    }

    private void UpdateUI(RoomAction a)
    {
        if (a is AddRemoveRoomObject)
        {
            if (a.ActionText.Contains("sprite"))
            {
                menuItem_outlineSprites.Enabled = menuItem_viewSprites.Enabled =
                    toolStrip_outlineSprites.Enabled = toolStrip_viewSprites.Enabled = room.enemyList.Count > 0;
                menuItem_viewSprites.Checked = toolStrip_viewSprites.Checked = toolStrip_viewSprites.Enabled;
                menuItem_outlineSprites.Checked = toolStrip_outlineSprites.Checked = toolStrip_outlineSprites.Enabled;
            }
            else if (a.ActionText.Contains("door"))
            {
                menuItem_outlineDoors.Enabled = toolStrip_outlineDoors.Enabled = room.doorList.Count > 0;
                menuItem_outlineDoors.Checked = toolStrip_outlineDoors.Checked = toolStrip_outlineDoors.Enabled;
            }
            else
            {
                menuItem_outlineScrolls.Enabled = toolStrip_outlineScrolls.Enabled = room.scrollList.Count > 0;
                menuItem_outlineScrolls.Checked = toolStrip_outlineScrolls.Checked = toolStrip_outlineScrolls.Enabled;
            }
        }

        // block edits (painting / pasting / filling, the hot path while dragging the mouse) only re-render the changed area
        // (the original had this commented out and always redrew the whole room)
        // (not with the clipdata values overlay: ClipTypes.DrawValues blends 2 extra tiles beyond the redrawn region a second time)
        if (a is EditBlocks eb && !ViewValues && roomView.BackgroundImage != null) roomView.Redraw(eb.AffectedRegion);
        else roomView.RedrawAll();
    }

    public void UpdateUiAfterClear()
    {
        menuItem_outlineSprites.Enabled = menuItem_viewSprites.Enabled =
                    toolStrip_outlineSprites.Enabled = toolStrip_viewSprites.Enabled = room.enemyList.Count > 0;
        menuItem_viewSprites.Checked = toolStrip_viewSprites.Checked = toolStrip_viewSprites.Enabled;
        menuItem_outlineSprites.Checked = toolStrip_outlineSprites.Checked = toolStrip_outlineSprites.Enabled;

        menuItem_outlineDoors.Enabled = toolStrip_outlineDoors.Enabled = room.doorList.Count > 0;
        menuItem_outlineDoors.Checked = toolStrip_outlineDoors.Checked = toolStrip_outlineDoors.Enabled;

        menuItem_outlineScrolls.Enabled = toolStrip_outlineScrolls.Enabled = room.scrollList.Count > 0;
        menuItem_outlineScrolls.Checked = toolStrip_outlineScrolls.Checked = toolStrip_outlineScrolls.Enabled;
    }

    private void UpdateUndoRedo()
    {
        menuItem_undo.Enabled = toolStrip_undo.IsEnabled = undoRedo.CanUndo;
        if (toolStrip_undo.IsEnabled)
        {
            RoomAction a = undoRedo.UndoStack.Peek();
            ToolTip.SetTip(toolStrip_undo, "Undo \"" + a.ActionText + "\"");
        }
        else
        {
            ToolTip.SetTip(toolStrip_undo, null);
        }

        menuItem_redo.Enabled = toolStrip_redo.IsEnabled = undoRedo.CanRedo;
        if (toolStrip_redo.IsEnabled)
        {
            RoomAction a = undoRedo.RedoStack.Peek();
            ToolTip.SetTip(toolStrip_redo, "Redo \"" + a.ActionText + "\"");
        }
        else
        {
            ToolTip.SetTip(toolStrip_redo, null);
        }
    }

    private void PopulateUndoRedoList(MenuFlyout flyout, DropOutStack<RoomAction> stack, bool undo)
    {
        int count = Math.Min(16, stack.Count);
        int lastIndex = stack.Count - 1;

        flyout.Items.Clear();
        for (int i = 0; i < count; i++)
        {
            int num = i + 1;
            var item = new MenuItem { Header = stack[lastIndex - i].ActionText.Replace("_", "__"), Tag = num };
            item.Click += (_, _) =>
            {
                for (int j = 0; j < num; j++)
                {
                    if (undo) Undo(); else Redo();
                }
            };
            flyout.Items.Add(item);
        }
    }

    #endregion
}

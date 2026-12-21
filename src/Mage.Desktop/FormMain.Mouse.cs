using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Threading;
using mage.Actions;
using mage.Actions.RoomEditor;
using mage.Controls;
using mage.Data;
using mage.Platform;
using mage.UI;
using mage.Utility;
using mage.Warnings;
using System;
using System.Collections.Generic;
using System.ComponentModel;
using DialogResult = mage.Platform.DialogResult;
using MessageBox = mage.Platform.MessageBox;
using Rectangle = System.Drawing.Rectangle;
using Point = System.Drawing.Point;

namespace mage;

// keyboard, mouse (room view + tile view), tooltips, right click menu
public partial class FormMain
{
    #region map/tileset events

    private void FormMain_KeyDown(object sender, KeyEventArgs e)
    {
        // shortcuts of the menu are handled by the key bindings; plain keys only here
        if ((e.KeyModifiers & (KeyModifiers.Control | KeyModifiers.Alt | KeyModifiers.Meta)) != 0) return;

        // check if roomView active
        if (room == null || roomCursor.X == -1) { return; }
        if (e.Source is TextBox) return;

        // objects can't be edited while placing doors or stamps
        if ((DoorMode || StampMode) && e.Key is Key.W or Key.A or Key.S or Key.D or Key.Delete
            or Key.OemOpenBrackets or Key.OemCloseBrackets) { return; }

        switch (e.Key)
        {
            case Key.W:
            case Key.A:
            case Key.S:
            case Key.D:
                ResizeDoor(e.Key);
                break;
            case Key.T:
                IsRam saveram = Version.IsMF ? TestRoomSettingsMF : TestRoomSettingsZM;
                Test.Room(this, saveram.DebugMenu, roomCursor.X, roomCursor.Y, saveram);
                break;
            case Key.G:
                GoThroughDoor();
                break;
            case Key.Delete:
                RemoveObject();
                break;
            case Key.OemOpenBrackets:
                ChangeEnemyProperty(true);
                break;
            case Key.OemCloseBrackets:
                ChangeEnemyProperty(false);
                break;
            case Key.F:
                if (!toolStrip_fill.Enabled) break;
                toolStrip_fill_Click(this, new RoutedEventArgs());
                break;
        }
    }

    private void ResizeDoor(Key keyCode)
    {
        int selDoor = room.doorList.FindDoor(roomCursor);
        if (selDoor != -1)
        {
            Door door = (Door)room.doorList[selDoor].Copy();

            switch (keyCode)
            {
                case Key.W:
                    if (door.yEnd - door.yStart <= 0) { return; }
                    door.yEnd--;
                    break;
                case Key.A:
                    if (door.xEnd - door.xStart <= 0) { return; }
                    door.xEnd--;
                    break;
                case Key.S:
                    door.yEnd++;
                    break;
                case Key.D:
                    door.xEnd++;
                    break;
            }

            EditRoomObject a = new EditRoomObject(door, selDoor, false);
            PerformAction(a);
        }
    }

    private void GoThroughDoor()
    {
        // check for door and destination room
        int selObject = room.doorList.FindDoor(roomCursor);
        if (selObject == -1) { return; }

        Door dst = DoorData.GetDestinationDoor(room.doorList[selObject]);
        if (dst == null) { return; }
        if (dst.srcRoom >= Version.RoomsPerArea[dst.areaID]) { return; }

        JumpToRoom(dst.areaID, dst.srcRoom);
    }

    private void RemoveObject()
    {
        RoomObject obj;
        int selObject = FindObject(out obj);
        if (selObject == -1) { return; }

        AddRemoveRoomObject a = new AddRemoveRoomObject(obj, selObject);
        PerformAction(a);
        ResetRoomTip(true);
    }

    private void ChangeEnemyProperty(bool left)
    {
        int selEnemy = room.enemyList.FindEnemy(roomCursor);
        if (selEnemy != -1)
        {
            int cmp;
            if (left) { cmp = 1; }
            else { cmp = 0xF; }
            Enemy enemy = (Enemy)room.enemyList[selEnemy].Copy();

            if ((enemy.prop & 0xF) != cmp)
            {
                if (left) { enemy.prop--; }
                else { enemy.prop++; }
                EditRoomObject a = new EditRoomObject(enemy, selEnemy, false);
                PerformAction(a);
                ResetRoomTip(true);
            }
        }
    }

    private int FindObject(out RoomObject obj)
    {
        int selObject = room.enemyList.FindEnemy(roomCursor);
        if (selObject != -1)
        {
            obj = room.enemyList[selObject];
            return selObject;
        }
        selObject = room.doorList.FindDoor(roomCursor);
        if (selObject != -1)
        {
            obj = room.doorList[selObject];
            return selObject;
        }
        selObject = room.scrollList.FindScroll(roomCursor);
        if (selObject != -1)
        {
            obj = room.scrollList[selObject / 6];
            return selObject;
        }

        obj = null;
        return -1;
    }

    private void UpdateStatusCoor()
    {
        int xPos = roomCursor.X;
        int yPos = roomCursor.Y;
        Block b = room.backgrounds.GetBlock(xPos, yPos);
        if (b.CLP != 0xFFFF && b.CLP < comboBox_clipdata.Items.Count)
        {
            statusLabel_clip.Text = (string)comboBox_clipdata.Items[b.CLP];
        }
        statusLabel_coor.Text = "(" + Hex.ToString(xPos) + ", " + Hex.ToString(yPos) + ")";
    }

    private void UpdateStatusSel()
    {
        int w = selection.Width;
        int h = selection.Height;
        statusLabel_sel.Text = Hex.ToString(w) + " x " + Hex.ToString(h);
    }

    #endregion


    #region mouse events

    private Point roomCursor = new Point(-1, -1);
    private Point pixelCursor;

    private Point pivot = new Point(-1, -1);
    private Rectangle selection = new Rectangle(-1, -1, 1, 1);
    private Block[,] blocks;
    private FormClipboard clipboard;

    private int selEnemy = -1;
    private int selDoor = -1;
    private int exitLocationDoor = -1;
    private int selScroll = -1;
    private bool selEffect;

    private readonly DispatcherTimer roomTimer = new() { Interval = TimeSpan.FromMilliseconds(700) };
    private readonly DispatcherTimer tileTimer = new() { Interval = TimeSpan.FromMilliseconds(700) };

    private void ResizeSelection(Point pos)
    {
        int width = Math.Abs(pos.X - pivot.X) + 1;
        int height = Math.Abs(pos.Y - pivot.Y) + 1;

        int x = (pos.X >= pivot.X) ? pivot.X : pos.X;
        int y = (pos.Y >= pivot.Y) ? pivot.Y : pos.Y;
        selection = new Rectangle(x, y, width, height);
    }

    private void CopyBlocks()
    {
        int xStart = selection.X;
        int yStart = selection.Y;
        int width = selection.Width;
        int height = selection.Height;

        pivot = new Point(-1, -1);
        blocks = new Block[width, height];

        if (tileSelectionVisible)
        {
            for (int y = 0; y < height; y++)
            {
                for (int x = 0; x < width; x++)
                {
                    Block b;
                    b.BG0 = b.BG1 = b.BG2 = (ushort)((yStart + y) * 16 + (xStart + x));
                    b.CLP = 0xFFFF;
                    blocks[x, y] = b;
                }
            }
        }
        else
        {
            for (int y = 0; y < height; y++)
            {
                for (int x = 0; x < width; x++)
                {
                    blocks[x, y] = room.backgrounds.GetBlock(xStart + x, yStart + y);
                }
            }
        }

        UpdateClipboard();
    }

    private void PasteBlocks(bool combine)
    {
        int bgNum = -1;
        if (EditBG0) { bgNum = 0; Sound.PlaySound("bg0.wav"); }
        else if (EditBG1) { bgNum = 1; Sound.PlaySound("bg1.wav"); }
        else if (EditBG2) { bgNum = 2; Sound.PlaySound("bg2.wav"); }

        ushort clip = 0xFFFF;
        if (EditCLP)
        {
            bool onlyEditingClip = !EditBG0 && !EditBG1 && !EditBG2 && selection.X == -1;

            if (tileSelectionVisible || menuItem_forceClipdata.Checked || onlyEditingClip)
            {
                clip = Clipdata;
            }
            else { clip = 0xFFFE; }
            Sound.PlaySound("clip.wav");

            // Handle case where only editing clipdata with no selection
            if (selection.X == -1 && onlyEditingClip)
            {
                blocks = new Block[1, 1];
                blocks[0, 0] = new Block()
                {
                    BG0 = 0,
                    BG1 = 0,
                    BG2 = 0,
                    CLP = clip
                };
            }
        }

        EditBlocks a = new EditBlocks(room.backgrounds, blocks, roomCursor, bgNum, clip, combine);
        PerformAction(a);
    }

    private void ResizeRedCursor()
    {
        // fill mode uses `selection` as a pool of tiles, so the cursor stays a single block
        if (DoorMode) { roomView.ResizeRed(DoorPlacer.Width, DoorPlacer.Height); }
        else if (StampMode) { roomView.ResizeRed(Math.Max(selectedStamp?.Width ?? 1, 1), Math.Max(selectedStamp?.Height ?? 1, 1)); }
        else if (EditBGs && !FillMode && selection.X != -1) { roomView.ResizeRed(selection.Width, selection.Height); }
        else { roomView.ResizeRed(1, 1); }
    }

    private void toolStrip_fill_Click(object sender, RoutedEventArgs e)
    {
        toolStrip_fill.Checked = !toolStrip_fill.Checked;
        menuItem_fill.Checked = toolStrip_fill.Checked;
        if (toolStrip_fill.Checked) { SetDoorMode(false); SetStampMode(false); }
        UpdateLayerMoveControls();

        Rectangle prev = roomView.redRect;
        ResizeRedCursor();
        roomView.Invalidate(Draw.Union(prev, roomView.redRect));
    }

    // Flood fills the area of identical blocks under the cursor. The selected tiles (or room selection)
    // are a pool that each filled block picks from at random.
    private void FillBlocks()
    {
        if (blocks == null || blocks.Length == 0 || selection.X == -1) { return; }

        int bgNum = -1;
        if (EditBG0) { bgNum = 0; Sound.PlaySound("bg0.wav"); }
        else if (EditBG1) { bgNum = 1; Sound.PlaySound("bg1.wav"); }
        else if (EditBG2) { bgNum = 2; Sound.PlaySound("bg2.wav"); }
        if (bgNum == -1 && !EditCLP) { return; }

        // pool tiles from the tileset don't carry clipdata, so give them the selected clipdata
        List<Block> pool = new();
        foreach (Block b in blocks)
        {
            Block poolBlock = b;
            if (tileSelectionVisible) { poolBlock.CLP = Clipdata; }
            pool.Add(poolBlock);
        }

        // match on the edited BG, or on clipdata if only that is edited
        int matchLayer = bgNum != -1 ? bgNum : 3;
        if (!BlockFill.TryFill(room.backgrounds, roomCursor, matchLayer, pool, checkBox_fillNeighbouring.Checked, Random.Shared,
            out Block[,] filled, out Point origin)) { return; }

        ushort clip = 0xFFFF;
        if (EditCLP)
        {
            clip = 0xFFFE;
            Sound.PlaySound("clip.wav");
        }

        PerformAction(new EditBlocks(room.backgrounds, filled, origin, bgNum, clip, false, "Fill blocks"));
    }

    #region door placing mode

    private ToolToggle[] hatchButtons;
    private int selectedHatch = 1;
    private bool settingDoorLayers;

    // Creates the hatch buttons of the door toolbar. Their game specific look is set by UpdateDoorToolbar.
    private void InitDoorToolbar()
    {
        hatchButtons = new ToolToggle[DoorPlacer.HatchCount];
        for (int i = 0; i < hatchButtons.Length; i++)
        {
            int hatch = i;
            ToolToggle button = new() { Checked = i == selectedHatch };
            button.Click += (s, e) => SelectHatch(hatch);
            hatchButtons[i] = button;
            panel_hatchButtons.Children.Add(button);
        }

        for (int i = 1; i <= DoorPlacer.SlotCount; i++) { comboBox_doorSlot.Items.Add(i.ToString()); }
        comboBox_doorSlot.SelectedIndex = 0;
    }

    // Hatch types and door slots differ between the games
    private void UpdateDoorToolbar()
    {
        bool isMF = Version.IsMF;
        for (int i = 0; i < hatchButtons.Length; i++)
        {
            hatchButtons[i].IconName = DoorPlacer.GetHatchIconName(i, isMF);
            hatchButtons[i].ToolTipText = DoorPlacer.GetHatchName(i, isMF);
        }

        separator_doorSlot.IsVisible = label_doorSlot.IsVisible = comboBox_doorSlot.IsVisible = isMF;
        comboBox_doorSlot.SelectedIndex = 0;
    }

    private void SelectHatch(int hatch)
    {
        selectedHatch = hatch;
        for (int i = 0; i < hatchButtons.Length; i++) { hatchButtons[i].Checked = i == hatch; }
    }

    private void toolStrip_door_Click(object sender, RoutedEventArgs e)
    {
        SetDoorMode(!toolStrip_door.Checked);
    }

    // Door placing mode edits BG1 and clipdata only, so those layers are selected when entering it.
    // Selecting another layer, tiles or object mode leaves it again.
    private void SetDoorMode(bool enable)
    {
        if (toolStrip_door.Checked == enable) { return; }
        if (enable && !toolStrip_door.Enabled) { return; }

        if (enable) { SetStampMode(false); }

        toolStrip_door.Checked = menuItem_door.Checked = enable;
        if (enable)
        {
            toolStrip_fill.Checked = menuItem_fill.Checked = false;

            settingDoorLayers = true;
            checkBox_editBG1.Checked = true;    // deselects BG0 and BG2
            checkBox_editCLP.Checked = true;
            settingDoorLayers = false;
        }

        UpdateLayerMoveControls();

        Rectangle prev = roomView.redRect;
        ResizeRedCursor();
        roomView.Invalidate(Draw.Union(prev, roomView.redRect));
    }

    private void LeaveDoorModeOnLayerChange()
    {
        if (!settingDoorLayers) { SetDoorMode(false); }
    }

    private void PlaceDoor()
    {
        if (!EditBG1 || !EditCLP) { return; }

        bool facesRight = DoorPlacer.FacesRight(roomCursor.X, room.Width);
        Block[,] door = DoorPlacer.Create(selectedHatch, Math.Max(0, comboBox_doorSlot.SelectedIndex), facesRight, Version.IsMF);

        Sound.PlaySound("bg1.wav");
        Sound.PlaySound("clip.wav");
        PerformAction(new EditBlocks(room.backgrounds, door, roomCursor, 1, 0xFFFE, false, "Place door"));
    }

    #endregion

    private void toolStrip_moveToBg_Click(object sender, RoutedEventArgs e)
    {
        int dstBg = sender == toolStrip_moveToBg0 ? 0 : sender == toolStrip_moveToBg1 ? 1 : 2;
        int srcBg = EditBG0 ? 0 : EditBG1 ? 1 : EditBG2 ? 2 : -1;
        if (srcBg == -1 || srcBg == dstBg || !toolStrip_swapLayers.IsEnabled) { return; }

        Sound.PlaySound($"bg{dstBg}.wav");
        PerformAction(new MoveBlocksToLayer(room, selection, srcBg, dstBg));
    }

    // Layer moving needs a finished room selection and exactly one BG being edited.
    // Destinations must be editable (RLE) and different from the BG being edited.
    private void UpdateLayerMoveControls()
    {
        if (room == null) { return; }

        toolStrip_fill.Enabled = EditBGs;
        menuItem_fill.Enabled = EditBGs;
        panel_fillSettings.IsVisible = FillMode;
        toolStrip_door.Enabled = menuItem_door.Enabled = EditBGs && checkBox_editBG1.Enabled && checkBox_editCLP.Enabled;
        toolStrip_doorSettings.IsVisible = DoorMode;
        toolStrip_stamp.Enabled = menuItem_stamp.Enabled = EditBGs;
        ShowStampPanel(StampMode);
        toolStrip_swapLayers.IsEnabled = EditBGs && (EditBG0 || EditBG1 || EditBG2)
            && roomView.HasSelection && pivot.X == -1;
        toolStrip_moveToBg0.IsEnabled = checkBox_editBG0.Enabled && !EditBG0;
        toolStrip_moveToBg1.IsEnabled = checkBox_editBG1.Enabled && !EditBG1;
        toolStrip_moveToBg2.IsEnabled = checkBox_editBG2.Enabled && !EditBG2;
    }

    private void UpdateClipboard()
    {
        if (clipboard == null || !clipboard.IsVisible) { return; }

        if (tileSelectionVisible)
        {
            clipboard.UpdateImage(tileView.Image, selection);
        }
        else if (roomView.HasSelection)
        {
            clipboard.UpdateImage(roomView.BackgroundImage, selection);
        }
        else
        {
            clipboard.Clear();
        }
    }

    private void SelectObjects()
    {
        if (ViewSprites || OutlineSprites)
        {
            selEnemy = room.enemyList.FindEnemy(roomCursor);
        }
        if (OutlineDoors)
        {
            selDoor = room.doorList.FindDoor(roomCursor);
            exitLocationDoor = room.doorList.FindExitLocation(pixelCursor);
        }
        if (OutlineScrolls)
        {
            selScroll = room.scrollList.FindScroll(roomCursor);
        }
        if (OutlineEffect)
        {
            selEffect = (roomCursor.Y == room.header.effectY) && (roomCursor.X == 0 || roomCursor.X == room.Width - 1);
        }
    }

    private void UpdateTilesetZoom(int value)
    {
        int shift = Math.Clamp(value, 0, 4);
        tileView.ZoomShift = shift;
        button_tilesZoomIn.Enabled = shift < 4;
        button_tilesZoomOut.Enabled = shift > 0;
        label_tileZoom.Text = $"{1 << shift}00%";
    }
    private void button_tilesZoomIn_Click(object sender, RoutedEventArgs e) => UpdateTilesetZoom(tileView.ZoomShift + 1);
    private void button_tilesZoomOut_Click(object sender, RoutedEventArgs e) => UpdateTilesetZoom(tileView.ZoomShift - 1);
    private void tileView_Scrolled(object sender, PixelPointerEventArgs e)
    {
        if (e.Ctrl)
        {
            if (e.Delta.Y > 0) UpdateTilesetZoom(tileView.ZoomShift + 1);
            if (e.Delta.Y < 0) UpdateTilesetZoom(tileView.ZoomShift - 1);
            e.Handled = true;
        }
    }

    // ---- tooltips (original: WinForms Timer + ToolTip)
    private static void ShowTip(Control anchor, string caption)
    {
        ToolTip.SetTip(anchor, caption);
        ToolTip.SetPlacement(anchor, PlacementMode.Pointer);
        ToolTip.SetVerticalOffset(anchor, 18);
        ToolTip.SetIsOpen(anchor, true);
    }

    private static void HideTip(Control anchor)
    {
        ToolTip.SetIsOpen(anchor, false);
        ToolTip.SetTip(anchor, null);
    }

    private void ResetRoomTip(bool restart)
    {
        roomTimer.Stop();
        HideTip(roomView.Surface);
        if (restart && !tooltipsHidden) { roomTimer.Start(); }
    }

    private void ResetTileTip(bool restart)
    {
        tileTimer.Stop();
        HideTip(tileView);
        if (restart && !tooltipsHidden) { tileTimer.Start(); }
    }

    private void roomTimer_Tick(object sender, EventArgs e)
    {
        roomTimer.Stop();
        if (tooltipsHidden || room == null) return;
        if (roomCursor.X == -1) { return; }

        string caption;

        if (EditBGs)
        {
            caption = room.backgrounds.GetBlock(roomCursor.X, roomCursor.Y).ToString();
            ShowTip(roomView.Surface, caption);
        }
        else
        {
            RoomObject obj;
            int selObject = FindObject(out obj);

            if (obj is Enemy)
            {
                Enemy en = (Enemy)obj;
                caption = "Slot: " + Hex.ToString(en.SlotNum);
                caption += "\nProperty: " + Hex.ToString(en.Property);
                byte spriteID;
                if (en.Property == 0) { spriteID = en.SlotNum; }
                else
                {
                    spriteID = room.spritesets[enemySet].GetSpriteID(en.SlotNum);
                }
                caption += "\nSprite ID: " + Hex.ToString(spriteID);
                ShowTip(roomView.Surface, caption);
            }
            else if (obj is Door)
            {
                Door src = (Door)obj;
                caption = "Current door: " + Hex.ToString(src.doorNum);
                caption += "\nDestination door: " + Hex.ToString(src.dstDoor);
                Door dst = DoorData.GetDestinationDoor(src);
                if (dst != null)
                {
                    caption += "\nDestination room: " + Hex.ToString(dst.srcRoom);
                }
                int hatchNum = room.GetHatchNumber(src.doorNum);
                if (hatchNum >= 0)
                {
                    caption += "\nHatch number: " + hatchNum;
                }
                ShowTip(roomView.Surface, caption);
            }
        }
    }

    private void tileTimer_Tick(object sender, EventArgs e)
    {
        tileTimer.Stop();
        if (tooltipsHidden) return;
        if (!tileCursorVisible) { return; }

        string caption = "Block: " + Hex.ToString(TileCursorIndex.Y * 16 + TileCursorIndex.X);
        ShowTip(tileView, caption);
    }

    // ---- tile view (original: TileDisplay events)
    private void tileView_PixelPointerPressed(object sender, PixelPointerEventArgs e)
    {
        if (room == null) return;
        if (e.IsLeft || e.IsRight)
        {
            // make sure the cursor index is the clicked tile
            int ex = e.X / 16, ey = e.Y / 16;
            if (e.InImage) { TileCursorIndex.X = ex; TileCursorIndex.Y = ey; }

            // selecting tiles switches back to tile editing
            SetDoorMode(false);
            SetStampMode(false);

            // start new selection
            pivot = TileCursorIndex;
            selection = new Rectangle(pivot.X, pivot.Y, 1, 1);

            // remove selection from room if necessary
            if (roomView.HasSelection)
            {
                Rectangle rect1 = roomView.selRect;
                rect1.Width++; rect1.Height++;
                roomView.selRect = new Rectangle(-1, -1, 15, 15);
                roomView.Invalidate(rect1);
            }
            // remove previous selection from tileset if necessary
            int ts = 16;
            tileSelectionRect = new Rectangle(pivot.X * ts, pivot.Y * ts, ts, ts);
            tileView.SelectionRect = tileSelectionRect;
            tileSelectionVisible = true;
            UpdateStatusSel();
            UpdateLayerMoveControls();
        }
    }

    private void tileView_PixelPointerMoved(object sender, PixelPointerEventArgs e)
    {
        if (room == null) return;
        int ts = 16;
        int x = e.X / ts;
        int y = e.Y / ts;
        if (e.X < 0 || e.Y < 0) return;
        if (x == TileCursorIndex.X && y == TileCursorIndex.Y) return;
        int rows = tileView.Image == null ? 0 : tileView.Image.Height / ts;
        if (x < 0 || x >= 16 || y < 0 || y >= rows) return;

        TileCursorIndex.X = x;
        TileCursorIndex.Y = y;
        ResetTileTip(true);

        // if any mouse button is pressed
        if (e.Properties.IsLeftButtonPressed || e.Properties.IsRightButtonPressed)
        {
            if (tileSelectionVisible)
            {
                // redraw selection using pivot
                ResizeSelection(TileCursorIndex);
                tileSelectionRect = new(selection.X * ts, selection.Y * ts, selection.Width * ts, selection.Height * ts);
                tileView.SelectionRect = tileSelectionRect;
                tileCursorRect = new(x * ts, y * ts, ts, ts);
                tileView.CursorRect = tileCursorRect;
                UpdateStatusSel();
            }
        }
        else
        {
            // redraw red rectangle
            tileCursorRect = new(x * ts, y * ts, ts, ts);
            tileView.CursorRect = tileCursorRect;
        }

        tileCursorVisible = true;
    }

    private void tileView_PixelPointerReleased(object sender, PixelPointerEventArgs e)
    {
        if (room == null) return;
        if (e.Button == MouseButton.Left || e.Button == MouseButton.Right)
        {
            if (tileSelectionVisible)
            {
                CopyBlocks();
                pivot = new Point(-1, -1);

                if (EditBGs)
                {
                    // redraw room's red rectangle
                    Rectangle rect = roomView.redRect;
                    ResizeRedCursor();
                    rect = Draw.Union(rect, roomView.redRect);
                    roomView.Invalidate(rect);
                }
            }
        }
    }

    private void tileView_MouseLeave()
    {
        ResetTileTip(false);
    }

    // ---- room view
    private void roomView_MouseDown(object sender, RoomMouseEventArgs e)
    {
        if (room == null) return;
        bool editOnlyClip = EditCLP && !EditBG0 && !EditBG1 && !EditBG2;
        if (e.Button == MouseButton.Left && pivot.X == -1)
        {
            if (EditBGs)
            {
                if (DoorMode)
                {
                    PlaceDoor();
                    UpdateStatusCoor();
                }
                else if (StampMode)
                {
                    PlaceSelectedStamp();
                    UpdateStatusCoor();
                }
                else if (FillMode)
                {
                    FillBlocks();
                    UpdateStatusCoor();
                }
                else if (selection.X != -1 || editOnlyClip)
                {
                    PasteBlocks(false);
                    UpdateStatusCoor();
                }
            }
            else
            {
                SelectObjects();
            }
        }
        else if (e.Button == MouseButton.Right)
        {
            if (EditBGs)
            {
                // selecting tiles switches back to tile editing
                SetDoorMode(false);
                SetStampMode(false);

                // start new selection
                pivot = roomCursor;
                selection = new Rectangle(pivot.X, pivot.Y, 1, 1);

                // remove selection from tileset if necessary
                if (tileSelectionVisible)
                {
                    tileSelectionVisible = false;
                    tileView.SelectionRect = Rectangle.Empty;
                }
                // remove previous selection from room if necessary
                Rectangle rect2 = roomView.redRect;
                if (roomView.HasSelection)
                {
                    rect2 = Draw.Union(roomView.redRect, roomView.selRect);
                }
                else { rect2.Width++; rect2.Height++; }
                roomView.ResizeSelection(selection);
                roomView.ResizeRed(1, 1);
                roomView.Invalidate(rect2);
                UpdateStatusSel();
                UpdateLayerMoveControls();
            }
            else
            {
                SelectObjects();
            }
        }
        else if (e.Button == MouseButton.Middle)
        {
            ToggleEditMode();
        }
    }

    private void roomView_MouseMove(object sender, RoomMouseEventArgs e)
    {
        if (room == null) return;
        int x = e.X >> (4 + zoom);
        int y = e.Y >> (4 + zoom);
        if (e.X < 0 || e.Y < 0 || x < 0 || x >= room.Width || y < 0 || y >= room.Height) { return; }

        int pixelX = e.X >> zoom;
        int pixelY = e.Y >> zoom;
        if (pixelX == pixelCursor.X && pixelY == pixelCursor.Y) return;
        pixelCursor.X = pixelX;
        pixelCursor.Y = pixelY;

        bool handledExitDistance = handleExitDistanceEditing(e);
        if (x == roomCursor.X && y == roomCursor.Y) { return; }


        if (contextMenuOpen)
        {
            selEnemy = -1;
            selDoor = -1;
            selScroll = -1;
            exitLocationDoor = -1;
            selEffect = false;
            contextMenuOpen = false;
            return;
        }

        Point prev = roomCursor;
        roomCursor.X = x;
        roomCursor.Y = y;
        ResetRoomTip(true);

        if (handledExitDistance) return;

        if (e.Button == MouseButton.Left && pivot.X == -1)
        {
            bool editOnlyClip = EditCLP && !EditBG0 && !EditBG1 && !EditBG2;
            if (EditBGs)
            {
                if (!FillMode && !DoorMode && !StampMode && (selection.X != -1 && EditAnyBG || editOnlyClip))
                {
                    Rectangle rect = roomView.redRect;
                    rect.Width++; rect.Height++;
                    roomView.Invalidate(rect);
                    roomView.MoveRed(x, y);
                    PasteBlocks(true);
                    return;
                }
            }
            else
            {
                RoomObject obj = null;
                int selObject = -1;
                if (selEnemy != -1)
                {
                    obj = room.enemyList[selEnemy];
                    selObject = selEnemy;
                }
                else if (selDoor != -1)
                {
                    obj = room.doorList[selDoor];
                    selObject = selDoor;
                }
                else if (selScroll != -1)
                {
                    obj = room.scrollList[selScroll / 6];
                    selObject = selScroll;
                }
                else if (selEffect == true)
                {
                    byte val = (byte)roomCursor.Y;
                    SetNewEffectYPosition(val);
                }

                if (selObject != -1)
                {
                    if (obj is Scroll)
                    {
                        obj = obj.Move(roomCursor, selObject);
                    }
                    else
                    {
                        Point diff = new Point(x - prev.X, y - prev.Y);
                        obj = obj.Move(diff, selObject);
                    }
                    roomView.MoveRed(x, y);
                    EditRoomObject a = new EditRoomObject(obj, selObject, true);
                    PerformAction(a);
                    UpdateStatusCoor();
                    return;
                }
            }
        }
        else if (e.Button == MouseButton.Right)
        {
            if (EditBGs && roomView.HasSelection)
            {
                // redraw selection using pivot
                Rectangle rect = roomView.selRect;
                ResizeSelection(roomCursor);
                roomView.ResizeSelection(selection);
                roomView.MoveRed(x, y);
                rect = Draw.Union(rect, roomView.selRect);
                roomView.Invalidate(rect);
                UpdateStatusSel();
                UpdateStatusCoor();
                return;
            }
        }

        // redraw red rectangle
        Rectangle rect2 = roomView.redRect;
        roomView.MoveRed(x, y);
        rect2 = Draw.Union(rect2, roomView.redRect);
        roomView.Invalidate(rect2);

        UpdateStatusCoor();
    }

    private bool handleExitDistanceEditing(RoomMouseEventArgs e)
    {
        //Exit location moving
        if (exitLocationDoor == -1 || e.Button != MouseButton.Left || pivot.X != -1 || EditBGs) return false;
        RoomObject obj = room.doorList[exitLocationDoor];
        Door d = obj as Door;

        // Snap to grid
        Point diff = new Point(pixelCursor.X - d.startPoint.X, pixelCursor.Y - d.startPoint.Y);

        // Free Movement
        if (e.Modifiers != KeyModifiers.Shift)
        {
            diff.X = (diff.X + Math.Sign(diff.X) * 8) / 16 * 16;
            diff.Y = (diff.Y + Math.Sign(diff.Y) * 8) / 16 * 16;
        }

        //Update Door
        Door changed = (Door)d.Copy();
        changed.xExitDistance = Hex.ToByte(Math.Clamp(diff.X, -128, 127));
        changed.yExitDistance = Hex.ToByte(Math.Clamp(diff.Y, -128, 127));
        EditRoomObject a = new EditRoomObject(changed, exitLocationDoor, true);
        PerformAction(a);
        return true;
    }

    private void roomView_MouseUp(object sender, RoomMouseEventArgs e)
    {
        if (room == null) return;
        if (e.Button == MouseButton.Left)
        {
            selEnemy = -1;
            selDoor = -1;
            selScroll = -1;
            exitLocationDoor = -1;
            selEffect = false;
            undoRedo.FinalizePreviousAction();
        }
        else if (e.Button == MouseButton.Right)
        {
            if (EditBGs && roomView.HasSelection)
            {
                CopyBlocks();
                pivot = new Point(-1, -1);

                Rectangle rect = roomView.redRect;
                ResizeRedCursor();
                rect = Draw.Union(rect, roomView.redRect);
                roomView.Invalidate(rect);
                UpdateLayerMoveControls();
            }
        }
    }

    private void SetNewEffectYPosition(byte val)
    {
        int offset = ROM.Stream.ReadPtr(Version.AreaHeaderOffset + Room.AreaID * 4) + (Room.RoomID * 0x3C);

        ROM.Stream.Write8(offset + 0x38, val);
        ReloadRoom(false);
    }

    private void roomView_DoubleClick(object sender, EventArgs e)
    {
        if (room == null || EditBGs) return;
        SelectObjects();
        if (selEnemy != -1) contextItem_editSprite_Click(this, new RoutedEventArgs());
        else if (selDoor != -1) contextItem_editDoor_Click(this, new RoutedEventArgs());
        else if (selScroll != -1) contextItem_editScroll_Click(this, new RoutedEventArgs());
    }

    private void roomView_MouseLeave(object sender, EventArgs e)
    {
        ResetRoomTip(false);
    }

    private void roomView_Scrolled(object sender, PointerWheelEventArgs e)
    {
        if (HotKeys.IsPrimary(e.KeyModifiers))   // Ctrl (Command on macOS)
        {
            if (e.Delta.Y > 0) UpdateZoom(zoom + 1);
            if (e.Delta.Y < 0) UpdateZoom(zoom - 1);
        }
    }

    #endregion


    #region right click menu

    private void contextMenu_Opening(object sender, CancelEventArgs e)
    {
        if (room == null || !menuItem_editObjects.Checked)
        {
            e.Cancel = true;
            return;
        }

        contextMenuOpen = true;

        // add sprite
        bool enable = (room.enemyList.Count < 24);
        contextItem_addSprite.Enabled = enable;

        // edit/remove sprite
        enable = (selEnemy != -1);
        contextItem_editSprite.Enabled = enable;
        contextItem_removeSprite.Enabled = enable;

        // add door
        enable = DoorData.CanAddDoor((byte)comboBox_area.SelectedIndex);
        contextItem_addDoor.Enabled = enable;

        // edit/remove door
        enable = (selDoor != -1);
        contextItem_editDoor.Enabled = enable;
        contextItem_removeDoor.Enabled = enable;
        contextItem_goThroughDoor.Enabled = enable;

        // add scroll
        enable = (room.scrollList.Count < 16);
        contextItem_addScroll.Enabled = enable;

        // edit/remove effect position
        enable = selEffect;
        contextItem_setEffectPos.Enabled = !enable;
        contextItem_removeEffectPos.Enabled = enable;

        // edit/remove scroll
        enable = (selScroll != -1);
        contextItem_editScroll.Enabled = enable;
        contextItem_removeScroll.Enabled = enable;

        Sound.PlaySound("context.wav");
    }

    private void contextItem_addSprite_Click(object sender, RoutedEventArgs e)
    {
        AddRemoveRoomObject a = new AddRemoveRoomObject(room, typeof(Enemy), roomCursor);
        PerformAction(a);
    }

    private void contextItem_editSprite_Click(object sender, RoutedEventArgs e)
    {
        FindOpenForm(typeof(FormEditEnemy), true);

        ShowForm(new FormEditEnemy(this, selEnemy));
        selEnemy = -1;
    }

    private void contextItem_removeSprite_Click(object sender, RoutedEventArgs e)
    {
        AddRemoveRoomObject a = new AddRemoveRoomObject(room.enemyList[selEnemy], selEnemy);
        PerformAction(a);
        selEnemy = -1;
    }

    private void contextItem_addDoor_Click(object sender, RoutedEventArgs e)
    {
        AddRemoveRoomObject a = new AddRemoveRoomObject(room, typeof(Door), roomCursor);
        PerformAction(a);
    }

    private void contextItem_editDoor_Click(object sender, RoutedEventArgs e)
    {
        FindOpenForm(typeof(FormEditDoor), true);

        ShowForm(new FormEditDoor(this, selDoor));
        selDoor = -1;
    }

    private void contextItem_removeDoor_Click(object sender, RoutedEventArgs e)
    {
        AddRemoveRoomObject a = new AddRemoveRoomObject(room.doorList[selDoor], selDoor);
        PerformAction(a);
        selDoor = -1;
    }

    private void contextItem_goThroughDoor_Click(object sender, RoutedEventArgs e)
    {
        GoThroughDoor();
    }

    private void contextItem_addScroll_Click(object sender, RoutedEventArgs e)
    {
        AddRemoveRoomObject a = new AddRemoveRoomObject(room, typeof(Scroll), roomCursor);
        PerformAction(a);
    }

    private void contextItem_editScroll_Click(object sender, RoutedEventArgs e)
    {
        FindOpenForm(typeof(FormEditScroll), true);

        ShowForm(new FormEditScroll(this, selScroll));
        selScroll = -1;
    }

    private void contextItem_removeScroll_Click(object sender, RoutedEventArgs e)
    {
        AddRemoveRoomObject a = new AddRemoveRoomObject(room.scrollList[selScroll / 6], selScroll);
        PerformAction(a);
        selScroll = -1;
    }

    private void contextItem_testRoom_Click(object sender, RoutedEventArgs e)
    {
        if (Version.IsMF)
        {
            TestRoomSettingsMF.xPos = roomCursor.X;
            TestRoomSettingsMF.yPos = roomCursor.Y;
            ShowModal(new FormTestRoomFusion(this, TestRoomSettingsMF));
            return;
        }

        TestRoomSettingsZM.xPos = roomCursor.X;
        TestRoomSettingsZM.yPos = roomCursor.Y;
        ShowModal(new FormTestRoom(this, TestRoomSettingsZM));
    }

    private void contextItem_setEffectPos_Click(object sender, RoutedEventArgs e) => SetNewEffectYPosition((byte)roomCursor.Y);

    private void contextItem_removeEffectPos_Click(object sender, RoutedEventArgs e) => SetNewEffectYPosition(0xFF);

    #endregion

    private void errorList_ErrorActivated(RuleError obj)
    {
        roomView.HighlightedWarning = obj.Area;
    }

    private void errorList_FixRequested(RuleError error, FixStrategy fix)
    {
        if (room == null) return;

        // the action is built from the room as it is now; null means the fix no longer applies
        RoomAction action = fix.CreateAction(room);
        if (action == null) return;

        PerformAction(action);

        // same as the room view's own remove commands: indices of a removed object are stale now
        if (action is AddRemoveRoomObject)
        {
            selEnemy = -1;
            selDoor = -1;
            selScroll = -1;
        }
    }
}

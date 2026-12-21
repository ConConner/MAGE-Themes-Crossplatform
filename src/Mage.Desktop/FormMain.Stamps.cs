using Avalonia.Controls;
using Avalonia.Interactivity;
using mage.Actions.RoomEditor;
using mage.Controls;
using mage.Editors;
using mage.Stamps;
using mage.UI;
using System;
using System.Collections.Generic;
using System.Linq;
using Rectangle = System.Drawing.Rectangle;

namespace mage;

// stamp placing mode (original: region "stamp placing mode" of FormMain.cs)
public partial class FormMain
{
    private Stamp selectedStamp;
    // collection index of every listed stamp, empty stamps aren't listed
    private readonly List<int> listedStampIndices = new();
    private bool settingStampLayers;
    private bool savedEditBG0, savedEditBG1, savedEditBG2, savedEditCLP;
    // room for two columns of stamps
    private double stampPanelWidth = 2 * (StampList.DefaultButtonSize + 4) + 40;

    // The stamp list next to the room and the stamp settings bar are in the XAML; they are shown while placing stamps
    private void InitStampPanel()
    {
        stampList_room.SelectedIndexChanged += stampList_room_SelectedIndexChanged;
        stampList_room.StampActivated += (s, e) => button_editStamps_Click(s, null);

        StampManager.CollectionChanged += (s, tileset) =>
        {
            if (room != null && tileset == room.tileset.number) RefreshStampPanel();
        };
    }

    private void ShowStampPanel(bool show)
    {
        panel_stampSettings.IsVisible = show;
        if (groupBox_stamps.IsVisible == show) return;

        // (original: collapsing Panel2 of a SplitContainer) the stamp column keeps the width it was given with the splitter
        ColumnDefinition column = splitContainer1.ColumnDefinitions[4];
        if (!show && column.ActualWidth > 0) stampPanelWidth = column.ActualWidth;
        column.MinWidth = show ? StampList.DefaultButtonSize + 30 : 0;
        column.Width = new GridLength(show ? stampPanelWidth : 0);
        groupBox_stamps.IsVisible = splitter_stamps.IsVisible = show;
    }

    // Lists the stamps of the room's tileset
    private void RefreshStampPanel()
    {
        if (room == null) return;

        // keep the selected stamp selected if it still exists
        int prevIndex = stampList_room.SelectedIndex >= 0 && stampList_room.SelectedIndex < listedStampIndices.Count
            ? listedStampIndices[stampList_room.SelectedIndex] : -1;

        StampCollection collection = StampManager.Get(room.tileset.number);
        List<Stamp> stamps = new();
        listedStampIndices.Clear();
        if (collection != null)
        {
            for (int i = 0; i < collection.Stamps.Count; i++)
            {
                if (collection.Stamps[i].IsEmpty) continue;
                stamps.Add(collection.Stamps[i]);
                listedStampIndices.Add(i);
            }
        }

        button_addCollection.IsVisible = collection == null;
        button_editStamps.IsVisible = collection != null;
        stampList_room.EmptyText = collection == null ? "No stamp collection for this tileset" : "No stamps";
        stampList_room.SetStamps(stamps, room.vram.Image, listedStampIndices.IndexOf(prevIndex));
    }

    private void stampList_room_SelectedIndexChanged(object sender, EventArgs e)
    {
        int index = stampList_room.SelectedIndex;
        StampCollection collection = room == null ? null : StampManager.Get(room.tileset.number);
        selectedStamp = index >= 0 && collection != null ? collection.Stamps[listedStampIndices[index]] : null;

        if (!StampMode) return;
        Rectangle prev = roomView.redRect;
        ResizeRedCursor();
        roomView.Invalidate(Draw.Union(prev, roomView.redRect));
    }

    private void toolStrip_stamp_Click(object sender, RoutedEventArgs e)
    {
        SetStampMode(!toolStrip_stamp.Checked);
    }

    // Stamps are placed on every background and the clipdata, so all of them are selected when entering the mode.
    // Selecting other layers, tiles or object mode leaves it again and goes back to editing a single background.
    private void SetStampMode(bool enable, OptionCheckBox changedLayer = null)
    {
        if (toolStrip_stamp.Checked == enable) { return; }
        if (enable && (!toolStrip_stamp.Enabled || !Program.VibecodedFeatures)) { return; }

        if (enable)
        {
            SetDoorMode(false);
            toolStrip_fill.Checked = menuItem_fill.Checked = false;
        }
        toolStrip_stamp.Checked = menuItem_stamp.Checked = enable;

        OptionCheckBox[] bgs = { checkBox_editBG0, checkBox_editBG1, checkBox_editBG2 };
        settingStampLayers = true;
        if (enable)
        {
            savedEditBG0 = EditBG0;
            savedEditBG1 = EditBG1;
            savedEditBG2 = EditBG2;
            savedEditCLP = EditCLP;
            foreach (OptionCheckBox cb in bgs) { if (cb.Enabled) cb.Checked = true; }
            if (checkBox_editCLP.Enabled) checkBox_editCLP.Checked = true;
        }
        else
        {
            // outside of stamp mode only one background is edited
            if (bgs.Contains(changedLayer))
            {
                foreach (OptionCheckBox cb in bgs) { cb.Checked = cb == changedLayer; }
            }
            else
            {
                checkBox_editBG0.Checked = savedEditBG0;
                checkBox_editBG1.Checked = savedEditBG1;
                checkBox_editBG2.Checked = savedEditBG2;
            }
            if (changedLayer != checkBox_editCLP) checkBox_editCLP.Checked = savedEditCLP;
        }
        settingStampLayers = false;

        if (enable) { RefreshStampPanel(); }
        UpdateLayerMoveControls();

        Rectangle prev = roomView.redRect;
        ResizeRedCursor();
        roomView.Invalidate(Draw.Union(prev, roomView.redRect));
    }

    private void LeaveStampModeOnLayerChange(OptionCheckBox changed)
    {
        if (!settingStampLayers) { SetStampMode(false, changed); }
    }

    private void PlaceSelectedStamp()
    {
        if (selectedStamp == null || selectedStamp.IsEmpty) return;

        Sound.PlaySound("bg1.wav");
        Sound.PlaySound("clip.wav");
        PerformAction(new PlaceStamp(room.backgrounds, selectedStamp.Blocks, roomCursor, checkBox_stampIgnoreEmpty.Checked));
    }

    private void button_editStamps_Click(object sender, RoutedEventArgs e)
    {
        if (room == null) return;
        int index = stampList_room.SelectedIndex;
        OpenStampEditor(room.tileset.number, index >= 0 ? listedStampIndices[index] : -1);
    }

    private void menuItem_stampEditor_Click(object sender, RoutedEventArgs e)
    {
        if (room == null) return;
        OpenStampEditor(room.tileset.number, -1);
    }

    public void OpenStampEditor(byte tileset, int stampIndex)
    {
        foreach (Window form in WindowManager.OpenWindows.ToList())
        {
            if (form is FormStampEditor editor)
            {
                editor.Open(tileset, stampIndex);
                editor.Activate();
                return;
            }
        }
        ShowForm(new FormStampEditor(this, tileset, stampIndex));
    }
}

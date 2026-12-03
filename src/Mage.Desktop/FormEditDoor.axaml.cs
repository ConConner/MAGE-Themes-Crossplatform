#pragma warning disable CS0414 // foundAdjacent is assigned but unused (same as the original)
using mage.Actions.RoomEditor;
using Avalonia.Controls;
using Avalonia.Interactivity;
using mage.UI;
using mage.Platform;
using System;
using System.Collections.Generic;
using DialogResult = mage.Platform.DialogResult;
using MessageBox = mage.Platform.MessageBox;
using Point = System.Drawing.Point;

namespace mage
{
    /// <summary>Port of <c>mage/FormEditDoor.cs</c>.</summary>
    public partial class FormEditDoor : Window
    {
        private struct AdjacentDoor
        {
            public Door Door { get; set; }
            public Room Room { get; set; }
            public int RoomDoorNumber { get; set; }
        }

        // fields
        private int doorNum;
        private string[] areaNames;

        private FormMain main;
        private ByteStream romStream;
        private Room room;
        private Status status;
        private bool onEdge => doorPosition != DoorPosition.None;
        private DoorPosition doorPosition => room.doorList[doorNum].EdgePosition();
        private bool loading;
        AdjacentDoor adjacentDoor;
        bool foundAdjacent = false;

        public FormEditDoor() { InitializeComponent(); }   // XAML loader

        // constructor
        public FormEditDoor(FormMain main, int doorNum)
        {
            InitializeComponent();

            this.main = main;
            this.romStream = ROM.Stream;
            this.doorNum = doorNum;

            this.room = main.Room;

            Initialize();
            if (onEdge) CheckForAutoConnect();
        }

        private void Initialize()
        {
            status = StatusAdapter.Create(statusLabel_changes, button_apply);
            status.LoadNew();
            loading = true;

            Door door = room.doorList[doorNum];

            // type (the first three come from the designer in the original)
            comboBox_type.Items.Add("Area connection");
            comboBox_type.Items.Add("No hatch");
            comboBox_type.Items.Add("Open hatch");
            if (Version.IsMF)
            {
                comboBox_type.Items.Add("Hatch (can lock)");
            }
            else
            {
                comboBox_type.Items.Add("Closed hatch");
                comboBox_type.Items.Add("Remove mother ship");
                comboBox_type.Items.Add("Set mother ship");
            }
            comboBox_type.SelectedIndex = (door.type & 0xF) - 1;
            checkBox_event.IsChecked = ((door.type & 0x20) != 0);
            checkBox_location.IsChecked = ((door.type & 0x40) != 0);

            // other values
            textBox_width.Text = Hex.ToString(door.xEnd - door.xStart + 1);
            textBox_height.Text = Hex.ToString(door.yEnd - door.yStart + 1);
            textBox_ownerRoom.Text = Hex.ToString(door.srcRoom);
            textBox_connectedDoor.Text = Hex.ToString(door.dstDoor);
            textBox_xExitDistance.Text = Hex.ToString(door.xExitDistance);
            textBox_yExitDistance.Text = Hex.ToString(door.yExitDistance);

            DisplayInfo(door);

            loading = false;
        }

        private void CheckForAutoConnect()
        {
            Door srcDoor = room.doorList[doorNum];

            //Check if a door exists, thats on the opposite edge of a screen, next to this screen
            Point srcScreen = srcDoor.ScreenCoordinatesFixed(room);
            int srcScreenX = room.header.mapX + srcScreen.X; //The screen coordinates of the current screen
            int srcScreenY = room.header.mapY + srcScreen.Y; //

            //Setting the direction in which to check
            int xOffset = doorPosition == DoorPosition.Left ? -1 : doorPosition == DoorPosition.Right ? 1 : 0;
            int yOffset = doorPosition == DoorPosition.Top ? -1 : doorPosition == DoorPosition.Down ? 1 : 0;

            //Screen coordinates where to check for doors
            int goalScreenX = srcScreenX + xOffset;
            int goalScreenY = srcScreenY + yOffset;

            //Get list of rooms that include the goal screen
            List<Room> rooms = new();
            for (byte room = 0; room < Version.RoomsPerArea[srcDoor.areaID]; room++)
            {
                try
                {
                    Room r = new Room(srcDoor.areaID, room);
                    if (r.Contains(goalScreenX, goalScreenY)) rooms.Add(r);
                }
                catch {}
            }

            //Check each room if they contain a door on the goal screen
            foreach (Room room in rooms)
            {
                //Get relative screen coordinate in the room
                int checkScreenX = goalScreenX - room.header.mapX;
                int checkScreenY = goalScreenY - room.header.mapY;
                
                //Loop through every door from that room
                for (int i = 0; i < room.doorList.NumOfDoors; i++)
                {
                    Door d = room.doorList[i];

                    //Check if door exists on goal Screen
                    Point doorCoord = d.ScreenCoordinatesFixed(room);
                    if (doorCoord.X != checkScreenX || doorCoord.Y != checkScreenY) continue;

                    DoorPosition opposite = DoorPosition.None;
                    if (doorPosition == DoorPosition.Left) opposite = DoorPosition.Right;
                    if (doorPosition == DoorPosition.Right) opposite = DoorPosition.Left;
                    if (doorPosition == DoorPosition.Top) opposite = DoorPosition.Down;
                    if (doorPosition == DoorPosition.Down) opposite = DoorPosition.Top;

                    if (d.EdgePosition() == opposite)
                    {
                        lbl_door_found.Text = "Adjacent Door found:";
                        adjacentDoor = new AdjacentDoor()
                        {
                            Door = d,
                            Room = room,
                            RoomDoorNumber = i
                        };
                        grp_setup.IsEnabled = true;
                        foundAdjacent = true;
                    }
                }
            }
        }

        private void DisplayInfo(Door src)
        {
            areaNames = Version.AreaNames;
            label_srcArea.Text = areaNames[src.areaID];
            label_srcRoom.Text = Hex.ToString(src.srcRoom);
            label_srcDoor.Text = Hex.ToString(src.doorNum);

            Door dst = DoorData.GetDestinationDoor(src);
            if (dst != null)
            {
                label_dstArea.Text = areaNames[dst.areaID];
                label_dstRoom.Text = Hex.ToString(dst.srcRoom);
                label_dstDoor.Text = Hex.ToString(src.dstDoor);
            }
            else
            {
                label_dstArea.Text = "–";
                label_dstRoom.Text = "–";
                label_dstDoor.Text = "–";
            }
        }

        private void ValueChanged(object sender, RoutedEventArgs e)
        {
            if (status != null && !loading) { status.ChangeMade(); }
        }

        private void ValueChangedSel(object sender, SelectionChangedEventArgs e) => ValueChanged(sender, (RoutedEventArgs)e);

        private void ValueChangedText(object sender, TextChangedEventArgs e) => ValueChanged(sender, (RoutedEventArgs)e);

        private void button_apply_Click(object sender, RoutedEventArgs e)
        {
            bool badArea = false;
            bool badEvent = false;
            bool badLocation = false;
            bool badDst = false;

            try
            {
                Door d = (Door)room.doorList[doorNum].Copy();

                int type;
                if (checkBox_event.IsChecked == true) { type = 0x20; }
                else { type = 0x10; }
                if (checkBox_location.IsChecked == true) { type |= 0x40; }
                type |= (comboBox_type.SelectedIndex + 1);

                d.type = (byte)type;
                d.dstDoor = Hex.ToByte(textBox_connectedDoor.Text);
                d.xExitDistance = Hex.ToByte(textBox_xExitDistance.Text);
                d.yExitDistance = Hex.ToByte(textBox_yExitDistance.Text);

                // update owner room
                byte srcRoom = Hex.ToByte(textBox_ownerRoom.Text);
                if (srcRoom != d.srcRoom)
                {
                    // set room and move to upper left corner
                    d.srcRoom = srcRoom;
                    d.xEnd -= d.xStart;
                    d.yEnd -= d.yStart;
                    d.xStart = 0; d.yStart = 0;
                }
                else
                {
                    byte width = Hex.ToByte(textBox_width.Text);
                    byte height = Hex.ToByte(textBox_height.Text);
                    if (width == 0 || height == 0)
                    {
                        throw new FormatException("Width and height must be greater than 0.");
                    }
                    d.xEnd = (byte)(d.xStart + width - 1);
                    d.yEnd = (byte)(d.yStart + height - 1);
                }

                // check area connection
                byte dstArea = d.areaID;
                if ((d.type & 0xF) == 1)
                {
                    dstArea = DoorData.FindAreaConnection(d);
                    if (dstArea == 0xFF)
                    {
                        badArea = true;
                        dstArea = d.areaID;
                    }

                    // check not also event connection
                    if (checkBox_event.IsChecked == true)
                    {
                        string message = "A door cannot be an area connection and an event connection.";
                        message += " Only the area connection will apply.";
                        MessageBox.Show(message, "Warning", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    }
                }

                // check event connection
                if (checkBox_event.IsChecked == true)
                {
                    // check if code changes have been applied
                    Patch p = Version.DoorEventCode;
                    if (!p.IsApplied())
                    {
                        p.Apply();
                    }

                    // TODO: move?
                    int offset = Version.DoorEventsOffset;
                    int numDoorEvents = Version.NumOfDoorEvents;
                    bool found = false;

                    for (int i = 0; i < numDoorEvents; i++)
                    {
                        if (d.areaID == romStream.Read8(offset) && d.doorNum == romStream.Read8(offset + 1))
                        {
                            found = true;
                            break;
                        }
                        offset += 4;
                    }

                    if (!found) { badEvent = true; }
                }

                // check location name
                if (checkBox_location.IsChecked == true)
                {
                    // check if code changes have been applied
                    Patch p = Version.LocationNameCode;
                    if (!p.IsApplied())
                    {
                        p.Apply();
                    }

                    // TODO: move?
                    int offset = Version.LocationNamesOffset;
                    bool found = false;

                    for (int i = 0; i < 0x100; i++)
                    {
                        byte currArea = romStream.Read8(offset);
                        if (currArea == 0xFF) { break; }

                        if (d.areaID == currArea && d.srcRoom == romStream.Read8(offset + 1))
                        {
                            found = true;
                            break;
                        }
                        offset += 3;
                    }

                    if (!found) { badLocation = true; }
                }

                // update source info
                label_srcArea.Text = areaNames[d.areaID];
                label_srcRoom.Text = Hex.ToString(d.srcRoom);
                label_srcDoor.Text = Hex.ToString(d.doorNum);

                // update destination
                Door dst = DoorData.GetDoor(dstArea, d.dstDoor);
                if (dst != null)
                {
                    // update connected room
                    if (checkBox_autoConnect.IsChecked == true && !badArea)
                    {
                        dst.dstDoor = d.doorNum;
                        dst.Edited = true;
                    }

                    label_dstArea.Text = areaNames[dst.areaID];
                    label_dstRoom.Text = Hex.ToString(dst.srcRoom);
                    label_dstDoor.Text = Hex.ToString(d.dstDoor);
                }
                else
                {
                    badDst = true;
                    label_dstArea.Text = "–";
                    label_dstRoom.Text = "–";
                    label_dstDoor.Text = "–";
                }

                EditRoomObject a = new EditRoomObject(d, doorNum, false);
                main.PerformAction(a);
                status.Save();
            }
            catch (Exception ex)
            {
                MessageBox.Show("One of the values entered was not valid.\n\n" + ex.Message,
                    "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
                return;
            }

            // check for problems
            if (badDst)
            {
                string message = "The connected door does not exist.";
                if (checkBox_autoConnect.IsChecked == true)
                {
                    message += "\n\nDoor could not be automatically connected.";
                }
                MessageBox.Show(message, "Warning", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
            else if (badArea)
            {
                string message = "An area connection could not be found for this door.";
                if (checkBox_autoConnect.IsChecked == true)
                {
                    message += "\n\nDoor could not be automatically connected.";
                }
                message += "\n\nWould you like to add one now?";
                var result = MessageBox.Show(message, "Warning", MessageBoxButtons.YesNo, MessageBoxIcon.Warning);
                if (result == DialogResult.Yes)
                {
                    FormConnection form = new FormConnection(main, 0);
                    form.Show();
                }
            }
            else if (badEvent)
            {
                string message = "An event based connection could not be found for this door.";
                message += "\n\nWould you like to add one now?";
                var result = MessageBox.Show(message, "Warning", MessageBoxButtons.YesNo, MessageBoxIcon.Warning);
                if (result == DialogResult.Yes)
                {
                    FormConnection form = new FormConnection(main, 1);
                    form.Show();
                }
            }
            else if (badLocation)
            {
                string message = "A location name could not be found for this room.";
                message += "\n\nWould you like to add one now?";
                var result = MessageBox.Show(message, "Warning", MessageBoxButtons.YesNo, MessageBoxIcon.Warning);
                if (result == DialogResult.Yes)
                {
                    FormConnection form = new FormConnection(main, 2);
                    form.Show();
                }
            }
        }

        private void button_close_Click(object sender, RoutedEventArgs e)
        {
            Close();
        }

        private void checkBox_autoConnect_CheckedChanged(object sender, RoutedEventArgs e)
        {
            if (checkBox_autoConnect.IsChecked != true) return;
            ValueChanged(sender, e);
        }

        private void button_preset_x_Click(object sender, RoutedEventArgs e)
        {
            var Dialog = new FormEditDoorPresets(true);
            if (Dialog.ShowDialogSync(this) != DialogResult.OK) return;
            textBox_xExitDistance.Text = Hex.ToString(Dialog.Result);
        }

        private void button_preset_y_Click(object sender, RoutedEventArgs e)
        {
            var Dialog = new FormEditDoorPresets(false);
            if (Dialog.ShowDialogSync(this) != DialogResult.OK) return;
            textBox_yExitDistance.Text = Hex.ToString(Dialog.Result);
        }

        private void btn_setup_Click(object sender, RoutedEventArgs e)
        {
            //Apply changes to the door first
            checkBox_autoConnect.IsChecked = false;
            button_apply_Click(sender, e);

            Door srcDoor = room.doorList[doorNum].Copy() as Door;
            Door dstDoor = adjacentDoor.Door;

            //Create link between them
            srcDoor.dstDoor = dstDoor.doorNum;
            dstDoor.dstDoor = srcDoor.doorNum;

            //Setting same type
            dstDoor.type = srcDoor.type;

            //Set exit distance
            byte currentExitDistance = srcDoor.xExitDistance = Hex.ToByte(textBox_xExitDistance.Text);
            dstDoor.xExitDistance =  (byte)(0xFF - currentExitDistance + 1);
            currentExitDistance = dstDoor.yExitDistance = Hex.ToByte(textBox_yExitDistance.Text);
            dstDoor.yExitDistance = (byte)(0xFF - currentExitDistance + 1);

            EditRoomObject src = new EditRoomObject(srcDoor, doorNum, false);
            main.PerformAction(src);
            EditRoomObject dst = new EditRoomObject(dstDoor, adjacentDoor.RoomDoorNumber, false);
            dst.Do(adjacentDoor.Room);
            status.Save();
            UpdateInfoText(srcDoor, dstDoor);
        }

        private void btn_auto_link_Click(object sender, RoutedEventArgs e)
        {
            //Apply changes to the door first
            checkBox_autoConnect.IsChecked = false;
            button_apply_Click(sender, e);

            Door srcDoor = room.doorList[doorNum].Copy() as Door;
            Door dstDoor = adjacentDoor.Door;

            //Create link between them
            srcDoor.dstDoor = dstDoor.doorNum;
            dstDoor.dstDoor = srcDoor.doorNum;

            EditRoomObject src = new EditRoomObject(srcDoor, doorNum, false);
            main.PerformAction(src);
            EditRoomObject dst = new EditRoomObject(dstDoor, adjacentDoor.RoomDoorNumber, false);
            dst.Do(adjacentDoor.Room);
            status.Save();
            UpdateInfoText(srcDoor, dstDoor);
        }

        private void UpdateInfoText(Door src, Door dst)
        {
            label_dstArea.Text = areaNames[dst.areaID];
            label_dstRoom.Text = Hex.ToString(dst.srcRoom);
            label_dstDoor.Text = Hex.ToString(src.dstDoor);

            label_srcArea.Text = areaNames[src.areaID];
            label_srcRoom.Text = Hex.ToString(src.srcRoom);
            label_srcDoor.Text = Hex.ToString(src.doorNum);
        }
    }
}
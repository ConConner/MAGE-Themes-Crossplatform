using Avalonia.Controls;
using Avalonia.Interactivity;
using mage.Platform;
using mage.UI;
using System;
using System.Collections.Generic;

namespace mage
{
    public partial class FormAdd : Window
    {
        // fields
        private FormMain main;
        private ByteStream romStream;
        private readonly bool[] tabInitialized = new bool[6];   // original: TabPage.Tag
        private bool constructing = true;

        /// <summary>Only for the XAML runtime loader / previewer – use the constructor with arguments.</summary>
        public FormAdd() { InitializeComponent(); }

        // constructor
        public FormAdd(FormMain main, int tab) : this()
        {
            this.main = main;
            this.romStream = ROM.Stream;

            // original event wiring of the designer (done here so nothing fires while the XAML is loaded)
            tabControl.SelectionChanged += tabControl_SelectedIndexChanged;
            comboBox_bg.SelectionChanged += comboBox_bg_SelectedIndexChanged;
            comboBox_roomCopyArea.SelectionChanged += comboBox_roomCopyArea_SelectedIndexChanged;
            foreach (RadioButton rb in new[] { radioButton_bgBlank, radioButton_bgCopy, radioButton_enemyBlank, radioButton_enemyCopy,
                radioButton_roomBlank, radioButton_roomCopy, radioButton_tilesetBlank, radioButton_tilesetCopy,
                radioButton_spritesetBlank, radioButton_spritesetCopy, radioButton_animBlank, radioButton_animCopy })
            {
                rb.IsCheckedChanged += radioButton_option_CheckedChanged;
            }
            foreach (RadioButton rb in new[] { radioButton_animTileset, radioButton_animGfx, radioButton_animPalette })
            {
                rb.IsCheckedChanged += radioButton_animation_CheckedChanged;
            }

            constructing = false;
            tabControl.SelectedIndex = tab;
            InitializeTab();
        }

        private void tabControl_SelectedIndexChanged(object sender, SelectionChangedEventArgs e)
        {
            // the event also bubbles up from the combo boxes inside the tabs
            if (e.Source != tabControl) return;
            InitializeTab();
        }

        private void InitializeTab()
        {
            int tab = tabControl.SelectedIndex;
            if (tab < 0) return;

            // check to enable add button
            switch (tab)
            {
                case 0:  // background
                    button_add.IsEnabled = radioButton_bgBlank.IsChecked == true || radioButton_bgCopy.IsChecked == true;
                    break;
                case 1:  // room sprites
                    button_add.IsEnabled = radioButton_enemyBlank.IsChecked == true || radioButton_enemyCopy.IsChecked == true;
                    break;
                case 2:  // room
                    button_add.IsEnabled = radioButton_roomBlank.IsChecked == true || radioButton_roomCopy.IsChecked == true;
                    break;
                case 3:  // tileset
                    button_add.IsEnabled = radioButton_tilesetBlank.IsChecked == true || radioButton_tilesetCopy.IsChecked == true;
                    break;
                case 4:  // spriteset
                    button_add.IsEnabled = radioButton_spritesetBlank.IsChecked == true || radioButton_spritesetCopy.IsChecked == true;
                    break;
                case 5:  // animation
                    button_add.IsEnabled = radioButton_animBlank.IsChecked == true || radioButton_animCopy.IsChecked == true;
                    break;
            }

            if (tabInitialized[tab]) { return; }

            switch (tab)
            {
                case 0:  // background
                    comboBox_bg.SelectedIndex = 0;
                    break;
                case 1:  // room sprites
                    comboBox_enemySet.SelectedIndex = 0;
                    break;
                case 2:  // room
                    foreach (string name in Version.AreaNames) comboBox_roomArea.Items.Add(name);
                    comboBox_roomArea.SelectedIndex = 0;
                    foreach (string name in Version.AreaNames) comboBox_roomCopyArea.Items.Add(name);
                    comboBox_roomCopyArea.SelectedIndex = 0;
                    break;
                case 3:  // tileset
                    AdjustNumOfItems(comboBox_tileset, Version.NumOfTilesets);
                    break;
                case 4:  // spriteset
                    AdjustNumOfItems(comboBox_spriteset, Version.NumOfSpritesets);
                    break;
                case 5:  // animation
                    radioButton_animTileset.IsChecked = true;
                    break;
            }

            tabInitialized[tab] = true;
        }

        // background
        private void comboBox_bg_SelectedIndexChanged(object sender, SelectionChangedEventArgs e)
        {
            switch (comboBox_bg.SelectedIndex)
            {
                case 1:
                case 2:
                case 4:
                    radioButton_bgRLE.IsEnabled = true;
                    radioButton_bgLZ77.IsEnabled = false;
                    radioButton_bgRLE.IsChecked = true;
                    break;
                case 0:
                    radioButton_bgRLE.IsEnabled = true;
                    radioButton_bgLZ77.IsEnabled = true;
                    radioButton_bgRLE.IsChecked = true;
                    break;
                case 3:
                    radioButton_bgRLE.IsEnabled = false;
                    radioButton_bgLZ77.IsEnabled = true;
                    radioButton_bgLZ77.IsChecked = true;
                    break;
            }
        }

        private void AddBackground()
        {
            Room room = main.Room;
            bool rle = radioButton_bgRLE.IsChecked == true;

            int offset;
            if (radioButton_bgBlank.IsChecked == true)
            {
                // blank data
                if (rle)
                {
                    offset = Add.BlankBgRLE(room.Width, room.Height);
                }
                else
                {
                    offset = Add.BlankBgLZ77();
                }
            }
            else
            {
                // copy
                try
                {
                    offset = Hex.ToInt(textBox_bgOffset.Text);
                }
                catch (Exception ex)
                {
                    DisplayError(ex.Message);
                    return;
                }
                if (rle)
                {
                    offset = Add.BgRleCopy(offset);
                }
            }

            // fix property
            Header.FixBgProp(room.AreaID, room.RoomID, comboBox_bg.SelectedIndex, rle);

            // get background pointer
            int ptr = Header.GetBgPointer(room.AreaID, room.RoomID, comboBox_bg.SelectedIndex);

            romStream.WritePtr(ptr, offset);

            if (rle)
            {
                Layer layer = (Layer)comboBox_bg.SelectedIndex;
                ROM.RemoveBG(room.AreaID, room.RoomID, layer);
            }

            main.ReloadRoom(true);
        }

        // room sprites
        private void AddRoomSprites()
        {
            Room room = main.Room;

            int offset;
            if (radioButton_enemyBlank.IsChecked == true)
            {
                // blank
                offset = Add.BlankEnemySet();
            }
            else
            {
                // copy
                try
                {
                    offset = Hex.ToInt(textBox_enemyOffset.Text);
                }
                catch (Exception ex)
                {
                    DisplayError(ex.Message);
                    return;
                }
                offset = Add.EnemySetCopy(offset);
            }

            // get enemyset pointer
            int ptr = romStream.ReadPtr(Version.AreaHeaderOffset + room.AreaID * 4) + (room.RoomID * 0x3C);
            ptr += (0x20 + comboBox_enemySet.SelectedIndex * 8);

            romStream.WritePtr(ptr, offset);
            main.ReloadRoom(true);
        }

        // room
        private void comboBox_roomCopyArea_SelectedIndexChanged(object sender, SelectionChangedEventArgs e)
        {
            int area = comboBox_roomCopyArea.SelectedIndex;
            if (area < 0) return;
            int numOfRooms = Version.RoomsPerArea[area];
            AdjustNumOfItems(comboBox_roomCopyRoom, numOfRooms);
        }

        private void AddRoom()
        {
            byte area = (byte)comboBox_roomArea.SelectedIndex;
            byte numRooms = Version.RoomsPerArea[area];
            if (numRooms >= 0xFF)
            {
                DisplayLimitError(Version.AreaNames[area] + " room");
                return;
            }

            if (radioButton_roomBlank.IsChecked == true)
            {
                byte width, height;
                bool inScreens = chb_screens.IsChecked == true;
                try
                {
                    // get width and height
                    width = Hex.ToByte(textBox_roomWidth.Text);
                    height = Hex.ToByte(textBox_roomHeight.Text);
                    if (inScreens)
                    {
                        width = (byte)(width * 15 + 4);
                        height = (byte)(height * 10 + 4);
                    }
                    // check if valid
                    Room.CheckValidSize(width, height);
                }
                catch (Exception ex)
                {
                    DisplayError(ex.Message);
                    return;
                }

                Add.BlankRoom(area, width, height);
            }
            else if (radioButton_roomCopy.IsChecked == true)
            {
                byte copyArea = (byte)comboBox_roomCopyArea.SelectedIndex;
                byte copyRoom = (byte)comboBox_roomCopyRoom.SelectedIndex;
                Add.RoomCopy(area, copyArea, copyRoom);
            }

            main.LoadAddedRoom(area);
            main.Activate();   // original: main.Focus()
        }

        // tileset
        private void AddTileset()
        {
            byte numTilesets = Version.NumOfTilesets;
            if (numTilesets >= 0xFF)
            {
                DisplayLimitError("Tileset");
                return;
            }

            if (radioButton_tilesetBlank.IsChecked == true)
            {
                Add.BlankTileset();
            }
            else if (radioButton_tilesetCopy.IsChecked == true)
            {
                byte tsNum = (byte)comboBox_tileset.SelectedIndex;
                Add.TilesetCopy(tsNum);
            }

            FormMain.FindOpenForm(typeof(FormTileset), true);
            FormTileset form = new FormTileset(main, numTilesets);
            form.Show();
        }

        // spriteset
        private void AddSpriteset()
        {
            byte numSpritesets = Version.NumOfSpritesets;
            if (numSpritesets >= 0xFF)
            {
                DisplayLimitError("Spriteset");
                return;
            }

            if (radioButton_spritesetBlank.IsChecked == true)
            {
                Add.BlankSpriteset();
            }
            else if (radioButton_spritesetCopy.IsChecked == true)
            {
                byte ssNum = (byte)comboBox_spriteset.SelectedIndex;
                Add.SpritesetCopy(ssNum);
            }

            FormMain.FindOpenForm(typeof(FormSpriteset), true);
            FormSpriteset form = new FormSpriteset(main, numSpritesets);
            form.Show();
        }

        // animation
        private void radioButton_animation_CheckedChanged(object sender, RoutedEventArgs e)
        {
            // only react to the radio button that became checked (WinForms raised the event for both, the list is rebuilt anyway)
            bool hasStates = radioButton_animCopy.IsChecked != true && radioButton_animTileset.IsChecked != true;
            label_animationStates.IsVisible = textBox_animationState.IsVisible = hasStates;
            textBox_animationState.Text = "1";

            if (radioButton_animTileset.IsChecked == true)
            {
                AdjustNumOfItems(comboBox_animNum, Version.NumOfAnimTilesets);
            }
            else if (radioButton_animGfx.IsChecked == true)
            {
                AdjustNumOfItems(comboBox_animNum, Version.NumOfAnimGfx);
            }
            else if (radioButton_animPalette.IsChecked == true)
            {
                AdjustNumOfItems(comboBox_animNum, Version.NumOfAnimPalettes);
            }
        }

        private void AddAnimation()
        {
            byte animNum = (byte)comboBox_animNum.SelectedIndex;
            int window = 0;
            int number = 0;

            if (radioButton_animTileset.IsChecked == true)
            {
                window = 0;
                number = Version.NumOfAnimTilesets;
                if (number >= 0xFF)
                {
                    DisplayLimitError("Animated tileset");
                    return;
                }

                if (radioButton_animBlank.IsChecked == true)
                {
                    Add.BlankAnimTileset();
                }
                else if (radioButton_animCopy.IsChecked == true)
                {
                    Add.AnimTilesetCopy(animNum);
                }
            }
            else if (radioButton_animGfx.IsChecked == true)
            {
                window = 1;
                number = Version.NumOfAnimGfx;
                if (number >= 0xFF)
                {
                    DisplayLimitError("Animated graphics");
                    return;
                }

                if (radioButton_animBlank.IsChecked == true)
                {
                    byte states = 1;
                    try
                    {
                        states = Hex.ToByte(textBox_animationState.Text);
                        states = Math.Max(Math.Min(states, (byte)0xFF), (byte)1);
                    }
                    catch
                    {
                        DisplayError("Input number of states is invalid.");
                        return;
                    }

                    Add.BlankAnimGfx(states);
                }
                else if (radioButton_animCopy.IsChecked == true)
                {
                    Add.AnimGfxCopy(animNum);
                }
            }
            else if (radioButton_animPalette.IsChecked == true)
            {
                window = 2;
                number = Version.NumOfAnimPalettes;
                if (number >= 0xFF)
                {
                    DisplayLimitError("Animated palette");
                    return;
                }

                if (radioButton_animBlank.IsChecked == true)
                {
                    byte states = 1;
                    try
                    {
                        states = Hex.ToByte(textBox_animationState.Text);
                        states = Math.Max(Math.Min(states, (byte)0xF), (byte)1);
                    }
                    catch
                    {
                        DisplayError("Input number of states is invalid.");
                        return;
                    }

                    Add.BlankAnimPalette(states);
                }
                else if (radioButton_animCopy.IsChecked == true)
                {
                    Add.AnimPaletteCopy(animNum);
                }
            }

            FormMain.FindOpenForm(typeof(FormAnimation), true);
            FormAnimation form = new FormAnimation(main, window, number);
            form.Show();
        }


        private void AdjustNumOfItems(ComboBox comboBox, int newNum)
        {
            int currNum = comboBox.Items.Count;
            if (newNum > currNum)
            {
                for (int i = currNum; i < newNum; i++)
                {
                    comboBox.Items.Add(Hex.ToString(i));
                }
            }
            else if (newNum < currNum)
            {
                for (int i = currNum - 1; i >= newNum; i--)
                {
                    comboBox.Items.RemoveAt(i);
                }
            }

            comboBox.SelectedIndex = 0;
        }

        private void radioButton_option_CheckedChanged(object sender, RoutedEventArgs e)
        {
            if (constructing) return;
            button_add.IsEnabled = true;

            bool hasStates = radioButton_animCopy.IsChecked != true && radioButton_animTileset.IsChecked != true;
            label_animationStates.IsVisible = textBox_animationState.IsVisible = hasStates;
        }

        private void DisplayError(string message)
        {
            MessageBox.Show("One of the values entered was not valid.\n\n" + message,
                        "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }

        private void DisplayLimitError(string dataType)
        {
            string text = dataType + " limit reached. No more can be added.";
            MessageBox.Show(text, "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }

        private void button_add_Click(object sender, RoutedEventArgs e)
        {
            switch (tabControl.SelectedIndex)
            {
                case 0:
                    AddBackground();
                    break;
                case 1:
                    AddRoomSprites();
                    break;
                case 2:
                    AddRoom();
                    break;
                case 3:
                    AddTileset();
                    break;
                case 4:
                    AddSpriteset();
                    break;
                case 5:
                    AddAnimation();
                    break;
            }
        }

        private void button_close_Click(object sender, RoutedEventArgs e)
        {
            Close();
        }
    }
}

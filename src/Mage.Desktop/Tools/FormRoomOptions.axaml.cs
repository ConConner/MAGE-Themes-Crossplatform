using Avalonia.Controls;
using Avalonia.Interactivity;
using mage.Platform;
using mage.Theming;
using mage.UI;
using System;
using DialogResult = mage.Platform.DialogResult;
using MessageBox = mage.Platform.MessageBox;

namespace mage
{
    /// <summary>Port of <c>mage/Tools/FormRoomOptions.cs</c>: clear data of the room / resize the room.</summary>
    public partial class FormRoomOptions : MageDialog
    {
        // fields
        private FormMain main;
        private Room room;
        private bool updatedScreenBoxes = false;
        private bool updatedBlocksBoxes = false;

        public FormRoomOptions() { InitializeComponent(); }   // XAML loader

        // constructor
        public FormRoomOptions(FormMain main)
        {
            InitializeComponent();

            this.main = main;
            this.room = main.Room;
            Initialize();
        }

        private void Initialize()
        {
            checkBox_bg0.IsEnabled = room.BG0.IsRLE;
            checkBox_bg1.IsEnabled = room.BG1.IsRLE;
            checkBox_bg2.IsEnabled = room.BG2.IsRLE;

            textbox_screenX.TextChanged += textbox_screenX_TextChanged;
            textbox_screenY.TextChanged += textbox_screenY_TextChanged;
            textBox_width.Text = Hex.ToString(room.Width);   // (the screen boxes are filled by the TextChanged handlers once wired)
            textBox_height.Text = Hex.ToString(room.Height);
        }

        private void UpdateTextScreen(TextBox textBox, TextBox label, int size)
        {
            updatedScreenBoxes = true;
            try
            {
                double screen = Hex.ToByte(textBox.Text);
                screen = Math.Round((screen - 4) / size, 4);
                label.Text = Hex.ToString((int)screen);
                if (screen % 1 == 0 & screen > 0)
                {
                    label.Foreground = ThemeSwitcher.ProjectTheme.TextColor.ToBrush();
                }
                else
                {
                    label.Foreground = ThemeSwitcher.ProjectTheme.AccentColor.ToBrush();
                }
            }
            catch
            {
                label.Text = "–";
                label.Foreground = ThemeSwitcher.ProjectTheme.AccentColor.ToBrush();
            }
            updatedScreenBoxes = false;
        }

        private void UpdateTextBlocks(TextBox textBox, TextBox label, int size)
        {
            updatedBlocksBoxes = true;
            try
            {
                textBox.Foreground = ThemeSwitcher.ProjectTheme.TextColor.ToBrush();
                int blocks = Hex.ToByte(textBox.Text);
                blocks = blocks * size + 4;
                label.Text = Hex.ToString(blocks);
            }
            catch
            {
                label.Text = "0";
                textBox.Foreground = ThemeSwitcher.ProjectTheme.AccentColor.ToBrush();
            }
            updatedBlocksBoxes = false;
        }

        private void textBox_width_TextChanged(object sender, TextChangedEventArgs e)
        {
            if (updatedBlocksBoxes) return;
            UpdateTextScreen(textBox_width, textbox_screenX, 15);
        }

        private void textBox_height_TextChanged(object sender, TextChangedEventArgs e)
        {
            if (updatedBlocksBoxes) return;
            UpdateTextScreen(textBox_height, textbox_screenY, 10);
        }

        private void button_clearBG_Click(object sender, RoutedEventArgs e)
        {
            if (checkBox_bg0.Checked)
            {
                room.BG0.Clear();
                checkBox_bg0.Checked = false;
            }
            if (checkBox_bg1.Checked)
            {
                room.BG1.Clear();
                checkBox_bg1.Checked = false;
            }
            if (checkBox_bg2.Checked)
            {
                room.BG2.Clear();
                checkBox_bg2.Checked = false;
            }
            if (checkBox_clip.Checked)
            {
                room.Clip.Clear();
                checkBox_clip.Checked = false;
            }

            if (checkBox_sprites.Checked)
            {
                foreach (EnemyList l in room.enemyLists) l?.Clear();
                checkBox_sprites.Checked = false;
            }

            if (checkBox_doors.Checked)
            {
                room.doorList.Clear();
                checkBox_doors.Checked = false;
            }

            if (checkBox_scrolls.Checked)
            {
                room.scrollList.Clear();
                checkBox_scrolls.Checked = false;
            }

            chb_all.Checked = false;

            Sound.PlaySound("clear.wav");

            main.ReloadRoom(true);
            room = main.Room;
            main.UpdateUiAfterClear();
        }

        private void button_resize_Click(object sender, RoutedEventArgs e)
        {
            // get width and height
            byte width, height;
            try
            {
                width = Hex.ToByte(textBox_width.Text);
                height = Hex.ToByte(textBox_height.Text);
            }
            catch (Exception ex)
            {
                MessageBox.Show("One of the values entered was not valid.\n\n" + ex.Message,
                    "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
                return;
            }

            // check if valid
            try
            {
                Room.CheckValidSize(width, height);
            }
            catch (ArgumentOutOfRangeException ex)
            {
                MessageBox.Show(ex.Message, "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
                return;
            }

            room.backgrounds.ResizeRoom(width, height);
            main.ReloadRoom(true);
            room = main.Room;
        }

        private void button_close_Click(object sender, RoutedEventArgs e) => Close();

        private void textbox_screenX_TextChanged(object sender, TextChangedEventArgs e)
        {
            if (updatedScreenBoxes) return;
            UpdateTextBlocks(sender as TextBox, textBox_width, 15);
        }

        private void textbox_screenY_TextChanged(object sender, TextChangedEventArgs e)
        {
            if (updatedScreenBoxes) return;
            UpdateTextBlocks(sender as TextBox, textBox_height, 10);
        }

        private void chb_all_CheckedChanged(object sender, RoutedEventArgs e)
        {
            foreach (OptionCheckBox c in new[] { checkBox_bg0, checkBox_bg1, checkBox_bg2, checkBox_clip, checkBox_sprites, checkBox_doors, checkBox_scrolls })
            {
                if (!c.IsEnabled) continue;
                c.Checked = chb_all.Checked;
            }
        }
    }
}

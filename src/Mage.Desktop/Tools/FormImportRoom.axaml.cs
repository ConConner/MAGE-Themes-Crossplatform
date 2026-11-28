using Avalonia.Interactivity;
using mage.Platform;
using mage.UI;
using System;
using System.IO;
using System.Text;

namespace mage
{
    public partial class FormImportRoom : MageDialog
    {
        // fields
        private string filename;
        private bool diffGame;
        private byte areaID;
        private byte roomID;

        private FormMain main;
        private Room room;

        /// <summary>Only for the XAML runtime loader / previewer – use the constructor with arguments.</summary>
        public FormImportRoom() { InitializeComponent(); }

        // constructor
        public FormImportRoom(FormMain main, string filename) : this()
        {
            AcceptButton = button_ok;
            CancelButton = button_cancel;

            this.main = main;
            this.room = main.Room;
            this.filename = filename;

            Initialize();
        }

        private void Initialize()
        {
            // check header
            byte[] headerArr = new byte[0x20];
            using (FileStream fs = File.Open(filename, FileMode.Open, FileAccess.Read))
            {
                // like BinaryReader.ReadBytes(0x20): fewer bytes when the file is shorter
                fs.Read(headerArr, 0, headerArr.Length);
            }

            string header = Encoding.ASCII.GetString(headerArr, 0, 0x10);
            if (!header.Contains("MAGE") || !header.Contains("ROOM"))
            {
                MessageBox.Show("Wrong file type. File is not a MAGE room.", "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
                Abort();
                return;
            }

            byte game = Convert.ToByte(!Version.IsMF);
            diffGame = (headerArr[0x10] != game);
            if (diffGame)
            {
                radioButton_original.IsEnabled = false;
                checkBox_convertClip.IsChecked = true;
            }
            else
            {
                checkBox_convertClip.IsEnabled = false;
                checkBox_sprites.IsChecked = true;
                checkBox_doors.IsChecked = true;
            }
            radioButton_current.IsChecked = true;
            checkBox_BGs.IsChecked = true;
            checkBox_scrolls.IsChecked = true;

            areaID = headerArr[0x11];
            roomID = headerArr[0x12];
        }

        private void button_ok_Click(object sender, RoutedEventArgs e)
        {
            if (radioButton_current.IsChecked == true)
            {
                areaID = room.AreaID;
                roomID = room.RoomID;
            }
            else
            {
                if (areaID >= Version.AreaNames.Length || roomID >= Version.RoomsPerArea[areaID])
                {
                    MessageBox.Show("Original room does not exist.",
                        "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
                    return;
                }
            }

            // import room
            bool[] items = new bool[4];
            items[0] = checkBox_BGs.IsChecked == true;
            items[1] = checkBox_sprites.IsChecked == true;
            items[2] = checkBox_doors.IsChecked == true;
            items[3] = checkBox_scrolls.IsChecked == true;
            bool shared = checkBox_preserveData.IsChecked != true;

            Room rm = new Room(areaID, roomID);
            byte[] data = File.ReadAllBytes(filename);
            ByteStream src = new ByteStream(data);
            try
            {
                rm.Import(src, items, diffGame, checkBox_convertClip.IsChecked == true, shared);
            }
            catch
            {
                MessageBox.Show("Room could not be imported. Data may be corrupt.\n\n",
                    "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
                Close();
                return;
            }

            // update current room if necessary
            if (room.AreaID == areaID && room.RoomID == roomID)
            {
                ToolsUi.SetMainRoom(main, rm);
                main.ReloadRoom(true);
            }

            DialogResult = DialogResult.OK;
        }

        private void button_cancel_Click(object sender, RoutedEventArgs e)
        {
            DialogResult = DialogResult.Cancel;
        }
    }
}

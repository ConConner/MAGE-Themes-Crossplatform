using Avalonia.Interactivity;
using mage.Platform;
using mage.UI;
using System;
using System.IO;
using System.Text;

namespace mage
{
    /// <summary>Imports a MAGE tileset (.mgt) file into the original / current room's / a chosen tileset.</summary>
    public partial class FormImportTileset : MageDialog
    {
        // fields
        private string filename;
        private byte origNumber;

        private FormMain main;
        private Room room;

        // constructor
        /// <summary>Only for the XAML runtime loader / previewer – use the constructor with arguments.</summary>
        public FormImportTileset() { InitializeComponent(); }

        public FormImportTileset(FormMain main, string filename) : this()
        {
            /* InitializeComponent() runs in the parameterless constructor */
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
            BinaryReader reader = new BinaryReader(File.Open(filename, FileMode.Open));
            byte[] headerArr = reader.ReadBytes(0x20);
            reader.Close();

            string header = Encoding.ASCII.GetString(headerArr, 0, Math.Min(headerArr.Length, 0x10));
            if (!header.Contains("MAGE") || !header.Contains("TILE"))
            {
                MessageBox.Show("Wrong file type. File is not a MAGE tileset.", "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
                Abort();   // original: Close() inside the constructor
                return;
            }

            byte game = Convert.ToByte(!Version.IsMF);
            if (headerArr[0x10] == game) { checkBox_genericTiles.IsEnabled = false; }
            else
            {
                radioButton_original.IsEnabled = false;
                checkBox_genericTiles.IsChecked = true;
            }
            origNumber = headerArr[0x11];

            // check first available by default
            if (radioButton_original.IsEnabled)
            {
                radioButton_original.IsChecked = true;
            }
            else { radioButton_current.IsChecked = true; }

            // initialize combobox
            for (int i = 0; i < Version.NumOfTilesets; i++)
            {
                comboBox_tileset.Items.Add(Hex.ToString(i));
            }
            comboBox_tileset.SelectedIndex = 0;
        }

        private void button_ok_Click(object sender, RoutedEventArgs e)
        {
            // get tileset number
            byte tsNum = 0;

            if (radioButton_original.IsChecked == true)
            {
                if (origNumber >= Version.NumOfTilesets)
                {
                    MessageBox.Show("Original tileset does not exist.",
                        "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
                    return;
                }
                tsNum = origNumber;
            }
            else if (radioButton_current.IsChecked == true)
            {
                tsNum = room.tileset.number;
            }
            else
            {
                tsNum = (byte)comboBox_tileset.SelectedIndex;
            }

            // import tileset
            Tileset ts = new Tileset(ROM.Stream, tsNum);
            byte[] data = File.ReadAllBytes(filename);
            ByteStream src = new ByteStream(data);
            bool shared = checkBox_preserveData.IsChecked != true;
            try
            {
                ts.Import(src, checkBox_genericTiles.IsChecked == true, shared);
            }
            catch
            {
                MessageBox.Show("Tileset could not be imported. Data may be corrupt.\n\n",
                    "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
                DialogResult = DialogResult.Cancel;
                return;
            }

            // update editors
            FormMain.UpdateEditors();

            DialogResult = DialogResult.OK;
        }

        private void button_cancel_Click(object sender, RoutedEventArgs e)
        {
            DialogResult = DialogResult.Cancel;
        }
    }
}

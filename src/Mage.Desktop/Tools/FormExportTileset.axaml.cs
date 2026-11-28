using Avalonia.Interactivity;
using mage.Platform;
using mage.UI;
using System;

namespace mage
{
    /// <summary>Exports the current room's tileset (or a chosen one) to a MAGE tileset (.mgt) file.</summary>
    public partial class FormExportTileset : MageDialog
    {
        // fields
        private FormMain main;

        /// <summary>Only for the XAML runtime loader / previewer – use the constructor with arguments.</summary>
        public FormExportTileset() { InitializeComponent(); }

        public FormExportTileset(FormMain main) : this()
        {
            /* InitializeComponent() runs in the parameterless constructor */
            AcceptButton = button_ok;
            CancelButton = button_cancel;

            this.main = main;

            for (int i = 0; i < Version.NumOfTilesets; i++)
            {
                comboBox_tileset.Items.Add(Hex.ToString(i));
            }
            comboBox_tileset.SelectedIndex = 0;
        }

        /// <summary>Test hook: replaces the native "save file" dialog (null result = cancelled).</summary>
        public Func<string> SaveFileOverride { get; set; }

        private void button_ok_Click(object sender, RoutedEventArgs e)
        {
            // get filename
            string filename = SaveFileOverride != null ? SaveFileOverride() : FileDialogs.SaveFile(this, "Export Tileset", "MAGE tileset (*.mgt)|*.mgt");
            if (filename != null)
            {
                // get tileset
                byte tsNum;

                if (radioButton_current.IsChecked == true)
                {
                    tsNum = main.Room.tileset.number;
                }
                else
                {
                    tsNum = (byte)comboBox_tileset.SelectedIndex;
                }

                Tileset ts = new Tileset(ROM.Stream, tsNum);
                ts.Export(filename);

                DialogResult = DialogResult.OK;
            }
        }

        private void button_cancel_Click(object sender, RoutedEventArgs e)
        {
            DialogResult = DialogResult.Cancel;
        }
    }
}

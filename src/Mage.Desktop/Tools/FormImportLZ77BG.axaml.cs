using Avalonia.Interactivity;
using mage.Drawing;
using mage.Platform;
using mage.UI;
using System;
using System.Collections.Generic;
using System.Linq;

namespace mage
{
    public partial class FormImportLZ77BG : MageDialog
    {
        // fields
        private PortImage pi;

        private FormMain main;
        private Room room;

        /// <summary>Test hook: replaces the native "open file" dialog (null result = cancelled).</summary>
        public Func<string> OpenFileOverride { get; set; }

        /// <summary>Only for the XAML runtime loader / previewer – use the constructor with arguments.</summary>
        public FormImportLZ77BG() { InitializeComponent(); }

        // constructor
        public FormImportLZ77BG(FormMain main) : this()
        {
            AcceptButton = button_ok;
            CancelButton = button_cancel;

            this.main = main;
            this.room = main.Room;
        }

        private void button_open_Click(object sender, RoutedEventArgs e)
        {
            string file = OpenFileOverride != null ? OpenFileOverride()
                : FileDialogs.OpenFile(this, "Open image", "Bitmaps (*.png, *.bmp, *.gif, *.jpeg, *.jpg, *.tif, *.tiff)|*.png;*.bmp;*.gif;*.jpeg;*.jpg;*.tif;*.tiff");
            if (file != null)
            {
                Bitmap image = Draw.BitmapFromFile(file);

                // check dimensions
                bool valid = false;
                if (image.Width == 256 && image.Height == 256) { valid = true; }
                else if (image.Width == 512 && image.Height == 256) { valid = true; }
                else if (image.Width == 256 && image.Height == 512) { valid = true; }
                if (!valid)
                {
                    MessageBox.Show("Invalid dimensions. Image must be 256 x 256, 512 x 256, or 256 x 512.", "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
                    image.Dispose();
                    return;
                }

                try
                {
                    pi = new PortImage(image);
                }
                catch (FormatException ex)
                {
                    MessageBox.Show(ex.Message, "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
                    return;
                }

                groupBox_options.IsEnabled = true;
                groupBox_palette.IsEnabled = true;
                button_ok.IsEnabled = true;
            }
        }

        private void checkBox_autoRows_CheckedChanged(object sender, RoutedEventArgs e)
        {
            listBox_rows.IsEnabled = checkBox_autoRows.IsChecked != true;
        }

        private List<int> GetPaletteRows(Tileset ts)
        {
            List<int> rows = new List<int>();

            if (checkBox_autoRows.IsChecked == true)
            {
                // find rows used in tileset
                bool[] rowsUsed = new bool[16];
                foreach (ushort tile in room.tileset.tileTable)
                {
                    int pal = tile >> 12;
                    rowsUsed[pal] = true;
                }

                // find rows used in BG0 or BG3
                if (checkBox_addToGraphics.IsChecked == true)
                {
                    if (radioButton_BG0.IsChecked == true)
                    {
                        foreach (ushort tile in room.BG3.tileTable)
                        {
                            int pal = tile >> 12;
                            rowsUsed[pal] = true;
                        }
                    }
                    else
                    {
                        if (room.BG0.IsLZ77)
                        {
                            foreach (ushort tile in room.BG0.tileTable)
                            {
                                int pal = tile >> 12;
                                rowsUsed[pal] = true;
                            }
                        }
                    }
                }

                for (int i = 1; i < 14; i++)
                {
                    if (!rowsUsed[i + 2])
                    {
                        rows.Add(i);
                    }
                }
            }
            else
            {
                foreach (int r in listBox_rows.Selection.SelectedIndexes.OrderBy(i => i))
                {
                    rows.Add(r + 1);
                }
            }

            return rows;
        }

        private void button_ok_Click(object sender, RoutedEventArgs e)
        {
            // get rows
            List<int> rows = GetPaletteRows(room.tileset);

            // try getting data
            try
            {
                bool addToGfx = checkBox_addToGraphics.IsChecked == true;
                pi.GetData(room.vram, rows, false, addToGfx);
            }
            catch (FormatException ex)
            {
                MessageBox.Show(ex.Message, "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
                return;
            }

            // write data
            Tileset ts = room.tileset;
            bool shared = checkBox_preserveData.IsChecked != true;
            int bgPtr, ttbLen;
            if (radioButton_BG0.IsChecked == true)
            {
                bgPtr = Header.GetBgPointer(room.AreaID, room.RoomID, 0);
                ttbLen = room.BG0.origLen;
            }
            else
            {
                bgPtr = Header.GetBgPointer(room.AreaID, room.RoomID, 3);
                ttbLen = room.BG3.origLen;
            }
            pi.WritePalette(ts.addr + 4, shared);
            pi.WriteGfx(ts.addr + 8, ts.LZ77gfx.origLen, shared);
            pi.WriteTileTable(bgPtr, ttbLen, shared);

            // fix BG0 propery if necessary
            if (radioButton_BG0.IsChecked == true)
            {
                Header.FixBgProp(room.AreaID, room.RoomID, 0, false);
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

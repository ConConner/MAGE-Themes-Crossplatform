using Avalonia.Controls;
using Avalonia.Interactivity;
using mage.Drawing;
using mage.Platform;
using mage.UI;
using System;

namespace mage
{
    public partial class FormImportEnding : Window
    {
        // fields
        private Ending ending;
        private Quantize quantize;

        private ByteStream romStream;

        /// <summary>Test hook: replaces the native "open file" dialog (null result = cancelled).</summary>
        public Func<string> OpenFileOverride { get; set; }

        // constructor
        public FormImportEnding()
        {
            InitializeComponent();

            this.romStream = ROM.Stream;

            int total;
            if (Version.IsMF) { total = 5; }
            else { total = 8; }

            for (int i = 0; i < total; i++)
            {
                comboBox_number.Items.Add(i + 1);
            }

            comboBox_number.SelectedIndex = 0;
        }

        private void comboBox_number_SelectedIndexChanged(object sender, SelectionChangedEventArgs e)
        {
            int number = comboBox_number.SelectedIndex;
            if (number < 0 || romStream == null) return;
            ending = new Ending(romStream, number);
            pictureBox_ending.Image = ending.img;
            label_stats.Text = ending.Requirements;
        }

        private void button_open_Click(object sender, RoutedEventArgs e)
        {
            // load image
            string file = OpenFileOverride != null ? OpenFileOverride()
                : FileDialogs.OpenFile(this, "Open image", "Bitmaps (*.png, *.bmp, *.gif, *.jpeg, *.jpg, *.tif, *.tiff)|*.png;*.bmp;*.gif;*.jpeg;*.jpg;*.tif;*.tiff");
            if (file != null)
            {
                Bitmap image = Draw.BitmapFromFile(file);

                // check dimensions
                if (image.Width != 240 || image.Height != 416)
                {
                    MessageBox.Show("Invalid dimensions. Image must be 240 x 416", "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
                    image.Dispose();
                    return;
                }

                try
                {
                    quantize = new Quantize(image, 16);
                }
                catch (FormatException ex)
                {
                    MessageBox.Show(ex.Message, "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
                    return;
                }

                groupBox_convert.IsEnabled = true;
                statusLabel.Text = "Image opened (awaiting conversion)";
            }
        }

        private void button_go_Click(object sender, RoutedEventArgs e)
        {
            statusLabel.Text = "Converting...";
            ToolsUi.FlushUi();
            quantize.Kmeans();
            pictureBox_ending.Image = quantize.DrawImage();

            button_apply.IsEnabled = true;
            statusLabel.Text = "Image converted (unsaved)";
        }

        private void button_apply_Click(object sender, RoutedEventArgs e)
        {
            statusLabel.Text = "Saving...";
            ToolsUi.FlushUi();
            ending.SaveEnding(quantize);
            statusLabel.Text = "Image saved";
        }

        private void button_close_Click(object sender, RoutedEventArgs e)
        {
            Close();
        }
    }
}

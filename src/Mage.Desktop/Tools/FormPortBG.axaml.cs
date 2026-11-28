using Avalonia.Interactivity;
using mage.Platform;
using mage.UI;
using System;
using System.IO;

namespace mage
{
    public partial class FormPortBG : MageDialog
    {
        private byte[] data;
        private FormMain main;
        private Room room;
        private int action;

        /// <summary>Test hook: replaces the native "open file" dialog used by the constructor when no file is given (null result = cancelled).</summary>
        public static Func<string> OpenFileOverride { get; set; }

        /// <summary>Test hook: replaces the native "save file" dialog of the export (null result = cancelled).</summary>
        public Func<string> SaveFileOverride { get; set; }

        /// <summary>Only for the XAML runtime loader / previewer – use the constructor with arguments.</summary>
        public FormPortBG() { InitializeComponent(); }

        public FormPortBG(FormMain main, int action, string file = "") : this()
        {
            AcceptButton = button_ok;
            CancelButton = button_cancel;

            this.main = main;
            this.room = main.Room;
            this.action = action;

            // open file if importing
            if (action < 2)
            {
                if (string.IsNullOrEmpty(file))
                {
                    string filter = "All files (*.*)|*.*";
                    if (action == 0) { filter = "RLE compressed backgrounds (*.rlebg)|*.rlebg|" + filter; }
                    else if (action == 1) { filter = "LZ77 compressed backgrounds (*.lzbg)|*.lzbg|" + filter; }

                    string chosen = OpenFileOverride != null ? OpenFileOverride() : FileDialogs.OpenFile(null, "Open background", filter);
                    if (chosen == null)
                    {
                        // the original closed the form in its constructor: the caller checks IsDisposed
                        Abort();
                        return;
                    }
                    file = chosen;
                }
                data = File.ReadAllBytes(file);
            }

            // set up form
            if (action == 0)
            {
                // import RLE
                this.Title = "Import Background";
                checkBox_preserveData.IsVisible = false;
                comboBox_bg.Items.Add("BG 0");
                comboBox_bg.Items.Add("BG 1");
                comboBox_bg.Items.Add("BG 2");
                comboBox_bg.Items.Add("Clipdata");
            }
            else if (action == 1)
            {
                // import LZ77
                this.Title = "Import Background";
                comboBox_bg.Items.Add("BG 0");
                comboBox_bg.Items.Add("BG 3");
            }
            else if (action == 2)
            {
                // export
                this.Title = "Export Background";
                checkBox_preserveData.IsVisible = false;
                bool[] exists = room.backgrounds.GetExists();
                for (int bg = 0; bg < 4; bg++)
                {
                    if (exists[bg]) { comboBox_bg.Items.Add("BG " + bg); }
                }
                comboBox_bg.Items.Add("Clipdata");
            }

            comboBox_bg.SelectedIndex = 0;
        }

        private BG GetBackground()
        {
            string s = comboBox_bg.SelectedItem.ToString();

            switch (s)
            {
                case "BG 0":
                    return room.BG0;
                case "BG 1":
                    return room.BG1;
                case "BG 2":
                    return room.BG2;
                case "BG 3":
                    return room.BG3;
                case "Clipdata":
                    return room.Clip;
                default:
                    return null;
            }
        }

        private void button_ok_Click(object sender, RoutedEventArgs e)
        {
            BG bg = GetBackground();

            if (action < 2)
            {
                ByteStream source = new ByteStream(data);
                bool rle = (action == 0);
                bool shared = checkBox_preserveData.IsChecked != true;
                bg.Import(source, rle, room.Width, room.Height, shared);

                FormMain.UpdateEditors();
            }
            else if (action == 2)
            {
                // export background
                string filter = "All files (*.*)|*.*";
                if (bg.IsRLE) { filter = "RLE compressed backgrounds (*.rlebg)|*.rlebg|" + filter; }
                else if (bg.IsLZ77) { filter = "LZ77 compressed backgrounds (*.lzbg)|*.lzbg|" + filter; }

                string saveFile = SaveFileOverride != null ? SaveFileOverride() : FileDialogs.SaveFile(this, "Export background", filter);
                if (saveFile != null)
                {
                    ByteStream outputStream = new ByteStream();
                    if (bg.IsRLE)
                    {
                        bg.WriteRLE(outputStream, false, true);
                    }
                    else if (bg.IsLZ77)
                    {
                        bg.WriteLZ77(outputStream, false, false, true);
                    }

                    outputStream.Export(saveFile);
                }
            }

            DialogResult = DialogResult.OK;
        }

        private void button_cancel_Click(object sender, RoutedEventArgs e)
        {
            DialogResult = DialogResult.Cancel;
        }
    }
}

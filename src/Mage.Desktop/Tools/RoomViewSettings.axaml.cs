using Avalonia.Input;
using mage.Dialogs;
using mage.UI;
using System;
using System.Drawing;

namespace mage.Tools
{
    /// <summary>Port of <c>mage/Tools/RoomViewSettings.cs</c>: the colour shown behind BG3 in the room view.</summary>
    public partial class RoomViewSettings : MageDialog
    {
        FormMain parent;

        public RoomViewSettings() { InitializeComponent(); }   // XAML loader

        public RoomViewSettings(FormMain main)
        {
            InitializeComponent();

            parent = main;
            pnl_color.Background = GBAtoRGB(main.Bg3Color).ToBrush();
            Closed += RoomViewSettings_FormClosing;
        }

        private void pnl_color_Click(object sender, PointerPressedEventArgs e)
        {
            Color c = GBAtoRGB(parent.Bg3Color);
            if (ColorPickDialog.Pick(this, ref c))
            {
                //Set new background color
                ushort gbaColor = RGBtoGBA(c);
                parent.Bg3Color = gbaColor;

                //Set new color on Panel
                pnl_color.Background = GBAtoRGB(gbaColor).ToBrush();
            }
        }

        private void RoomViewSettings_FormClosing(object sender, EventArgs e)
        {
            if (parent.Room == null) return;
            parent.ReloadRoom(false);
        }

        private static Color GBAtoRGB(ushort color)
        {
            byte red = (byte)((color >> 10 & 0b11111) << 3);
            byte green = (byte)((color >> 5 & 0b11111) << 3);
            byte blue = (byte)((color & 0b11111) << 3);

            return Color.FromArgb(red, green, blue);
        }

        private static ushort RGBtoGBA(Color color)
        {
            byte red = (byte)(color.R >> 3);
            byte green = (byte)(color.G >> 3);
            byte blue = (byte)(color.B >> 3);

            return (ushort)(red << 10 | green << 5 | blue);
        }
    }
}

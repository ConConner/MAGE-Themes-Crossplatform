using Avalonia.Controls;
using Avalonia.Input;
using mage.Controls;
using mage.Platform;
using mage.UI;
using System;
using System.Collections.Generic;

namespace mage.Dialogs
{
    /// <summary>Lets the user pick a tileset by clicking its rendered VRAM BG image (used by the header editor).</summary>
    public partial class TilesetDialog : MageDialog
    {
        public byte SelectedTileset { get; private set; }

        public List<VramBG> TilesetImages;

        public TilesetDialog()
        {
            InitializeComponent();

            for (byte i = 0; i < Version.NumOfTilesets; i++)
            {
                Tileset t = new Tileset(ROM.Stream, i);
                VramBG vram = new VramBG(t, true);
                PixelCanvas tv = new PixelCanvas()
                {
                    Image = vram.Image,
                    Zoom = 1,
                    Tag = i,
                    Cursor = new Cursor(StandardCursorType.Hand),
                };
                tv.PixelPointerReleased += pressedTileset;

                // original: GroupBox "Tileset XX" with the TileView inside
                var border = new Border
                {
                    BorderThickness = new Avalonia.Thickness(1),
                    Margin = new Avalonia.Thickness(3),
                    Padding = new Avalonia.Thickness(5),
                    Child = new StackPanel { Children = { new TextBlock { Text = $"Tileset {Hex.ToString(i)}", Margin = new Avalonia.Thickness(0, 0, 0, 3) }, tv } },
                    Tag = i,
                };
                border.Bind(Border.BorderBrushProperty, border.GetResourceObservable(Theming.ThemeKeys.PrimaryOutlineBrush));
                pnl_flow.Children.Add(border);
            }
        }

        private void pressedTileset(object sender, PixelPointerEventArgs e)
        {
            if (!e.IsLeft) return;
            byte id = (byte)((sender as Control).Tag);
            SelectedTileset = id;
            DialogResult = DialogResult.OK;
        }
    }
}

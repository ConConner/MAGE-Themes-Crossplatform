using Avalonia.Controls;
using Avalonia.Interactivity;
using mage.Drawing;
using mage.Platform;
using mage.UI;
using System;
using System.Drawing;

namespace mage.Dialogs;

/// <summary>Dialog to choose one row of a <see cref="Palette"/> (port of <c>mage/Dialogs/PaletteDialog.cs</c>). Result in <see cref="SelectedIndex"/>.</summary>
public partial class PaletteDialog : MageDialog
{
    public int SelectedIndex = -1;
    private const int TileSize = 17;
    private readonly int len;

    public PaletteDialog() : this(new Palette(16), 16) { }

    public PaletteDialog(Palette palette, int len)
    {
        InitializeComponent();
        this.len = len;
        AcceptButton = button_ok;
        CancelButton = button_cancel;

        DialogResult = DialogResult.Cancel;
        Bitmap paletteImage = palette.Draw(16, 0, len, 0x0);
        paletteView.Image = paletteImage;

        paletteView.PixelPointerMoved += paletteView_TileMouseMove;
        paletteView.PixelPointerReleased += paletteView_TileMouseUp;
        paletteView.PixelPointerExited += (_, _) => paletteView.CursorRect = Rectangle.Empty;

        for (int i = 0; i < len; i++) comboBox_palette.Items.Add(Hex.ToString(i));
    }

    private bool InImage(int y) => y >= 0 && y < paletteView.Image.Height;

    private void paletteView_TileMouseMove(object sender, mage.Controls.PixelPointerEventArgs e)
    {
        if (!e.InImage) { paletteView.CursorRect = Rectangle.Empty; return; }
        int tileY = e.Y / TileSize * TileSize;
        paletteView.CursorRect = new Rectangle(0, Math.Min(tileY, 17 * 15), 16 * 16 + 17, 17);
    }

    private void paletteView_TileMouseUp(object sender, mage.Controls.PixelPointerEventArgs e)
    {
        if (!e.InImage) return;
        int index = e.Y / TileSize;
        if (index >= len) return;
        SelectedIndex = index;
        DialogResult = DialogResult.OK;
    }

    private void button_cancel_Click(object sender, RoutedEventArgs e)
    {
        DialogResult = DialogResult.Cancel;
    }

    private void comboBox_palette_SelectedIndexChanged(object sender, SelectionChangedEventArgs e)
    {
        button_ok.IsEnabled = true;
    }

    private void button_ok_Click(object sender, RoutedEventArgs e)
    {
        SelectedIndex = comboBox_palette.SelectedIndex;
        DialogResult = DialogResult.OK;
    }
}

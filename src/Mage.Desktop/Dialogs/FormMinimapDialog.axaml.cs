using mage.Controls;
using mage.Platform;
using mage.UI;
using System;
using System.Drawing;

namespace mage.Tools;

/// <summary>"Select Map Coordinate" dialog of the header editor (port of <c>mage/Dialogs/FormMinimapDialog.cs</c>): click a map square to choose it.</summary>
public partial class FormMinimapDialog : MageDialog
{
    Minimap current;
    Palette palette;

    Point mPos;
    Size RoomSize;

    public Point SelectedPoint { get; private set; }

    /// <summary>Parameterless constructor for the XAML runtime loader / previewer only.</summary>
    public FormMinimapDialog()
    {
        InitializeComponent();
    }

    public FormMinimapDialog(byte areaID, Size roomSize) : this()
    {

        RoomSize = roomSize;

        //Loading Palette
        int paletteOffset = Version.MinimapPaletteOffset;
        int numPalettes;
        if (Version.IsMF) { numPalettes = 3; }
        else { numPalettes = 5; }
        palette = new Palette(ROM.Stream, paletteOffset, numPalettes);
        palette.SetARGB(1, 0, 0);

        //loading map gfx
        current = ROM.LoadMinimap(areaID);
        LoadMap();

        gfxView_map.PixelPointerPressed += gfxView_map_MouseClick;
        gfxView_map.PixelPointerMoved += gfxView_map_MouseMove;
    }

    private void LoadMap()
    {
        Drawing.Bitmap mapImg = current.Draw(ROM.Stream, palette, 0);
        gfxView_map.Image = mapImg;   // 256x256 image shown at zoom 2 (original: 512x512 stretched)
    }

    private void gfxView_map_MouseClick(object sender, PixelPointerEventArgs e)
    {
        if (!e.IsLeft) { return; }
        int x = e.X >> 3;
        int y = e.Y >> 3;

        SelectedPoint = new Point(x, y);
        DialogResult = DialogResult.OK;
    }

    private void gfxView_map_MouseMove(object sender, PixelPointerEventArgs e)
    {
        int x = e.X >> 3;
        int y = e.Y >> 3;
        if (x == mPos.X && y == mPos.Y) { return; }
        if (x < 0 || x >= 32 || y < 0 || y >= 32) { return; }

        mPos = new Point(x, y);

        // draw red rectangle (map squares are 8x8 image pixels, shown at zoom 2 = 16 px like the original)
        gfxView_map.CursorRect = new Rectangle(x * 8, y * 8, 8 * RoomSize.Width, 8 * RoomSize.Height);
    }
}

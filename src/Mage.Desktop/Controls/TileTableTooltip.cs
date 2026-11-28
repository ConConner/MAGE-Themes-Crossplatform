using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using mage.Drawing;
using mage.Theming;
using mage.UI;
using System;

namespace mage.Controls;

/// <summary>
/// Port of the owner-drawn WinForms tooltip of the tile table editor: a small popup showing "Tile Info" (tile ID, palette)
/// and a 56x56 preview of the hovered 8x8 tile with the flip icons. It is an Avalonia <see cref="Popup"/> that is shown
/// next to the mouse position with <see cref="Show"/> and removed with <see cref="RemoveAll"/> (same method names as the
/// WinForms <c>ToolTip</c>).
/// </summary>
public class TileTableTooltip
{
    private const int PreviewSize = 56;

    // ---- data (same members as the original) ----
    public mage.Drawing.Image TileGFX { get; set; } = null;
    public System.Drawing.Point PositionOnImage = new System.Drawing.Point(-1, -1);
    public ushort TileVal = 0;
    public int Shift = 0;

    public int TileID => TileVal - Shift & 0x3FF;
    public int TilePal => TileVal >> 12;
    public bool FlipH => (TileVal & 0x400) != 0;
    public bool FlipV => (TileVal & 0x800) != 0;

    private Control host;
    private Control content;

    /// <summary>The content of the tooltip currently showing (null when hidden) – exposed for tests.</summary>
    public Control Content => content;

    public bool IsOpen => host != null && ToolTip.GetIsOpen(host);

    public TileTableTooltip() { }

    /// <summary>
    /// Shows the tooltip for the current <see cref="TileVal"/> / <see cref="TileGFX"/> next to the mouse pointer over
    /// <paramref name="target"/> (WinForms: <c>ToolTip.Show(text, control, position)</c>).
    /// </summary>
    public void Show(Control target)
    {
        RemoveAll();
        if (target == null) return;

        host = target;
        content = BuildContent();
        ToolTip.SetTip(target, content);
        ToolTip.SetPlacement(target, PlacementMode.Pointer);
        ToolTip.SetHorizontalOffset(target, 12);
        ToolTip.SetVerticalOffset(target, 12);
        ToolTip.SetIsOpen(target, true);
    }

    /// <summary>Hides the tooltip (WinForms: <c>ToolTip.RemoveAll</c>).</summary>
    public void RemoveAll()
    {
        if (host == null) return;
        ToolTip.SetIsOpen(host, false);
        ToolTip.SetTip(host, null);
        host = null;
        content = null;
    }

    private static IBrush Brush(string key, IBrush fallback)
    {
        if (Avalonia.Application.Current != null && Avalonia.Application.Current.TryGetResource(key, Avalonia.Application.Current.ActualThemeVariant, out object o) && o is IBrush b)
            return b;
        return fallback;
    }

    /// <summary>Builds the popup content for the current data (also used to preview it).</summary>
    public Control BuildContent()
    {
        IBrush fore = Brush(ThemeKeys.ForegroundBrush, Avalonia.Media.Brushes.Black);
        IBrush back = Brush(ThemeKeys.BackgroundBrush, Avalonia.Media.Brushes.White);
        IBrush outline = Brush(ThemeKeys.PrimaryOutlineBrush, Avalonia.Media.Brushes.Gray);
        IBrush secOutline = Brush(ThemeKeys.SecondaryOutlineBrush, Avalonia.Media.Brushes.Gray);

        var stack = new StackPanel { Spacing = 5 };
        stack.Children.Add(new TextBlock
        {
            Text = "Tile Info",
            FontWeight = FontWeight.Bold,
            TextDecorations = TextDecorations.Underline,
            Foreground = fore,
        });
        stack.Children.Add(new TextBlock { Text = $"ID:\t {Hex.ToString(TileID)}", Foreground = fore });
        stack.Children.Add(new TextBlock { Text = $"Pal:\t {Hex.ToString(TilePal)}", Foreground = fore });

        if (TileGFX != null && PositionOnImage.X != -1)
        {
            Avalonia.Media.Imaging.Bitmap arrowH = Icons.Get("flip_h");
            Avalonia.Media.Imaging.Bitmap arrowV = Icons.Get("flip_v");

            // original layout: horizontal flip icon above the preview, vertical flip icon left of it
            var grid = new Grid
            {
                ColumnDefinitions = new ColumnDefinitions($"{arrowV.PixelSize.Width},{PreviewSize + 2}"),
                RowDefinitions = new RowDefinitions($"{arrowH.PixelSize.Height},{PreviewSize + 2}"),
                HorizontalAlignment = HorizontalAlignment.Left,
            };
            var topBox = new Border { BorderBrush = secOutline, BorderThickness = new Thickness(1), Height = arrowH.PixelSize.Height + 1 };
            Grid.SetColumn(topBox, 1);
            grid.Children.Add(topBox);
            var leftBox = new Border { BorderBrush = secOutline, BorderThickness = new Thickness(1) };
            Grid.SetRow(leftBox, 1);
            grid.Children.Add(leftBox);
            if (FlipH)
            {
                var img = new Avalonia.Controls.Image { Source = arrowH, Width = arrowH.PixelSize.Width, Height = arrowH.PixelSize.Height, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Top };
                Grid.SetColumn(img, 1);
                grid.Children.Add(img);
            }
            if (FlipV)
            {
                var img = new Avalonia.Controls.Image { Source = arrowV, Width = arrowV.PixelSize.Width, Height = arrowV.PixelSize.Height, HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Center };
                Grid.SetRow(img, 1);
                grid.Children.Add(img);
            }

            var tile = new Avalonia.Controls.Image
            {
                Source = RenderTile(),
                Width = PreviewSize,
                Height = PreviewSize,
                Stretch = Stretch.Fill,
                Margin = new Thickness(1),
                HorizontalAlignment = HorizontalAlignment.Left,
                VerticalAlignment = VerticalAlignment.Top,
            };
            RenderOptions.SetBitmapInterpolationMode(tile, BitmapInterpolationMode.None);
            Grid.SetColumn(tile, 1);
            Grid.SetRow(tile, 1);
            grid.Children.Add(tile);
            stack.Children.Add(grid);
        }

        return new Border
        {
            Background = back,
            BorderBrush = outline,
            BorderThickness = new Thickness(1),
            Padding = new Thickness(5),
            Child = stack,
        };
    }

    /// <summary>The 8x8 (the original copies a 7x7 source rectangle, i.e. the bottom/right row is not part of the preview... see PORT-NOTE) tile region of <see cref="TileGFX"/>.</summary>
    private Avalonia.Media.Imaging.Bitmap RenderTile()
    {
        // PORT-NOTE: the original DrawImage used a 7x7 source rectangle (new Rectangle(x, y, 7, 7)) stretched to 56x56,
        // so the preview lacks the last row/column of the tile. Kept 1:1.
        var src = new System.Drawing.Rectangle(PositionOnImage.X, PositionOnImage.Y, 7, 7);
        mage.Drawing.Bitmap crop = new mage.Drawing.Bitmap(7, 7, PixelFormat.Format32bppArgb);
        using (Graphics g = Graphics.FromImage(crop))
        {
            g.DrawImage(TileGFX, new System.Drawing.Rectangle(0, 0, 7, 7), src, GraphicsUnit.Pixel);
        }
        return crop.ToAvalonia();
    }
}

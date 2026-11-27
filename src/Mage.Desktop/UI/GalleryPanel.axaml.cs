using Avalonia.Controls;
using Avalonia.Interactivity;
using mage.Controls;
using mage.Platform;
using System.Collections.Generic;
using System.Drawing;

namespace mage.UI;

/// <summary>One column of the <see cref="ControlGallery"/> (instantiated once per theme).</summary>
public partial class GalleryPanel : UserControl
{
    public GalleryPanel()
    {
        InitializeComponent();

        // PixelCanvas: show a toolbar icon scaled up (the gallery must not need Mage.Drawing)
        pixelCanvas.Source = Icons.Get("shortcut_missile_block");
        pixelCanvas.ShowGrid = true;
        pixelCanvas.GridSize = 8;
        pixelCanvas.ShowCheckerboard = true;
        pixelCanvas.CursorRect = new Rectangle(0, 0, 8, 8);
        pixelCanvas.SelectionRect = new Rectangle(8, 8, 8, 8);
        pixelCanvas.PixelPointerMoved += (_, e) => label_pixel.Text = $"pixel: {e.X}, {e.Y}  (inside: {e.InImage})";
        pixelCanvas.PixelPointerPressed += (_, e) =>
        {
            pixelCanvas.CursorRect = new Rectangle(e.X / 8 * 8, e.Y / 8 * 8, 8, 8);
        };

        swatch1.Color = Color.FromArgb(0x7F, 0xB0, 0xFF);
        swatch2.Color = Color.FromArgb(0xE0, 0x60, 0x40);
        dualSwatch.PrimaryColor = Color.FromArgb(0xC0, 0x30, 0x30);
        dualSwatch.SecondaryColor = Color.FromArgb(0x30, 0xA0, 0x60);
        dualBox.ColorLeft = Color.Goldenrod;
        dualBox.ColorRight = Color.SteelBlue;
        dualSwatch.ColorsChanged += (_, _) => label_colors.Text = $"primary {dualSwatch.PrimaryColor.Name}";

        barRed.SetColor(24, 12, 6);
        barGreen.SetColor(24, 12, 6);
        barBlue.SetColor(24, 12, 6);
        EventHandlerPair(barRed, barGreen, barBlue);
        hsv.SetRgb5(24, 12, 6);
        hsv.ColorChanged += (_, _) =>
        {
            hsv.GetRgb5(out int r, out int g, out int b);
            barRed.SetColor(r, g, b); barGreen.SetColor(r, g, b); barBlue.SetColor(r, g, b);
        };
        hsv.ColorCommitted += (_, _) => recent.AddColor(hsv.SelectedColor);
        recent.AddColors(new[]
        {
            Color.Red, Color.Orange, Color.Gold, Color.YellowGreen, Color.SeaGreen, Color.Teal, Color.DodgerBlue,
            Color.SlateBlue, Color.Purple, Color.HotPink, Color.Gray, Color.White, Color.Black, Color.SaddleBrown,
        });
        recent.ColorClicked += (_, e) => hsv.SetColor(e.Color);

        grid.ItemsSource = new List<Row>
        {
            new("Samus", 1, "Power suit"),
            new("Ridley", 2, "Boss"),
            new("Zebesian", 3, "Enemy"),
        };

        button_info.Click += (_, _) => Show("This is an information message.", MessageBoxIcon.Information);
        button_question.Click += (_, _) => Show("Do you want to save your changes?", MessageBoxIcon.Question);
        button_warning.Click += (_, _) => Show("The ROM is larger than expected.", MessageBoxIcon.Warning);
        button_error.Click += (_, _) => Show("Could not open the file.", MessageBoxIcon.Error);
    }

    private static void EventHandlerPair(params ColorBar[] bars)
    {
        foreach (ColorBar b in bars)
        {
            ColorBar self = b;
            self.ValueChanged += (_, _) =>
            {
                foreach (ColorBar other in bars)
                    if (other != self) other.SetColor(self.Red, self.Green, self.Blue);
            };
        }
    }

    private async void Show(string text, MessageBoxIcon icon)
        => await MessageBoxAsync.Show(TopLevel.GetTopLevel(this) as Window, text, "Message", MessageBoxButtons.YesNoCancel, icon);

    public string Title { get => label_title.Text; set => label_title.Text = value; }

    private record Row(string Name, int Id, string Description);
}

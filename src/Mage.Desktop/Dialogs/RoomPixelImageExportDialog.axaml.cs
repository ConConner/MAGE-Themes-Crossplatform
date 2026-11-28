using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Media;
using mage.Platform;
using mage.UI;
using System;
using DColor = System.Drawing.Color;
using DialogResult = mage.Platform.DialogResult;

namespace mage.Dialogs;

/// <summary>Port of <c>mage/Dialogs/RoomPixelImageExportDialog.cs</c>: picks the colours of the "pixel" room / area image (<see cref="Colors"/>; the struct lives in Core).</summary>
public partial class RoomPixelImageExportDialog : MageDialog
{
    public PixelImageColors Colors { get; set; }

    public RoomPixelImageExportDialog()
    {
        InitializeComponent();

        Colors = Program.Config.PixelImageColors;
        UpdatePanels();
    }

    private void btn_ok_Click(object sender, RoutedEventArgs e)
    {
        Colors = UpdateColors();
        Program.Config.PixelImageColors = Colors;
        DialogResult = DialogResult.OK;
    }

    private void btn_cancel_Click(object sender, RoutedEventArgs e)
    {
        DialogResult = DialogResult.Cancel;
    }

    private static void SetColor(Border p, DColor c) => p.Background = c.ToBrush();
    private static DColor GetColor(Border p) => p.Background is ISolidColorBrush b ? DColor.FromArgb(b.Color.A, b.Color.R, b.Color.G, b.Color.B) : DColor.Empty;

    private void UpdatePanels()
    {
        SetColor(pnl_colBackground, Colors.ColorBackground);
        SetColor(pnl_colSolid, Colors.ColorSolid);
        SetColor(pnl_colGrayHatch, Colors.ColorGrayHatch);
        SetColor(pnl_colBlueHatch, Colors.ColorBlueHatch);
        SetColor(pnl_colRedHatch, Colors.ColorRedHatch);
        SetColor(pnl_colGreenHatch, Colors.ColorGreenHatch);
        SetColor(pnl_colYellowHatch, Colors.ColorYellowHatch);
        SetColor(pnl_colShot, Colors.ColorShotBlock);
        SetColor(pnl_colBombs, Colors.ColorBombBlock);
        SetColor(pnl_colPowerBombs, Colors.ColorPowerBlock);
        SetColor(pnl_colMissile, Colors.ColorMissileBlock);
        SetColor(pnl_colSuper, Colors.ColorSuperBlock);
        SetColor(pnl_colSpeed, Colors.ColorSpeedBlock);
        SetColor(pnl_colScrew, Colors.ColorScrewBlock);
        SetColor(pnl_colCrumble, Colors.ColorCrumbleBlock);
    }

    private PixelImageColors UpdateColors()
    {
        return new()
        {
            ColorBackground = GetColor(pnl_colBackground),
            ColorSolid = GetColor(pnl_colSolid),
            ColorGrayHatch = GetColor(pnl_colGrayHatch),
            ColorBlueHatch = GetColor(pnl_colBlueHatch),
            ColorRedHatch = GetColor(pnl_colRedHatch),
            ColorGreenHatch = GetColor(pnl_colGreenHatch),
            ColorYellowHatch = GetColor(pnl_colYellowHatch),
            ColorShotBlock = GetColor(pnl_colShot),
            ColorBombBlock = GetColor(pnl_colBombs),
            ColorPowerBlock = GetColor(pnl_colPowerBombs),
            ColorMissileBlock = GetColor(pnl_colMissile),
            ColorSuperBlock = GetColor(pnl_colSuper),
            ColorSpeedBlock = GetColor(pnl_colSpeed),
            ColorScrewBlock = GetColor(pnl_colScrew),
            ColorCrumbleBlock = GetColor(pnl_colCrumble),
        };
    }

    private void pnl_color_Click(object sender, PointerPressedEventArgs e)
    {
        if (sender is not Border p) return;

        DColor c = GetColor(p);
        if (!ColorPickDialog.Pick(this, ref c)) return;

        SetColor(p, c);
    }

    private void btn_reset_Click(object sender, RoutedEventArgs e)
    {
        Colors = new();
        UpdatePanels();
    }
}

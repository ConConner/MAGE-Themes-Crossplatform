using Avalonia.Media;
using Avalonia.Media.Immutable;
using DColor = System.Drawing.Color;
using AColor = Avalonia.Media.Color;

namespace mage.UI;

/// <summary>Conversions between <c>System.Drawing.Color</c> (used by the ported editor code) and Avalonia colours / brushes.</summary>
public static class Colors
{
    public static AColor ToAvalonia(this DColor c) => AColor.FromArgb(c.A, c.R, c.G, c.B);
    public static DColor ToDrawing(this AColor c) => DColor.FromArgb(c.A, c.R, c.G, c.B);

    /// <summary>Immutable solid brush (cheap, safe to cache).</summary>
    public static IBrush ToBrush(this DColor c) => new ImmutableSolidColorBrush(c.ToAvalonia());
    public static IBrush ToBrush(this AColor c) => new ImmutableSolidColorBrush(c);

    /// <summary>Pen with the given (screen pixel) thickness.</summary>
    public static IPen ToPen(this DColor c, double thickness = 1) => new Pen(c.ToBrush(), thickness);

    /// <summary>Packed 0xAARRGGBB (same as <c>Color.ToArgb()</c>).</summary>
    public static int ToArgb(this AColor c) => (c.A << 24) | (c.R << 16) | (c.G << 8) | c.B;
}

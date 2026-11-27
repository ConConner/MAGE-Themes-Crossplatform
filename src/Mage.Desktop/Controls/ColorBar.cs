using Avalonia;
using Avalonia.Input;
using Avalonia.Media;
using System;
using DColor = System.Drawing.Color;

namespace mage.Controls;

public enum ColorChannel
{
    Red,
    Green,
    Blue
}

/// <summary>
/// 15bpp colour channel slider (0..31) drawn as a ramp of the channel with a marker. Port of <c>mage/Controls/ColorBar.cs</c>:
/// same properties, <see cref="ValueChanged"/> while dragging and <see cref="ValueCommitted"/> when the user finished.
/// </summary>
public class ColorBar : ThemedControl
{
    // 15bpp: 5 bits per channel -> 32 levels
    private const int Levels = 32;
    private const int MaxValue = Levels - 1;

    private bool dragging;
    private ColorChannel channel = ColorChannel.Red;
    private int red, green, blue;
    private int markerWidth = 4;
    private int minBarHeight = 3;
    private DColor? borderColor, markerColor;

    public ColorBar()
    {
        Focusable = true;
    }

    public ColorChannel Channel
    {
        get => channel;
        set { if (channel == value) return; channel = value; InvalidateVisual(); }
    }

    /// <summary>Marker outline. Unset = theme primary outline (ThemeSwitcher did <c>cbar.BorderColor = PrimaryOutline</c>).</summary>
    public DColor BorderColor { get => borderColor ?? Palette.PrimaryOutline; set { borderColor = value; InvalidateVisual(); } }
    /// <summary>Marker fill. Unset = theme background.</summary>
    public DColor MarkerColor { get => markerColor ?? Palette.BackgroundColor; set { markerColor = value; InvalidateVisual(); } }

    public int MarkerWidth
    {
        get => markerWidth;
        set { value = Math.Max(2, value); if (markerWidth == value) return; markerWidth = value; InvalidateVisual(); }
    }

    public int MinimumBarHeight
    {
        get => minBarHeight;
        set { minBarHeight = Math.Max(1, value); InvalidateMeasure(); }
    }

    /// <summary>Value of this bar's channel, 0..31.</summary>
    public int Value
    {
        get => GetChannel(channel);
        set => SetChannelInternal(channel, value, true);
    }

    public int Red { get => red; set => SetChannelInternal(ColorChannel.Red, value, true); }
    public int Green { get => green; set => SetChannelInternal(ColorChannel.Green, value, true); }
    public int Blue { get => blue; set => SetChannelInternal(ColorChannel.Blue, value, true); }

    /// <summary>Current colour expanded to 8 bit per channel.</summary>
    public DColor SelectedColor => DColor.FromArgb(Expand5To8(red), Expand5To8(green), Expand5To8(blue));

    public event EventHandler ValueChanged;
    public event EventHandler ValueCommitted;

    public void SetColor(int r, int g, int b)
    {
        SetChannelInternal(ColorChannel.Red, r, false);
        SetChannelInternal(ColorChannel.Green, g, false);
        SetChannelInternal(ColorChannel.Blue, b, false);
    }

    private static int Expand5To8(int v) => (v << 3) | (v >> 2);

    private int GetChannel(ColorChannel c) => c switch { ColorChannel.Red => red, ColorChannel.Green => green, _ => blue };

    private void SetChannelInternal(ColorChannel c, int value, bool raise)
    {
        value = Math.Clamp(value, 0, MaxValue);
        if (GetChannel(c) == value) return;
        switch (c)
        {
            case ColorChannel.Red: red = value; break;
            case ColorChannel.Green: green = value; break;
            default: blue = value; break;
        }
        InvalidateVisual();
        if (raise && c == channel) OnValueChanged(EventArgs.Empty);
    }

    protected virtual void OnValueChanged(EventArgs e) => ValueChanged?.Invoke(this, e);
    protected virtual void OnValueCommitted(EventArgs e) => ValueCommitted?.Invoke(this, e);

    protected override Size MeasureOverride(Size availableSize)
        => new(Math.Max(markerWidth, double.IsInfinity(availableSize.Width) ? 256 : Math.Min(256, availableSize.Width)), Math.Max(minBarHeight, 20));

    // --- input --------------------------------------------------------

    protected override void OnPointerPressed(PointerPressedEventArgs e)
    {
        base.OnPointerPressed(e);
        if (!e.GetCurrentPoint(this).Properties.IsLeftButtonPressed) return;
        Focus();
        dragging = true;
        e.Pointer.Capture(this);
        ValueFromX(e.GetPosition(this).X);
        e.Handled = true;
    }

    protected override void OnPointerMoved(PointerEventArgs e)
    {
        base.OnPointerMoved(e);
        if (dragging) ValueFromX(e.GetPosition(this).X);
    }

    protected override void OnPointerReleased(PointerReleasedEventArgs e)
    {
        base.OnPointerReleased(e);
        if (!dragging) return;
        dragging = false;
        e.Pointer.Capture(null);
        OnValueCommitted(EventArgs.Empty);
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);
        int step = (e.KeyModifiers & KeyModifiers.Control) != 0 ? 4 : 1;
        switch (e.Key)
        {
            case Key.Left: Value -= step; e.Handled = true; break;
            case Key.Right: Value += step; e.Handled = true; break;
            case Key.Home: Value = 0; e.Handled = true; break;
            case Key.End: Value = MaxValue; e.Handled = true; break;
        }
        if (e.Handled) OnValueCommitted(EventArgs.Empty);
    }

    /// <summary>Maps a pixel x to a value using segment centres.</summary>
    private void ValueFromX(double xPos)
    {
        int width = (int)Bounds.Width;
        int travel = Math.Max(1, width - markerWidth);
        int x = Math.Clamp((int)xPos - markerWidth / 2, 0, travel);
        Value = (x * MaxValue + travel / 2) / travel;
    }

    // --- rendering ----------------------------------------------------

    public override void Render(DrawingContext ctx)
    {
        int width = (int)Bounds.Width, height = (int)Bounds.Height;
        if (width <= 0 || height <= 0) return;

        int r8 = Expand5To8(red), g8 = Expand5To8(green), b8 = Expand5To8(blue);
        Color from, to;
        switch (channel)
        {
            case ColorChannel.Red: from = Color.FromRgb(0, (byte)g8, (byte)b8); to = Color.FromRgb(255, (byte)g8, (byte)b8); break;
            case ColorChannel.Green: from = Color.FromRgb((byte)r8, 0, (byte)b8); to = Color.FromRgb((byte)r8, 255, (byte)b8); break;
            default: from = Color.FromRgb((byte)r8, (byte)g8, 0); to = Color.FromRgb((byte)r8, (byte)g8, 255); break;
        }
        // continuous 0..255 ramp, no visible banding (first pixel = 0, last pixel = 255)
        var ramp = new LinearGradientBrush
        {
            StartPoint = new RelativePoint(0.5 / width, 0, RelativeUnit.Relative),
            EndPoint = new RelativePoint(1 - 0.5 / width, 0, RelativeUnit.Relative),
            GradientStops = { new GradientStop(from, 0), new GradientStop(to, 1) },
        };
        ctx.DrawRectangle(ramp, null, new Rect(0, 0, width, height));

        // marker: distributed over the full travel so 0 is flush left and Max flush right
        int value = GetChannel(channel);
        int travel = Math.Max(0, width - markerWidth);
        int start = (value * travel + MaxValue / 2) / MaxValue;
        int end = Math.Min(width, start + markerWidth);
        var markerRect = new Rect(start, 0, end - start, height);
        ctx.DrawRectangle(Brush(MarkerColor), null, markerRect);
        ctx.DrawRectangle(null, new Pen(Brush(BorderColor), 1), new Rect(markerRect.X + 0.5, 0.5, Math.Max(0, markerRect.Width - 1), Math.Max(0, height - 1)));
    }
}

using Avalonia;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Platform;
using System;
using DColor = System.Drawing.Color;

namespace mage.Controls;

/// <summary>
/// Hue/saturation matrix with a value (brightness) bar, quantised to 15bpp. Port of <c>mage/Controls/HsvColorPicker.cs</c>:
/// same properties, <see cref="ColorChanged"/> while dragging, <see cref="ColorCommitted"/> when the user finished, and the
/// static <see cref="HsvToRgb"/> / <see cref="RgbToHsv"/> helpers (all components 0..255).
/// </summary>
public unsafe class HsvColorPicker : ThemedControl
{
    private const int Max = 255;

    private int[] gradient;               // static pixels (0xAARRGGBB), depends only on the size
    private int gradientWidth, gradientHeight;
    private WriteableBitmap composed;     // gradient + markers
    private bool dirty = true;

    private enum Drag { None, Matrix, Bar }
    private Drag drag;

    private int hue, sat = Max, val = Max;
    private int barWidth = 20;
    private int gap = 4;
    private int markerWidth = 4;
    private int markerRadius = 5;
    private DColor? borderColor, markerColor;
    private DColor backColor = DColor.Transparent;

    public HsvColorPicker()
    {
        Focusable = true;
    }

    // --- appearance ---------------------------------------------------

    /// <summary>Marker outline. Unset = theme primary outline.</summary>
    public DColor BorderColor { get => borderColor ?? Palette.PrimaryOutline; set { borderColor = value; MarkDirty(); } }
    /// <summary>Marker fill. Unset = theme background.</summary>
    public DColor MarkerColor { get => markerColor ?? Palette.BackgroundColor; set { markerColor = value; MarkDirty(); } }
    /// <summary>Colour of the gap between matrix and bar (original: the control's BackColor). Transparent = see through.</summary>
    public DColor BackColor { get => backColor; set { backColor = value; InvalidateGradient(); } }

    public int MarkerWidth { get => markerWidth; set { value = Math.Max(2, value); if (markerWidth == value) return; markerWidth = value; MarkDirty(); } }
    public int MarkerRadius { get => markerRadius; set { value = Math.Max(2, value); if (markerRadius == value) return; markerRadius = value; MarkDirty(); } }
    public int ValueBarWidth { get => barWidth; set { value = Math.Max(3, value); if (barWidth == value) return; barWidth = value; InvalidateGradient(); } }
    public int Spacing { get => gap; set { value = Math.Max(0, value); if (gap == value) return; gap = value; InvalidateGradient(); } }

    // --- state --------------------------------------------------------

    public int Hue { get => hue; set => SetHsv(value, sat, val, true); }
    public int Saturation { get => sat; set => SetHsv(hue, value, val, true); }
    public int Value { get => val; set => SetHsv(hue, sat, value, true); }

    /// <summary>Current colour, quantised to 15bpp then expanded to 8 bit.</summary>
    public DColor SelectedColor
    {
        get
        {
            GetRgb5(out int r, out int g, out int b);
            return DColor.FromArgb(Expand5To8(r), Expand5To8(g), Expand5To8(b));
        }
    }

    public event EventHandler ColorChanged;
    public event EventHandler ColorCommitted;

    protected virtual void OnColorChanged(EventArgs e) => ColorChanged?.Invoke(this, e);
    protected virtual void OnColorCommitted(EventArgs e) => ColorCommitted?.Invoke(this, e);

    // --- rgb api ------------------------------------------------------

    /// <summary>Gets the current colour as 5 bit channels (0..31).</summary>
    public void GetRgb5(out int red, out int green, out int blue)
    {
        HsvToRgb(hue, sat, val, out int r, out int g, out int b);
        red = r >> 3;
        green = g >> 3;
        blue = b >> 3;
    }

    /// <summary>Sets the colour from 5 bit channels (0..31).</summary>
    public void SetRgb5(int red, int green, int blue)
        => SetRgb8(Expand5To8(Math.Clamp(red, 0, 31)), Expand5To8(Math.Clamp(green, 0, 31)), Expand5To8(Math.Clamp(blue, 0, 31)));

    public void SetRgb8(int red, int green, int blue)
    {
        RgbToHsv(Math.Clamp(red, 0, 255), Math.Clamp(green, 0, 255), Math.Clamp(blue, 0, 255), out int h, out int s, out int v);
        if (s == 0) h = hue;
        if (v == 0) s = sat;
        SetHsv(h, s, v, true);
    }

    public void SetColor(DColor c) => SetRgb8(c.R, c.G, c.B);

    public void SetHsv(int h, int s, int v) => SetHsv(h, s, v, true);

    private void SetHsv(int h, int s, int v, bool raise)
    {
        h = ((h % (Max + 1)) + Max + 1) % (Max + 1);
        s = Math.Clamp(s, 0, Max);
        v = Math.Clamp(v, 0, Max);
        if (h == hue && s == sat && v == val) return;
        hue = h; sat = s; val = v;
        MarkDirty();
        if (raise) OnColorChanged(EventArgs.Empty);
    }

    private static int Expand5To8(int v) => (v << 3) | (v >> 2);

    // --- layout -------------------------------------------------------

    private int W => (int)Bounds.Width;
    private int H => (int)Bounds.Height;

    /// <summary>Hue / saturation matrix area (control coordinates).</summary>
    public PixelRect MatrixRectangle => new(0, 0, Math.Max(1, W - barWidth - gap), H);
    /// <summary>Value bar area.</summary>
    public PixelRect ValueBarRectangle => new(W - barWidth, 0, barWidth, H);

    protected override Size MeasureOverride(Size availableSize)
        => new(Math.Max(barWidth + gap + 8, double.IsInfinity(availableSize.Width) ? 256 : Math.Min(256, availableSize.Width)),
               Math.Max(markerWidth * 2, double.IsInfinity(availableSize.Height) ? 200 : Math.Min(200, availableSize.Height)));

    private void MarkDirty() { dirty = true; InvalidateVisual(); }

    private void InvalidateGradient() { gradient = null; MarkDirty(); }

    protected override void OnThemeChanged() => MarkDirty();

    // --- input --------------------------------------------------------

    protected override void OnPointerPressed(PointerPressedEventArgs e)
    {
        base.OnPointerPressed(e);
        if (!e.GetCurrentPoint(this).Properties.IsLeftButtonPressed) return;
        Focus();
        Point p = e.GetPosition(this);
        e.Pointer.Capture(this);
        if ((int)p.X >= ValueBarRectangle.X) { drag = Drag.Bar; ValueFromY((int)p.Y); }
        else { drag = Drag.Matrix; HueSatFromPoint((int)p.X, (int)p.Y); }
        e.Handled = true;
    }

    protected override void OnPointerMoved(PointerEventArgs e)
    {
        base.OnPointerMoved(e);
        Point p = e.GetPosition(this);
        switch (drag)
        {
            case Drag.Bar: ValueFromY((int)p.Y); break;
            case Drag.Matrix: HueSatFromPoint((int)p.X, (int)p.Y); break;
        }
    }

    protected override void OnPointerReleased(PointerReleasedEventArgs e)
    {
        base.OnPointerReleased(e);
        if (drag == Drag.None) return;
        drag = Drag.None;
        e.Pointer.Capture(null);
        OnColorCommitted(EventArgs.Empty);
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);
        int step = (e.KeyModifiers & KeyModifiers.Control) != 0 ? 16 : 4;
        switch (e.Key)
        {
            case Key.Left: Hue -= step; e.Handled = true; break;
            case Key.Right: Hue += step; e.Handled = true; break;
            case Key.Up: Saturation += step; e.Handled = true; break;
            case Key.Down: Saturation -= step; e.Handled = true; break;
            case Key.PageUp: Value += step; e.Handled = true; break;
            case Key.PageDown: Value -= step; e.Handled = true; break;
        }
        if (e.Handled) OnColorCommitted(EventArgs.Empty);
    }

    private void ValueFromY(int y)
    {
        int travel = Math.Max(1, H - markerWidth);
        y = Math.Clamp(y - markerWidth / 2, 0, travel);
        SetHsv(hue, sat, Max - (y * Max + travel / 2) / travel, true);
    }

    private void HueSatFromPoint(int x, int y)
    {
        PixelRect m = MatrixRectangle;
        int tw = Math.Max(1, m.Width - 1);
        int th = Math.Max(1, m.Height - 1);
        x = Math.Clamp(x, 0, tw);
        y = Math.Clamp(y, 0, th);
        SetHsv((x * Max + tw / 2) / tw, Max - (y * Max + th / 2) / th, val, true);
    }

    // --- rendering ----------------------------------------------------

    public override void Render(DrawingContext ctx)
    {
        int width = W, height = H;
        if (width <= 0 || height <= 0) return;

        if (gradient == null || gradientWidth != width || gradientHeight != height)
        {
            gradient = RenderGradient(width, height);
            gradientWidth = width;
            gradientHeight = height;
            dirty = true;
        }

        if (dirty || composed == null || composed.PixelSize.Width != width || composed.PixelSize.Height != height)
        {
            composed?.Dispose();
            composed = Compose(gradient, width, height);
            dirty = false;
        }

        ctx.DrawImage(composed, new Rect(0, 0, width, height), new Rect(0, 0, width, height));
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnDetachedFromVisualTree(e);
        composed?.Dispose();
        composed = null;
        dirty = true;
    }

    private static int Pack(int r, int g, int b) => unchecked((int)0xFF000000) | (r << 16) | (g << 8) | b;

    /// <summary>Static gradients: full value hue/sat matrix + grey value ramp.</summary>
    private int[] RenderGradient(int width, int height)
    {
        var px = new int[width * height];
        int back = backColor.ToArgb();

        PixelRect m = MatrixRectangle;
        PixelRect bar = ValueBarRectangle;

        // hue (x) / saturation (y) at full value
        int tw = Math.Max(1, m.Width - 1);
        int th = Math.Max(1, m.Height - 1);
        for (int y = 0; y < m.Height; y++)
        {
            int s = Max - y * Max / th;
            for (int x = 0; x < m.Width; x++)
            {
                HsvToRgb(x * Max / tw, s, Max, out int r, out int g, out int b);
                px[(m.Y + y) * width + m.X + x] = Pack(r, g, b);
            }
        }

        // gap + vertical value ramp (white top -> black bottom)
        int bth = Math.Max(1, bar.Height - 1);
        for (int y = 0; y < height; y++)
        {
            for (int x = m.X + m.Width; x < bar.X; x++) px[y * width + x] = back;
            int v = Max - y * Max / bth;
            int grey = Pack(v, v, v);
            for (int x = bar.X; x < bar.X + bar.Width && x < width; x++) px[y * width + x] = grey;
        }
        return px;
    }

    private WriteableBitmap Compose(int[] source, int width, int height)
    {
        var wb = new WriteableBitmap(new PixelSize(width, height), new Vector(96, 96), PixelFormat.Bgra8888, AlphaFormat.Unpremul);
        using ILockedFramebuffer fb = wb.Lock();
        int stride = fb.RowBytes / 4;
        int* ptr = (int*)fb.Address;
        for (int y = 0; y < height; y++)
            for (int x = 0; x < width; x++)
                ptr[y * stride + x] = source[y * width + x];

        DrawCircleMarker(ptr, stride, MatrixRectangle);
        DrawBarMarker(ptr, stride, ValueBarRectangle);
        return wb;
    }

    private void DrawBarMarker(int* ptr, int stride, PixelRect bar)
    {
        int travel = Math.Max(0, bar.Height - markerWidth);
        int start = ((Max - val) * travel + Max / 2) / Max;
        int end = Math.Min(bar.Height, start + markerWidth);

        int border = Pack(BorderColor.R, BorderColor.G, BorderColor.B);
        int fill = Pack(MarkerColor.R, MarkerColor.G, MarkerColor.B);

        for (int y = start; y < end; y++)
        {
            int* p = ptr + (bar.Y + y) * stride;
            bool edgeRow = y == start || y == end - 1;
            for (int x = 0; x < bar.Width; x++)
            {
                bool edgeCol = x == 0 || x == bar.Width - 1;
                p[bar.X + x] = edgeRow || edgeCol ? border : fill;
            }
        }
    }

    /// <summary>Ring marker: outer border ring, inner ring in marker colour.</summary>
    private void DrawCircleMarker(int* ptr, int stride, PixelRect m)
    {
        int tw = Math.Max(1, m.Width - 1);
        int th = Math.Max(1, m.Height - 1);
        int cx = m.X + (hue * tw + Max / 2) / Max;
        int cy = m.Y + ((Max - sat) * th + Max / 2) / Max;

        int rOut = markerRadius;
        int rIn = Math.Max(1, markerRadius - 2);

        int border = Pack(BorderColor.R, BorderColor.G, BorderColor.B);
        int fill = Pack(MarkerColor.R, MarkerColor.G, MarkerColor.B);

        int outSq = rOut * rOut;
        int midSq = (rOut - 1) * (rOut - 1);
        int inSq = rIn * rIn;

        for (int dy = -rOut; dy <= rOut; dy++)
        {
            int y = cy + dy;
            if (y < m.Y || y >= m.Y + m.Height) continue;
            int* p = ptr + y * stride;
            for (int dx = -rOut; dx <= rOut; dx++)
            {
                int x = cx + dx;
                if (x < m.X || x >= m.X + m.Width) continue;
                int d = dx * dx + dy * dy;
                if (d > outSq) continue;
                if (d > midSq) p[x] = border;
                else if (d >= inSq) p[x] = fill;
            }
        }
    }

    // --- hsv <-> rgb (all components 0..255) --------------------------

    public static void HsvToRgb(int h, int s, int v, out int r, out int g, out int b)
    {
        if (s == 0) { r = g = b = v; return; }

        int region = h * 6 / 256;
        int rem = h * 6 - region * 256;
        int p = v * (255 - s) / 255;
        int q = v * (255 - s * rem / 255) / 255;
        int t = v * (255 - s * (255 - rem) / 255) / 255;

        switch (region)
        {
            case 0: r = v; g = t; b = p; break;
            case 1: r = q; g = v; b = p; break;
            case 2: r = p; g = v; b = t; break;
            case 3: r = p; g = q; b = v; break;
            case 4: r = t; g = p; b = v; break;
            default: r = v; g = p; b = q; break;
        }
    }

    public static void RgbToHsv(int r, int g, int b, out int h, out int s, out int v)
    {
        int max = Math.Max(r, Math.Max(g, b));
        int min = Math.Min(r, Math.Min(g, b));
        int delta = max - min;

        v = max;
        s = max == 0 ? 0 : delta * 255 / max;

        if (delta == 0) { h = 0; return; }

        int hue6;
        if (max == r) hue6 = (g - b) * 256 / delta;
        else if (max == g) hue6 = 512 + (b - r) * 256 / delta;
        else hue6 = 1024 + (r - g) * 256 / delta;

        h = ((hue6 / 6) + 256) % 256;
    }
}

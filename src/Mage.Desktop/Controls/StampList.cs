using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using mage.Stamps;
using mage.Theming;
using mage.UI;
using System;
using System.Collections.Generic;
using DrawingBitmap = mage.Drawing.Bitmap;

namespace mage.Controls;

/// <summary>
/// Shows stamps as buttons with a preview image. The buttons have a fixed size and wrap into
/// more columns when the list gets wider.
/// Port of <c>mage/Controls/StampList.cs</c>: a <see cref="WrapPanel"/> in a <see cref="ScrollViewer"/> replaces the
/// FlowLayoutPanel, and the previews are scaled while drawing (smoothly when shrinking) instead of in a bitmap.
/// </summary>
public class StampList : UserControl
{
    public const int DefaultButtonSize = 76;

    private readonly List<StampButton> buttons = new();
    private readonly WrapPanel panel;
    private readonly ScrollViewer scroll;
    private readonly TextBlock emptyLabel;

    /// <summary>
    /// Index of the selected stamp, -1 if none is selected
    /// </summary>
    public int SelectedIndex
    {
        get => selectedIndex;
        set
        {
            if (value < -1 || value >= buttons.Count) value = -1;
            if (selectedIndex == value) return;
            selectedIndex = value;
            for (int i = 0; i < buttons.Count; i++) buttons[i].Selected = i == value;
            if (value != -1) buttons[value].BringIntoView();
            SelectedIndexChanged?.Invoke(this, EventArgs.Empty);
        }
    }
    private int selectedIndex = -1;

    public int Count => buttons.Count;

    public int ButtonSize { get; set; } = DefaultButtonSize;

    /// <summary>
    /// Text that is shown when the list has no stamps
    /// </summary>
    public string EmptyText
    {
        get => emptyLabel.Text;
        set => emptyLabel.Text = value;
    }

    public event EventHandler SelectedIndexChanged;

    /// <summary>
    /// Raised when a stamp gets double clicked
    /// </summary>
    public event EventHandler StampActivated;

    public StampList()
    {
        emptyLabel = new TextBlock
        {
            Text = "No stamps",
            TextWrapping = TextWrapping.Wrap,
            TextAlignment = TextAlignment.Center,
            HorizontalAlignment = HorizontalAlignment.Stretch,
            Margin = new Thickness(4, 12),
        };
        panel = new WrapPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(2) };
        scroll = new ScrollViewer
        {
            HorizontalScrollBarVisibility = Avalonia.Controls.Primitives.ScrollBarVisibility.Disabled,
            VerticalScrollBarVisibility = Avalonia.Controls.Primitives.ScrollBarVisibility.Auto,
            Content = panel,
        };
        Content = new Panel { Children = { scroll, emptyLabel } };
        emptyLabel.VerticalAlignment = VerticalAlignment.Top;
    }

    /// <summary>
    /// Replaces all buttons. Previews are drawn with <paramref name="tileImage"/>.
    /// </summary>
    public void SetStamps(IReadOnlyList<Stamp> stamps, DrawingBitmap tileImage, int selected = -1)
    {
        panel.Children.Clear();
        buttons.Clear();

        for (int i = 0; i < stamps.Count; i++)
        {
            StampButton b = CreateButton();
            if (tileImage != null) b.Preview = RenderPreview(stamps[i], tileImage);
            buttons.Add(b);
            panel.Children.Add(b);
        }

        emptyLabel.IsVisible = stamps.Count == 0;

        // always raise SelectedIndexChanged, the stamps behind the index changed
        selectedIndex = -2;
        SelectedIndex = selected;
    }

    /// <summary>
    /// Redraws the preview of one stamp
    /// </summary>
    public void UpdatePreview(int index, Stamp stamp, DrawingBitmap tileImage)
    {
        if (index < 0 || index >= buttons.Count) return;
        buttons[index].Preview = RenderPreview(stamp, tileImage);
    }

    private static Bitmap RenderPreview(Stamp stamp, DrawingBitmap tileImage)
    {
        using DrawingBitmap image = StampRenderer.RenderPreviewImage(stamp, tileImage);
        return image?.ToAvalonia();
    }

    private StampButton CreateButton()
    {
        StampButton b = new StampButton
        {
            Width = ButtonSize,
            Height = ButtonSize,
            Margin = new Thickness(2),
        };
        b.PointerPressed += (s, e) =>
        {
            if (!e.GetCurrentPoint(b).Properties.IsLeftButtonPressed) return;
            SelectedIndex = buttons.IndexOf(b);
            if (e.ClickCount == 2) StampActivated?.Invoke(this, EventArgs.Empty);
        };
        return b;
    }

    /// <summary>Clicks the button of stamp <paramref name="index"/> (tests).</summary>
    internal StampButton ButtonAt(int index) => buttons[index];

    internal class StampButton : ThemedControl
    {
        private const int PreviewMargin = 4;

        public Bitmap Preview
        {
            get => preview;
            set
            {
                preview?.Dispose();
                preview = value;
                InvalidateVisual();
            }
        }
        private Bitmap preview;

        public bool Selected
        {
            get => selected;
            set => Set(ref selected, value);
        }
        private bool selected;
        private bool hovered;

        public StampButton()
        {
            Cursor = HandCursor;
        }

        protected override void OnPointerEntered(PointerEventArgs e)
        {
            base.OnPointerEntered(e);
            Set(ref hovered, true);
        }

        protected override void OnPointerExited(PointerEventArgs e)
        {
            base.OnPointerExited(e);
            Set(ref hovered, false);
        }

        public override void Render(DrawingContext ctx)
        {
            ThemeColors theme = Palette;
            Rect rect = new Rect(Bounds.Size);

            // preview area is a bit darker or lighter than the background, so stamps stand out
            System.Drawing.Color back = theme.IsDarkTheme
                ? Mix(theme.BackgroundColor, System.Drawing.Color.Black, 0.15f)
                : Mix(theme.BackgroundColor, System.Drawing.Color.White, 0.5f);
            if (hovered && !selected) back = System.Drawing.Color.FromArgb(0x40, theme.AccentColor);
            ctx.FillRectangle(Brush(theme.BackgroundColor), rect);
            ctx.FillRectangle(Brush(back), rect);

            if (preview != null)
            {
                double size = Math.Min(rect.Width, rect.Height) - 2 * PreviewMargin;
                double w = preview.PixelSize.Width, h = preview.PixelSize.Height;
                double scale = Math.Min(size / w, size / h);
                BitmapInterpolationMode mode;
                if (scale >= 1)
                {
                    // whole numbers keep the pixels even
                    scale = Math.Floor(scale);
                    mode = BitmapInterpolationMode.None;
                }
                else
                {
                    mode = BitmapInterpolationMode.HighQuality;
                }
                double dw = Math.Max(1, Math.Floor(w * scale)), dh = Math.Max(1, Math.Floor(h * scale));
                Rect dst = new Rect(Math.Floor((rect.Width - dw) / 2), Math.Floor((rect.Height - dh) / 2), dw, dh);
                using (ctx.PushRenderOptions(new RenderOptions { BitmapInterpolationMode = mode }))
                {
                    ctx.DrawImage(preview, new Rect(0, 0, w, h), dst);
                }
            }

            if (selected)
            {
                ctx.DrawRectangle(new Pen(Brush(theme.AccentColor), 3), rect.Deflate(1.5));
            }
            else
            {
                ctx.DrawRectangle(new Pen(Brush(theme.PrimaryOutline), 1), rect.Deflate(0.5));
            }
        }

        // (original: ControlPaint.Dark / Light)
        private static System.Drawing.Color Mix(System.Drawing.Color a, System.Drawing.Color b, float t)
        {
            t = Math.Clamp(t, 0, 1);
            return System.Drawing.Color.FromArgb(
                (int)(a.R + (b.R - a.R) * t), (int)(a.G + (b.G - a.G) * t), (int)(a.B + (b.B - a.B) * t));
        }
    }
}

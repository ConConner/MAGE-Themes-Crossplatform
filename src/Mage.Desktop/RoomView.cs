using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Platform;
using Avalonia.Threading;
using mage.Drawing;
using mage.Warnings;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Pen = Avalonia.Media.Pen;
using Brushes = Avalonia.Media.Brushes;
using DashStyle = Avalonia.Media.DashStyle;
using PixelFormat = mage.Drawing.PixelFormat;
using DPoint = System.Drawing.Point;
using DRect = System.Drawing.Rectangle;
using DrawingBitmap = mage.Drawing.Bitmap;
using AvBitmap = Avalonia.Media.Imaging.Bitmap;

namespace mage;

/// <summary>Mouse event of the room view. <see cref="X"/>/<see cref="Y"/> are in view pixels (room pixels &lt;&lt; zoom), like WinForms
/// <c>MouseEventArgs.X/Y</c> (may be outside of the room while a button is held).</summary>
public class RoomMouseEventArgs : EventArgs
{
    public int X { get; init; }
    public int Y { get; init; }
    /// <summary>For down/up the button that changed, for move the single pressed button (None if none or more than one – WinForms flag semantics).</summary>
    public MouseButton Button { get; init; }
    public KeyModifiers Modifiers { get; init; }
    public int Clicks { get; init; }
    public bool Shift => (Modifiers & KeyModifiers.Shift) != 0;
    public bool Control => mage.UI.HotKeys.IsPrimary(Modifiers);   // Command on macOS
}

/// <summary>
/// Port of <c>mage/RoomView.cs</c>: shows the rendered room (backgrounds, sprites, outlines, clipdata) with a red cursor rectangle, a marching ants
/// selection and the pulsing rule-warning highlights. The room is drawn by <see cref="Redraw"/> (same code as the original) into a 15 bit bitmap and
/// only the redrawn region is converted and uploaded to the GPU bitmap. Scrolls inside its own <see cref="ScrollViewer"/>.
/// <para><see cref="redRect"/> / <see cref="selRect"/> are in view pixels (room pixels &lt;&lt; zoom) exactly like in the original so FormMain's code is unchanged.</para>
/// </summary>
public class RoomView : UserControl
{
    // ---------------------------------------------------------------- properties
    public bool HasSelection => selRect.X != -1;

    public FormMain Main { get => main; set => main = value; }

    public Room Room
    {
        get => room;
        set
        {
            room = value;
            canvas.SetImage(room == null ? null : new DrawingBitmap(room.Width * 16, room.Height * 16, PixelFormat.Format16bppRgb555));
        }
    }

    /// <summary>The 15 bit bitmap holding the rendered room (original: <c>BackgroundImage</c>).</summary>
    public DrawingBitmap BackgroundImage => canvas.Image;

    public int Zoom => zoom;

    /// <summary>The scrolling surface (pointer events are raised from here); the context menu is attached to it.</summary>
    public Control Surface => canvas;

    public ScrollViewer ScrollViewer => scroller;

    // ---------------------------------------------------------------- fields
    public DRect redRect;
    public DRect selRect;
    private int zoom;
    private FormMain main;
    private Room room;
    private readonly ScrollViewer scroller;
    private readonly RoomCanvas canvas;

    // rule warnings
    private IReadOnlyList<RuleError> errors;
    private readonly List<DRect> errorRects = new();
    /// <summary>Area of the warning selected in the warning list, in tile units.</summary>
    public DRect? HighlightedWarning = null;
    private float pulsePhase;
    private int dashOffset;

    private DRect HighlightedWarningRect
    {
        get
        {
            if (HighlightedWarning is null) return new DRect(-1, -1, 0, 0);
            return TileAreaToView(HighlightedWarning.Value);
        }
    }

    private DRect TileAreaToView(DRect area) =>
        new((area.X * 16) << zoom, (area.Y * 16) << zoom, (area.Width * 16) << zoom, (area.Height * 16) << zoom);

    // pens (original: GDI pens)
    private static readonly Avalonia.Media.Pen RedPen = new(Brushes.Red, 1);

    private readonly DispatcherTimer dashTimer;
    private readonly DispatcherTimer pulseTimer;

    // ---------------------------------------------------------------- events
    /// <summary>Raised on mouse wheel over the view (original: <c>Scrolled</c>, WinForms MouseEventArgs; <c>e.Delta.Y</c> replaces <c>e.Delta</c>).</summary>
    public event EventHandler<PointerWheelEventArgs> Scrolled;
    public event EventHandler<RoomMouseEventArgs> RoomMouseDown;
    public event EventHandler<RoomMouseEventArgs> RoomMouseMove;
    public event EventHandler<RoomMouseEventArgs> RoomMouseUp;
    public event EventHandler RoomMouseLeave;
    public event EventHandler RoomDoubleClick;

    public RoomView()
    {
        canvas = new RoomCanvas(this);
        scroller = new ScrollViewer
        {
            HorizontalScrollBarVisibility = ScrollBarVisibility.Auto,
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
            Content = canvas,
        };
        Content = scroller;
        Focusable = false;

        dashTimer = new DispatcherTimer(TimeSpan.FromMilliseconds(100), DispatcherPriority.Background, (_, _) =>
        {
            dashOffset = (dashOffset + 1) % 5;
            if (selRect.X != -1) canvas.InvalidateVisual();
        });
        pulseTimer = new DispatcherTimer(TimeSpan.FromMilliseconds(33), DispatcherPriority.Background, OnPulseTick);
    }

    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        dashTimer.Start();
        if (errorRects.Count > 0) pulseTimer.Start();
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnDetachedFromVisualTree(e);
        dashTimer.Stop();
        pulseTimer.Stop();
    }

    private void OnPulseTick(object sender, EventArgs e)
    {
        pulsePhase += 0.12f;
        if (pulsePhase > MathF.Tau) pulsePhase -= MathF.Tau;
        canvas.InvalidateVisual();
    }

    // ---------------------------------------------------------------- original public API
    /// <summary>WinForms <c>Invalidate()</c>: the overlay (cursor/selection/warnings) is repainted.</summary>
    public void Invalidate() => canvas.InvalidateVisual();

    /// <summary>WinForms <c>Invalidate(Rectangle)</c> (view pixels).</summary>
    public void Invalidate(DRect rect) => canvas.InvalidateVisual();

    public bool UpdateZoom(int newZoom, bool resize)
    {
        if (zoom == newZoom) return false;

        zoom = newZoom;
        RebuildErrorRectangles();

        if (resize) canvas.InvalidateMeasure();
        canvas.InvalidateVisual();
        return true;
    }

    public void Reset()
    {
        int size = (16 << zoom) - 1;
        redRect = new DRect(-1, -1, size, size);
        selRect = new DRect(-1, -1, size, size);
    }

    public void MoveRed(int x, int y)
    {
        redRect.X = x << (4 + zoom);
        redRect.Y = y << (4 + zoom);
    }

    public void ResizeRed(int w, int h)
    {
        int shift = 4 + zoom;
        redRect.Width = (w << shift) - 1;
        redRect.Height = (h << shift) - 1;
    }

    public void ResizeSelection(DRect rect)
    {
        int shift = 4 + zoom;
        selRect = new DRect(rect.X << shift, rect.Y << shift, (rect.Width << shift) - 1, (rect.Height << shift) - 1);
    }

    public void RedrawAll()
    {
        if (room == null || canvas.Image == null) return;
        Redraw(new DRect(0, 0, canvas.Image.Width, canvas.Image.Height));
    }

    /// <summary>Port of the original <c>Redraw</c>: renders the (expanded by 16 pixels) region of the room into the 15 bit bitmap and uploads it.</summary>
    public unsafe void Redraw(DRect rect)
    {
        DrawingBitmap image = canvas.Image;
        if (room == null || image == null) return;

        // get rectangles
        rect.X -= 16;
        rect.Y -= 16;
        rect.Width += 32;
        rect.Height += 32;
        DRect roomSize = new DRect(0, 0, image.Width, image.Height);
        rect.Intersect(roomSize);
        if (rect.Width <= 0 || rect.Height <= 0) return;

        BitmapData dstData = image.LockBits(roomSize, ImageLockMode.WriteOnly, PixelFormat.Format16bppRgb555);
        int imgWidth = image.Width;
        int dstWidth = rect.Width;

        // fill with the background colour
        ushort* dstPtr = (ushort*)dstData.Scan0;
        dstPtr += rect.Y * imgWidth + rect.X;
        ushort bg = main.Bg3Color;
        for (int y = 0; y < rect.Height; y++)
        {
            for (int x = 0; x < dstWidth; x++) *dstPtr++ = bg;
            dstPtr += imgWidth - dstWidth;
        }

        // backgrounds
        DRect region = new DRect(rect.X >> 4, rect.Y >> 4, rect.Width >> 4, rect.Height >> 4);
        DrawingBitmap srcImg = room.vram.Image;
        BitmapData srcData = srcImg.LockBits(new DRect(0, 0, 256, srcImg.Height), ImageLockMode.ReadOnly, srcImg.PixelFormat);

        int nextLayer = 3;
        for (int i = 0; i < 4; i++)
        {
            bool drawSprites = room.backgrounds.DrawNextLayer(region, dstData, srcData, ref nextLayer);
            if (drawSprites && main.ViewSprites)
                room.enemyList.DrawSprites(rect, dstData, room.spritesets[main.EnemySet], room.vramObj);
        }

        srcImg.UnlockBits(srcData);
        image.UnlockBits(dstData);

        using (Graphics g = Graphics.FromImage(image))
        {
            if (main.OutlineSprites) room.enemyList.DrawOutlines(g, rect);
            if (main.OutlineDoors) room.doorList.Draw(g, rect, true);
            if (main.OutlineScrolls) room.scrollList.Draw(g, rect);
            if (main.ViewValues) room.backgrounds.clipTypes.DrawValues(g, rect);
            if (main.ViewBreakable) room.backgrounds.clipTypes.DrawBreakable(g, rect);
            if (main.ViewCollision) room.backgrounds.clipTypes.DrawCollision(g, rect);
            if (main.OutlineEffect) DrawEffectPosition(g, room.header.effectY);
            if (main.OutlineScreens) DrawScreenOutlines(g, rect);
        }

        canvas.Upload(rect);
    }

    private void DrawEffectPosition(Graphics g, byte effectY)
    {
        System.Drawing.Point p1 = new(0, effectY * 16);
        System.Drawing.Point p2 = new(room.Width * 16, effectY * 16);
        System.Drawing.Color c = System.Drawing.Color.FromArgb(0xFF, 0x00, 0x84);
        using var mp = new mage.Drawing.Pen(c);
        g.DrawLine(mp, p1, p2);

        // rectangle
        using var brush = new mage.Drawing.SolidBrush(c);
        g.FillRectangle(brush, new DRect(p1.X + 4, p1.Y + 14, 8, 2));
        g.FillRectangle(brush, new DRect(p2.X - 16 + 4, p2.Y + 14, 8, 2));

        // numbers
        Draw.DrawNumber(g, p1, effectY);
        Draw.DrawNumber(g, new System.Drawing.Point(p2.X - 16, p2.Y), effectY);
    }

    private static void DrawScreenOutlines(Graphics g, DRect rect)
    {
        int xEnd = rect.X + rect.Width;
        int yEnd = rect.Y + rect.Height;
        using var sp = new mage.Drawing.Pen(System.Drawing.Color.White, 2);

        int pos = ((rect.X + 192) / 240) * 240 + 32;
        while (pos <= xEnd)
        {
            g.DrawLine(sp, pos, rect.Y, pos, yEnd);
            pos += 240;
        }
        pos = ((rect.Y + 112) / 160) * 160 + 32;
        while (pos <= yEnd)
        {
            g.DrawLine(sp, rect.X, pos, xEnd, pos);
            pos += 160;
        }
    }

    public void OnErrorsChanged(RuleValidator rv)
    {
        errors = rv?.Errors;
        RebuildErrorRectangles();

        if (errorRects.Count > 0) { if (IsAttachedToVisualTree()) pulseTimer.Start(); }
        else pulseTimer.Stop();
        canvas.InvalidateVisual();
    }

    private bool IsAttachedToVisualTree() => VisualRoot != null;

    private void RebuildErrorRectangles()
    {
        errorRects.Clear();
        if (errors is null) return;

        // several warnings can share an area; draw each area once so the alpha doesn't stack
        foreach (var area in errors.Select(e => e.Area).Distinct())
            errorRects.Add(TileAreaToView(area));
    }

    // ---------------------------------------------------------------- pointer events (raised by the canvas)
    internal void RaiseDown(RoomMouseEventArgs e) => RoomMouseDown?.Invoke(this, e);
    internal void RaiseMove(RoomMouseEventArgs e) => RoomMouseMove?.Invoke(this, e);
    internal void RaiseUp(RoomMouseEventArgs e) => RoomMouseUp?.Invoke(this, e);
    internal void RaiseLeave() => RoomMouseLeave?.Invoke(this, EventArgs.Empty);
    internal void RaiseDoubleClick() => RoomDoubleClick?.Invoke(this, EventArgs.Empty);
    internal void RaiseScrolled(PointerWheelEventArgs e) => Scrolled?.Invoke(this, e);

    // ---------------------------------------------------------------- the canvas
    private sealed class RoomCanvas : Control
    {
        private readonly RoomView view;
        private DrawingBitmap image;
        private WriteableBitmap wb;
        private int pressedButtons;

        public RoomCanvas(RoomView view)
        {
            this.view = view;
            ClipToBounds = true;
            Focusable = true;
            RenderOptions.SetBitmapInterpolationMode(this, BitmapInterpolationMode.None);
            RenderOptions.SetEdgeMode(this, EdgeMode.Aliased);
            Cursor = new Cursor(StandardCursorType.Arrow);
        }

        public DrawingBitmap Image => image;

        public void SetImage(DrawingBitmap bmp)
        {
            image = bmp;
            wb?.Dispose();
            wb = bmp == null ? null : new WriteableBitmap(new PixelSize(bmp.Width, bmp.Height), new Vector(96, 96), Avalonia.Platform.PixelFormat.Bgra8888, AlphaFormat.Opaque);
            InvalidateMeasure();
            InvalidateVisual();
        }

        /// <summary>Converts the region (in image pixels) of the 15 bit bitmap into the BGRA bitmap shown on screen.</summary>
        public unsafe void Upload(DRect rect)
        {
            if (image == null || wb == null) return;
            BitmapData src = image.LockBits(new DRect(0, 0, image.Width, image.Height), ImageLockMode.ReadOnly, PixelFormat.Format16bppRgb555);
            try
            {
                using ILockedFramebuffer fb = wb.Lock();
                byte* srcBase = (byte*)src.Scan0;
                byte* dstBase = (byte*)fb.Address;
                int srcStride = src.Stride, dstStride = fb.RowBytes;
                int x0 = rect.X, w = rect.Width;
                void Row(int y)
                {
                    ushort* s = (ushort*)(srcBase + y * srcStride) + x0;
                    uint* d = (uint*)(dstBase + y * dstStride) + x0;
                    for (int x = 0; x < w; x++)
                    {
                        uint v = s[x];
                        uint r = (v >> 10) & 31, g = (v >> 5) & 31, b = v & 31;
                        r = (r << 3) | (r >> 2); g = (g << 3) | (g >> 2); b = (b << 3) | (b >> 2);
                        d[x] = 0xFF000000u | (r << 16) | (g << 8) | b;
                    }
                }
                if ((long)rect.Width * rect.Height > 1_000_000)
                    Parallel.For(rect.Y, rect.Y + rect.Height, Row);
                else
                    for (int y = rect.Y; y < rect.Y + rect.Height; y++) Row(y);
            }
            finally { image.UnlockBits(src); }
            InvalidateVisual();
        }

        protected override Size MeasureOverride(Size availableSize)
            => image == null ? new Size(0, 0) : new Size(image.Width << view.zoom, image.Height << view.zoom);

        public override void Render(DrawingContext ctx)
        {
            if (view.room == null || image == null || wb == null) return;
            int zoom = view.zoom;
            ctx.DrawImage(wb, new Rect(0, 0, image.Width, image.Height), new Rect(0, 0, image.Width << zoom, image.Height << zoom));

            if (view.redRect.X != -1)
            {
                DRect r = view.redRect;
                ctx.DrawRectangle(null, RedPen, new Rect(r.X + 0.5, r.Y + 0.5, r.Width, r.Height));
            }
            if (view.selRect.X != -1)
            {
                DRect r = view.selRect;
                int off = view.dashOffset;
                var white = new Pen(Brushes.White, 1, new DashStyle(new double[] { 2, 3 }, off % 5));
                var black = new Pen(Brushes.Black, 1, new DashStyle(new double[] { 3, 2 }, (off + 2) % 5));
                var rr = new Rect(r.X + 0.5, r.Y + 0.5, r.Width, r.Height);
                ctx.DrawRectangle(null, black, rr);
                ctx.DrawRectangle(null, white, rr);
            }

            // errors
            if (view.errorRects.Count == 0) return;

            float wave = (MathF.Sin(view.pulsePhase) + 1f) * 0.5f;
            byte alpha = (byte)(10 + (int)(wave * 90));
            IBrush pulse = new SolidColorBrush(Color.FromArgb(alpha, 255, 215, 0));

            DRect hl = view.HighlightedWarningRect;
            bool highlightedStillThere = false;
            foreach (DRect rect in view.errorRects)
            {
                if (rect == hl)
                {
                    highlightedStillThere = true;
                    continue;
                }
                ctx.FillRectangle(pulse, new Rect(rect.X, rect.Y, rect.Width, rect.Height));
            }

            if (!highlightedStillThere) view.HighlightedWarning = null;
            if (view.HighlightedWarning is null) return;

            wave = (MathF.Sin(view.pulsePhase * 3) + 1f) * 0.5f;
            alpha = (byte)(20 + (int)(wave * 90));
            ctx.FillRectangle(new SolidColorBrush(Color.FromArgb(alpha, 255, 0, 0)), new Rect(hl.X, hl.Y, hl.Width, hl.Height));
        }

        // ------------------------------------------------------------ input
        private RoomMouseEventArgs Make(PointerEventArgs e, MouseButton button, int clicks = 0)
        {
            Point p = e.GetPosition(this);
            return new RoomMouseEventArgs
            {
                X = (int)Math.Floor(p.X),
                Y = (int)Math.Floor(p.Y),
                Button = button,
                Modifiers = e.KeyModifiers,
                Clicks = clicks,
            };
        }

        private static MouseButton ButtonOf(PointerPointProperties p) => p.PointerUpdateKind switch
        {
            PointerUpdateKind.LeftButtonPressed or PointerUpdateKind.LeftButtonReleased => MouseButton.Left,
            PointerUpdateKind.RightButtonPressed or PointerUpdateKind.RightButtonReleased => MouseButton.Right,
            PointerUpdateKind.MiddleButtonPressed or PointerUpdateKind.MiddleButtonReleased => MouseButton.Middle,
            _ => MouseButton.None,
        };

        private static MouseButton PressedButton(PointerPointProperties p)
        {
            int n = (p.IsLeftButtonPressed ? 1 : 0) + (p.IsRightButtonPressed ? 1 : 0) + (p.IsMiddleButtonPressed ? 1 : 0);
            if (n != 1) return MouseButton.None;
            return p.IsLeftButtonPressed ? MouseButton.Left : p.IsRightButtonPressed ? MouseButton.Right : MouseButton.Middle;
        }

        protected override void OnPointerPressed(PointerPressedEventArgs e)
        {
            base.OnPointerPressed(e);
            if (view.room == null) return;
            var props = e.GetCurrentPoint(this).Properties;
            MouseButton button = ButtonOf(props);
            Focus();
            e.Pointer.Capture(this);
            pressedButtons++;
            view.RaiseDown(Make(e, button, e.ClickCount));
            if (button == MouseButton.Left && e.ClickCount == 2) view.RaiseDoubleClick();
            // the right button is left unhandled so the context menu opens on release
            if (button != MouseButton.Right) e.Handled = true;
        }

        protected override void OnPointerMoved(PointerEventArgs e)
        {
            base.OnPointerMoved(e);
            if (view.room == null) return;
            view.RaiseMove(Make(e, PressedButton(e.GetCurrentPoint(this).Properties)));
        }

        protected override void OnPointerReleased(PointerReleasedEventArgs e)
        {
            base.OnPointerReleased(e);
            if (view.room == null) return;
            var props = e.GetCurrentPoint(this).Properties;
            MouseButton button = ButtonOf(props);
            if (pressedButtons > 0) pressedButtons--;
            if (!props.IsLeftButtonPressed && !props.IsRightButtonPressed && !props.IsMiddleButtonPressed)
            {
                pressedButtons = 0;
                e.Pointer.Capture(null);
            }
            view.RaiseUp(Make(e, button));
        }

        protected override void OnPointerExited(PointerEventArgs e)
        {
            base.OnPointerExited(e);
            view.RaiseLeave();
        }

        protected override void OnPointerWheelChanged(PointerWheelEventArgs e)
        {
            base.OnPointerWheelChanged(e);
            view.RaiseScrolled(e);
            // Ctrl+wheel zooms: never scroll the view with it
            if (mage.UI.HotKeys.IsPrimary(e.KeyModifiers)) e.Handled = true;
        }

        protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
        {
            base.OnDetachedFromVisualTree(e);
        }
    }
}

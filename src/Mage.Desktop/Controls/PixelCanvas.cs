using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.Media.Immutable;
using Avalonia.Media.Imaging;
using Avalonia.Threading;
using System;
using DrawingBitmap = mage.Drawing.Bitmap;
using DRect = System.Drawing.Rectangle;
using DPoint = System.Drawing.Point;
using AvBitmap = Avalonia.Media.Imaging.Bitmap;
using mage.UI;
using Colors = Avalonia.Media.Colors;

namespace mage.Controls;

/// <summary>
/// Zoomable nearest-neighbour view of a <see cref="mage.Drawing.Bitmap"/> (or of an Avalonia bitmap, see
/// <see cref="Source"/>). Replaces <c>GfxView</c>, <c>TileView</c>, <c>TileDisplay</c>, <c>InterpolatedPictureBox</c> and the plain
/// PictureBoxes showing ROM graphics.
/// <para>
/// The control measures to <c>image size × Zoom</c>, so put it into a <c>ScrollViewer</c>. Rendering order: background /
/// checkerboard, bitmap, tile grid, <see cref="CursorRect"/> (red), <see cref="SelectionRect"/> (marching ants),
/// <see cref="RenderOverlay"/> / <see cref="Overlay"/>. All rectangles are in <b>image pixel</b> coordinates.
/// </para>
/// <code>
/// canvas.Image = bmp;  canvas.Zoom = 4;  canvas.ShowGrid = true;  canvas.GridSize = 16;
/// canvas.PixelPointerPressed += (s, e) =&gt; { if (e.IsLeft) Paint(e.X, e.Y); };
/// canvas.SelectionRect = new Rectangle(0, 0, 16, 16);
/// // after drawing into bmp through Core: canvas.Refresh();
/// </code>
/// </summary>
public class PixelCanvas : Control
{
    // ------------------------------------------------------------------------------------------------
    // styled properties
    // ------------------------------------------------------------------------------------------------
    public static readonly StyledProperty<DrawingBitmap> ImageProperty =
        AvaloniaProperty.Register<PixelCanvas, DrawingBitmap>(nameof(Image));

    public static readonly StyledProperty<AvBitmap> SourceProperty =
        AvaloniaProperty.Register<PixelCanvas, AvBitmap>(nameof(Source));

    public static readonly StyledProperty<int> ZoomProperty =
        AvaloniaProperty.Register<PixelCanvas, int>(nameof(Zoom), 1, coerce: (_, v) => Math.Max(1, v));

    public static readonly StyledProperty<bool> ShowGridProperty =
        AvaloniaProperty.Register<PixelCanvas, bool>(nameof(ShowGrid));

    public static readonly StyledProperty<int> GridCellWidthProperty =
        AvaloniaProperty.Register<PixelCanvas, int>(nameof(GridCellWidth), 16, coerce: (_, v) => Math.Max(1, v));

    public static readonly StyledProperty<int> GridCellHeightProperty =
        AvaloniaProperty.Register<PixelCanvas, int>(nameof(GridCellHeight), 16, coerce: (_, v) => Math.Max(1, v));

    public static readonly StyledProperty<Color> GridColorProperty =
        AvaloniaProperty.Register<PixelCanvas, Color>(nameof(GridColor), Color.FromArgb(0x80, 255, 255, 255));

    public static readonly StyledProperty<DRect> SelectionRectProperty =
        AvaloniaProperty.Register<PixelCanvas, DRect>(nameof(SelectionRect), DRect.Empty);

    public static readonly StyledProperty<DRect> CursorRectProperty =
        AvaloniaProperty.Register<PixelCanvas, DRect>(nameof(CursorRect), DRect.Empty);

    public static readonly StyledProperty<Color> CursorColorProperty =
        AvaloniaProperty.Register<PixelCanvas, Color>(nameof(CursorColor), Colors.Red);

    public static readonly StyledProperty<Color> BackgroundColorProperty =
        AvaloniaProperty.Register<PixelCanvas, Color>(nameof(BackgroundColor), Colors.Transparent);

    public static readonly StyledProperty<bool> ShowCheckerboardProperty =
        AvaloniaProperty.Register<PixelCanvas, bool>(nameof(ShowCheckerboard));

    static PixelCanvas()
    {
        AffectsMeasure<PixelCanvas>(ImageProperty, SourceProperty, ZoomProperty);
        AffectsRender<PixelCanvas>(ImageProperty, SourceProperty, ZoomProperty, ShowGridProperty, GridCellWidthProperty,
            GridCellHeightProperty, GridColorProperty, SelectionRectProperty, CursorRectProperty, CursorColorProperty,
            BackgroundColorProperty, ShowCheckerboardProperty);
        SelectionRectProperty.Changed.AddClassHandler<PixelCanvas>((c, _) => c.UpdateAnts());
        ImageProperty.Changed.AddClassHandler<PixelCanvas>((c, _) => c.OnImageChanged());
    }

    public PixelCanvas()
    {
        ClipToBounds = true;
        RenderOptions.SetBitmapInterpolationMode(this, BitmapInterpolationMode.None);
        RenderOptions.SetEdgeMode(this, EdgeMode.Aliased);
        Focusable = false;
    }

    // ------------------------------------------------------------------------------------------------
    // properties
    // ------------------------------------------------------------------------------------------------

    /// <summary>The image to show. Call <see cref="Refresh"/> after modifying its pixels (the control also notices a changed
    /// <c>Image.Version</c> on every render).</summary>
    public DrawingBitmap Image { get => GetValue(ImageProperty); set => SetValue(ImageProperty, value); }

    /// <summary>Alternative to <see cref="Image"/> for ready made Avalonia bitmaps (e.g. <c>Icons.Get(...)</c>). Ignored if <see cref="Image"/> is set.</summary>
    public AvBitmap Source { get => GetValue(SourceProperty); set => SetValue(SourceProperty, value); }

    /// <summary>Integer scale factor (screen pixels per image pixel), &gt;= 1.</summary>
    public int Zoom { get => GetValue(ZoomProperty); set => SetValue(ZoomProperty, value); }

    /// <summary>log2 of <see cref="Zoom"/> (the original used <c>x &lt;&lt; zoom</c> everywhere). Setting 3 gives Zoom 8.</summary>
    public int ZoomShift
    {
        get => (int)Math.Round(Math.Log2(Zoom));
        set => Zoom = 1 << Math.Clamp(value, 0, 10);
    }

    public bool ShowGrid { get => GetValue(ShowGridProperty); set => SetValue(ShowGridProperty, value); }

    /// <summary>Square grid cell size in image pixels (sets both <see cref="GridCellWidth"/> and <see cref="GridCellHeight"/>).</summary>
    public int GridSize
    {
        get => GridCellWidth;
        set { GridCellWidth = value; GridCellHeight = value; }
    }
    public int GridCellWidth { get => GetValue(GridCellWidthProperty); set => SetValue(GridCellWidthProperty, value); }
    public int GridCellHeight { get => GetValue(GridCellHeightProperty); set => SetValue(GridCellHeightProperty, value); }
    public Color GridColor { get => GetValue(GridColorProperty); set => SetValue(GridColorProperty, value); }

    /// <summary>Selection in image pixels, drawn as marching ants. <c>Rectangle.Empty</c>, a non-positive size or X = -1 means none.</summary>
    public DRect SelectionRect { get => GetValue(SelectionRectProperty); set => SetValue(SelectionRectProperty, value); }

    /// <summary>Rectangle in image pixels drawn as a red outline (the "cursor" of tile / palette views).</summary>
    public DRect CursorRect { get => GetValue(CursorRectProperty); set => SetValue(CursorRectProperty, value); }
    public Color CursorColor { get => GetValue(CursorColorProperty); set => SetValue(CursorColorProperty, value); }

    /// <summary>Solid fill behind the image (default transparent).</summary>
    public Color BackgroundColor { get => GetValue(BackgroundColorProperty); set => SetValue(BackgroundColorProperty, value); }

    /// <summary>Draw a checkerboard behind (semi-)transparent pixels.</summary>
    public bool ShowCheckerboard { get => GetValue(ShowCheckerboardProperty); set => SetValue(ShowCheckerboardProperty, value); }

    /// <summary>Mark Ctrl+wheel as handled so the parent <c>ScrollViewer</c> does not scroll (default true; Ctrl+wheel is for zooming).</summary>
    public bool SwallowCtrlWheel { get; set; } = true;

    public bool HasSelection => IsRectSet(SelectionRect);
    public bool HasCursor => IsRectSet(CursorRect);
    private static bool IsRectSet(DRect r) => r.X != -1 && r.Width > 0 && r.Height > 0;

    /// <summary>Size of the shown image in image pixels (0 x 0 if none).</summary>
    public PixelSize ImageSize
    {
        get
        {
            DrawingBitmap img = Image;
            if (img != null) return new PixelSize(img.Width, img.Height);
            AvBitmap src = Source;
            return src != null ? src.PixelSize : default;
        }
    }

    // ------------------------------------------------------------------------------------------------
    // events
    // ------------------------------------------------------------------------------------------------
    public event EventHandler<PixelPointerEventArgs> PixelPointerPressed;
    public event EventHandler<PixelPointerEventArgs> PixelPointerMoved;
    /// <summary>Button released. For the right button the attached <c>ContextMenu</c> / <c>ContextFlyout</c> opens after this event
    /// (like on any control); set <c>Handled</c> to suppress it.</summary>
    public event EventHandler<PixelPointerEventArgs> PixelPointerReleased;
    public event EventHandler<PixelPointerEventArgs> PixelPointerExited;
    /// <summary>Mouse wheel; set <c>Handled</c> to keep the surrounding ScrollViewer from scrolling (zoom with Ctrl+wheel etc.).</summary>
    public event EventHandler<PixelPointerEventArgs> PixelPointerWheelChanged;
    /// <summary>Extra drawing above everything else (see <see cref="PixelCanvasOverlayEventArgs"/>).</summary>
    public event EventHandler<PixelCanvasOverlayEventArgs> Overlay;

    // ------------------------------------------------------------------------------------------------
    // coordinate helpers
    // ------------------------------------------------------------------------------------------------

    /// <summary>Control (screen pixel) position to image pixel: floor(p / zoom).</summary>
    public DPoint ControlToPixel(Point p)
        => new((int)Math.Floor(p.X / Zoom), (int)Math.Floor(p.Y / Zoom));

    /// <summary>Image pixel rectangle to control coordinates (x*zoom, y*zoom, w*zoom, h*zoom).</summary>
    public Rect PixelToControl(DRect r)
        => new(r.X * (double)Zoom, r.Y * (double)Zoom, r.Width * (double)Zoom, r.Height * (double)Zoom);

    // ------------------------------------------------------------------------------------------------
    // image upload
    // ------------------------------------------------------------------------------------------------
    private WriteableBitmap uploaded;
    private DrawingBitmap uploadedFrom;
    private int uploadedVersion = -1;
    private PixelSize measuredFor;

    /// <summary>Re-uploads the image if <c>Image.Version</c> changed (or the image object/size changed) and repaints.</summary>
    public void Refresh()
    {
        Upload();
        if (ImageSize != measuredFor) InvalidateMeasure();
        InvalidateVisual();
    }

    private void OnImageChanged()
    {
        uploadedFrom = null;   // force re-upload
    }

    private void Upload()
    {
        DrawingBitmap img = Image;
        if (img == null)
        {
            if (uploaded != null) { uploaded.Dispose(); uploaded = null; }
            uploadedFrom = null;
            return;
        }
        int version = img.Version;
        if (ReferenceEquals(img, uploadedFrom) && version == uploadedVersion && uploaded != null) return;
        img.UpdateAvalonia(ref uploaded);
        uploadedFrom = img;
        uploadedVersion = version;
    }

    // ------------------------------------------------------------------------------------------------
    // layout
    // ------------------------------------------------------------------------------------------------
    protected override Size MeasureOverride(Size availableSize)
    {
        PixelSize s = ImageSize;
        measuredFor = s;
        return new Size(s.Width * (double)Zoom, s.Height * (double)Zoom);
    }

    // ------------------------------------------------------------------------------------------------
    // rendering
    // ------------------------------------------------------------------------------------------------
    private static IBrush checkerBrush;

    private static IBrush GetCheckerBrush()
    {
        if (checkerBrush != null) return checkerBrush;
        var light = new ImmutableSolidColorBrush(Color.FromRgb(0xFF, 0xFF, 0xFF));
        var dark = new ImmutableSolidColorBrush(Color.FromRgb(0xCC, 0xCC, 0xCC));
        var group = new DrawingGroup();
        group.Children.Add(new GeometryDrawing { Brush = light, Geometry = new RectangleGeometry(new Rect(0, 0, 16, 16)) });
        group.Children.Add(new GeometryDrawing { Brush = dark, Geometry = new RectangleGeometry(new Rect(0, 0, 8, 8)) });
        group.Children.Add(new GeometryDrawing { Brush = dark, Geometry = new RectangleGeometry(new Rect(8, 8, 8, 8)) });
        checkerBrush = new DrawingBrush(group)
        {
            TileMode = TileMode.Tile,
            DestinationRect = new RelativeRect(0, 0, 16, 16, RelativeUnit.Absolute),
            Stretch = Stretch.None,
        };
        return checkerBrush;
    }

    public override void Render(DrawingContext ctx)
    {
        int zoom = Zoom;
        PixelSize size = ImageSize;
        if (size.Width <= 0 || size.Height <= 0) return;
        if (size != measuredFor) Dispatcher.UIThread.Post(InvalidateMeasure);

        var dest = new Rect(0, 0, size.Width * (double)zoom, size.Height * (double)zoom);

        // background
        if (ShowCheckerboard) ctx.DrawRectangle(GetCheckerBrush(), null, dest);
        Color bg = BackgroundColor;
        if (bg.A != 0) ctx.DrawRectangle(new ImmutableSolidColorBrush(bg), null, dest);

        // image
        AvBitmap bmp = null;
        if (Image != null) { Upload(); bmp = uploaded; }
        else bmp = Source;
        if (bmp != null)
            ctx.DrawImage(bmp, new Rect(0, 0, size.Width, size.Height), dest);

        // grid
        if (ShowGrid) DrawGrid(ctx, size, zoom);

        // cursor (red, 1 screen pixel)
        if (HasCursor)
        {
            Rect r = OutlineRect(CursorRect, zoom);
            ctx.DrawRectangle(null, new Pen(new ImmutableSolidColorBrush(CursorColor), 1), r);
        }

        // selection (marching ants)
        if (HasSelection)
        {
            Rect r = OutlineRect(SelectionRect, zoom);
            var black = new Pen(Brushes.Black, 1, new DashStyle(new double[] { 2, 3 }, (antPhase + 2) % 5));
            var white = new Pen(Brushes.White, 1, new DashStyle(new double[] { 2, 3 }, antPhase % 5));
            ctx.DrawRectangle(null, black, r);
            ctx.DrawRectangle(null, white, r);
        }

        RenderOverlay(ctx, zoom);
        Overlay?.Invoke(this, new PixelCanvasOverlayEventArgs(ctx, zoom, Bounds.Size));
    }

    /// <summary>Hook for subclasses: draw above the grid / cursor / selection. Coordinates are screen pixels.</summary>
    protected virtual void RenderOverlay(DrawingContext ctx, double scale) { }

    /// <summary>Rectangle for a 1px outline covering exactly the screen pixels of the image rect (the original drew
    /// <c>DrawRectangle(w*zoom - 1)</c>), shifted by half a pixel so lines are crisp.</summary>
    private static Rect OutlineRect(DRect r, int zoom)
        => new(r.X * (double)zoom + 0.5, r.Y * (double)zoom + 0.5, r.Width * (double)zoom - 1, r.Height * (double)zoom - 1);

    private void DrawGrid(DrawingContext ctx, PixelSize size, int zoom)
    {
        var pen = new Pen(new ImmutableSolidColorBrush(GridColor), 1);
        double w = size.Width * (double)zoom, h = size.Height * (double)zoom;
        int cw = GridCellWidth, ch = GridCellHeight;
        for (int x = 0; x < size.Width; x += cw)
            ctx.DrawLine(pen, new Point(x * (double)zoom + 0.5, 0), new Point(x * (double)zoom + 0.5, h));
        for (int y = 0; y < size.Height; y += ch)
            ctx.DrawLine(pen, new Point(0, y * (double)zoom + 0.5), new Point(w, y * (double)zoom + 0.5));
    }

    // ------------------------------------------------------------------------------------------------
    // marching ants
    // ------------------------------------------------------------------------------------------------
    private DispatcherTimer antTimer;
    private int antPhase;

    private void UpdateAnts()
    {
        bool need = HasSelection && attached;
        if (need && antTimer == null)
        {
            antTimer = new DispatcherTimer(TimeSpan.FromMilliseconds(100), DispatcherPriority.Background, (_, _) =>
            {
                antPhase = (antPhase + 1) % 5;
                InvalidateVisual();
            });
            antTimer.Start();
        }
        else if (!need && antTimer != null)
        {
            antTimer.Stop();
            antTimer = null;
        }
    }

    /// <summary>True while the animation timer is running (only with a selection and while attached).</summary>
    public bool IsMarching => antTimer != null;

    private bool attached;

    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        attached = true;
        UpdateAnts();
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnDetachedFromVisualTree(e);
        attached = false;
        if (antTimer != null) { antTimer.Stop(); antTimer = null; }
        uploaded?.Dispose();
        uploaded = null;
        uploadedFrom = null;
    }

    // ------------------------------------------------------------------------------------------------
    // pointer input
    // ------------------------------------------------------------------------------------------------
    private PixelPointerEventArgs Make(PointerEventArgs e, MouseButton button, PointerUpdateKind kind, Vector delta = default, int clicks = 0)
    {
        Point pos = e.GetPosition(this);
        DPoint px = ControlToPixel(pos);
        PixelSize s = ImageSize;
        PointerPoint pp = e.GetCurrentPoint(this);
        return new PixelPointerEventArgs
        {
            X = px.X, Y = px.Y, Position = pos, Button = button, UpdateKind = kind, Modifiers = e.KeyModifiers,
            Properties = pp.Properties, Delta = delta, ClickCount = clicks, OriginalEvent = e,
            InImage = px.X >= 0 && px.Y >= 0 && px.X < s.Width && px.Y < s.Height,
        };
    }

    private static MouseButton ButtonOf(PointerUpdateKind kind) => kind switch
    {
        PointerUpdateKind.LeftButtonPressed or PointerUpdateKind.LeftButtonReleased => MouseButton.Left,
        PointerUpdateKind.RightButtonPressed or PointerUpdateKind.RightButtonReleased => MouseButton.Right,
        PointerUpdateKind.MiddleButtonPressed or PointerUpdateKind.MiddleButtonReleased => MouseButton.Middle,
        PointerUpdateKind.XButton1Pressed or PointerUpdateKind.XButton1Released => MouseButton.XButton1,
        PointerUpdateKind.XButton2Pressed or PointerUpdateKind.XButton2Released => MouseButton.XButton2,
        _ => MouseButton.None,
    };

    protected override void OnPointerPressed(PointerPressedEventArgs e)
    {
        base.OnPointerPressed(e);
        PointerUpdateKind kind = e.GetCurrentPoint(this).Properties.PointerUpdateKind;
        if (Focusable) Focus();
        e.Pointer.Capture(this);
        var args = Make(e, ButtonOf(kind), kind, clicks: e.ClickCount);
        PixelPointerPressed?.Invoke(this, args);
        e.Handled = true;
    }

    protected override void OnPointerMoved(PointerEventArgs e)
    {
        base.OnPointerMoved(e);
        var args = Make(e, MouseButton.None, PointerUpdateKind.Other);
        PixelPointerMoved?.Invoke(this, args);
        if (args.Handled) e.Handled = true;
    }

    protected override void OnPointerReleased(PointerReleasedEventArgs e)
    {
        PointerUpdateKind kind = e.GetCurrentPoint(this).Properties.PointerUpdateKind;
        var args = Make(e, e.InitialPressMouseButton, kind);
        // capture is released once all buttons are up
        if (!args.Properties.IsLeftButtonPressed && !args.Properties.IsRightButtonPressed && !args.Properties.IsMiddleButtonPressed)
            e.Pointer.Capture(null);
        PixelPointerReleased?.Invoke(this, args);
        // Control raises ContextRequested (-> attached ContextMenu / ContextFlyout) from its OnPointerReleased for a right click,
        // but only for an event that is not handled yet: a PixelPointerReleased handler that sets Handled suppresses the menu.
        if (args.Handled) e.Handled = true;
        base.OnPointerReleased(e);
        e.Handled = true;
    }

    protected override void OnPointerExited(PointerEventArgs e)
    {
        base.OnPointerExited(e);
        PixelPointerExited?.Invoke(this, Make(e, MouseButton.None, PointerUpdateKind.Other));
    }

    protected override void OnPointerWheelChanged(PointerWheelEventArgs e)
    {
        base.OnPointerWheelChanged(e);
        var args = Make(e, MouseButton.None, PointerUpdateKind.Other, e.Delta);
        PixelPointerWheelChanged?.Invoke(this, args);
        // Ctrl+wheel is the zoom gesture: never let it scroll the surrounding ScrollViewer
        if (args.Handled || (SwallowCtrlWheel && (e.KeyModifiers & KeyModifiers.Control) != 0)) e.Handled = true;
    }
}

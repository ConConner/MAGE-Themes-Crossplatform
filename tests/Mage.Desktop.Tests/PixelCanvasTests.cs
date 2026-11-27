using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using mage.Controls;
using mage.UI;
using System.Collections.Generic;
using Rectangle = System.Drawing.Rectangle;
using Color = System.Drawing.Color;
using Xunit;
using DrawingBitmap = mage.Drawing.Bitmap;

namespace mage.Desktop.Tests;

public class PixelCanvasTests
{
    private static (Window, PixelCanvas) Host(int zoom = 4, double width = 200, double height = 200)
    {
        var canvas = new PixelCanvas
        {
            Source = Icons.Get("toolbar_save"),   // 16 x 16
            Zoom = zoom,
            HorizontalAlignment = HorizontalAlignment.Left,
            VerticalAlignment = VerticalAlignment.Top,
        };
        var w = new Window { Width = width, Height = height, Content = canvas };
        w.Show();
        HeadlessTestHelper.Pump();
        return (w, canvas);
    }

    [AvaloniaFact]
    public void DesiredSizeIsImageSizeTimesZoom()
    {
        var c = new PixelCanvas { Source = Icons.Get("toolbar_save") };
        c.Measure(Size.Infinity);
        Assert.Equal(new Size(16, 16), c.DesiredSize);
        c.Zoom = 4;
        c.Measure(Size.Infinity);
        Assert.Equal(new Size(64, 64), c.DesiredSize);
        c.ZoomShift = 3;
        Assert.Equal(8, c.Zoom);
        c.Measure(Size.Infinity);
        Assert.Equal(new Size(128, 128), c.DesiredSize);
        Assert.Equal(3, c.ZoomShift);
        c.Zoom = 0;
        Assert.Equal(1, c.Zoom);   // zoom is coerced to >= 1
    }

    [AvaloniaFact]
    public void NoImageMeansNoSize()
    {
        var c = new PixelCanvas { Zoom = 8 };
        c.Measure(Size.Infinity);
        Assert.Equal(new Size(0, 0), c.DesiredSize);
        Assert.Equal(default, c.ImageSize);
    }

    [AvaloniaFact]
    public void ControlToPixelFloorsPositions()
    {
        var c = new PixelCanvas { Zoom = 4 };
        Assert.Equal(new System.Drawing.Point(0, 0), c.ControlToPixel(new Point(0, 0)));
        Assert.Equal(new System.Drawing.Point(0, 0), c.ControlToPixel(new Point(3.9, 3.99)));
        Assert.Equal(new System.Drawing.Point(1, 2), c.ControlToPixel(new Point(4, 8)));
        Assert.Equal(new System.Drawing.Point(-1, -1), c.ControlToPixel(new Point(-0.5, -4)));
        Assert.Equal(new Rect(8, 12, 16, 8), c.PixelToControl(new Rectangle(2, 3, 4, 2)));
    }

    [AvaloniaFact]
    public void PointerPressedReportsImagePixel()
    {
        var (w, c) = Host(4);
        PixelPointerEventArgs got = null;
        bool captured = false;
        c.PixelPointerPressed += (_, e) => { got = e; captured = e.OriginalEvent.Pointer.Captured == c; };
        w.MouseDown(new Point(9, 13), MouseButton.Left, RawInputModifiers.Control);
        Assert.NotNull(got);
        Assert.Equal(2, got.X);
        Assert.Equal(3, got.Y);
        Assert.Equal(MouseButton.Left, got.Button);
        Assert.True(got.IsLeft);
        Assert.True(got.InImage);
        Assert.True(got.Ctrl);
        Assert.True(got.Properties.IsLeftButtonPressed);
        Assert.True(captured, "pointer must be captured on press");
        w.MouseUp(new Point(9, 13), MouseButton.Left);

        got = null;
        w.MouseDown(new Point(63, 0), MouseButton.Right);
        Assert.Equal(15, got.X);
        Assert.Equal(0, got.Y);
        Assert.True(got.IsRight);
        w.MouseUp(new Point(63, 0), MouseButton.Right);
        w.Close();
    }

    [AvaloniaFact]
    public void CapturedPointerKeepsReportingOutsideTheImage()
    {
        var (w, c) = Host(4);
        var moves = new List<PixelPointerEventArgs>();
        PixelPointerEventArgs released = null;
        c.PixelPointerMoved += (_, e) => moves.Add(e);
        c.PixelPointerReleased += (_, e) => released = e;

        w.MouseDown(new Point(10, 10), MouseButton.Left);
        w.MouseMove(new Point(120, 150), RawInputModifiers.LeftMouseButton);   // far outside the 64x64 control, but captured
        Assert.NotEmpty(moves);
        var last = moves[^1];
        Assert.Equal(30, last.X);
        Assert.Equal(37, last.Y);
        Assert.False(last.InImage);
        Assert.True(last.Properties.IsLeftButtonPressed);
        w.MouseUp(new Point(120, 150), MouseButton.Left);
        Assert.NotNull(released);
        Assert.Equal(MouseButton.Left, released.Button);
        Assert.Equal(30, released.X);

        // capture was released: moving outside no longer reaches the canvas
        moves.Clear();
        w.MouseMove(new Point(150, 150));
        Assert.Empty(moves);
        w.Close();
    }

    [AvaloniaFact]
    public void WheelIsReportedAndCanBeHandled()
    {
        var (w, c) = Host(2);
        PixelPointerEventArgs got = null;
        c.PixelPointerWheelChanged += (_, e) => { got = e; e.Handled = true; };
        w.MouseWheel(new Point(10, 6), new Vector(0, 1), RawInputModifiers.Control);
        Assert.NotNull(got);
        Assert.Equal(5, got.X);
        Assert.Equal(3, got.Y);
        Assert.True(got.Delta.Y > 0);
        Assert.True(got.Ctrl);
        w.Close();
    }

    [AvaloniaFact]
    public void MarchingAntsTimerOnlyRunsWithSelectionWhileAttached()
    {
        var (w, c) = Host(4);
        Assert.False(c.IsMarching);
        c.SelectionRect = new Rectangle(1, 1, 4, 4);
        Assert.True(c.HasSelection);
        Assert.True(c.IsMarching);
        c.SelectionRect = new Rectangle(-1, -1, 4, 4);   // X = -1: none (original sentinel)
        Assert.False(c.HasSelection);
        Assert.False(c.IsMarching);
        c.SelectionRect = Rectangle.Empty;
        Assert.False(c.IsMarching);
        c.SelectionRect = new Rectangle(0, 0, 2, 2);
        Assert.True(c.IsMarching);
        w.Close();
        HeadlessTestHelper.Pump();
        Assert.False(c.IsMarching);   // detached: timer stopped

        var detached = new PixelCanvas { SelectionRect = new Rectangle(0, 0, 3, 3) };
        Assert.False(detached.IsMarching);   // never started while not attached
    }

    private sealed class OverlayCanvas : PixelCanvas
    {
        public double Scale;
        public int Calls;
        protected override void RenderOverlay(DrawingContext ctx, double scale) { Scale = scale; Calls++; }
    }

    [AvaloniaFact]
    public void OverlayHooksAreCalledWithTheScale()
    {
        var c = new OverlayCanvas { Source = Icons.Get("toolbar_save"), Zoom = 5, HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Top };
        double eventScale = 0;
        c.Overlay += (_, e) => eventScale = e.Scale;
        var w = new Window { Width = 120, Height = 120, Content = c };
        w.Show();
        HeadlessTestHelper.Pump();
        Assert.True(c.Calls > 0);
        Assert.Equal(5, c.Scale);
        Assert.Equal(5, eventScale);
        w.Close();
    }

    [AvaloniaFact]
    public void ImageIsDrawnNearestNeighbourAtTheZoom()
    {
        var (w, c) = Host(4);
        c.ShowGrid = false;
        byte[] icon = BitmapConversion.GetBgra32(Icons.Get("toolbar_save"), out int iw, out _);
        byte[] shot = RenderUtil.Capture(w, out int sw, out _);

        int compared = 0;
        for (int y = 0; y < 16; y += 3)
            for (int x = 0; x < 16; x += 3)
            {
                Color expected = RenderUtil.PixelAt(icon, iw, x, y);
                if (expected.A != 255) continue;
                // every screen pixel of the 4x4 block shows the same colour (no interpolation)
                foreach ((int dx, int dy) in new[] { (0, 0), (3, 0), (0, 3), (3, 3), (1, 2) })
                {
                    Color actual = RenderUtil.PixelAt(shot, sw, x * 4 + dx, y * 4 + dy);
                    Assert.True(System.Math.Abs(actual.R - expected.R) <= 1 && System.Math.Abs(actual.G - expected.G) <= 1 && System.Math.Abs(actual.B - expected.B) <= 1,
                        $"pixel {x},{y}+{dx},{dy}: expected {expected} got {actual}");
                }
                compared++;
            }
        Assert.True(compared > 5);
        w.Close();
    }

    [AvaloniaFact]
    public void CursorRectIsARedOnePixelOutline()
    {
        var (w, c) = Host(4);
        c.CursorRect = new Rectangle(2, 2, 3, 3);   // screen box 8,8 .. 19,19
        byte[] shot = RenderUtil.Capture(w, out int sw, out _);
        Color red = Color.FromArgb(255, 255, 0, 0);
        Assert.Equal(red, RenderUtil.PixelAt(shot, sw, 8, 8));
        Assert.Equal(red, RenderUtil.PixelAt(shot, sw, 19, 19));
        Assert.Equal(red, RenderUtil.PixelAt(shot, sw, 13, 8));
        Assert.NotEqual(red, RenderUtil.PixelAt(shot, sw, 9, 9));     // 1px wide
        Assert.NotEqual(red, RenderUtil.PixelAt(shot, sw, 20, 20));   // nothing outside
        w.Close();
    }

    [AvaloniaFact]
    public void GridAndSelectionAndCheckerboardScreenshot()
    {
        var (w, c) = Host(8, 260, 200);
        c.ShowGrid = true;
        c.GridSize = 4;
        c.GridColor = Avalonia.Media.Color.FromArgb(0x90, 255, 255, 0);
        c.ShowCheckerboard = true;
        c.CursorRect = new Rectangle(4, 4, 4, 4);
        c.SelectionRect = new Rectangle(8, 8, 8, 4);
        string path = HeadlessTestHelper.Screenshot(w, "pixelcanvas-zoom8.png");
        Assert.True(System.IO.File.Exists(path));
        w.Close();
    }

    // ---- tests needing the real Mage.Drawing implementation -----------------------------------------------

    [AvaloniaFact(Skip = HeadlessTestHelper.NeedsDrawing)]
    public void HugeImageMeasuresToImageSizeTimesZoom()
    {
        var c = new PixelCanvas { Image = new DrawingBitmap(4096, 4096), Zoom = 4 };
        c.Measure(Size.Infinity);
        Assert.Equal(new Size(16384, 16384), c.DesiredSize);
    }

    [AvaloniaFact(Skip = HeadlessTestHelper.NeedsDrawing)]
    public void RefreshUploadsChangedImageContents()
    {
        var bmp = new DrawingBitmap(8, 8);
        bmp.SetPixel(1, 1, Color.FromArgb(255, 10, 200, 30));
        var c = new PixelCanvas { Image = bmp, Zoom = 4, HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Top };
        var w = new Window { Width = 100, Height = 100, Content = c };
        w.Show();
        byte[] shot = RenderUtil.Capture(w, out int sw, out _);
        Assert.Equal(Color.FromArgb(255, 10, 200, 30), RenderUtil.PixelAt(shot, sw, 5, 5));

        bmp.SetPixel(1, 1, Color.FromArgb(255, 200, 10, 30));   // bumps Image.Version
        c.Refresh();
        shot = RenderUtil.Capture(w, out sw, out _);
        Assert.Equal(Color.FromArgb(255, 200, 10, 30), RenderUtil.PixelAt(shot, sw, 5, 5));
        w.Close();
    }

    [AvaloniaFact(Skip = HeadlessTestHelper.NeedsDrawing)]
    public void ImageSizeChangeRemeasures()
    {
        var c = new PixelCanvas { Image = new DrawingBitmap(8, 8), Zoom = 2 };
        c.Measure(Size.Infinity);
        Assert.Equal(new Size(16, 16), c.DesiredSize);
        c.Image = new DrawingBitmap(32, 16);
        c.Measure(Size.Infinity);
        Assert.Equal(new Size(64, 32), c.DesiredSize);
    }
}

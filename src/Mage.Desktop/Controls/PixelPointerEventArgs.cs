using Avalonia;
using Avalonia.Input;
using System;

namespace mage.Controls;

/// <summary>Pointer event of <see cref="PixelCanvas"/> translated to image pixel coordinates.</summary>
public class PixelPointerEventArgs : EventArgs
{
    /// <summary>Image pixel column under the pointer: floor(position / zoom). May be negative or &gt;= image width
    /// (the pointer is captured while a button is down).</summary>
    public int X { get; init; }
    /// <summary>Image pixel row under the pointer.</summary>
    public int Y { get; init; }
    /// <summary>Position in control (screen pixel) coordinates.</summary>
    public Point Position { get; init; }
    /// <summary>The button that caused Pressed/Released; <c>None</c> for Moved / Exited / WheelChanged.</summary>
    public MouseButton Button { get; init; }
    public PointerUpdateKind UpdateKind { get; init; }
    public KeyModifiers Modifiers { get; init; }
    /// <summary>State of all buttons (valid for every event; use for dragging: <c>Properties.IsLeftButtonPressed</c>).</summary>
    public PointerPointProperties Properties { get; init; }
    /// <summary>Mouse wheel delta (WheelChanged only; one notch = 1.0, positive = up/away from user).</summary>
    public Vector Delta { get; init; }
    public int ClickCount { get; init; }
    /// <summary>True if X/Y lie inside the image.</summary>
    public bool InImage { get; init; }
    /// <summary>The original Avalonia event (null for Exited with no event).</summary>
    public PointerEventArgs OriginalEvent { get; init; }
    /// <summary>Set to true to stop further processing (e.g. wheel: do not scroll the ScrollViewer).</summary>
    public bool Handled { get; set; }

    public System.Drawing.Point Pixel => new(X, Y);
    public bool IsLeft => Button == MouseButton.Left;
    public bool IsRight => Button == MouseButton.Right;
    public bool IsMiddle => Button == MouseButton.Middle;
    /// <summary>The primary shortcut modifier (WinForms Ctrl; Command on macOS, see <see cref="mage.UI.HotKeys.Primary"/>).</summary>
    public bool Ctrl => mage.UI.HotKeys.IsPrimary(Modifiers);
    public bool Shift => (Modifiers & KeyModifiers.Shift) != 0;
    public bool Alt => (Modifiers & KeyModifiers.Alt) != 0;
}

/// <summary>Argument of <see cref="PixelCanvas.Overlay"/>.</summary>
public sealed class PixelCanvasOverlayEventArgs : EventArgs
{
    public PixelCanvasOverlayEventArgs(Avalonia.Media.DrawingContext context, double scale, Size size)
    {
        Context = context; Scale = scale; Size = size;
    }
    /// <summary>Drawing context in control coordinates (screen pixels; multiply image pixels by <see cref="Scale"/>).</summary>
    public Avalonia.Media.DrawingContext Context { get; }
    /// <summary>Screen pixels per image pixel (= <see cref="PixelCanvas.Zoom"/>).</summary>
    public double Scale { get; }
    /// <summary>Size of the control.</summary>
    public Size Size { get; }
}

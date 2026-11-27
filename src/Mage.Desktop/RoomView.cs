// STUB (WP-Integration): replaced by WP-Main – keep the public members listed below, they are used by: FormMain.Designer.cs, FormMain.cs
using System;
using System.Collections.Generic;
using System.Drawing;
using Avalonia.Controls;
using mage.UI;
using mage.Warnings;

namespace mage;

/// <summary>
/// STUB (UserControl) for <c>mage/RoomView.cs</c>, owned by <b>WP-Main</b>. Only the members used from outside the class exist; bodies do nothing.
/// See docs/UI-API.md.
/// </summary>
[Stub("WP-Main")]
public class RoomView : UserControl
{
    public RoomView()
    {
        StubInfo.Apply(this);
    }

    public bool HasSelection => false;

    public FormMain Main { get; set; }   // original: get-only property returning the owning FormMain

    public Room Room { get; set; }

    public Rectangle redRect;   // red cursor rectangle in room pixels (WinForms Rectangle -> System.Drawing.Rectangle)

    public Rectangle selRect;   // selection rectangle in room pixels

    public Point? HighlightedWarning = null;

    public void MoveRed(int x, int y) { /* STUB */ }

    public void ResizeRed(int w, int h) { /* STUB */ }

    public void ResizeSelection(Rectangle rect) { /* STUB */ }

    public void RedrawAll() { /* STUB */ }

    public void Reset() { /* STUB */ }

    public bool UpdateZoom(int newZoom, bool resize) { /* STUB */ return false; }

    public void OnErrorsChanged(RuleValidator rv) { /* STUB */ }   // original: RuleValidator?

    /// <summary>Mouse wheel over the view (WinForms: EventHandler&lt;MouseEventArgs&gt;; e.Delta.Y replaces e.Delta).</summary>
    public event EventHandler<Avalonia.Input.PointerWheelEventArgs> Scrolled { add { } remove { } }
}

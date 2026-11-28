using Avalonia.Controls;
using System;

namespace mage.Controls;

/// <summary>
/// Scrolling container (WinForms <c>Panel</c> with <c>AutoScroll</c>). Differences to a plain <c>ScrollViewer</c>, like the original:
/// focusing a child does not scroll it into view (<c>ScrollToControl</c> returned the current position) and Shift+wheel scrolls
/// horizontally (built in). The original also ignored the wheel while Ctrl was held so that a child could zoom; in Avalonia the
/// scroll presenter sees the wheel only after the child, so <see cref="PixelCanvas"/> swallows Ctrl+wheel itself
/// (<see cref="PixelCanvas.SwallowCtrlWheel"/>) - any other child that uses Ctrl+wheel must set <c>e.Handled = true</c>.
/// </summary>
public class ExtendedPanel : ScrollViewer
{
    public ExtendedPanel()
    {
        HorizontalScrollBarVisibility = Avalonia.Controls.Primitives.ScrollBarVisibility.Auto;
        VerticalScrollBarVisibility = Avalonia.Controls.Primitives.ScrollBarVisibility.Auto;
        BringIntoViewOnFocusChange = false;
    }

    protected override Type StyleKeyOverride => typeof(ScrollViewer);
}

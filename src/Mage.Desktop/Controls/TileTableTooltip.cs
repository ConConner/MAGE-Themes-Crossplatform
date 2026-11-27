// STUB (WP-Integration): replaced by WP-Editors-Tiles – keep the public members listed below, they are used by: Editors/NewEditors/FormTileTableNew.cs
using System;
using System.Collections.Generic;
using System.Drawing;
using Avalonia.Controls;
using mage.UI;

namespace mage.Controls;

/// <summary>
/// STUB (class) for <c>mage/Controls/TileTableTooltip.cs</c>, owned by <b>WP-Editors-Tiles</b>. Only the members used from outside the class exist; bodies do nothing.
/// Original base class: WinForms <c>ToolTip</c> (owner-drawn tile preview). In Avalonia this becomes a tooltip/popup
/// <see cref="Avalonia.Controls.Control"/> (e.g. <c>Avalonia.Controls.Primitives.Popup</c> hosting a <c>PixelCanvas</c>).
/// See docs/UI-API.md.
/// </summary>
[Stub("WP-Editors-Tiles")]
public class TileTableTooltip
{
    public TileTableTooltip() { /* STUB */ }

    public Point PositionOnImage;

    public int Shift;

    public mage.Drawing.Image TileGFX { get; set; }   // original: System.Drawing.Image

    public ushort TileVal;
}

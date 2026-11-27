// STUB (WP-Integration): replaced by WP-Tools – keep the public members listed below, they are used by: FormMain.cs
using System;
using System.Collections.Generic;
using Avalonia.Controls;
using mage.Data;
using mage.UI;

namespace mage;

/// <summary>
/// STUB (modal dialog (MageDialog)) for <c>mage/Tools/FormTestRoom.cs</c>, owned by <b>WP-Tools</b>. Only the members used from outside the class exist; bodies do nothing.
/// See docs/UI-API.md.
/// </summary>
[Stub("WP-Tools")]
public class FormTestRoom : MageDialog
{
    public FormTestRoom(FormMain main, sRamZm save = null)
    {
        StubInfo.Apply(this);
    }
}

/// <summary>
/// Picture box with a "Checked" toggle and an interpolation mode (declared in <c>Tools/FormTestRoom.cs</c> in the original, used by
/// FormTestRoom and FormTestRoomFusion). Avalonia: an <see cref="Avalonia.Controls.Image"/> - the interpolation mode maps to
/// <c>RenderOptions.BitmapInterpolationMode</c>.
/// </summary>
public class PictureBoxInterpolation : Avalonia.Controls.Image
{
    public PictureBoxInterpolation() { /* STUB */ }
    public bool Checked { get; set; }
    public Avalonia.Media.Imaging.BitmapInterpolationMode InterpolationMode { get; set; }   // original: System.Drawing.Drawing2D.InterpolationMode
}

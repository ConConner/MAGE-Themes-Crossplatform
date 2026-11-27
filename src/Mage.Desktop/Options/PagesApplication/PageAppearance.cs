// STUB (WP-Integration): replaced by WP-Options – keep the public members listed below, they are used by: Options/PageLists.cs
using System;
using System.Collections.Generic;
using Avalonia.Controls;
using mage.UI;

namespace mage.Options.Pages;

/// <summary>
/// STUB (UserControl) for <c>mage/Options/PagesApplication/PageAppearance.cs</c>, owned by <b>WP-Options</b>. Only the members used from outside the class exist; bodies do nothing.
/// See docs/UI-API.md.
/// </summary>
[Stub("WP-Options")]
public class PageAppearance : UserControl, IReloadablePage
{
    public PageAppearance()
    {
        StubInfo.Apply(this);
    }

    public void LoadPage() { /* STUB (IReloadablePage) */ }

    public Avalonia.Controls.Control CustomStrip;   // original: StatusStrip (custom status strip shown by FormOption)
}

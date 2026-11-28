using Avalonia.Controls;

namespace mage.Options;

/// <summary>One entry of the options dialog's page list (port of <c>mage/Options/OptionsPage.cs</c>).</summary>
public struct OptionsPage
{
    public OptionsPage() { }

    public string Name = "";
    public UserControl Page = null;
    public bool RequiresROM = false;
    public bool RequiresProject = false;
    /// <summary>Optional replacement of the (empty) status strip at the bottom of the page (original: <c>StatusStrip?</c>).</summary>
    public Control CustomStatusStrip = null;
}

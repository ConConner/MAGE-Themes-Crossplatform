using Avalonia.Controls;
using Avalonia.Interactivity;
using mage.Platform;
using mage.UI;
using System;

namespace mage.Tools;

/// <summary>Port of <c>mage/Dialogs/BackgroundPropertyDialog.cs</c>: picks the BG property value (<see cref="Value"/> = the button's tag).</summary>
public partial class BackgroundPropertyDialog : MageDialog
{
    public byte Value = 0;

    public BackgroundPropertyDialog()
    {
        InitializeComponent();

        grp_zm.IsEnabled = !Version.IsMF;
        grp_fusion.IsEnabled = Version.IsMF;
        // (original: if (Version.IsMF) grp_fusion.SendToBack() - the groups do not overlap here)
    }

    private void returnValue(byte value)
    {
        Value = value;
        DialogResult = DialogResult.OK;
    }

    private void buttonClicked(object sender, RoutedEventArgs e)
    {
        Button b = sender as Button;
        int val = Convert.ToInt32(b.Tag.ToString(), 10);
        returnValue((byte)val);
    }
}

using Avalonia.Controls;
using Avalonia.Interactivity;
using mage.Platform;
using mage.UI;
using System;

namespace mage.Dialogs;

/// <summary>Port of <c>mage/Dialogs/BG3ScrollDialog.cs</c>: picks the BG3 scroll type (<see cref="Value"/> = the button's tag).</summary>
public partial class BG3ScrollDialog : MageDialog
{
    public byte Value = 0;

    public BG3ScrollDialog()
    {
        InitializeComponent();
        DialogResult = DialogResult.None;   // (original: Cancel until a button is clicked; closing with the title bar gives Cancel)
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

using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using System;

namespace mage.Tweaks.ParameterControls;

/// <summary>Number parameter (hex / decimal like the rest of the program): a text box that writes the parsed value into the parameter.</summary>
public partial class TweakParameterValue : UserControl, ITweakParameterControl
{
    private TweakParameter Parameter;

    public TweakParameterValue() : this(new TweakParameter()) { }

    public TweakParameterValue(TweakParameter param)
    {
        InitializeComponent();

        Parameter = param;
        if (param.Value == null) txb_value.Text = "";
        else txb_value.Text = Hex.ToString((int)param.Value);

        lbl_name.Text = param.DisplayName ?? param.Name;

        // TextChanged is raised asynchronously in Avalonia: observe the property instead (like the synchronous WinForms event)
        txb_value.PropertyChanged += (_, e) => { if (e.Property == TextBox.TextProperty) txb_value_TextChanged(); };
    }

    public long? Value
    {
        get => Parameter.Value;
        set { txb_value.Text = value == null ? "" : Hex.ToString((int)value.Value); }
    }

    private void txb_value_TextChanged()
    {
        txb_value.ClearValue(TextBox.ForegroundProperty);   // original: ForeColor = theme text colour
        string text = txb_value.Text ?? "";
        if (text == String.Empty)
        {
            Parameter.Value = null;
            return;
        }

        try
        {
            Parameter.Value = Hex.ToInt(text);
        }
        catch
        {
            txb_value.Foreground = Brushes.Red;
            Parameter.Value = null;
        }
    }
}

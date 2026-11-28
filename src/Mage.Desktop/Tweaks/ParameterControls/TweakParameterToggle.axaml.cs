using Avalonia.Controls;
using Avalonia.Interactivity;

namespace mage.Tweaks.ParameterControls;

/// <summary>On / off parameter (value 1 / 0).</summary>
public partial class TweakParameterToggle : UserControl, ITweakParameterControl
{
    private TweakParameter Parameter;

    public TweakParameterToggle() : this(new TweakParameter()) { }

    public TweakParameterToggle(TweakParameter param)
    {
        InitializeComponent();

        Parameter = param;
        Parameter.Value = Parameter.Value ?? 0;
        bool check = (Parameter.Value) > 0;

        chb_value.IsChecked = check;
        chb_value.Content = param.DisplayName ?? param.Name;
        chb_value.IsCheckedChanged += chb_value_CheckedChanged;
    }

    public long? Value
    {
        get => Parameter.Value;
        set => chb_value.IsChecked = value > 0;
    }

    private void chb_value_CheckedChanged(object sender, RoutedEventArgs e)
    {
        Parameter.Value = chb_value.IsChecked == true ? 1 : 0;
    }
}

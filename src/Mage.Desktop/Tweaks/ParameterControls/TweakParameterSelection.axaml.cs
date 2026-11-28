using Avalonia.Controls;
using mage.Platform;
using NCalc;
using System;
using System.Collections.Generic;

namespace mage.Tweaks.ParameterControls;

/// <summary>Drop-down parameter: <c>Options</c> is a list of (display text, value expression) pairs.</summary>
public partial class TweakParameterSelection : UserControl, ITweakParameterControl
{
    private TweakParameter Parameter;
    private List<int> Values = new();

    public TweakParameterSelection() : this(new TweakParameter { Type = ParameterType.Selection, Options = new[] { "None", "0" } }) { }

    public TweakParameterSelection(TweakParameter param)
    {
        InitializeComponent();

        Parameter = param;
        lbl_name.Text = param.DisplayName ?? param.Name;

        if (param.Options is null || param.Options.Length % 2 != 0 || param.Options.Length < 2)
        {
            // PORT-NOTE: the original continued after the message box (and crashed on the null Options); we stop here
            Invalid();
            return;
        }

        LoadCombobox();

        cbb_value.SelectedIndex = Values.IndexOf((int)(param.Value ?? -1));
        cbb_value.SelectionChanged += cbb_value_SelectedIndexChanged;
    }

    public long? Value
    {
        get => Parameter.Value;
        set => cbb_value.SelectedIndex = Values.IndexOf((int)(value ?? -1));
    }

    private void LoadCombobox()
    {
        Values = new();

        var names = new List<string>();
        for (int i = 0; i < Parameter.Options.Length; i += 2)
        {
            string key = Parameter.Options[i];
            int val = evaluate(Parameter.Options[i + 1]);
            names.Add(key);
            Values.Add(val);
        }
        cbb_value.ItemsSource = names;
    }

    private void Invalid()
    {
        MessageBox.Show($"Could not load Parameter {lbl_name.Text}. Options are malformed.", "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
        IsEnabled = false;
    }

    private static int evaluate(string expression)
    {
        Expression ex = new Expression(expression);
        return Convert.ToInt32(ex.Evaluate());
    }

    private void cbb_value_SelectedIndexChanged(object sender, SelectionChangedEventArgs e)
    {
        if (cbb_value.SelectedIndex == -1)
        {
            Parameter.Value = null;
            return;
        }
        Parameter.Value = Values[cbb_value.SelectedIndex];
    }
}

using Avalonia;
using Avalonia.Controls;
using System;

namespace mage.Controls;

/// <summary>
/// TextBox for offsets and byte values. Reads and writes hex (default) or decimal like <c>Hex.cs</c> does with
/// <c>Convert.ToInt32(text, radix)</c>; a "0x" prefix is accepted when typing hex. Invalid text puts the control into the
/// <c>:invalid</c> pseudo class (red border).
/// <code>
/// var t = new HexTextBox { Value = 0x08000000 };    // text "8000000"
/// if (t.IsValid) Jump(t.Value);
/// if (t.TryGetValue(out int v)) ...
/// </code>
/// </summary>
public class HexTextBox : TextBox
{
    /// <summary>Initial value of <see cref="Hexadecimal"/> for newly created controls (app sets it from the settings).</summary>
    public static bool DefaultHexadecimal { get; set; } = true;

    public static readonly StyledProperty<bool> HexadecimalProperty =
        AvaloniaProperty.Register<HexTextBox, bool>(nameof(Hexadecimal), true);

    public static readonly StyledProperty<bool> IsValidProperty =
        AvaloniaProperty.Register<HexTextBox, bool>(nameof(IsValid), true);

    private bool updating;

    static HexTextBox()
    {
        HexadecimalProperty.Changed.AddClassHandler<HexTextBox>((c, _) => c.OnHexadecimalChanged());
    }

    public HexTextBox()
    {
        Hexadecimal = DefaultHexadecimal;
    }

    protected override Type StyleKeyOverride => typeof(TextBox);

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == TextProperty) Revalidate();
    }

    public bool Hexadecimal { get => GetValue(HexadecimalProperty); set => SetValue(HexadecimalProperty, value); }

    /// <summary>True if the text parses as a 32-bit number in the current base (empty text is invalid).</summary>
    public bool IsValid { get => GetValue(IsValidProperty); private set => SetValue(IsValidProperty, value); }

    /// <summary>Raised when the text changed (check <see cref="IsValid"/>).</summary>
    public event EventHandler ValueChanged;

    /// <summary>Parsed value; 0 if the text is invalid. Setting formats the number (upper case hex without prefix).</summary>
    public int Value
    {
        get => TryGetValue(out int v) ? v : 0;
        set => SetText(HexFormat.ToString(value, Hexadecimal));
    }

    /// <summary>64 bit variant of <see cref="Value"/>.</summary>
    public long LongValue
    {
        get => HexFormat.TryParseLong(Text, Hexadecimal, out long v) ? v : 0;
        set => SetText(HexFormat.ToString(value, Hexadecimal));
    }

    public bool TryGetValue(out int value) => HexFormat.TryParseInt(Text, Hexadecimal, out value);
    public bool TryGetValue(out long value) => HexFormat.TryParseLong(Text, Hexadecimal, out value);

    private void SetText(string text)
    {
        updating = true;
        try { Text = text; }
        finally { updating = false; }
    }

    private void OnHexadecimalChanged()
    {
        // keep the number, change the representation
        if (HexFormat.TryParseLong(Text, !Hexadecimal, out long v)) LongValue = v;
        Revalidate();
    }

    private void Revalidate()
    {
        bool valid = HexFormat.TryParseInt(Text, Hexadecimal, out _);
        IsValid = valid;
        PseudoClasses.Set(":invalid", !valid);
        if (!updating) ValueChanged?.Invoke(this, EventArgs.Empty);
    }
}

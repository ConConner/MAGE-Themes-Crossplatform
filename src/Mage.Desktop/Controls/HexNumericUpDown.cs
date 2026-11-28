using Avalonia;
using Avalonia.Controls;
using Avalonia.Data.Converters;
using System;
using System.Globalization;

namespace mage.Controls;

/// <summary>Hex / decimal text helpers shared by <see cref="HexNumericUpDown"/> and <see cref="HexTextBox"/> (logic of <c>mage/Utility/Hex.cs</c>).</summary>
internal static class HexFormat
{
    /// <summary>Same as <c>Hex.ToString(int)</c>: <c>Convert.ToString(value, radix).ToUpper()</c>.</summary>
    public static string ToString(long value, bool hex)
    {
        if (!hex) return value.ToString(CultureInfo.InvariantCulture);
        return value >= int.MinValue && value <= int.MaxValue
            ? Convert.ToString((int)value, 16).ToUpperInvariant()
            : Convert.ToString(value, 16).ToUpperInvariant();
    }

    private static string StripPrefix(string text, bool hex)
    {
        text = text.Trim();
        if (hex && (text.StartsWith("0x", StringComparison.OrdinalIgnoreCase)))
            text = text.Substring(2);
        return text;
    }

    /// <summary>Like <c>Hex.ToInt</c> (<c>Convert.ToInt32(text, radix)</c>) but returns false instead of throwing.</summary>
    public static bool TryParseInt(string text, bool hex, out int value)
    {
        value = 0;
        if (string.IsNullOrWhiteSpace(text)) return false;
        try { value = Convert.ToInt32(StripPrefix(text, hex), hex ? 16 : 10); return true; }
        catch (Exception) { return false; }
    }

    public static bool TryParseLong(string text, bool hex, out long value)
    {
        value = 0;
        if (string.IsNullOrWhiteSpace(text)) return false;
        try { value = Convert.ToInt64(StripPrefix(text, hex), hex ? 16 : 10); return true; }
        catch (Exception) { return false; }
    }
}

/// <summary>
/// Numeric up/down that shows and parses hexadecimal when <see cref="Hexadecimal"/> is true (like WinForms
/// <c>NumericUpDown.Hexadecimal</c>). <c>Minimum</c>, <c>Maximum</c>, <c>Increment</c> and <c>Value</c> are decimals;
/// <c>ValueChanged</c> is the standard Avalonia event (handlers written as <c>(object, EventArgs)</c> still bind).
/// <code>
/// HexNumericUpDown.DefaultHexadecimal = Settings.Default.hexadecimal;   // once at start-up / when the option changes
/// var n = new HexNumericUpDown { Minimum = 0, Maximum = 0xFFFF, Value = 0x1234 };   // shows "1234"
/// int v = (int)n.Value;
/// </code>
/// </summary>
public class HexNumericUpDown : NumericUpDown
{
    /// <summary>Initial value of <see cref="Hexadecimal"/> for newly created controls (the app sets it from <c>Settings.Default.hexadecimal</c>).</summary>
    public static bool DefaultHexadecimal { get; set; } = true;

    public static readonly StyledProperty<bool> HexadecimalProperty =
        AvaloniaProperty.Register<HexNumericUpDown, bool>(nameof(Hexadecimal), true);

    static HexNumericUpDown()
    {
        HexadecimalProperty.Changed.AddClassHandler<HexNumericUpDown>((c, _) => c.OnHexadecimalChanged());
    }

    public HexNumericUpDown()
    {
        // WinForms defaults
        Minimum = 0;
        Maximum = 100;
        Increment = 1;
        base.Value = 0;
        TextConverter = new HexConverter(this);
        Hexadecimal = DefaultHexadecimal;
        OnHexadecimalChanged();
    }

    protected override Type StyleKeyOverride => typeof(NumericUpDown);

    /// <summary>Display and parse the value as hexadecimal (upper case digits, optional "0x" prefix when typing).</summary>
    public bool Hexadecimal
    {
        get => GetValue(HexadecimalProperty);
        set => SetValue(HexadecimalProperty, value);
    }

    /// <summary>The value (never null; an empty text box reads as <c>Minimum</c>).</summary>
    public new decimal Value
    {
        get => base.Value ?? Minimum;
        set => base.Value = value;
    }

    private void OnHexadecimalChanged()
    {
        // The format string only serves as a trigger: changing it makes NumericUpDown regenerate the text via the converter
        // (the converter ignores it; "X" would be an invalid format for decimal values).
        FormatString = Hexadecimal ? "0;;0" : "0";   // see comment above
    }

    /// <summary>
    /// NumericUpDown.TextConverter is used "reversed": <c>ConvertBack</c> turns the value into text, <c>Convert</c> parses text.
    /// Both directions therefore dispatch on the argument type.
    /// </summary>
    private sealed class HexConverter : IValueConverter
    {
        private readonly HexNumericUpDown owner;
        public HexConverter(HexNumericUpDown owner) { this.owner = owner; }

        public object Convert(object value, Type targetType, object parameter, CultureInfo culture) => Dispatch(value, culture);
        public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture) => Dispatch(value, culture);

        private object Dispatch(object value, CultureInfo culture)
        {
            if (value is decimal d)
            {
                long l = (long)Math.Round(d, MidpointRounding.AwayFromZero);
                return HexFormat.ToString(l, owner.Hexadecimal);
            }
            if (value is string text)
            {
                if (string.IsNullOrWhiteSpace(text)) return null;
                if (HexFormat.TryParseLong(text, owner.Hexadecimal, out long l)) return (decimal)l;
                if (!owner.Hexadecimal && decimal.TryParse(text, NumberStyles.Number, culture, out decimal dec)) return dec;
                return null;
            }
            return null;
        }
    }
}

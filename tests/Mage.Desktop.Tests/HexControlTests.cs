using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using mage.Controls;
using System.Linq;
using Xunit;

namespace mage.Desktop.Tests;

public class HexControlTests
{
    private static Window Host(Control c)
    {
        var w = new Window { Width = 300, Height = 120, Content = c };
        w.Show();
        HeadlessTestHelper.Pump();
        return w;
    }

    [AvaloniaFact]
    public void NumericUpDownFormatsHexAndDecimal()
    {
        var n = new HexNumericUpDown { Minimum = 0, Maximum = 65535, Value = 0xABCD, Hexadecimal = true };
        var w = Host(n);
        Assert.Equal("ABCD", n.Text);
        Assert.Equal(0xABCD, (int)n.Value);
        n.Hexadecimal = false;
        HeadlessTestHelper.Pump();
        Assert.Equal("43981", n.Text);
        n.Hexadecimal = true;
        n.Value = 255;
        HeadlessTestHelper.Pump();
        Assert.Equal("FF", n.Text);
        w.Close();
    }

    [AvaloniaFact]
    public void NumericUpDownParsesTypedText()
    {
        var n = new HexNumericUpDown { Minimum = 0, Maximum = 65535, Value = 1, Hexadecimal = true };
        var w = Host(n);
        n.Text = "1F";
        HeadlessTestHelper.Pump();
        Assert.Equal(31, (int)n.Value);
        n.Text = "0x10";
        HeadlessTestHelper.Pump();
        Assert.Equal(16, (int)n.Value);
        n.Hexadecimal = false;
        n.Text = "99";
        HeadlessTestHelper.Pump();
        Assert.Equal(99, (int)n.Value);
        w.Close();
    }

    [AvaloniaFact]
    public void NumericUpDownArrowKeysStepAndClamp()
    {
        var n = new HexNumericUpDown { Minimum = 0, Maximum = 0xFF, Value = 0xFE, Hexadecimal = true };
        var w = Host(n);
        n.Focus();
        HeadlessTestHelper.Pump();
        w.KeyPress(Key.Up, RawInputModifiers.None, PhysicalKey.ArrowUp, null);
        HeadlessTestHelper.Pump();
        Assert.Equal(0xFF, (int)n.Value);
        Assert.Equal("FF", n.Text);
        w.KeyPress(Key.Up, RawInputModifiers.None, PhysicalKey.ArrowUp, null);
        HeadlessTestHelper.Pump();
        Assert.Equal(0xFF, (int)n.Value);   // clamped at Maximum
        w.KeyPress(Key.Down, RawInputModifiers.None, PhysicalKey.ArrowDown, null);
        HeadlessTestHelper.Pump();
        Assert.Equal(0xFE, (int)n.Value);
        Assert.Equal("FE", n.Text);
        w.Close();
    }

    [AvaloniaFact]
    public void NumericUpDownRaisesValueChanged()
    {
        var n = new HexNumericUpDown { Minimum = 0, Maximum = 100, Value = 5 };
        var w = Host(n);
        decimal? seen = null;
        n.ValueChanged += (_, e) => seen = e.NewValue;
        n.Value = 42;
        Assert.Equal(42m, seen);
        w.Close();
    }

    [AvaloniaFact]
    public void DefaultHexadecimalInitialisesNewControls()
    {
        bool old = HexNumericUpDown.DefaultHexadecimal;
        try
        {
            HexNumericUpDown.DefaultHexadecimal = false;
            Assert.False(new HexNumericUpDown().Hexadecimal);
            HexNumericUpDown.DefaultHexadecimal = true;
            Assert.True(new HexNumericUpDown().Hexadecimal);
        }
        finally { HexNumericUpDown.DefaultHexadecimal = old; }
    }

    [AvaloniaFact]
    public void TextBoxParsesHexAndDecimal()
    {
        var t = new HexTextBox { Hexadecimal = true, Text = "1F" };
        Assert.True(t.IsValid);
        Assert.Equal(31, t.Value);
        t.Text = "0x08000000";
        Assert.True(t.IsValid);
        Assert.Equal(0x08000000, t.Value);
        t.Text = "FFFFFFFF";   // Convert.ToInt32("FFFFFFFF", 16) == -1 (like Hex.ToInt)
        Assert.True(t.IsValid);
        Assert.Equal(-1, t.Value);
        t.Text = "XYZ";
        Assert.False(t.IsValid);
        Assert.Equal(0, t.Value);
        Assert.Contains(":invalid", (System.Collections.Generic.IEnumerable<string>)t.Classes);
        t.Text = "";
        Assert.False(t.IsValid);

        t.Hexadecimal = false;
        t.Text = "255";
        Assert.True(t.IsValid);
        Assert.Equal(255, t.Value);
        t.Text = "FF";
        Assert.False(t.IsValid);
        t.Text = "-7";
        Assert.Equal(-7, t.Value);
    }

    [AvaloniaFact]
    public void TextBoxFormatsValues()
    {
        var t = new HexTextBox { Hexadecimal = true };
        t.Value = 255;
        Assert.Equal("FF", t.Text);
        t.Value = 0x08000000;
        Assert.Equal("8000000", t.Text);
        t.Hexadecimal = false;                       // keeps the number, changes representation
        Assert.Equal("134217728", t.Text);
        t.LongValue = 0x1_0000_0000;
        Assert.Equal("4294967296", t.Text);
        Assert.False(t.TryGetValue(out int _));      // does not fit into 32 bit
        Assert.True(t.TryGetValue(out long l));
        Assert.Equal(0x1_0000_0000, l);
    }

    [AvaloniaFact]
    public void TextBoxRaisesValueChanged()
    {
        var t = new HexTextBox();
        int count = 0;
        t.ValueChanged += (_, _) => count++;
        t.Text = "10";
        t.Text = "11";
        Assert.Equal(2, count);
        t.Value = 3;    // programmatic set does not raise the event
        Assert.Equal(2, count);
    }
}

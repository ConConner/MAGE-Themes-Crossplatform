using Avalonia.Controls;
using Avalonia.Interactivity;
using mage.Platform;
using mage.UI;
using System;

namespace mage.Dialogs;

/// <summary>
/// Dialog that builds the header's transparency byte (BG0 priority = low 2 bits, BLDALPHA group = value / 4).
/// Port of <c>mage/Dialogs/TransparencyDialog.cs</c>.
/// </summary>
public partial class TransparencyDialog : MageDialog
{
    //Button Arrays for easier management
    private Button[] positionButtons;
    private Button[] transparencyButtons;

    public byte Value = 0; //Hex.ToByte(FormHeader.textBox_transparency.Text);
    private byte PositionValue;
    private byte TransparencyValue;
    private bool updating;

    public TransparencyDialog() : this(0) { }

    public TransparencyDialog(byte initialValue)
    {
        InitializeComponent();

        // Store incoming value
        Value = initialValue;

        // Split into components
        separateValues();

        positionButtons = new[] { btn_overBG1_overSprite, btn_overBG2_overSprite, btn_overBG2_underSprite, btn_overBG3_underSprite };
        transparencyButtons = new[]
        {
            button0, button1, button2, button3, button4,
            button5, button6, button7, button8, button9, button10
        };

        textBox_Value_Dialog.TextChanged += textChanged;
        AcceptButton = btn_apply;

        Opened += (_, _) => UpdateUI();
        UpdateUI();

        DialogResult = DialogResult.Cancel;
    }

    private void textChanged(object sender, TextChangedEventArgs e)
    {
        if (updating) return;
        //Validate values or ignore the text
        try
        {
            byte newValue = Hex.ToByte(textBox_Value_Dialog.Text);
            Value = newValue; //update Value
            separateValues();
            UpdateUI();
        }
        catch (Exception)
        {
            // invalid text: leave everything as it is (the original swallowed the message)
        }
    }

    private void UpdateUI()
    {
        combineValues();
        string text = Hex.ToString(Value);
        if (textBox_Value_Dialog.Text != text)
        {
            updating = true;
            try { textBox_Value_Dialog.Text = text; }
            finally { updating = false; }
        }

        // the selected buttons are highlighted with the accent colour
        foreach (Button b in positionButtons) b.Classes.Set("accent", false);
        foreach (Button b in transparencyButtons) b.Classes.Set("accent", false);

        positionButtons[PositionValue].Classes.Set("accent", true);
        transparencyButtons[GetButtonIndexForGroup(TransparencyValue)].Classes.Set("accent", true);
    }

    private byte combineValues()
    {
        Value = (byte)(PositionValue + 4 * TransparencyValue);
        return Value;
    }

    private void separateValues()
    {
        PositionValue = (byte)(Value % 4);
        TransparencyValue = (byte)(Value / 4);
    }

    private void returnValue(byte value)
    {
        Value = value;
        DialogResult = DialogResult.OK;
    }

    private void buttonPositionClicked(object sender, RoutedEventArgs e)
    {
        Button b = sender as Button;
        int val = Convert.ToInt32(b.Tag.ToString(), 10);
        PositionValue = (byte)val;
        UpdateUI();
    }

    private void buttonTransparencyClicked(object sender, RoutedEventArgs e)
    {
        Button b = sender as Button;
        int buttonIndex = Convert.ToInt32(b.Tag.ToString(), 10);
        TransparencyValue = AlphaGroupForButton[buttonIndex]; // group index (0..13)
        UpdateUI();
    }

    private void returnCombined(object sender, RoutedEventArgs e)
    {
        Value = combineValues();
        returnValue(Value);
    }

    private int GetButtonIndexForGroup(byte group)
    {
        for (int i = 0; i < AlphaGroupForButton.Length; i++)
            if (AlphaGroupForButton[i] == group)
                return i;

        // Fallback: if group is a duplicate (1,12,13), map to 0 (16,0)
        return 0;
    }

    // Which BLDALPHA group each transparency button represents
    // index = button.Tag (0..10), value = group index (0..13)
    private static readonly byte[] AlphaGroupForButton =
    {
        12,  // button0 → group 13  (0x00–0x03, EVA=16, EVB=0)
        2,  // button1 → group 2  (0x08–0x0B, 16,7)
        3,  // button2 → group 3  (0x0C–0x0F, 16,10)
        4,  // button3 → group 4  (0x10–0x13, 16,13)
        5,  // button4 → group 5  (0x14–0x17, 16,16)
        6,  // button5 → group 6  (0x18–0x1B, 0,16)
        7,  // button6 → group 7  (0x1C–0x1F, 3,13)
        8,  // button7 → group 8  (0x20–0x23, 6,10)
        9,  // button8 → group 9  (0x24–0x27, 9,7)
        10, // button9 → group 10 (0x28–0x2B, 11,5)
        11  // button10 → group 11 (0x2C–0x2F, 13,3)
    };
}

using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using mage.Drawing;
using mage.Editors.NewEditors;
using mage.Platform;
using mage.UI;
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Text.RegularExpressions;

namespace mage;

/// <summary>Text editor (port of <c>mage/Editors/FormText.cs</c>): edit the game's text strings with a live in-game font preview.</summary>
public partial class FormText : Window, Editor
{
    // fields
    private struct TextList
    {
        public string type;
        public int offset;
        public int count;
    }
    private List<TextList> textLists;

    private List<ushort> textVals;
    private int prevLen;
    private Drawing.Bitmap textImg;
    private Palette palette;
    private string display;

    private Dictionary<ushort, string> chars;
    private Dictionary<string, ushort> codes;

    private FormMain main;
    private ByteStream romStream;
    private Status status;
    private bool loading;
    private string loadedText;
    private bool ready;

    private int zoom = 0;

    /// <summary>Parameterless constructor for the XAML runtime loader / previewer only.</summary>
    public FormText()
    {
        InitializeComponent();
    }

    // constructor
    public FormText(FormMain main) : this()
    {
        this.main = main;
        this.romStream = ROM.Stream;

        textBox.TextChanged += textBox_TextChanged;
        Initialize();
    }

    public void UpdateEditor()
    {
        palette = new Palette(romStream, Version.TextPaletteOffset, 1);
        pictureBox_palette.Image = palette.Draw(15, 0, 1);
        DrawText();
    }

    private void Initialize()
    {
        status = StatusAdapter.Create(statusLabel_changes, button_apply);

        // initialize dictionaries
        chars = new Dictionary<ushort, string>();
        codes = new Dictionary<string, ushort>();

        string[] charList = Version.CharacterList;
        foreach (string s in charList)
        {
            string[] items = s.Split('\t');
            ushort val = Convert.ToUInt16(items[0], 16);

            chars.Add(val, items[1]);
            if (!codes.ContainsKey(items[1]))
            {
                codes.Add(items[1], val);
            }
        }

        // initialize text options
        string gameCode = Version.GameCode;
        string[] lines = Properties.Resources.textLists.Split(
            new string[] { "\r\n", "\r", "\n" }, StringSplitOptions.RemoveEmptyEntries);

        int index = 0;
        while (!lines[index].Contains(gameCode))
        {
            index++;
        }
        index++;

        textLists = new List<TextList>();
        while (index < lines.Length)
        {
            MatchCollection mc = Regex.Matches(lines[index++], @"[^,]+");
            if (mc.Count != 3) { break; }

            TextList tl;
            tl.offset = Convert.ToInt32(mc[0].Value, 16);
            tl.count = Convert.ToInt32(mc[1].Value, 16);
            tl.type = mc[2].Value;
            textLists.Add(tl);
        }

        // fill combo boxes
        List<string> types = new List<string>();
        foreach (TextList tl in textLists)
        {
            types.Add(tl.type);
        }
        comboBox_text.ItemsSource = types;
        comboBox_language.ItemsSource = Version.Languages;

        // get palette and draw
        palette = new Palette(romStream, Version.TextPaletteOffset, 1);
        pictureBox_palette.Image = palette.Draw(15, 0, 1);

        ready = true;
        comboBox_language.SelectedIndex = 2;
        comboBox_text.SelectedIndex = 0;
    }

    private void GetText()
    {
        // get offset
        int type = comboBox_text.SelectedIndex;
        int language = comboBox_language.SelectedIndex;
        int number = comboBox_number.SelectedIndex;
        if (type < 0 || language < 0 || number < 0) { return; }

        int offset = romStream.ReadPtr(textLists[type].offset + language * 4);
        offset = romStream.ReadPtr(offset + number * 4);
        textBox_offsetVal.Text = Hex.ToString(offset);

        // get text
        textVals = new List<ushort>();
        while (true)
        {
            ushort val = romStream.Read16(offset);
            textVals.Add(val);
            if (val == 0xFF00) { break; }
            offset += 2;
        }
        prevLen = textVals.Count;

        DrawText();
        DisplayText();
        status.LoadNew();
    }

    private void DisplayText()
    {
        display = "";
        foreach (ushort val in textVals)
        {
            if (chars.ContainsKey(val))
            {
                display += chars[val];
            }
            else
            {
                int ctrl = val >> 8;
                if (ctrl == 0x80) { display += "[INDENT=" + Hex.ToString((byte)val) + "]"; }
                else if (ctrl == 0x81) { display += "[COLOR=" + Hex.ToString((byte)val % 0xF) + "]"; }
                else if (val >> 12 == 0x9) { display += "[MUSIC=" + Hex.ToString(val & 0xFFF) + "]"; }
                else if (val >> 12 == 0xA) { display += "[MUSIC_STOP=" + Hex.ToString(val & 0xFFF) + "]"; }
                else if (ctrl == 0xE1) { display += "[DELAY=" + Hex.ToString((byte)val) + "]"; }
                else if (ctrl == 0xFD) { display += "[NEXT]\r\n"; }
                else if (ctrl == 0xFE)
                {
                    if (checkBox_newLine.IsChecked == true) { display += "[NEWLINE]"; }
                    else { display += "\r\n"; }
                }
                else if (val >> 8 == 0xFF) { break; }
                else { display += @"[\x" + Hex.ToString(val) + "]"; }
            }
        }

        // set text
        // PORT-NOTE: Avalonia may raise TextChanged after the assignment returned, so besides the 'loading' flag the text that was set by
        // the program is remembered and its change event is ignored.
        loading = true;
        loadedText = display;
        textBox.Text = display;
        loading = false;
    }

    private unsafe void DrawText()
    {
        // get number of rows of text
        int rows = 1;
        foreach (ushort val in textVals)
        {
            if (val == 0xFB00 || val == 0xFD00 || val == 0xFE00) { rows++; }
        }

        // draw text
        textImg = new Drawing.Bitmap(240, rows * 16, Drawing.PixelFormat.Format8bppIndexed);
        palette.SetBitmapPalette(textImg, 0, 1);
        Drawing.BitmapData imgData = textImg.LockBits(new Rectangle(0, 0, 240, rows * 16), Drawing.ImageLockMode.WriteOnly, textImg.PixelFormat);

        int gfxOffset = Version.TextGfxOffset;
        int charWidthsOffset = Version.CharacterWidthsOffset;
        Point pos = new Point(8, 0);

        byte color, change;
        if (Version.IsMF) { color = change = 2; }
        else { color = change = 4; }

        byte* startPtr = (byte*)imgData.Scan0;
        byte* imgPtr;

        foreach (ushort val in textVals)
        {
            if (val < 0x8000)
            {
                imgPtr = startPtr + pos.Y * 240 + pos.X;

                int cw;
                if (val < 0x4A0)
                {
                    cw = romStream.Read8(charWidthsOffset + val);
                }
                else
                {
                    cw = 10;
                }

                int w = (int)Math.Ceiling(cw / 8.0);
                if (pos.X > 240 - w * 8) { continue; }
                pos.X += cw;

                for (int y = 0; y < 2; y++)  // for each tile down
                {
                    int tOffset = gfxOffset + val * 0x20 + y * 0x400;

                    for (int x = 0; x < w; x++)  // for each tile across
                    {
                        for (int r = 0; r < 8; r++)  // for each row in tile
                        {
                            for (int pp = 0; pp < 4; pp++)  // for each pixel pair
                            {
                                byte c = romStream.Read8(tOffset++);

                                if ((c & 0xF) == change) { *imgPtr++ = color; }
                                else { *imgPtr++ = (byte)(c & 0xF); }

                                if ((c >> 4) == change) { *imgPtr++ = color; }
                                else { *imgPtr++ = (byte)(c >> 4); }
                            }
                            imgPtr += 232;  // 240 - 8
                        }
                        imgPtr -= 1912;  // 240 * 8 - 8
                    }
                    imgPtr += (1920 - w * 8);  // 240 * 8 - w * 8
                }
            }
            else if (val >> 8 == 0x80)
            {
                pos.X += val & 0xFF;
            }
            else if (val >> 8 == 0x81)
            {
                if (Version.IsMF) { color = (byte)((change + (val & 0xFF) * 2) % 0xF); }
                else { color = (byte)Math.Max(4, (val & 0xFF) % 0xF); }
            }
            else if (val == 0xFB00 || val == 0xFD00 || val == 0xFE00)
            {
                pos.X = 8;
                pos.Y += 16;
            }
        }

        textImg.UnlockBits(imgData);

        pictureBox_text.BackgroundColor = palette.GetOpaqueColor(0, 0).ToAvalonia();
        pictureBox_text.Image = textImg;
        pictureBox_text.Zoom = 1 << zoom;
    }

    private bool ParseText()
    {
        textVals = new List<ushort>();
        // PORT-NOTE: the Avalonia TextBox may hand out "\n" line breaks; the original (WinForms) text always had "\r\n", which the parser below expects.
        string text = (textBox.Text ?? "").Replace("\r\n", "\n").Replace('\r', '\n').Replace("\n", "\r\n");
        int i = 0;

        try
        {
            for (; i < text.Length; i++)
            {
                // bracketed expression
                if (text[i] == '[')
                {
                    string str = "[";
                    do
                    {
                        str += text[++i];
                    } while (text[i] != ']');

                    if (str[1] == '\\')  // raw char data
                    {
                        string tmp = str.Substring(3, str.Length - 4);
                        textVals.Add(Hex.ToUshort(tmp));
                    }
                    else if (codes.ContainsKey(str))  // special label
                    {
                        textVals.Add(codes[str]);
                    }
                    else if (str == "[NEWLINE]") { textVals.Add(0xFE00); }
                    else if (str == "[NEXT]")
                    {
                        textVals.Add(0xFD00);
                        // check for optional newline after [NEXT]
                        if (i + 2 < text.Length && text[i + 1] == '\r' && text[i + 2] == '\n') { i += 2; }
                    }
                    else  // label with value
                    {
                        string[] strs = str.Substring(1, str.Length - 2).Split('=');
                        if (strs[0] == "COLOR") { textVals.Add((ushort)(0x8100 + Hex.ToByte(strs[1]))); }
                        else if (strs[0] == "INDENT") { textVals.Add((ushort)(0x8000 + Hex.ToByte(strs[1]))); }
                        else if (strs[0] == "MUSIC") { textVals.Add((ushort)(0x9000 + Hex.ToUshort(strs[1]))); }
                        else if (strs[0] == "DELAY") { textVals.Add((ushort)(0xE100 + Hex.ToUshort(strs[1]))); }
                        else if (strs[0] == "MUSIC_STOP") { textVals.Add((ushort)(0xA000 + Hex.ToUshort(strs[1]))); }
                        else
                        {
                            MessageBox.Show("Text could not be parsed.\r\nThe contents of the brackets at character "
                                + Hex.ToString(i) + " are not valid.", "Parsing Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
                            return false;
                        }
                    }
                }
                // new line
                else if (text[i] == '\r')
                {
                    if (text[++i] == '\n') { textVals.Add(0xFE00); }
                    else
                    {
                        MessageBox.Show("Text could not be parsed.\r\nInvalid newline at character "
                            + Hex.ToString(i) + ".", "Parsing Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
                        return false;
                    }
                }
                // escaped character
                else if (text[i] == '\\') { textVals.Add(codes[text[++i].ToString()]); }
                // normal character
                else { textVals.Add(codes[text[i].ToString()]); }
            }

            textVals.Add(0xFF00);
        }
        catch (IndexOutOfRangeException)
        {
            MessageBox.Show("Text could not be parsed.\r\nMake sure brackets are closed.",
                "Parsing Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
            return false;
        }
        catch (KeyNotFoundException)
        {
            MessageBox.Show("Text could not be parsed.\r\nCharacter "
                + Hex.ToString(i) + " was not recognized.", "Parsing Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
            return false;
        }
        catch (FormatException)
        {
            MessageBox.Show("Text could not be parsed.\r\nThe value starting at character "
                + Hex.ToString(i) + " is not valid.", "Parsing Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
            return false;
        }

        return true;
    }

    private void comboBox_text_SelectedIndexChanged(object sender, SelectionChangedEventArgs e)
    {
        if (!ready || comboBox_text.SelectedIndex < 0) { return; }
        int count = textLists[comboBox_text.SelectedIndex].count;

        List<string> numbers = new List<string>();
        for (int i = 0; i < count; i++)
        {
            numbers.Add(Hex.ToString(i));
        }
        comboBox_number.ItemsSource = numbers;

        comboBox_number.SelectedIndex = 0;
    }

    private void comboBox_language_SelectedIndexChanged(object sender, SelectionChangedEventArgs e)
    {
        if (!ready || comboBox_text.SelectedIndex == -1) { return; }
        GetText();
    }

    private void comboBox_number_SelectedIndexChanged(object sender, SelectionChangedEventArgs e)
    {
        if (!ready) { return; }
        GetText();
    }

    private void checkBox_wordWrap_CheckedChanged(object sender, RoutedEventArgs e)
    {
        textBox.TextWrapping = checkBox_wordWrap.IsChecked == true ? Avalonia.Media.TextWrapping.Wrap : Avalonia.Media.TextWrapping.NoWrap;
    }

    private void checkBox_newLine_CheckedChanged(object sender, RoutedEventArgs e)
    {
        if (!ready) { return; }
        if (ParseText()) { DisplayText(); }
    }

    private void button_editPalette_Click(object sender, RoutedEventArgs e)
    {
        FormPaletteNew.OpenPaletteEditor(Version.TextPaletteOffset, 1);
    }

    private void button_editGfx_Click(object sender, RoutedEventArgs e)
    {
        FormGraphicsNew.OpenGraphicsEditor(Version.TextGfxOffset, 32, 32, Version.TextPaletteOffset);
    }

    private void button_update_Click(object sender, RoutedEventArgs e)
    {
        if (ParseText()) { DrawText(); }
    }

    private void UpdatePos()
    {
        label_pos.Text = Hex.ToString(textBox.SelectionStart);
    }

    private void textBox_MouseClick(object sender, PointerReleasedEventArgs e)
    {
        UpdatePos();
    }

    private void textBox_KeyUp(object sender, KeyEventArgs e)
    {
        UpdatePos();
    }

    private void textBox_TextChanged(object sender, TextChangedEventArgs e)
    {
        if (loading || textBox.Text == loadedText) { return; }
        UpdatePos();
        status.ChangeMade();
    }

    private void button_apply_Click(object sender, RoutedEventArgs e)
    {
        if (!ParseText()) { return; }

        // get data
        ByteStream dataToWrite = new ByteStream();

        foreach (ushort val in textVals)
        {
            dataToWrite.Write16(val);
        }

        // get pointer
        int type = comboBox_text.SelectedIndex;
        int language = comboBox_language.SelectedIndex;
        int number = comboBox_number.SelectedIndex;
        int pointer = romStream.ReadPtr(textLists[type].offset + language * 4) + number * 4;

        // write new data
        romStream.Write(dataToWrite, prevLen * 2, pointer, false);

        // set new length
        prevLen = textVals.Count;

        DrawText();
        status.Save();
    }

    private void button_close_Click(object sender, RoutedEventArgs e)
    {
        Close();
    }

    private void SetZoom(int shift, string label)
    {
        zoom = shift;
        label_zoom.Text = label;
        pictureBox_text.Zoom = 1 << zoom;
    }

    private void button_zoom100_Click(object sender, RoutedEventArgs e) => SetZoom(0, "100%");
    private void button_zoom200_Click(object sender, RoutedEventArgs e) => SetZoom(1, "200%");
    private void button_zoom400_Click(object sender, RoutedEventArgs e) => SetZoom(2, "400%");
    private void button_zoom800_Click(object sender, RoutedEventArgs e) => SetZoom(3, "800%");
    private void button_zoom1600_Click(object sender, RoutedEventArgs e) => SetZoom(4, "1600%");
}

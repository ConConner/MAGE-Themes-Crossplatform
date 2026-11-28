using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using mage.Platform;
using mage.UI;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.IO;
using System.Linq;

namespace mage;

/// <summary>Demo editor (port of <c>mage/Editors/FormDemo.cs</c>): edit the recorded button inputs and the initial RAM state of the title screen demos.</summary>
public partial class FormDemo : Window
{
    /// <summary>One row of the input list (WinForms: ListViewItem "Frame" / "Input").</summary>
    public class InputRow : INotifyPropertyChanged
    {
        private string frame = "";
        private string input = "";
        public string Frame { get => frame; set { if (frame != value) { frame = value; Raise(nameof(Frame)); } } }
        public string Input { get => input; set { if (input != value) { input = value; Raise(nameof(Input)); } } }
        public event PropertyChangedEventHandler PropertyChanged;
        private void Raise(string name) => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
    }

    // fields
    private struct RamItem
    {
        public int offset;
        public byte size;
    }

    private Demo currDemo;
    private ByteStream ramData;
    private ushort[] clipboard;
    private bool selecting;

    private ByteStream romStream;
    private Status status;

    private readonly ObservableCollection<InputRow> inputRows = new();

    public FormDemo()
    {
        InitializeComponent();

        if (ROM.Stream == null) return;   // designer / no ROM
        this.romStream = ROM.Stream;

        status = StatusAdapter.Create(statusLabel_changes, button_apply);

        listView_input.ItemsSource = inputRows;
        textBox_input.PropertyChanged += (s, e) => { if (e.Property == TextBox.TextProperty) textBox_input_TextChanged(s, EventArgs.Empty); };
        textBox_ramVal.PropertyChanged += (s, e) => { if (e.Property == TextBox.TextProperty) textBox_ramVal_TextChanged(s, EventArgs.Empty); };
        contextMenuStrip.Opening += contextMenuStrip_Opening;
        // keyboard shortcuts of the context menu (WinForms ShortcutKeys); tunnel so the DataGrid's own Ctrl+C does not swallow them
        listView_input.AddHandler(KeyDownEvent, listView_input_KeyDown, RoutingStrategies.Tunnel);

        // fill in combobox
        int count = Version.NumOfDemos;
        List<string> demos = new List<string>();
        for (int i = 0; i < count; i++)
        {
            demos.Add(Hex.ToString(i));
        }
        comboBox_demo.ItemsSource = demos;

        InitializeRamTree();
        comboBox_demo.SelectedIndex = 0;
    }

    private void comboBox_demo_SelectedIndexChanged(object sender, SelectionChangedEventArgs e)
    {
        if (romStream == null || comboBox_demo.SelectedIndex < 0) { return; }
        byte demoNum = (byte)comboBox_demo.SelectedIndex;
        currDemo = ROM.LoadDemo(demoNum);
        LoadInputs();
        LoadRAM();

        status.LoadNew();
    }

    // inputs
    private void LoadInputs()
    {
        inputRows.Clear();

        foreach (ushort input in currDemo.inputs)
        {
            string inputText = StringFromInput(input);
            AddInputToEnd(inputText);
        }
    }

    private void AddInputToEnd(string inputText)
    {
        string frame = inputRows.Count.ToString();
        inputRows.Add(new InputRow { Frame = frame, Input = inputText });
    }

    private string StringFromInput(ushort input)
    {
        string text = "";
        if ((input & 0x001) != 0) { text += 'A'; }
        if ((input & 0x002) != 0) { text += 'B'; }
        if ((input & 0x004) != 0) { text += 's'; }
        if ((input & 0x008) != 0) { text += 'S'; }
        if ((input & 0x010) != 0) { text += '>'; }
        if ((input & 0x020) != 0) { text += '<'; }
        if ((input & 0x040) != 0) { text += '^'; }
        if ((input & 0x080) != 0) { text += 'v'; }
        if ((input & 0x100) != 0) { text += 'R'; }
        if ((input & 0x200) != 0) { text += 'L'; }
        return text;
    }

    private ushort InputFromString(string text)
    {
        text ??= "";
        ushort input = 0;
        if (text.Contains("A")) { input |= 1; }
        if (text.Contains("B")) { input |= 2; }
        if (text.Contains("s")) { input |= 4; }
        if (text.Contains("S")) { input |= 8; }
        if (text.Contains(">")) { input |= 0x10; }
        if (text.Contains("<")) { input |= 0x20; }
        if (text.Contains("^")) { input |= 0x40; }
        if (text.Contains("v")) { input |= 0x80; }
        if (text.Contains("R")) { input |= 0x100; }
        if (text.Contains("L")) { input |= 0x200; }
        return input;
    }

    /// <summary>Selected rows in list order (WinForms <c>SelectedItems</c> / <c>SelectedIndices</c> are ordered by index).</summary>
    private List<InputRow> SelectedRows()
        => listView_input.SelectedItems.Cast<InputRow>().OrderBy(r => inputRows.IndexOf(r)).ToList();

    private void listView_input_SelectedIndexChanged(object sender, SelectionChangedEventArgs e)
    {
        var selected = SelectedRows();
        if (selected.Count > 0)
        {
            selecting = true;
            textBox_input.Text = selected[0].Input;
            selecting = false;
        }
    }

    private void textBox_input_TextChanged(object sender, EventArgs e)
    {
        if (selecting) { return; }

        ushort input = InputFromString(textBox_input.Text);
        string inputText = StringFromInput(input);
        foreach (InputRow item in SelectedRows())
        {
            item.Input = inputText;
        }

        status.ChangeMade();
    }

    private void RenumberInputs(int index)
    {
        while (index < inputRows.Count)
        {
            inputRows[index].Frame = index.ToString();
            index++;
        }
    }

    private void listView_input_KeyDown(object sender, KeyEventArgs e)
    {
        bool ctrl = HotKeys.IsPrimary(e.KeyModifiers);
        bool none = e.KeyModifiers == KeyModifiers.None;
        if (none && e.Key == Key.Insert) menuItem_insert_Click(sender, e);
        else if (none && e.Key == Key.Delete) menuItem_delete_Click(sender, e);
        else if (ctrl && e.Key == Key.X) menuItem_cut_Click(sender, e);
        else if (ctrl && e.Key == Key.C) menuItem_copy_Click(sender, e);
        else if (ctrl && e.Key == Key.V) menuItem_pasteInsert_Click(sender, e);
        else if (ctrl && e.Key == Key.B) menuItem_pasteWrite_Click(sender, e);
        else return;
        e.Handled = true;
    }

    private void contextMenuStrip_Opening(object sender, CancelEventArgs e)
    {
        if (listView_input.SelectedItems.Count == 0)
        {
            e.Cancel = true;
        }
        else
        {
            bool canPaste = clipboard != null;
            menuItem_pasteInsert.IsEnabled = canPaste;
            menuItem_pasteWrite.IsEnabled = canPaste;
        }
    }

    private void menuItem_insert_Click(object sender, RoutedEventArgs e)
    {
        var selected = SelectedRows();
        if (selected.Count == 0) { return; }

        int index = inputRows.IndexOf(selected[0]);
        for (int i = 0; i < selected.Count; i++)
        {
            inputRows.Insert(index, new InputRow());
        }
        RenumberInputs(index);
        status.ChangeMade();
    }

    private void menuItem_delete_Click(object sender, RoutedEventArgs e)
    {
        var selected = SelectedRows();
        if (selected.Count == 0) { return; }

        int index = inputRows.IndexOf(selected[0]);
        foreach (InputRow item in selected)
        {
            inputRows.Remove(item);
        }
        RenumberInputs(index);
        textBox_input.Text = "";
        status.ChangeMade();
    }

    private void menuItem_cut_Click(object sender, RoutedEventArgs e)
    {
        if (listView_input.SelectedItems.Count == 0) { return; }

        menuItem_copy_Click(sender, e);
        menuItem_delete_Click(sender, e);
    }

    private void menuItem_copy_Click(object sender, RoutedEventArgs e)
    {
        var selected = SelectedRows();
        if (selected.Count == 0) { return; }

        clipboard = new ushort[selected.Count];
        for (int i = 0; i < clipboard.Length; i++)
        {
            ushort input = InputFromString(selected[i].Input);
            clipboard[i] = input;
        }
    }

    private void menuItem_pasteInsert_Click(object sender, RoutedEventArgs e)
    {
        var selected = SelectedRows();
        if (selected.Count == 0) { return; }
        if (clipboard == null) { return; }

        int startIndex = inputRows.IndexOf(selected[0]);
        int index = startIndex;
        foreach (ushort input in clipboard)
        {
            string inputText = StringFromInput(input);
            inputRows.Insert(index, new InputRow { Input = inputText });
            index++;
        }

        RenumberInputs(startIndex);
        status.ChangeMade();
    }

    private void menuItem_pasteWrite_Click(object sender, RoutedEventArgs e)
    {
        var selected = SelectedRows();
        if (selected.Count == 0) { return; }
        if (clipboard == null) { return; }

        int index = inputRows.IndexOf(selected[0]);
        foreach (ushort input in clipboard)
        {
            string inputText = StringFromInput(input);

            if (index >= inputRows.Count)
            {
                AddInputToEnd(inputText);
            }
            else
            {
                inputRows[index].Input = inputText;
            }
            index++;
        }
        status.ChangeMade();
    }

    private void SaveInputs()
    {
        List<ushort> inputs = new List<ushort>();
        ushort input = 0;

        for (int i = 0; i < inputRows.Count; i++)
        {
            string inputText = inputRows[i].Input;
            input = InputFromString(inputText);
            inputs.Add(input);
        }

        // check if last input is start
        if ((input & 8) == 0)
        {
            inputs.Add(8);
        }

        currDemo.inputs = inputs;
    }

    // ram
    private void InitializeRamTree()
    {
        StringReader sr = new StringReader(Version.DemoRam);

        string line;
        List<TreeViewItem> parents = new List<TreeViewItem>();   // parents[d] = last node added at depth d
        List<object> roots = new List<object>();
        while ((line = sr.ReadLine()) != null)
        {
            int tabs = 0;
            while (line[tabs] == '\t')
            {
                tabs++;
            }
            line = line.Remove(0, tabs);

            // get node
            TreeViewItem node;
            string[] items = line.Split(',');
            if (items.Length == 1)
            {
                node = new TreeViewItem { Header = line };
            }
            else if (items.Length == 2)
            {
                node = new TreeViewItem { Header = items[1] };
                string s = items[0];
                int off = Convert.ToInt32(s.Substring(0, s.Length - 2), 16);
                int bit = Convert.ToInt32(s.Substring(s.Length - 1, 1));
                RamItem ri;
                ri.offset = off * 8 + bit;
                ri.size = 1;
                node.Tag = ri;
            }
            else
            {
                RamItem ri;
                ri.offset = Convert.ToInt32(items[0], 16) * 8;
                ri.size = (byte)(Convert.ToByte(items[1]) * 8);
                node = new TreeViewItem { Header = items[2] };
                node.Tag = ri;
            }

            // add to tree
            if (tabs == 0)
            {
                roots.Add(node);
            }
            else
            {
                parents[tabs - 1].Items.Add(node);
            }

            if (parents.Count > tabs) parents.RemoveRange(tabs, parents.Count - tabs);
            parents.Add(node);
        }

        sr.Close();
        treeView_ram.ItemsSource = roots;
    }

    private void LoadRAM()
    {
        ramData = currDemo.ramData;

        // display values
        DisplayRamValues(treeView_ram.Items);

        button_set.IsEnabled = false;
    }

    private void DisplayRamValues(System.Collections.IEnumerable nodes)
    {
        foreach (object o in nodes)
        {
            TreeViewItem node = (TreeViewItem)o;
            if (node.Tag is RamItem)
            {
                RamItem ri = (RamItem)node.Tag;
                int val = GetRamValue(ri);
                SetLabelValue(node, val);
            }
            else
            {
                DisplayRamValues(node.Items);
            }
        }
    }

    private void SetLabelValue(TreeViewItem node, int val)
    {
        string s = (string)node.Header;
        int index = s.IndexOf(" (");
        if (index != -1)
        {
            s = s.Remove(index);
        }
        node.Header = s + " (" + Hex.ToString(val) + ")";
    }

    private void treeView_ram_AfterSelect(object sender, SelectionChangedEventArgs e)
    {
        if (treeView_ram.SelectedItem is not TreeViewItem node) { return; }
        if (node.Tag is RamItem)
        {
            RamItem ri = (RamItem)node.Tag;
            int val = GetRamValue(ri);

            button_set.IsEnabled = true;
            textBox_ramVal.Text = Hex.ToString(val);
        }
        else
        {
            button_set.IsEnabled = false;
        }
    }

    private int GetRamValue(RamItem ri)
    {
        int offset = ri.offset / 8;
        int val = 0;
        switch (ri.size)
        {
            case 1:
                val = ramData.Read8(offset);
                int bitIndex = ri.offset % 8;
                val = (val >> bitIndex) & 1;
                break;
            case 8:
                val = ramData.Read8(offset);
                break;
            case 16:
                val = ramData.Read16(offset);
                break;
        }

        return val;
    }

    private void CheckValidRam()
    {
        TreeViewItem node = treeView_ram.SelectedItem as TreeViewItem;
        if (node == null)
        {
            button_set.IsEnabled = false;
            return;
        }

        try
        {
            RamItem ri = (RamItem)node.Tag;
            switch (ri.size)
            {
                case 1:
                    byte val = Hex.ToByte(textBox_ramVal.Text);
                    if (val > 1)
                    {
                        button_set.IsEnabled = false;
                        return;
                    }
                    break;
                case 8:
                    Hex.ToByte(textBox_ramVal.Text);
                    break;
                case 16:
                    Hex.ToUshort(textBox_ramVal.Text);
                    break;
            }
        }
        catch
        {
            button_set.IsEnabled = false;
            return;
        }

        button_set.IsEnabled = true;
    }

    private void textBox_ramVal_TextChanged(object sender, EventArgs e)
    {
        CheckValidRam();
    }

    private void button_set_Click(object sender, RoutedEventArgs e)
    {
        TreeViewItem node = treeView_ram.SelectedItem as TreeViewItem;
        if (node == null || node.Tag is not RamItem) { return; }
        RamItem ri = (RamItem)node.Tag;
        int val = 0;

        switch (ri.size)
        {
            case 1:
                val = Hex.ToByte(textBox_ramVal.Text);
                byte prev = ramData.Read8(ri.offset / 8);
                int mask = 1 << (ri.offset % 8);
                if (val == 0)
                {
                    prev &= (byte)~mask;
                }
                else if (val == 1)
                {
                    prev |= (byte)mask;
                }
                else
                {
                    // TODO
                    return;
                }
                ramData.Write8(ri.offset / 8, prev);
                break;
            case 8:
                val = Hex.ToByte(textBox_ramVal.Text);
                ramData.Write8(ri.offset / 8, (byte)val);
                break;
            case 16:
                val = Hex.ToUshort(textBox_ramVal.Text);
                ramData.Write16(ri.offset / 8, (ushort)val);
                break;
        }

        SetLabelValue(node, val);
        status.ChangeMade();
    }

    private void SaveRam()
    {
        // create new bytestream so additional changes are separate
        byte[] data = (byte[])ramData.Data.Clone();
        currDemo.ramData = new ByteStream(data);
    }

    private void ApplyChanges()
    {
        SaveInputs();
        SaveRam();
        ROM.SaveDemo(currDemo);

        status.Save();
    }

    private void button_apply_Click(object sender, RoutedEventArgs e)
    {
        ApplyChanges();
    }

    private void button_testDemo_Click(object sender, RoutedEventArgs e)
    {
        if (status.UnsavedChanges)
        {
            ApplyChanges();
        }
        Test.Demo((byte)comboBox_demo.SelectedIndex);
    }

    private void statusStrip_importDemo_Click(object sender, RoutedEventArgs e)
    {
        string fileName = FileDialogs.OpenFile(this, "Import demo", "MAGE demo (*.mgd)|*.mgd");
        if (fileName != null)
        {
            byte[] temp = System.IO.File.ReadAllBytes(fileName);
            ByteStream input = new ByteStream(temp);

            try
            {
                currDemo.Import(input);
            }
            catch (Exception ex)
            {
                MessageBox.Show(ex.Message, "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
                return;
            }

            LoadInputs();
            LoadRAM();

            status.ChangeMade();
            ROM.SaveDemo(currDemo);
            status.Save();
        }
    }

    private void statusStrip_exportDemo_Click(object sender, RoutedEventArgs e)
    {
        string fileName = FileDialogs.SaveFile(this, "Export demo", "MAGE demo (*.mgd)|*.mgd", "demo.mgd");
        if (fileName != null)
        {
            currDemo.Export(fileName);
        }
    }
}

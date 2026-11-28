using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Media;
using mage.Platform;
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.IO;
using System.Runtime.CompilerServices;

namespace mage;

/// <summary>Physics editor (port of <c>mage/Editors/FormPhysics.cs</c>): list of physics constants read from the ROM, edit one value at a time.</summary>
public partial class FormPhysics : Window
{
    /// <summary>One row of the list (WinForms: ListViewItem + sub items). Section header rows have no offset/bytes/value.</summary>
    public class PhysicsItem : INotifyPropertyChanged
    {
        private string value;
        public string Description { get; set; }
        public string Offset { get; set; }
        public string Bytes { get; set; }
        public string Value
        {
            get => value;
            set { if (this.value != value) { this.value = value; PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(Value))); } }
        }
        public bool IsSection { get; set; }
        public event PropertyChangedEventHandler PropertyChanged;
    }

    // fields
    private ByteStream romStream;
    private readonly List<PhysicsItem> items = new();

    public FormPhysics()
    {
        InitializeComponent();

        this.romStream = ROM.Stream;
        Initialize();
    }

    private void Initialize()
    {
        string text;
        if (Version.IsMF) { text = Properties.Resources.MF_U_physics; }
        else { text = Properties.Resources.ZM_U_physics; }
        StringReader sr = new StringReader(text);

        string line;
        while ((line = sr.ReadLine()) != null)
        {
            if (line.StartsWith("["))
            {
                string section = line.Substring(1, line.Length - 2);
                items.Add(new PhysicsItem { Description = section, IsSection = true });
            }
            else
            {
                string[] parts = line.Split(';');
                if (parts.Length < 3) { continue; }

                // get name
                PhysicsItem entry = new PhysicsItem { Description = parts[0] };
                // get offsets
                List<int> offsets = new List<int>();
                foreach (string s in parts[1].Split(','))
                {
                    offsets.Add(Convert.ToInt32(s, 16));
                }
                string off = Hex.ToString(offsets[0]);
                for (int i = 1; i < offsets.Count; i++)
                {
                    // PORT-NOTE: original bug kept - uses offsets[1] for every additional offset (so the 3rd+ offsets are never written)
                    off += ", " + Hex.ToString(offsets[1]);
                }
                entry.Offset = off;
                // get size
                entry.Bytes = parts[2];
                // get value
                if (parts[2] == "1")
                {
                    byte value = romStream.Read8(offsets[0]);
                    entry.Value = Hex.ToString(value);
                }
                else
                {
                    ushort value = romStream.Read16(offsets[0]);
                    entry.Value = Hex.ToString(value);
                }

                items.Add(entry);
            }
        }

        listView_physics.ItemsSource = items;
        sr.Close();
    }

    private void listView_physics_LoadingRow(object sender, DataGridRowEventArgs e)
    {
        if (e.Row.DataContext is PhysicsItem item && item.IsSection) e.Row.FontWeight = FontWeight.Bold;
        else e.Row.FontWeight = FontWeight.Normal;
    }

    private void listView_physics_SelectedIndexChanged(object sender, SelectionChangedEventArgs e)
    {
        if (listView_physics.SelectedItem is not PhysicsItem item) { return; }

        if (item.IsSection)
        {
            button_apply.IsEnabled = false;
            textBox_value.IsEnabled = false;
            textBox_value.Text = "";
        }
        else
        {
            button_apply.IsEnabled = true;
            textBox_value.IsEnabled = true;
            textBox_value.Text = item.Value;
        }
    }

    private void button_apply_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            PhysicsItem item = (PhysicsItem)listView_physics.SelectedItem;
            if (item == null) throw new ArgumentOutOfRangeException("index");

            string[] offsets = item.Offset.Split(',');
            if (item.Bytes == "1")
            {
                byte value = Hex.ToByte(textBox_value.Text);
                foreach (string off in offsets)
                {
                    int offset = Hex.ToInt(off.Trim());
                    romStream.Write8(offset, value);
                }
                item.Value = Hex.ToString(value);
            }
            else
            {
                ushort value = Hex.ToUshort(textBox_value.Text);
                foreach (string off in offsets)
                {
                    int offset = Hex.ToInt(off);
                    romStream.Write16(offset, value);
                }
                item.Value = Hex.ToString(value);
            }
        }
        catch (Exception ex)
        {
            MessageBox.Show("The value entered was not valid.\n\n" + ex.Message,
                "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }

    private void button_close_Click(object sender, RoutedEventArgs e)
    {
        Close();
    }
}

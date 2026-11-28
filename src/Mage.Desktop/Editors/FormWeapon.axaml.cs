using Avalonia.Controls;
using Avalonia.Interactivity;
using mage.Editors.NewEditors;
using mage.Platform;
using mage.UI;
using System;
using System.Text.RegularExpressions;

namespace mage
{
    public partial class FormWeapon : Window
    {
        // fields
        private class WeaponInfo
        {
            public int graphics;
            public int palette;
            public int width;
            public int height;
            public int value;
            public TreeViewItem parent;   // Avalonia: TreeViewItem has no reliable Parent node (WinForms TreeNode.Parent)
        }

        private int gfxOffset;
        private int palOffset;
        private int width;
        private int height;
        private int value;

        private FormMain main;
        private ByteStream romStream;
        private Status status;
        private bool loading;

        // constuctor
        // parameterless constructor: needed by the Avalonia runtime XAML loader / previewer
        public FormWeapon()
        {
            InitializeComponent();
        }

        public FormWeapon(FormMain main) : this()
        {
            Icon = Icons.AppIcon;

            this.main = main;
            this.romStream = ROM.Stream;

            status = StatusAdapter.Create(statusLabel_changes, button_apply);
            statusLabel_changes.Text = "";

            treeView.SelectionChanged += treeView_AfterSelect;
            // TextChanged is raised asynchronously in Avalonia (after 'loading' was reset) -> observe the property change instead
            textBox_value.PropertyChanged += (s, e) => { if (e.Property == TextBox.TextProperty) textBox_value_TextChanged(s, null); };

            InitializeTree();
        }

        private void InitializeTree()
        {
            // PORT-NOTE: the embedded resource has LF line endings on Linux checkouts, the original split on "\r\n" only
            string[] lines = Version.WeaponData.Split(new string[] { "\r\n", "\n", "\r" }, StringSplitOptions.RemoveEmptyEntries);
            int level = 0;
            TreeViewItem currNode = new TreeViewItem();
            var roots = new System.Collections.Generic.List<TreeViewItem>();

            foreach (string line in lines)
            {
                if (line.Contains("["))
                {
                    if (level == 0)
                    {
                        currNode = new TreeViewItem();
                        currNode.Tag = new WeaponInfo();
                        roots.Add(currNode);
                    }
                    else
                    {
                        TreeViewItem t = new TreeViewItem();
                        t.Tag = new WeaponInfo { parent = currNode };
                        currNode.Items.Add(t);
                        currNode = t;
                    }
                    level++;
                }
                else if (line.Contains("]"))
                {
                    currNode = ((WeaponInfo)currNode.Tag).parent;
                    level--;
                }
                else
                {
                    MatchCollection mc = Regex.Matches(line, @"[^\t=]+");
                    string label = mc[0].Value;
                    string val = mc[1].Value;
                    WeaponInfo info = (WeaponInfo)currNode.Tag;

                    switch (label)
                    {
                        case "Name":
                            currNode.Header = val;
                            break;
                        case "Graphics":
                            info.graphics = Convert.ToInt32(val, 16);
                            break;
                        case "Palette":
                            info.palette = Convert.ToInt32(val, 16);
                            break;
                        case "Width":
                            info.width = Convert.ToInt32(val, 16);
                            break;
                        case "Height":
                            info.height = Convert.ToInt32(val, 16);
                            break;
                        case "Value":
                            info.value = Convert.ToInt32(val, 16);
                            break;
                    }
                }
            }

            foreach (TreeViewItem root in roots)
            {
                treeView.Items.Add(root);
            }
        }

        private void treeView_AfterSelect(object sender, SelectionChangedEventArgs e)
        {
            gfxOffset = 0;
            palOffset = 0;
            width = 0;
            height = 0;
            value = 0;

            TreeViewItem node = treeView.SelectedItem as TreeViewItem;
            if (node == null) { return; }
            while (node != null)
            {
                WeaponInfo info = (WeaponInfo)node.Tag;

                if (gfxOffset == 0) { gfxOffset = info.graphics; }
                if (palOffset == 0) { palOffset = info.palette; }
                if (width == 0) { width = info.width; }
                if (height == 0) { height = info.height; }
                if (value == 0) { value = info.value; }

                node = info.parent;
            }

            loading = true;
            if (value != 0)
            {
                textBox_valOffset.Text = Hex.ToString(value);
                textBox_value.Text = Hex.ToString(romStream.Read8(value));
                textBox_value.IsEnabled = true;
            }
            else
            {
                textBox_valOffset.Text = "–";
                textBox_value.Text = "";
                textBox_value.IsEnabled = button_apply.IsEnabled = false;
            }
            loading = false;

            if (gfxOffset != 0)
            {
                textBox_gfx.Text = Hex.ToString(gfxOffset);
                button_gfx.IsEnabled = true;
            }
            else
            {
                textBox_gfx.Text = "–";
                button_gfx.IsEnabled = false;
            }

            if (palOffset != 0)
            {
                textBox_palette.Text = Hex.ToString(palOffset);
                button_palette.IsEnabled = true;
            }
            else
            {
                textBox_palette.Text = "–";
                button_palette.IsEnabled = false;
            }

            status.LoadNew();
        }

        private void button_gfx_Click(object sender, RoutedEventArgs e)
        {
            FormGraphicsNew.OpenGraphicsEditor(gfxOffset, width, height, palOffset);
        }

        private void button_palette_Click(object sender, RoutedEventArgs e)
        {
            FormPaletteNew.OpenPaletteEditor(palOffset, 1);
        }

        private void textBox_value_TextChanged(object sender, EventArgs e)
        {
            if (loading) { return; }
            status.ChangeMade();
        }

        private void button_apply_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                byte val = Hex.ToByte(textBox_value.Text);
                romStream.Write8(value, val);
                status.Save();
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
}

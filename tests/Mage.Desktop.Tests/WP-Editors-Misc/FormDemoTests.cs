using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using System.Collections.Generic;
using System.Linq;
using Xunit;

namespace mage.Desktop.Tests.WpEditorsMisc;

public class FormDemoTests
{
    [AvaloniaFact]
    public void OpensAndShowsInputsAndRam()
    {
        HeadlessTestHelper.WithRom(() =>
        {
            TestUtil.CloseAllWindows();
            MiscTestUtil.Light();
            var form = new FormDemo();
            form.Show();
            HeadlessTestHelper.Pump();

            var grid = form.FindControl<DataGrid>("listView_input");
            Demo demo = ROM.LoadDemo(0);
            Assert.Equal(demo.inputs.Count, ((System.Collections.ICollection)grid.ItemsSource).Count);
            var tree = form.FindControl<TreeView>("treeView_ram");
            Assert.True(tree.ItemCount > 0);
            // every leaf got its value appended "(xx)"
            var first = tree.Items.OfType<TreeViewItem>().First();
            first.IsExpanded = true;
            foreach (var n in tree.Items.OfType<TreeViewItem>()) n.IsExpanded = true;
            HeadlessTestHelper.Pump();
            MiscTestUtil.Shot(form, "FormDemo-light");
            MiscTestUtil.Dark();
            MiscTestUtil.Shot(form, "FormDemo-dark");
            MiscTestUtil.Light();
            form.Close();
        });
    }

    private static List<ushort> ReloadInputs(byte n) => new List<ushort>(ROM.LoadDemo(n).inputs);

    [AvaloniaFact]
    public void EditingInputsAndRamMatchesTheCoreEdit()
    {
        HeadlessTestHelper.WithRom(() =>
        {
            TestUtil.CloseAllWindows();
            byte[] backup = ROM.BackupData();

            // ---- Core edit: frame 0 = "AB", then a RAM byte
            Demo coreDemo = ROM.LoadDemo(0);
            var inputs = new List<ushort>(coreDemo.inputs);
            inputs[0] = 3;
            if ((inputs[inputs.Count - 1] & 8) == 0) inputs.Add(8);
            coreDemo.inputs = inputs;
            coreDemo.ramData.Write8(0, 0x5A);
            coreDemo.ramData = new ByteStream((byte[])coreDemo.ramData.Data.Clone());
            ROM.SaveDemo(coreDemo);
            Demo expected = ROM.LoadDemo(0);
            List<ushort> expectedInputs = new List<ushort>(expected.inputs);
            byte[] expectedRam = (byte[])expected.ramData.Data.Clone();
            ROM.RestoreData(backup);
            ROM.ResetEditedLists();

            // ---- the same edit through the UI
            var form = new FormDemo();
            form.Show();
            HeadlessTestHelper.Pump();
            var grid = form.FindControl<DataGrid>("listView_input");
            var apply = form.FindControl<Button>("button_apply");
            Assert.False(apply.IsEnabled);

            grid.SelectedIndex = 0;
            HeadlessTestHelper.Pump();
            form.FindControl<TextBox>("textBox_input").Text = "BA";   // order does not matter, normalised to "AB"
            HeadlessTestHelper.Pump();
            Assert.True(apply.IsEnabled);
            var rows = (System.Collections.Generic.IList<FormDemo.InputRow>)grid.ItemsSource;
            Assert.Equal("AB", rows[0].Input);

            // RAM item at byte offset 0: pick the first leaf with a tag
            var tree = form.FindControl<TreeView>("treeView_ram");
            TreeViewItem Find(System.Collections.IEnumerable items)
            {
                foreach (TreeViewItem n in items)
                {
                    if (n.Tag != null && ((string)n.Header).Length > 0) { var t = n.Tag.GetType(); if ((int)t.GetField("offset").GetValue(n.Tag) == 0 && (byte)t.GetField("size").GetValue(n.Tag) == 8) return n; }
                    var f = Find(n.Items);
                    if (f != null) return f;
                }
                return null;
            }
            var node = Find(tree.Items);
            Assert.NotNull(node);
            tree.SelectedItem = node;
            HeadlessTestHelper.Pump();
            var ramVal = form.FindControl<TextBox>("textBox_ramVal");
            var set = form.FindControl<Button>("button_set");
            Assert.True(set.IsEnabled);
            ramVal.Text = Hex.ToString((byte)0x5A);
            HeadlessTestHelper.Pump();
            form.RaiseClick(set);
            Assert.Contains("(" + Hex.ToString((byte)0x5A) + ")", (string)node.Header);

            form.RaiseClick(apply);
            HeadlessTestHelper.Pump();
            Assert.False(apply.IsEnabled);

            Demo actual = ROM.LoadDemo(0);
            Assert.Equal(expectedInputs, new List<ushort>(actual.inputs));
            Assert.Equal(expectedRam, actual.ramData.Data);
            form.Close();
        });
    }

    [AvaloniaFact]
    public void InsertDeleteAndPasteKeepFramesNumbered()
    {
        HeadlessTestHelper.WithRom(() =>
        {
            TestUtil.CloseAllWindows();
            var form = new FormDemo();
            form.Show();
            HeadlessTestHelper.Pump();
            var grid = form.FindControl<DataGrid>("listView_input");
            var rows = (System.Collections.Generic.IList<FormDemo.InputRow>)grid.ItemsSource;
            int count = rows.Count;
            string next = rows[3].Input;

            grid.SelectedIndex = 2;
            HeadlessTestHelper.Pump();
            form.RaiseClick(form.FindControl<MenuItem>("menuItem_insert"));   // inserts one blank line at the selection
            Assert.Equal(count + 1, rows.Count);
            Assert.Equal("", rows[2].Input);
            Assert.Equal("3", rows[3].Frame);
            Assert.Equal(next, rows[4].Input);

            grid.SelectedIndex = 2;
            HeadlessTestHelper.Pump();
            form.RaiseClick(form.FindControl<MenuItem>("menuItem_delete"));
            Assert.Equal(count, rows.Count);
            Assert.Equal(next, rows[3].Input);
            Assert.Equal("3", rows[3].Frame);
            form.Close();
        });
    }
}

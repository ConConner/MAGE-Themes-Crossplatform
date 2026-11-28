using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using mage.Data;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Xunit;

namespace mage.Desktop.Tests.WpEditorsMisc;

public class FormCreditsTests
{
    [AvaloniaFact]
    public void OpensWithAllLinesAndRenders()
    {
        HeadlessTestHelper.WithRom(() =>
        {
            TestUtil.CloseAllWindows();
            MiscTestUtil.Light();
            var form = new FormCredits();
            form.Show();
            HeadlessTestHelper.Pump();
            var grid = form.FindControl<DataGrid>("dataGrid_credits");
            var expected = new Credits(ROM.Stream, Version.CreditsOffset);
            var rows = (IList<CreditsEntry>)grid.ItemsSource;
            Assert.Equal(expected.Entries.Count, rows.Count);
            Assert.Equal(expected.Entries.Select(e => e.Text), rows.Select(e => e.Text));
            Assert.False(form.FindControl<Button>("button_apply").IsEnabled);
            MiscTestUtil.Shot(form, "FormCredits-light");
            MiscTestUtil.Dark();
            MiscTestUtil.Shot(form, "FormCredits-dark");
            MiscTestUtil.Light();
            form.Close();
        });
    }

    [AvaloniaFact]
    public void AddingAndEditingALineWritesTheSameDataAsTheCoreEdit()
    {
        HeadlessTestHelper.WithRom(() =>
        {
            TestUtil.CloseAllWindows();
            byte[] backup = ROM.BackupData();

            // ---- Core: change the text of line 1 and the type of line 2
            var core = new Credits(ROM.Stream, Version.CreditsOffset);
            core.Entries[1].Text = "MAGE TEST LINE";
            core.Entries[2].Type = CreditsEntryType.TextRed;
            core.Write(ROM.Stream);
            var expected = new Credits(ROM.Stream, Version.CreditsOffset).Entries.Select(e => (e.Type, e.Text)).ToList();
            ROM.RestoreData(backup);
            ROM.ResetEditedLists();

            // ---- UI
            var form = new FormCredits();
            form.Show();
            HeadlessTestHelper.Pump();
            var grid = form.FindControl<DataGrid>("dataGrid_credits");
            var rows = (IList<CreditsEntry>)grid.ItemsSource;
            var apply = form.FindControl<Button>("button_apply");
            Assert.False(apply.IsEnabled);

            // (what the cell editors commit)
            rows[1].Text = "MAGE TEST LINE";
            rows[2].Type = CreditsEntryType.TextRed;
            // adding and deleting a line marks the changes, deleting it again leaves the data unchanged
            form.RaiseClick(form.FindControl<Button>("button_addLine"));
            Assert.True(apply.IsEnabled);
            Assert.Equal(expected.Count + 1, rows.Count);
            grid.SelectedItem = rows[rows.Count - 1];
            form.RaiseClick(form.FindControl<Button>("button_deleteLine"));
            Assert.Equal(expected.Count, rows.Count);

            form.RaiseClick(apply);
            HeadlessTestHelper.Pump();
            Assert.False(apply.IsEnabled);
            var actual = new Credits(ROM.Stream, Version.CreditsOffset).Entries.Select(e => (e.Type, e.Text)).ToList();
            Assert.Equal(expected, actual);
            form.Close();
        });
    }

    [AvaloniaFact]
    public void ImportFileFormatIsParsedLikeTheOriginal()
    {
        HeadlessTestHelper.WithRom(() =>
        {
            TestUtil.CloseAllWindows();
            var form = new FormCredits();
            string file = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "mage-credits-" + System.Guid.NewGuid().ToString("N") + ".txt");
            System.IO.File.WriteAllText(file, "00 HELLO WORLD\n05 \n06");
            try
            {
                var parse = typeof(FormCredits).GetMethod("ParseTextFile", BindingFlags.NonPublic | BindingFlags.Instance);
                var entries = (List<CreditsEntry>)parse.Invoke(form, new object[] { file });
                Assert.Equal(3, entries.Count);
                Assert.Equal(CreditsEntryType.TextBlue, entries[0].Type);
                Assert.Equal("HELLO WORLD", entries[0].Text);
                Assert.Equal(CreditsEntryType.LineBreak, entries[1].Type);
                Assert.Equal(CreditsEntryType.Stop, entries[2].Type);
            }
            finally { System.IO.File.Delete(file); }
            form.Close();
        });
    }
}

public class FormPhysicsTests
{
    [AvaloniaFact]
    public void ListsThePhysicsValuesAndRenders()
    {
        HeadlessTestHelper.WithRom(() =>
        {
            TestUtil.CloseAllWindows();
            MiscTestUtil.Light();
            var form = new FormPhysics();
            form.Show();
            HeadlessTestHelper.Pump();
            var grid = form.FindControl<DataGrid>("listView_physics");
            var items = (IList<FormPhysics.PhysicsItem>)grid.ItemsSource;
            Assert.True(items.Count > 10);
            Assert.Contains(items, i => i.IsSection);
            var leaf = items.First(i => !i.IsSection);
            int offset = Hex.ToInt(leaf.Offset.Split(',')[0].Trim());
            string value = leaf.Bytes == "1" ? Hex.ToString(ROM.Stream.Read8(offset)) : Hex.ToString(ROM.Stream.Read16(offset));
            Assert.Equal(value, leaf.Value);
            MiscTestUtil.Shot(form, "FormPhysics-light");
            MiscTestUtil.Dark();
            MiscTestUtil.Shot(form, "FormPhysics-dark");
            MiscTestUtil.Light();
            form.Close();
        });
    }

    [AvaloniaFact]
    public void ApplyingAValueWritesIt()
    {
        HeadlessTestHelper.WithRom(() =>
        {
            TestUtil.CloseAllWindows();
            var form = new FormPhysics();
            form.Show();
            HeadlessTestHelper.Pump();
            var grid = form.FindControl<DataGrid>("listView_physics");
            var items = (IList<FormPhysics.PhysicsItem>)grid.ItemsSource;
            var apply = form.FindControl<Button>("button_apply");
            var box = form.FindControl<TextBox>("textBox_value");
            Assert.False(apply.IsEnabled);

            // a section header can not be edited
            grid.SelectedItem = items.First(i => i.IsSection);
            HeadlessTestHelper.Pump();
            Assert.False(apply.IsEnabled);

            var one = items.First(i => !i.IsSection && i.Bytes == "1");
            var two = items.First(i => !i.IsSection && i.Bytes != "1");
            foreach (var (item, text) in new[] { (one, "7"), (two, "123") })
            {
                grid.SelectedItem = item;
                HeadlessTestHelper.Pump();
                Assert.True(apply.IsEnabled);
                Assert.Equal(item.Value, box.Text);
                box.Text = text;
                form.RaiseClick(apply);
                HeadlessTestHelper.Pump();

                foreach (string off in item.Offset.Split(','))
                {
                    int offset = Hex.ToInt(off.Trim());
                    if (item.Bytes == "1") Assert.Equal(Hex.ToByte(text), ROM.Stream.Read8(offset));
                    else Assert.Equal(Hex.ToUshort(text), ROM.Stream.Read16(offset));
                }
                Assert.Equal(text.ToUpperInvariant(), item.Value.ToUpperInvariant());
            }

            // invalid text: message box, ROM untouched
            int off0 = Hex.ToInt(one.Offset.Split(',')[0].Trim());
            byte before = ROM.Stream.Read8(off0);
            grid.SelectedItem = one;
            HeadlessTestHelper.Pump();
            box.Text = "xyz";
            TestUtil.WhenShown<mage.UI.MessageBoxWindow>(w => w.Close());
            form.RaiseClick(apply);
            Assert.Equal(before, ROM.Stream.Read8(off0));
            form.Close();
        });
    }
}

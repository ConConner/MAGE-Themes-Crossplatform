using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using System.Collections.Generic;
using System.Linq;
using Xunit;

namespace mage.Desktop.Tests.WpEditorsMisc;

public class FormConnectionTests
{
    private static List<(byte a, byte b, byte c)> ReadTriples(int offset)
    {
        var l = new List<(byte, byte, byte)>();
        for (int i = 0; i < 0x100; i++)
        {
            byte a = ROM.Stream.Read8(offset);
            if (a == 0xFF) break;
            l.Add((a, ROM.Stream.Read8(offset + 1), ROM.Stream.Read8(offset + 2)));
            offset += 3;
        }
        return l;
    }

    [AvaloniaFact]
    public void AllTabsOpenAndRender()
    {
        HeadlessTestHelper.WithRom(() =>
        {
            TestUtil.CloseAllWindows();
            MiscTestUtil.Light();
            string[] names = { "area", "event", "locations", "hatchlock" };
            for (int tab = 0; tab < 4; tab++)
            {
                var form = new FormConnection(new FormMain(), tab);
                form.Show();
                HeadlessTestHelper.Pump();
                var grids = new[] { "listView_areaConnections", "listView_doorEvents", "listView_locNames", "listView_lockHatches" };
                var grid = form.FindControl<DataGrid>(grids[tab]);
                Assert.True(((System.Collections.ICollection)grid.ItemsSource).Count > 0, "tab " + tab + " has rows");
                Assert.Equal(tab, form.FindControl<TabControl>("tabControl").SelectedIndex);
                MiscTestUtil.Shot(form, "FormConnection-" + names[tab] + "-light");
                if (tab == 0) { MiscTestUtil.Dark(); MiscTestUtil.Shot(form, "FormConnection-area-dark"); MiscTestUtil.Light(); }
                form.Close();
            }
        });
    }

    [AvaloniaFact]
    public void AreaConnectionAddRemoveApplyWritesTheTable()
    {
        HeadlessTestHelper.WithRom(() =>
        {
            TestUtil.CloseAllWindows();
            int offset = Version.AreaConnectionsOffset;
            var original = ReadTriples(offset);
            Assert.True(original.Count > 2);

            var form = new FormConnection(new FormMain(), 0);
            form.Show();
            HeadlessTestHelper.Pump();
            var grid = form.FindControl<DataGrid>("listView_areaConnections");
            var apply = form.FindControl<Button>("button_areaApply");
            Assert.False(apply.IsEnabled);

            // remove the first connection
            grid.SelectedIndex = 0;
            HeadlessTestHelper.Pump();
            var remove = form.FindControl<Button>("button_areaRemove");
            Assert.True(remove.IsEnabled);
            form.RaiseClick(remove);
            Assert.True(apply.IsEnabled);

            // add it again (it ends up last)
            var e0 = original[0];
            form.FindControl<ComboBox>("comboBox_areaSrcArea").SelectedIndex = e0.a;
            form.FindControl<TextBox>("textBox_areaSrcDoor").Text = Hex.ToString(e0.b);
            form.FindControl<ComboBox>("comboBox_areaDstArea").SelectedIndex = e0.c;
            HeadlessTestHelper.Pump();
            var add = form.FindControl<Button>("button_areaAdd");
            Assert.True(add.IsEnabled);
            Assert.NotEqual("–", form.FindControl<TextBlock>("label_areaSrcRoom").Text);
            form.RaiseClick(add);

            form.RaiseClick(apply);
            HeadlessTestHelper.Pump();
            Assert.False(apply.IsEnabled);

            var expected = original.Skip(1).Append(e0).ToList();
            Assert.Equal(expected, ReadTriples(Version.AreaConnectionsOffset));
            form.Close();
        });
    }

    [AvaloniaFact]
    public void DoorEventRemoveApplyUpdatesCountAndTable()
    {
        HeadlessTestHelper.WithRom(() =>
        {
            TestUtil.CloseAllWindows();
            var form = new FormConnection(new FormMain(), 1);
            form.Show();
            HeadlessTestHelper.Pump();   // (opening applies the door event code patch)
            int offset = Version.DoorEventsOffset;
            int count = Version.NumOfDoorEvents;
            var original = new List<byte[]>();
            for (int i = 0; i < count; i++) original.Add(MiscTestUtil.RomBytes(offset + i * 4, 4));

            var grid = form.FindControl<DataGrid>("listView_doorEvents");
            Assert.Equal(count, ((System.Collections.ICollection)grid.ItemsSource).Count);
            grid.SelectedIndex = 0;
            HeadlessTestHelper.Pump();
            form.RaiseClick(form.FindControl<Button>("button_eventRemove"));
            form.RaiseClick(form.FindControl<Button>("button_eventApply"));
            HeadlessTestHelper.Pump();

            Assert.Equal(count - 1, Version.NumOfDoorEvents);
            int off2 = Version.DoorEventsOffset;
            for (int i = 0; i < count - 1; i++)
                Assert.Equal(original[i + 1], MiscTestUtil.RomBytes(off2 + i * 4, 4));
            form.Close();
        });
    }

    [AvaloniaFact]
    public void LocationNamesShowTextAndRemoveApplyWorks()
    {
        HeadlessTestHelper.WithRom(() =>
        {
            TestUtil.CloseAllWindows();
            var form = new FormConnection(new FormMain(), 2);
            form.Show();
            HeadlessTestHelper.Pump();
            var rows = (IList<FormConnection.ConnRow>)form.FindControl<DataGrid>("listView_locNames").ItemsSource;
            Assert.False(string.IsNullOrWhiteSpace(rows[0].C2));   // name text of the first entry in the selected language

            var original = ReadTriples(Version.LocationNamesOffset);
            form.FindControl<DataGrid>("listView_locNames").SelectedIndex = rows.Count - 1;
            HeadlessTestHelper.Pump();
            form.RaiseClick(form.FindControl<Button>("button_locRemove"));
            form.RaiseClick(form.FindControl<Button>("button_locApply"));
            HeadlessTestHelper.Pump();
            Assert.Equal(original.Take(original.Count - 1).ToList(), ReadTriples(Version.LocationNamesOffset));
            form.Close();
        });
    }

    [AvaloniaFact]
    public void HatchLockEventAddInsertsSortedAndApplies()
    {
        HeadlessTestHelper.WithRom(() =>
        {
            TestUtil.CloseAllWindows();
            var form = new FormConnection(new FormMain(), 3);
            form.Show();
            HeadlessTestHelper.Pump();
            var rows = (IList<FormConnection.ConnRow>)form.FindControl<DataGrid>("listView_lockHatches").ItemsSource;
            int before = rows.Count;

            form.FindControl<ComboBox>("comboBox_lockArea").SelectedIndex = 0;
            form.FindControl<TextBox>("textBox_lockRoom").Text = "0";
            form.FindControl<TextBox>("textBox_lockEvent").Text = "5";
            form.FindControl<RadioButton>("radioButton_lockAfter").IsChecked = true;
            var hatches = form.FindControl<ListBox>("listBox_lockHatches");
            hatches.Selection.Select(1);
            hatches.Selection.Select(3);
            HeadlessTestHelper.Pump();
            var add = form.FindControl<Button>("button_lockAdd");
            Assert.True(add.IsEnabled);
            form.RaiseClick(add);
            Assert.Equal(before + 1, rows.Count);
            Assert.Equal("1, 3", rows.Single(r => r.C1 == "5" && r.C2 == "After").C3);

            form.RaiseClick(form.FindControl<Button>("button_lockApply"));
            HeadlessTestHelper.Pump();
            form.Close();

            // reopening reads the ROM again: the new event is there
            var form2 = new FormConnection(new FormMain(), 3);
            form2.Show();
            HeadlessTestHelper.Pump();
            var rows2 = (IList<FormConnection.ConnRow>)form2.FindControl<DataGrid>("listView_lockHatches").ItemsSource;
            Assert.Equal(before + 1, rows2.Count);
            Assert.Equal("1, 3", rows2.Single(r => r.C1 == "5" && r.C2 == "After").C3);
            form2.Close();
        });
    }
}

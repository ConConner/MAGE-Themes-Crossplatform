using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using System.Linq;
using Xunit;
using Asset = mage.RomClearer.Asset;

namespace mage.Desktop.Tests.WpTools;

public class PatchesClearRomTests
{
    [AvaloniaFact]
    public void PatchesListsAllPatchesAndApplyChangesTheRomLikeCore()
    {
        HeadlessTestHelper.WithRom(() =>
        {
            TestUtil.CloseAllWindows();
            ToolsTestUtil.Light();
            byte[] original = ToolsTestUtil.Snapshot();

            var form = new FormPatches();
            form.Show();
            HeadlessTestHelper.Pump();
            ToolsTestUtil.Shot(form, "FormPatches-light");
            ToolsTestUtil.Dark();
            ToolsTestUtil.Shot(form, "FormPatches-dark");
            ToolsTestUtil.Light();

            string[] lines = Version.PatchList;
            var grid = form.FindControl<DataGrid>("listView_patches");
            var rows = ((System.Collections.IEnumerable)grid.ItemsSource).Cast<FormPatches.PatchRow>().ToList();
            Assert.Equal(lines.Length, rows.Count);
            Assert.True(rows.Count > 3);
            Assert.All(rows, r => Assert.Contains(r.Applied, new[] { "Yes", "No" }));
            Assert.Equal(lines[0].Split(',')[1], rows[0].Description);
            Assert.Equal(lines[0].Split(',')[2], rows[0].Author);

            var apply = form.FindControl<Button>("button_apply");
            Assert.False(apply.IsEnabled);

            int index = rows.FindIndex(r => r.Applied == "No");
            Assert.True(index >= 0);
            grid.SelectedIndex = index;
            HeadlessTestHelper.Pump();
            Assert.True(apply.IsEnabled);
            form.RaiseClick(apply);
            HeadlessTestHelper.Pump();
            Assert.Equal("Yes", rows[index].Applied);
            Assert.False(apply.IsEnabled);

            byte[] viaUi = ToolsTestUtil.Snapshot();
            Assert.True(ToolsTestUtil.CountDifferences(original, viaUi) > 0, "the patch changed the ROM");
            form.Close();

            // the same patch through Core
            ToolsTestUtil.ReloadRom();
            Assert.Equal(original, ToolsTestUtil.Snapshot());
            string name = lines[index].Split(',')[0];
            new Patch((byte[])Properties.Resources.ResourceManager.GetObject(name)).Apply();
            Assert.Equal(ToolsTestUtil.Snapshot(), viaUi);
        });
    }

    [AvaloniaFact]
    public void ClearRomDialogHandlesDependenciesAndTheSelectionClearsATempRomLikeCore()
    {
        HeadlessTestHelper.WithRom(() =>
        {
            TestUtil.CloseAllWindows();
            ToolsTestUtil.Light();
            byte[] original = ToolsTestUtil.Snapshot();

            var dlg = new FormClearRom();
            dlg.Show();
            HeadlessTestHelper.Pump();
            ToolsTestUtil.Shot(dlg, "FormClearRom-light");
            ToolsTestUtil.Dark();
            ToolsTestUtil.Shot(dlg, "FormClearRom-dark");
            ToolsTestUtil.Light();

            Assert.Equal(Asset.All, dlg.Selection);
            Assert.True(dlg.CreateBackup);
            var clear = dlg.FindControl<Button>("button_clear");
            Assert.True(clear.IsEnabled);

            // none -> nothing to clear
            dlg.RaiseClick(dlg.FindControl<Button>("button_none"));
            Assert.Equal(Asset.None, dlg.Selection);
            Assert.False(clear.IsEnabled);
            Assert.False(dlg.FindControl<CheckBox>("checkBox_rooms").IsChecked == true);

            // tick "Rooms": its dependencies are checked and locked
            dlg.FindControl<CheckBox>("checkBox_rooms").IsChecked = true;
            Assert.True(clear.IsEnabled);
            Assert.True(dlg.FindControl<CheckBox>("checkBox_doors").IsChecked);
            Assert.False(dlg.FindControl<CheckBox>("checkBox_doors").IsEnabled);
            Assert.Equal(Asset.Rooms, dlg.Selection);
            Assert.Contains("rooms by their number", dlg.FindControl<TextBlock>("label_notes").Text);

            // and "Minimaps" on top
            dlg.FindControl<CheckBox>("checkBox_minimaps").IsChecked = true;
            Assert.Equal(Asset.Rooms | Asset.Minimaps, dlg.Selection);
            dlg.FindControl<CheckBox>("checkBox_backup").IsChecked = false;
            Assert.False(dlg.CreateBackup);
            Asset selection = dlg.Selection;
            dlg.RaiseClick(clear);
            HeadlessTestHelper.Pump();
            Assert.Equal(mage.Platform.DialogResult.OK, dlg.DialogResult);

            // clear the (temp copy of the) ROM with the selection and compare with the same Core call
            var res = RomClearer.Clear(selection);
            Assert.True(res.FreedBytes > 0);
            byte[] viaDialog = ToolsTestUtil.Snapshot();
            Assert.True(ToolsTestUtil.CountDifferences(original, viaDialog) > 0);

            ToolsTestUtil.ReloadRom();
            RomClearer.Clear(RomClearer.WithDependencies(Asset.Rooms | Asset.Minimaps));
            Assert.Equal(ToolsTestUtil.Snapshot(), viaDialog);
        });
    }
}

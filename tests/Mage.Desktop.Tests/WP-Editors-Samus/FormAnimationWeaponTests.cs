using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Headless.XUnit;
using mage.Controls;
using System.Collections.Generic;
using System.Linq;
using Xunit;

namespace mage.Desktop.Tests.WpEditorsSamus;

public class FormAnimationTests
{
    private static FormAnimation Open(int window = 0, int number = 0)
    {
        TestUtil.CloseAllWindows();
        SamusTestUtil.Light();
        var form = new FormAnimation(new FormMain(), window, number);
        form.Show();
        HeadlessTestHelper.Pump();
        return form;
    }

    [AvaloniaFact]
    public void OpensEveryTabAndRendersTheGraphics()
    {
        if (HeadlessTestHelper.RomPath == null) return;   // no test ROM: nothing to check
        Assert.True(HeadlessTestHelper.WithRom(() =>
        {
            var form = Open();
            var tabs = form.FindControl<TabControl>("tabControl");
            Assert.True(form.FindControl<ComboBox>("comboBox_tilesetNum").ItemCount > 0);
            Assert.Equal(16, form.FindControl<ComboBox>("comboBox_tilesetSlot").ItemCount);
            var tileset = form.FindControl<PixelCanvas>("pictureBox_tileset");
            Assert.NotNull(tileset.Image);
            Assert.Equal(256, tileset.Image.Width);
            SamusTestUtil.Shot(form, "FormAnimation-tileset-light");

            // graphics tab with an animated graphic
            tabs.SelectedIndex = 1;
            var gfxNum = form.FindControl<ComboBox>("comboBox_gfxNum");
            gfxNum.SelectedIndex = Enumerable.Range(0, gfxNum.ItemCount).First(i => { var g = new AnimGFX(ROM.Stream, (byte)i); return g.type != 0 && g.numStates > 1; });
            HeadlessTestHelper.Pump();
            Assert.NotNull(form.FindControl<PixelCanvas>("gfxView_gfx").Image);
            SamusTestUtil.Shot(form, "FormAnimation-graphics-light");

            tabs.SelectedIndex = 2;
            var palNum = form.FindControl<ComboBox>("comboBox_palNum");
            palNum.SelectedIndex = Enumerable.Range(0, palNum.ItemCount).First(i => { var p = new AnimPalette(ROM.Stream, (byte)i); return p.type != 0 && p.rows > 1; });
            HeadlessTestHelper.Pump();
            Assert.NotNull(form.FindControl<PixelCanvas>("pictureBox_pal").Image);
            SamusTestUtil.Shot(form, "FormAnimation-palette-light");

            SamusTestUtil.Dark();
            tabs.SelectedIndex = 0;
            SamusTestUtil.Shot(form, "FormAnimation-tileset-dark");
            tabs.SelectedIndex = 1;
            SamusTestUtil.Shot(form, "FormAnimation-graphics-dark");
            SamusTestUtil.Light();
            form.Close();
        }));
    }

    [AvaloniaFact]
    public void TilesetSlotEditWritesTheSameByteAsTheCoreEdit()
    {
        if (HeadlessTestHelper.RomPath == null) return;   // no test ROM: nothing to check
        byte[] ui = null, core = null;
        const int tilesetNum = 2, slot = 3, newGfx = 9;

        Assert.True(HeadlessTestHelper.WithRom(() =>
        {
            var form = Open(0, tilesetNum);
            var apply = form.FindControl<Button>("button_tilesetApply");
            Assert.False(apply.IsEnabled);
            form.FindControl<ComboBox>("comboBox_tilesetSlot").SelectedIndex = slot;
            HeadlessTestHelper.Pump();
            Assert.False(apply.IsEnabled);       // selecting a slot is no change
            var before = SamusTestUtil.RomImage();
            form.FindControl<ComboBox>("comboBox_tilesetGfxNum").SelectedIndex = newGfx;
            HeadlessTestHelper.Pump();
            Assert.True(apply.IsEnabled);
            Assert.True(before.SequenceEqual(SamusTestUtil.RomImage()));     // nothing is written before Apply
            apply.RaiseClick();
            HeadlessTestHelper.Pump();
            Assert.False(apply.IsEnabled);
            ui = SamusTestUtil.RomImage();
            form.Close();
        }));

        Assert.True(HeadlessTestHelper.WithRom(() =>
        {
            ROM.Stream.Write8(Version.AnimTilesetOffset + tilesetNum * 0x30 + slot * 3, newGfx);
            core = SamusTestUtil.RomImage();
        }));
        Assert.True(core.SequenceEqual(ui), "ROM differs from the Core edit");
    }

    [AvaloniaFact]
    public void GraphicsAndPaletteTimingEditsWriteTheSameBytesAsTheCoreEdit()
    {
        if (HeadlessTestHelper.RomPath == null) return;   // no test ROM: nothing to check
        byte[] ui = null, core = null;
        const int gfxNumber = 1, palNumber = 1;

        Assert.True(HeadlessTestHelper.WithRom(() =>
        {
            var form = Open(1, gfxNumber);
            var tabs = form.FindControl<TabControl>("tabControl");
            Assert.Equal(1, tabs.SelectedIndex);
            Assert.Equal(gfxNumber, form.FindControl<ComboBox>("comboBox_gfxNum").SelectedIndex);
            var gApply = form.FindControl<Button>("button_gfxApply");
            Assert.False(gApply.IsEnabled);
            form.FindControl<ComboBox>("comboBox_gfxDirection").SelectedIndex = 2;    // alternate -> type 4
            form.FindControl<TextBox>("textBox_gfxDelay").Text = "A";
            form.FindControl<TextBox>("textBox_gfxStates").Text = "3";
            HeadlessTestHelper.Pump();
            Assert.True(gApply.IsEnabled);
            gApply.RaiseClick();
            HeadlessTestHelper.Pump();
            Assert.False(gApply.IsEnabled);

            tabs.SelectedIndex = 2;
            form.FindControl<ComboBox>("comboBox_palNum").SelectedIndex = palNumber;
            HeadlessTestHelper.Pump();
            var pApply = form.FindControl<Button>("button_palApply");
            Assert.False(pApply.IsEnabled);
            form.FindControl<ComboBox>("comboBox_palDirection").SelectedIndex = 2;
            form.FindControl<TextBox>("textBox_palDelay").Text = "7";
            form.FindControl<TextBox>("textBox_palStates").Text = "2";
            HeadlessTestHelper.Pump();
            Assert.True(pApply.IsEnabled);
            pApply.RaiseClick();
            HeadlessTestHelper.Pump();
            ui = SamusTestUtil.RomImage();
            form.Close();
        }));

        Assert.True(HeadlessTestHelper.WithRom(() =>
        {
            int g = Version.AnimGfxOffset + gfxNumber * 8;
            ROM.Stream.Write8(g, 4);
            ROM.Stream.Write8(g + 1, 0xA);
            ROM.Stream.Write8(g + 2, 3);
            int p = Version.AnimPaletteOffset + palNumber * 8;
            ROM.Stream.Write8(p, 2);
            ROM.Stream.Write8(p + 1, 7);
            ROM.Stream.Write8(p + 2, 2);
            core = SamusTestUtil.RomImage();
        }));
        Assert.True(core.SequenceEqual(ui), "ROM differs from the Core edit");
    }

    [AvaloniaFact]
    public void InvalidValuesShowAnErrorAndWriteNothing()
    {
        if (HeadlessTestHelper.RomPath == null) return;   // no test ROM: nothing to check
        Assert.True(HeadlessTestHelper.WithRom(() =>
        {
            var form = Open(1, 0);
            var before = SamusTestUtil.RomImage();
            form.FindControl<TextBox>("textBox_gfxDelay").Text = "XYZ";
            HeadlessTestHelper.Pump();
            TestUtil.WhenShown<mage.UI.MessageBoxWindow>(w => mage.UI.MageDialog.Click(w.Buttons[0]));
            form.FindControl<Button>("button_gfxApply").RaiseClick();
            HeadlessTestHelper.Pump();
            Assert.True(before.SequenceEqual(SamusTestUtil.RomImage()));
            Assert.True(form.FindControl<Button>("button_gfxApply").IsEnabled);    // still unsaved
            form.Close();
        }));
    }

    [AvaloniaFact]
    public void TheGraphicsAndPalettePreviewsAdvance()
    {
        if (HeadlessTestHelper.RomPath == null) return;   // no test ROM: nothing to check
        Assert.True(HeadlessTestHelper.WithRom(() =>
        {
            var form = Open(1, 0);
            var tabs = form.FindControl<TabControl>("tabControl");
            var gfxNum = form.FindControl<ComboBox>("comboBox_gfxNum");
            gfxNum.SelectedIndex = Enumerable.Range(0, gfxNum.ItemCount).First(i => { var g = new AnimGFX(ROM.Stream, (byte)i); return g.type == 1 && g.numStates > 1 && g.delay > 0 && g.delay < 20; });
            tabs.SelectedIndex = 2;
            var palNum = form.FindControl<ComboBox>("comboBox_palNum");
            palNum.SelectedIndex = Enumerable.Range(0, palNum.ItemCount).First(i => { var p = new AnimPalette(ROM.Stream, (byte)i); return p.type == 1 && p.rows > 1 && p.delay > 0 && p.delay < 20; });
            HeadlessTestHelper.Pump();

            var gfx = form.FindControl<PixelCanvas>("gfxView_gfx");
            var pal = form.FindControl<PixelCanvas>("pictureBox_pal");
            var gfxImages = new HashSet<mage.Drawing.Bitmap> { gfx.Image };
            var palImages = new HashSet<mage.Drawing.Bitmap> { pal.Image };
            var sw = System.Diagnostics.Stopwatch.StartNew();
            while (sw.ElapsedMilliseconds < 5000 && (gfxImages.Count < 3 || palImages.Count < 3))
            {
                SamusTestUtil.RunLoop(100);
                gfxImages.Add(gfx.Image);
                palImages.Add(pal.Image);
            }
            Assert.True(gfxImages.Count >= 3, "graphics preview did not advance");
            Assert.True(palImages.Count >= 3, "palette preview did not advance");
            form.Close();
        }));
    }
}

public class FormWeaponTests
{
    private static IEnumerable<TreeViewItem> AllItems(ItemsControl parent)
    {
        foreach (var item in parent.Items.OfType<TreeViewItem>())
        {
            yield return item;
            foreach (var child in AllItems(item)) yield return child;
        }
    }

    [AvaloniaFact]
    public void OpensListsTheWeaponsAndRenders()
    {
        if (HeadlessTestHelper.RomPath == null) return;   // no test ROM: nothing to check
        Assert.True(HeadlessTestHelper.WithRom(() =>
        {
            TestUtil.CloseAllWindows();
            SamusTestUtil.Light();
            var form = new FormWeapon(new FormMain());
            form.Show();
            HeadlessTestHelper.Pump();
            var tree = form.FindControl<TreeView>("treeView");
            var all = AllItems(tree).ToList();
            Assert.True(all.Count > 3, "weapon tree is empty");
            foreach (var n in all) Assert.False(string.IsNullOrEmpty(n.Header as string));

            // select an item that has everything
            foreach (var n in all)
            {
                tree.SelectedItem = n;
                HeadlessTestHelper.Pump();
                if (form.FindControl<TextBox>("textBox_value").IsEnabled && form.FindControl<Button>("button_gfx").IsEnabled) break;
            }
            Assert.True(form.FindControl<Button>("button_gfx").IsEnabled);
            Assert.NotEqual("–", form.FindControl<TextBox>("textBox_gfx").Text);
            SamusTestUtil.Shot(form, "FormWeapon-light");
            SamusTestUtil.Dark();
            SamusTestUtil.Shot(form, "FormWeapon-dark");
            SamusTestUtil.Light();
            form.Close();
        }));
    }

    [AvaloniaFact]
    public void ValueEditWritesTheSameByteAsTheCoreEdit()
    {
        if (HeadlessTestHelper.RomPath == null) return;   // no test ROM: nothing to check
        byte[] ui = null, core = null;
        int valueOffset = 0;

        Assert.True(HeadlessTestHelper.WithRom(() =>
        {
            TestUtil.CloseAllWindows();
            var form = new FormWeapon(new FormMain());
            form.Show();
            HeadlessTestHelper.Pump();
            var tree = form.FindControl<TreeView>("treeView");
            var value = form.FindControl<TextBox>("textBox_value");
            var apply = form.FindControl<Button>("button_apply");

            TreeViewItem node = AllItems(tree).First(n =>
            {
                tree.SelectedItem = n;
                HeadlessTestHelper.Pump();
                return value.IsEnabled;
            });
            valueOffset = Hex.ToInt(form.FindControl<TextBox>("textBox_valOffset").Text);
            Assert.False(apply.IsEnabled);
            Assert.Equal(Hex.ToString(ROM.Stream.Read8(valueOffset)), value.Text);

            value.Text = "5A";
            HeadlessTestHelper.Pump();
            Assert.True(apply.IsEnabled);
            apply.RaiseClick();
            HeadlessTestHelper.Pump();
            Assert.False(apply.IsEnabled);
            ui = SamusTestUtil.RomImage();
            form.Close();
        }));

        Assert.True(HeadlessTestHelper.WithRom(() =>
        {
            ROM.Stream.Write8(valueOffset, 0x5A);
            core = SamusTestUtil.RomImage();
        }));
        Assert.True(core.SequenceEqual(ui), "ROM differs from the Core edit");
    }

    [AvaloniaFact]
    public void SelectingANodeWithoutValueDisablesTheValueBox()
    {
        if (HeadlessTestHelper.RomPath == null) return;   // no test ROM: nothing to check
        Assert.True(HeadlessTestHelper.WithRom(() =>
        {
            TestUtil.CloseAllWindows();
            var form = new FormWeapon(new FormMain());
            form.Show();
            HeadlessTestHelper.Pump();
            var tree = form.FindControl<TreeView>("treeView");
            bool sawDisabled = false, sawEnabled = false;
            foreach (var n in AllItems(tree))
            {
                tree.SelectedItem = n;
                HeadlessTestHelper.Pump();
                bool enabled = form.FindControl<TextBox>("textBox_value").IsEnabled;
                sawEnabled |= enabled;
                sawDisabled |= !enabled;
                if (!enabled)
                {
                    Assert.Equal("–", form.FindControl<TextBox>("textBox_valOffset").Text);
                    Assert.False(form.FindControl<Button>("button_apply").IsEnabled);
                }
            }
            Assert.True(sawEnabled);
            form.Close();
        }));
    }

    [AvaloniaFact]
    public void EditButtonsOpenTheGraphicsAndPaletteEditors()
    {
        if (HeadlessTestHelper.RomPath == null) return;   // no test ROM: nothing to check
        Assert.True(HeadlessTestHelper.WithRom(() =>
        {
            TestUtil.CloseAllWindows();
            var form = new FormWeapon(new FormMain());
            form.Show();
            HeadlessTestHelper.Pump();
            var tree = form.FindControl<TreeView>("treeView");
            foreach (var n in AllItems(tree))
            {
                tree.SelectedItem = n;
                HeadlessTestHelper.Pump();
                if (form.FindControl<Button>("button_gfx").IsEnabled) form.FindControl<Button>("button_gfx").RaiseClick();
                if (form.FindControl<Button>("button_palette").IsEnabled) form.FindControl<Button>("button_palette").RaiseClick();
            }
            form.Close();

            var anim = new FormAnimation(new FormMain(), 1, 1);
            anim.Show();
            HeadlessTestHelper.Pump();
            anim.FindControl<Button>("button_gfxEdit").RaiseClick();
            anim.FindControl<TabControl>("tabControl").SelectedIndex = 2;
            anim.FindControl<Button>("button_palEdit").RaiseClick();
            anim.Close();
        }));
    }
}

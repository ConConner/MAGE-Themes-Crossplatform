using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using mage.Controls;
using mage.Platform;
using mage.Theming;
using mage.UI;
using mage.Utility;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using Xunit;

namespace mage.Desktop.Tests.WPEditorsSprites;

/// <summary>Records / answers message boxes so editors can be driven without a user.</summary>
internal sealed class FakeUi : IUiServices
{
    private readonly IUiServices previous;
    public readonly List<string> Messages = new();
    public DialogResult Answer = DialogResult.Yes;

    public FakeUi() { previous = Ui.Services; Ui.Services = this; }
    public void Restore() => Ui.Services = previous;

    public DialogResult ShowMessage(string text, string caption, MessageBoxButtons buttons, MessageBoxIcon icon, MessageBoxDefaultButton defaultButton)
    {
        Messages.Add(caption + ": " + text);
        return Answer;
    }
    public void Post(Action action) => previous.Post(action);
}

public class EditorsSpritesTests
{
    // ---------------------------------------------------------------- helpers
    private static T Get<T>(Control root, string name) where T : Control => root.FindControl<T>(name) ?? throw new InvalidOperationException(name);
    private static void Press(Button b) => MageDialog.Click(b);
    private static T Field<T>(object target, string name)
        => (T)target.GetType().GetField(name, BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public)!.GetValue(target);
    private static object Invoke(object target, string method, params object[] args)
        => target.GetType().GetMethod(method, BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public)!.Invoke(target, args);

    private static byte[] Snapshot() => ROM.Stream.Data.AsSpan(0, ROM.Stream.Length).ToArray();
    private static List<int> Diff(byte[] a, byte[] b)
    {
        Assert.Equal(a.Length, b.Length);
        var d = new List<int>();
        for (int i = 0; i < a.Length; i++) if (a[i] != b[i]) d.Add(i);
        return d;
    }

    private static Avalonia.Point WinPt(Window w, PixelCanvas c, int px, int py)
    {
        Avalonia.Point? p = c.TranslatePoint(new Avalonia.Point(px * c.Zoom + c.Zoom / 2.0, py * c.Zoom + c.Zoom / 2.0), w);
        Assert.NotNull(p);
        return p.Value;
    }
    private static void Move(Window w, PixelCanvas c, int px, int py) { w.MouseMove(WinPt(w, c, px, py)); HeadlessTestHelper.Pump(); }
    private static void Click(Window w, PixelCanvas c, int px, int py, MouseButton b = MouseButton.Left)
    {
        var p = WinPt(w, c, px, py);
        w.MouseMove(p);
        w.MouseDown(p, b);
        w.MouseUp(p, b);
        HeadlessTestHelper.Pump();
    }
    private static void Drag(Window w, PixelCanvas c, (int x, int y) from, (int x, int y) to)
    {
        var p0 = WinPt(w, c, from.x, from.y);
        w.MouseMove(p0);
        w.MouseDown(p0, MouseButton.Left, RawInputModifiers.LeftMouseButton);
        // a few intermediate moves like a real drag
        for (int i = 1; i <= 3; i++)
        {
            var pi = WinPt(w, c, from.x + (to.x - from.x) * i / 3, from.y + (to.y - from.y) * i / 3);
            w.MouseMove(pi, RawInputModifiers.LeftMouseButton);
        }
        w.MouseUp(WinPt(w, c, to.x, to.y), MouseButton.Left);
        HeadlessTestHelper.Pump();
    }

    private static string ShotDir => "WP-Editors-Sprites/";

    // first sprite (primary) that has an OAM with at least minFrames frames
    private static byte FindSprite(int minFrames, int minParts = 1)
    {
        for (int id = 0x10; id < Version.NumOfSprites1; id++)
        {
            if (!Version.TryGetPrimarySpriteOAM((byte)id, out int oamOffset)) continue;
            try
            {
                OAM o = new OAM(oamOffset);
                if (o.NumFrames >= minFrames && o.Frames[0].parts.Count >= minParts && o.Frames.All(f => f.parts.Count > 0)) return (byte)id;
            }
            catch { }
        }
        throw new InvalidOperationException("no sprite found");
    }

    private static FormOam OpenOam(byte sprite, int width = 1180, int height = 780)
    {
        Version.TryGetPrimarySpriteOAM(sprite, out int oamOffset);
        int tableOffset = (sprite - 0x10) * 4;
        int gfx = ROM.Stream.ReadPtr(Version.SpriteGfxOffset + tableOffset);
        int pal = ROM.Stream.ReadPtr(Version.SpritePaletteOffset + tableOffset);
        var w = new FormOam(new FormMain(), gfx, pal, oamOffset, !Version.IsMF) { Width = width, Height = height };
        w.Show();
        HeadlessTestHelper.Pump();
        return w;
    }

    private static int NonBlankPixels(mage.Drawing.Bitmap bmp)
    {
        var colors = new HashSet<int>();
        for (int y = 0; y < bmp.Height; y++)
            for (int x = 0; x < bmp.Width; x++)
            {
                var c = bmp.GetPixel(x, y);
                if (c.A != 0) colors.Add(c.ToArgb());
            }
        return colors.Count;
    }

    // ================================================================= spriteset editor
    private static byte FindSpriteset(int minSlots)
    {
        for (byte i = 0; i < Version.NumOfSpritesets; i++)
            if (ROM.LoadSpriteset(i).spriteIDs.Count >= minSlots) return i;
        throw new InvalidOperationException("no spriteset");
    }

    [AvaloniaFact]
    public void Spriteset_OpensRendersAndScreenshots()
    {
        HeadlessTestHelper.WithRom(() =>
        {
            byte ss = FindSpriteset(3);
            Spriteset expected = ROM.LoadSpriteset(ss);
            var w = new FormSpriteset(new FormMain(), ss);
            w.Show();
            HeadlessTestHelper.Pump();

            Assert.Equal(ss, Get<ComboBox>(w, "comboBox_spriteset").SelectedIndex);
            Assert.Equal(Version.NumOfSpritesets, Get<ComboBox>(w, "comboBox_spriteset").ItemCount);
            Assert.Equal(expected.spriteIDs.Count, Get<ComboBox>(w, "comboBox_slot").ItemCount);
            Assert.Equal(0, Get<ComboBox>(w, "comboBox_slot").SelectedIndex);
            Assert.Equal(expected.spriteIDs[0] - 0x10, Get<ComboBox>(w, "comboBox_sprite").SelectedIndex);
            Assert.Equal(expected.gfxRows[0], Get<ComboBox>(w, "comboBox_gfxRow").SelectedIndex);
            Assert.Equal(Hex.ToString(expected.Offset), Get<TextBox>(w, "textBox_spritesetOffsetVal").Text);
            Assert.False(Get<Button>(w, "button_apply").IsEnabled);

            var tiles = Get<PixelCanvas>(w, "pictureBox_tiles");
            var pal = Get<PixelCanvas>(w, "pictureBox_palette");
            var prev = Get<PixelCanvas>(w, "pictureBox_preview");
            Assert.NotNull(tiles.Image); Assert.Equal(256, tiles.Image.Width);
            Assert.NotNull(pal.Image);
            Assert.True(NonBlankPixels(tiles.Image) > 3, "spriteset graphics look empty");
            Assert.True(NonBlankPixels(pal.Image) > 3, "spriteset palette looks empty");
            Assert.NotNull(prev.Image);
            Assert.True(NonBlankPixels(prev.Image) > 3, "sprite preview looks empty");
            // the label of the GFX row of slot 0 is bold
            Assert.Equal(Avalonia.Media.FontWeight.Bold, Get<TextBlock>(w, "label_gfx" + Math.Min(7, (int)expected.gfxRows[0])).FontWeight);

            ThemeColors before = ThemeManager.Current;
            try
            {
                ThemeManager.Apply(ThemeColors.StandardLight);
                HeadlessTestHelper.Screenshot(w, ShotDir + "FormSpriteset-light.png");
                ThemeManager.Apply(ThemeColors.StandardDark);
                HeadlessTestHelper.Screenshot(w, ShotDir + "FormSpriteset-dark.png");
            }
            finally { ThemeManager.Apply(before); }
            w.Close();
        });
    }

    [AvaloniaFact]
    public void Spriteset_EditSlots_Apply_MatchesCore_ImportExport()
    {
        byte ss = 0;
        byte[] viaUi = null, viaCore = null;
        string exportPath = Path.Combine(Path.GetTempPath(), "mage-ss-" + Guid.NewGuid().ToString("N") + ".bin");
        var ui = new FakeUi();
        try
        {
            bool ran = HeadlessTestHelper.WithRom(() =>
            {
                ss = FindSpriteset(2);
                Spriteset orig = ROM.LoadSpriteset(ss);
                byte newSprite = (byte)(orig.spriteIDs[0] == 0x13 ? 0x14 : 0x13);
                var main = new FormMain { Room = new Room(0, 0) };   // the real FormMain always has a room when editors are open
                var w = new FormSpriteset(main, ss);
                w.Show();
                HeadlessTestHelper.Pump();
                var apply = Get<Button>(w, "button_apply");

                // change the sprite of slot 0 and the gfx row of slot 1
                Get<ComboBox>(w, "comboBox_sprite").SelectedIndex = newSprite - 0x10;
                Assert.True(apply.IsEnabled);
                Get<ComboBox>(w, "comboBox_slot").SelectedIndex = 1;
                HeadlessTestHelper.Pump();
                int newRow = orig.gfxRows[1] == 5 ? 4 : 5;
                Get<ComboBox>(w, "comboBox_gfxRow").SelectedIndex = newRow;
                // add a slot (defaults to sprite 0x12, row 0)
                int slots = orig.spriteIDs.Count;
                if (slots < 0xF)
                {
                    Press(Get<Button>(w, "button_addSlot"));
                    Assert.Equal(slots + 1, Get<ComboBox>(w, "comboBox_slot").ItemCount);
                }
                Press(apply);
                Assert.False(apply.IsEnabled);

                Spriteset saved = ROM.LoadSpriteset(ss);
                Assert.Equal(newSprite, saved.spriteIDs[0]);
                Assert.Equal((byte)newRow, saved.gfxRows[1]);
                if (slots < 0xF) { Assert.Equal(slots + 1, saved.spriteIDs.Count); Assert.Equal(0x12, saved.spriteIDs[^1]); Assert.Equal(0, saved.gfxRows[^1]); }

                // export raw -> remove the slot again (core import restores) -> import raw
                w.SaveFileOverride = () => exportPath;
                Invoke(w, "statusStrip_exportRaw_Click", null, null);
                Assert.True(File.Exists(exportPath));
                var written = new ByteStream();
                saved.Write(written, false, true);
                Assert.Equal(written.Data.AsSpan(0, written.Length).ToArray(), File.ReadAllBytes(exportPath));

                // the same through Core, bytes written like Spriteset.Write(dst, ..) does
                viaUi = new byte[written.Length];
                Array.Copy(written.Data, viaUi, written.Length);

                // import the raw export of the ORIGINAL spriteset (reverts everything)
                var origBytes = new ByteStream();
                new Spriteset(ROM.Stream, ss).Write(origBytes, false, true);
                File.WriteAllBytes(exportPath, origBytes.Data.AsSpan(0, origBytes.Length).ToArray());
                w.OpenFileOverride = () => exportPath;
                Invoke(w, "statusStrip_importRaw_Click", null, null);
                Spriteset reverted = ROM.LoadSpriteset(ss);
                Assert.Equal(orig.spriteIDs, reverted.spriteIDs);
                Assert.Equal(orig.gfxRows, reverted.gfxRows);
                Assert.Equal(orig.spriteIDs.Count, Get<ComboBox>(w, "comboBox_slot").ItemCount);

                // remove slot button
                Press(Get<Button>(w, "button_removeSlot"));
                Assert.Equal(orig.spriteIDs.Count - 1, Get<ComboBox>(w, "comboBox_slot").ItemCount);
                Assert.True(apply.IsEnabled);
                w.Close();
            });
            if (!ran) return;

            // Core: apply the same edits directly
            HeadlessTestHelper.WithRom(() =>
            {
                Spriteset s = ROM.LoadSpriteset(ss);
                byte newSprite = (byte)(s.spriteIDs[0] == 0x13 ? 0x14 : 0x13);
                s.spriteIDs[0] = newSprite;
                s.gfxRows[1] = (byte)(s.gfxRows[1] == 5 ? 4 : 5);
                if (s.spriteIDs.Count < 0xF) { s.spriteIDs.Add(0x12); s.gfxRows.Add(0); }
                ROM.SaveSpriteset(s);
                var bs = new ByteStream();
                ROM.LoadSpriteset(ss).Write(bs, false, true);
                viaCore = bs.Data.AsSpan(0, bs.Length).ToArray();
            });
            Assert.Equal(viaCore, viaUi);
        }
        finally { ui.Restore(); try { File.Delete(exportPath); } catch { } }
    }

    // ================================================================= sprite editor
    [AvaloniaFact]
    public void Sprite_OpensRendersAndScreenshots()
    {
        HeadlessTestHelper.WithRom(() =>
        {
            byte id = FindSprite(1, 4);
            var w = new FormSprite(new FormMain(), id);
            w.Show();
            HeadlessTestHelper.Pump();

            Assert.Equal(id, Get<ComboBox>(w, "comboBox_sprite").SelectedIndex);
            Assert.Equal(0, Get<ComboBox>(w, "comboBox_type").SelectedIndex);
            Assert.False(Get<Button>(w, "toolStripButton_apply").IsEnabled);   // loading the sprite must not count as a change
            SpriteStats st = new SpriteStats(id, true);
            Assert.Equal(Hex.ToString(st.health), Get<TextBox>(w, "textBox_health").Text);
            Assert.Equal(Hex.ToString(st.damage), Get<TextBox>(w, "textBox_damage").Text);
            Assert.Equal(Hex.ToString(st.noDrop), Get<TextBox>(w, "textBox_noDrop").Text);
            Assert.Equal((st.vulnerability & 8) != 0, Get<CheckBox>(w, "checkBox_missiles").IsChecked);
            Assert.Equal(Hex.ToString(ROM.Stream.ReadPtr(Version.SpriteAI1Offset + id * 4)), Get<TextBox>(w, "textBox_AIoffset").Text);
            var preview = Get<PixelCanvas>(w, "pictureBox_preview");
            Assert.NotNull(preview.Image);
            Assert.True(NonBlankPixels(preview.Image) > 3, $"sprite preview looks empty id={id:X} {preview.Image.Width}x{preview.Image.Height} colors={NonBlankPixels(preview.Image)}");
            Assert.Equal(Hex.ToString(ROM.Stream.ReadPtr(Version.SpriteGfxOffset + (id - 0x10) * 4)), Get<TextBox>(w, "textBox_gfxOffsetVal").Text);
            Assert.False(Get<NumericUpDown>(w, "numericUpDown_gfxRows").IsEnabled);   // ZM

            // drop probability / percentage totals
            string total = Get<TextBlock>(w, "label_totalProb").Text;
            Assert.StartsWith(Hex.ToString(st.noDrop + st.smallHealth + st.largeHealth + st.missile + st.superMissile + st.powerBomb), total);

            ThemeColors before = ThemeManager.Current;
            try
            {
                ThemeManager.Apply(ThemeColors.StandardLight);
                HeadlessTestHelper.Screenshot(w, ShotDir + "FormSprite-light.png");
                ThemeManager.Apply(ThemeColors.StandardDark);
                HeadlessTestHelper.Screenshot(w, ShotDir + "FormSprite-dark.png");
            }
            finally { ThemeManager.Apply(before); }

            // secondary type
            Get<ComboBox>(w, "comboBox_type").SelectedIndex = 1;
            HeadlessTestHelper.Pump();
            Assert.Equal(Version.NumOfSprites2, Get<ComboBox>(w, "comboBox_sprite").ItemCount);
            Assert.False(Get<Border>(w, "groupBox_graphics").IsEnabled);
            w.Close();
        });
    }

    [Theory]
    [InlineData(99.99999999999999, "100")]
    [InlineData(12.5, "12.5")]
    [InlineData(33.333333333333336, "33.3")]
    [InlineData(0, "0")]
    public void Sprite_PercentagesShowAtMostOneDecimal(double value, string expected)
    {
        Assert.Equal(expected.Replace(".", System.Globalization.CultureInfo.CurrentCulture.NumberFormat.NumberDecimalSeparator), FormSprite.FormatPercent(value));
    }

    [AvaloniaFact]
    public void Sprite_DropPercentageTotalIsRounded()
    {
        if (HeadlessTestHelper.RomPath == null) return;
        var ui = new FakeUi();
        try
        {
            HeadlessTestHelper.WithRom(() =>
            {
                var w = new FormSprite(new FormMain(), FindSprite(1));
                w.Show();
                HeadlessTestHelper.Pump();
                // 0x001 / 0x400 = 0.1%, 0x002 = 0.2%: the sum of the doubles is 0.30000000000000004
                var boxes = new[] { "textBox_noDrop", "textBox_smallHealth", "textBox_largeHealth", "textBox_missile", "textBox_superMissile", "textBox_powerBomb" }
                    .Select(n => Get<TextBox>(w, n)).Where(b => b.IsEnabled).ToList();
                Assert.True(boxes.Count >= 3);
                foreach (var b in boxes) b.Text = "0";
                boxes[0].Text = "1"; boxes[1].Text = "2";
                HeadlessTestHelper.Pump();
                string total = Get<TextBlock>(w, "label_totalPercent").Text;
                Assert.True(total.Length <= 6, "total percentage not rounded: " + total);
                Assert.EndsWith("%", total);
                Assert.Equal(FormSprite.FormatPercent(0.3) + "%", total);
                foreach (var b in boxes.Take(2))
                {
                    string p = Get<TextBox>(w, b.Name + "P").Text;
                    Assert.True(p.Length <= 5, "percentage not rounded: " + p);
                }
                w.Close();
            });
        }
        finally { ui.Restore(); }
    }

    [AvaloniaFact]
    public void Sprite_EditStats_Apply_MatchesCore()
    {
        byte id = 0;
        byte[] viaUi = null, viaCore = null;
        var ui = new FakeUi();
        try
        {
            bool ran = HeadlessTestHelper.WithRom(() =>
            {
                id = FindSprite(1);
                var w = new FormSprite(new FormMain(), id);
                w.Show();
                HeadlessTestHelper.Pump();
                var apply = Get<Button>(w, "toolStripButton_apply");
                byte[] before = Snapshot();

                Get<TextBox>(w, "textBox_health").Text = "2A";
                Assert.True(apply.IsEnabled);
                Get<TextBox>(w, "textBox_damage").Text = "07";
                Get<CheckBox>(w, "checkBox_frozen").IsChecked = !(Get<CheckBox>(w, "checkBox_frozen").IsChecked == true);
                Get<CheckBox>(w, "checkBox_powerBombs").IsChecked = true;
                Get<TextBox>(w, "textBox_noDrop").Text = "100";
                // the percentage box follows the probability: 0x100 / 0x400 = 25 %
                Assert.Equal("25", Get<TextBox>(w, "textBox_noDropP").Text);
                // and the other way round: 50 % -> 0x200
                Get<TextBox>(w, "textBox_smallHealthP").Text = "50";
                Assert.Equal("200", Get<TextBox>(w, "textBox_smallHealth").Text);
                Press(apply);
                Assert.False(apply.IsEnabled);
                Assert.Empty(ui.Messages);

                SpriteStats s = new SpriteStats(id, true);
                Assert.Equal(0x2A, s.health);
                Assert.Equal(7, s.damage);
                Assert.Equal(0x100, s.noDrop);
                Assert.Equal(0x200, s.smallHealth);
                Assert.NotEqual(0, s.vulnerability & 0x10);
                viaUi = Snapshot();

                // invalid value -> error message, nothing written
                Get<TextBox>(w, "textBox_health").Text = "ZZ";
                Press(apply);
                Assert.Single(ui.Messages);
                Assert.Contains("not valid", ui.Messages[0]);
                Assert.Equal(viaUi, Snapshot());
                w.Close();
            });
            if (!ran) return;

            HeadlessTestHelper.WithRom(() =>
            {
                SpriteStats s = new SpriteStats(id, true);
                s.health = 0x2A;
                s.damage = 7;
                byte vul = s.vulnerability;
                vul = (byte)(vul ^ 0x40);   // toggled frozen (assumes it was in the state we flipped from, see below)
                s.vulnerability = (byte)((s.vulnerability & ~0x40) | ((s.vulnerability & 0x40) ^ 0x40) | 0x10);
                s.noDrop = 0x100;
                s.smallHealth = 0x200;
                s.Write();
                viaCore = Snapshot();
            });
            Assert.Equal(viaCore, viaUi);
        }
        finally { ui.Restore(); }
    }

    // ================================================================= OAM editor
    [AvaloniaFact]
    public void Oam_OpensRendersAndScreenshotsLightAndDark()
    {
        HeadlessTestHelper.WithRom(() =>
        {
            byte id = FindSprite(3, 3);
            Version.TryGetPrimarySpriteOAM(id, out int oamOffset);
            OAM expected = new OAM(oamOffset);
            var w = OpenOam(id);

            var frames = Get<ComboBox>(w, "comboBox_Frame");
            Assert.Equal(expected.NumFrames, frames.ItemCount);
            Assert.Equal(0, frames.SelectedIndex);
            Assert.Equal(Hex.ToString(expected.Frames[0].duration), Get<TextBox>(w, "textBox_duration").Text);
            Assert.Equal(Hex.ToString(oamOffset), Get<TextBox>(w, "textBox_oamOffset").Text);
            Assert.Equal(expected.Frames[0].parts.Count, Get<ComboBox>(w, "comboBox_part").ItemCount);
            Assert.True(Get<Border>(w, "groupBox_oam").IsEnabled);
            Assert.False(Get<Button>(w, "button_save").IsEnabled);

            var oamView = Get<PixelCanvas>(w, "tileDisplay_oam");
            var gfx = Get<PixelCanvas>(w, "gfxView_gfx");
            var pal = Get<PixelCanvas>(w, "paletteView");
            Assert.Equal(OAM.MaxWidth, oamView.Image.Width);
            Assert.True(NonBlankPixels(oamView.Image) > 3, "oam frame looks empty");
            Assert.Equal(256, gfx.Image.Width);
            Assert.True(NonBlankPixels(gfx.Image) > 3, "graphics look empty");
            Assert.Equal(16 * 16 + 17, pal.Image.Width);
            Assert.True(NonBlankPixels(pal.Image) > 3, "palette looks empty");
            // zoom comes from the config (OamEditorOamZoom, default 2 = 400 %)
            Assert.Equal(1 << Program.Config.OamEditorOamZoom, oamView.Zoom);

            // select the first part: details are shown, outline overlay exists
            Get<ComboBox>(w, "comboBox_part").SelectedIndex = 0;
            HeadlessTestHelper.Pump();
            OAM.Part p0 = expected.Frames[0].parts[0];
            Assert.Equal(Hex.ToString(p0.tileNum), Get<TextBox>(w, "textBox_tile").Text);
            Assert.Equal(p0.palRow, Get<ComboBox>(w, "comboBox_palette").SelectedIndex);
            Assert.Equal(p0.shape * 4 + p0.size, Get<ComboBox>(w, "comboBox_size").SelectedIndex);
            Assert.Equal(p0.Xflip, Get<CheckBox>(w, "checkBox_xFlip").IsChecked);
            Assert.Equal(Hex.ToString(p0.xPos < 0 ? p0.xPos + 512 : p0.xPos), Get<TextBox>(w, "textBox_x").Text);
            Assert.True(Get<Control>(w, "panel_partEditing").IsEnabled);

            ThemeColors before = ThemeManager.Current;
            try
            {
                ThemeManager.Apply(ThemeColors.StandardLight);
                HeadlessTestHelper.Screenshot(w, ShotDir + "FormOam-light.png");
                ThemeManager.Apply(ThemeColors.StandardDark);
                HeadlessTestHelper.Screenshot(w, ShotDir + "FormOam-dark.png");
            }
            finally { ThemeManager.Apply(before); }
            w.Close();
        });
    }

    [AvaloniaFact]
    public void Oam_EditPartThroughControls_Save_MatchesCore()
    {
        byte id = 0;
        var ui = new FakeUi();
        try
        {
            bool bool1 = false;
            byte[] original = null, savedUi = null;
            string coreJson = null, uiJson = null;
            int oamOffset = 0;
            bool ran = HeadlessTestHelper.WithRom(() =>
            {
                id = FindSprite(2, 2);
                Version.TryGetPrimarySpriteOAM(id, out oamOffset);
                original = Snapshot();
                var w = OpenOam(id);
                var save = Get<Button>(w, "button_save");

                Get<ComboBox>(w, "comboBox_part").SelectedIndex = 1;
                HeadlessTestHelper.Pump();
                // edit the part through its property controls
                OAM.Part before = Field<OAM>(w, "oam").Frames[0].parts[1];
                Get<TextBox>(w, "textBox_x").Text = "1F0";            // 9-bit raw -> -16
                Assert.True(save.IsEnabled);
                Get<TextBox>(w, "textBox_y").Text = "0A";             // 10
                Get<TextBox>(w, "textBox_tile").Text = "205";
                Get<ComboBox>(w, "comboBox_palette").SelectedIndex = 9;
                Get<ComboBox>(w, "comboBox_size").SelectedIndex = 5;  // 4x1 tiles -> shape 1 size 1
                Get<CheckBox>(w, "checkBox_yFlip").IsChecked = true;
                HeadlessTestHelper.Pump();

                OAM.Part after = Field<OAM>(w, "oam").Frames[0].parts[1];
                Assert.Equal(-16, after.xPos);
                Assert.Equal(10, after.yPos);
                Assert.Equal(0x205, after.tileNum);
                Assert.Equal(9, after.palRow);
                Assert.Equal(1, after.shape);
                Assert.Equal(1, after.size);
                Assert.True(after.Yflip);
                Assert.Equal(before.Xflip, after.Xflip);

                // the editor frame image shows the edit
                Assert.True(NonBlankPixels(Get<PixelCanvas>(w, "tileDisplay_oam").Image) > 1);

                // duration of frame 1
                Get<ComboBox>(w, "comboBox_Frame").SelectedIndex = 1;
                HeadlessTestHelper.Pump();
                Get<TextBox>(w, "textBox_duration").Text = "21";
                Get<ComboBox>(w, "comboBox_Frame").SelectedIndex = 0;

                Press(save);
                Assert.False(save.IsEnabled);
                Assert.Empty(ui.Messages);
                savedUi = Snapshot();

                OAM reloaded = new OAM(oamOffset);
                uiJson = OamSerializer.Serialize(reloaded);
                Assert.Equal(0x21, reloaded.Frames[1].duration);
                Assert.Equal(after.tileNum, reloaded.Frames[0].parts[1].tileNum);
                // only OAM related bytes changed
                Assert.True(Diff(original, savedUi).Count <= 6 + 4, "more bytes changed than expected: " + Diff(original, savedUi).Count);

                // undo + redo of the last part edit
                Get<ComboBox>(w, "comboBox_Frame").SelectedIndex = 0;
                HeadlessTestHelper.Pump();
                Assert.True(Get<SplitButton>(w, "button_undo").IsEnabled);
                Invoke(w, "Undo");
                Assert.True(Get<SplitButton>(w, "button_redo").IsEnabled);
                Invoke(w, "Redo");
                w.Close();
                bool1 = true;
            });
            if (!ran) return;
            Assert.True(bool1);

            // The same edit through Core types on a fresh copy
            HeadlessTestHelper.WithRom(() =>
            {
                OAM o = new OAM(oamOffset);
                OAM.Part p = o.Frames[0].parts[1];
                p.xPos = -16; p.yPos = 10; p.tileNum = 0x205; p.palRow = 9; p.shape = 1; p.size = 1; p.flip |= 2;
                new mage.Actions.OamEditor.ModifyOamPartAction(o, 0, 1, p).Do();
                OAM.Frame f1 = o.Frames[1]; f1.duration = 0x21; o.Frames[1] = f1;
                // frame bounds are derived data that Frame's constructor (re)computes when the ROM data is loaded again
                for (int i = 0; i < o.Frames.Count; i++) o.Frames[i] = new OAM.Frame(o.Frames[i].duration, o.Frames[i].parts, o.Frames[i].numParts);
                coreJson = OamSerializer.Serialize(o);
            });
            Assert.Equal(coreJson, uiJson);
        }
        finally { ui.Restore(); }
    }

    [AvaloniaFact]
    public void Oam_DragPartWithPointer_Save_MatchesCore()
    {
        var ui = new FakeUi();
        bool origSnap = Program.Config.OamEditorSnapParts;
        try
        {
            int oamOffset = 0;
            int dragIndex = -1;
            OAM.Part dragged = default;
            string uiJson = null;
            bool ran = HeadlessTestHelper.WithRom(() =>
            {
                byte id = FindSprite(1, 2);
                Version.TryGetPrimarySpriteOAM(id, out oamOffset);
                var w = OpenOam(id);
                var view = Get<PixelCanvas>(w, "tileDisplay_oam");
                // snapping off so the result is exactly the mouse delta
                var snap = Get<ToggleButton>(w, "button_snap");
                snap.IsChecked = false; Invoke(w, "button_snap_Click", snap, null);
                Assert.False(Program.Config.OamEditorSnapParts);

                OAM oam = Field<OAM>(w, "oam");
                OAM.Part start = oam.Frames[0].parts[0];
                int cx = start.xPos + OAM.FrameOriginX + start.Dimensions.Width / 2;
                int cy = start.yPos + OAM.FrameOriginY + start.Dimensions.Height / 2;
                dragIndex = oam.Frames[0].parts.FindIndex(p => p.Area.Contains(new System.Drawing.Point(cx - OAM.FrameOriginX, cy - OAM.FrameOriginY)));
                Assert.True(dragIndex >= 0);
                OAM.Part target = oam.Frames[0].parts[dragIndex];

                // press on the part, drag 9 px right and 5 px down, release
                Drag(w, view, (cx, cy), (cx + 9, cy + 5));
                OAM.Part moved = oam.Frames[0].parts[dragIndex];
                dragged = moved;
                Assert.Equal(target.xPos + 9, moved.xPos);
                Assert.Equal(target.yPos + 5, moved.yPos);
                // a drag is one undo step
                var undo = Get<SplitButton>(w, "button_undo");
                Assert.True(undo.IsEnabled);
                Assert.True(Get<Button>(w, "button_save").IsEnabled);

                Press(Get<Button>(w, "button_save"));
                Assert.Empty(ui.Messages);
                OAM reloaded = new OAM(oamOffset);
                Assert.Equal(moved.xPos, reloaded.Frames[0].parts[dragIndex].xPos);
                Assert.Equal(moved.yPos, reloaded.Frames[0].parts[dragIndex].yPos);
                uiJson = OamSerializer.Serialize(reloaded);

                // undo reverts the whole drag in one step
                Invoke(w, "Undo");
                Assert.Equal(target.xPos, oam.Frames[0].parts[dragIndex].xPos);
                Assert.Equal(target.yPos, oam.Frames[0].parts[dragIndex].yPos);

                // a plain click (no movement) must not move or add actions
                Click(w, view, cx, cy);
                Assert.Equal(target.xPos, oam.Frames[0].parts[dragIndex].xPos);

                // rubber band selection selects the parts inside
                Drag(w, view, (OAM.FrameOriginX - 130, OAM.FrameOriginY - 120), (OAM.FrameOriginX + 130, OAM.FrameOriginY + 120));
                Assert.True(Field<List<int>>(w, "selectedPartIndices").Count > 0, "rubber band selected nothing");
                w.Close();
            });
            if (!ran) return;

            HeadlessTestHelper.WithRom(() =>
            {
                OAM o = new OAM(oamOffset);
                OAM.Part p = o.Frames[0].parts[dragIndex];
                p.xPos += 9; p.yPos += 5;
                new mage.Actions.OamEditor.ModifyOamPartAction(o, 0, dragIndex, p).Do();
                Assert.Equal(uiJson, OamSerializer.Serialize(o));
            });
        }
        finally { ui.Restore(); Program.Config.OamEditorSnapParts = origSnap; }
    }

    [AvaloniaFact]
    public void Oam_AnimationPreview_AdvancesFrames()
    {
        HeadlessTestHelper.WithRom(() =>
        {
            byte id = FindSprite(3);
            var w = OpenOam(id);
            var frames = Get<ComboBox>(w, "comboBox_Frame");
            int n = frames.ItemCount;
            var timer = Field<Avalonia.Threading.DispatcherTimer>(w, "animationTimer");
            Assert.False(timer.IsEnabled);

            Press(Get<Button>(w, "button_playAnimation"));
            Assert.True(timer.IsEnabled);
            Assert.False(Get<Border>(w, "groupBox_part").IsEnabled);          // editing disabled while playing
            Assert.False(Get<ComboBox>(w, "comboBox_Frame").IsEnabled);
            OAM oam = Field<OAM>(w, "oam");
            Assert.Equal(TimeSpan.FromMilliseconds(Math.Max(1, (int)(16.67f * oam.Frames[0].duration))), timer.Interval);

            var img0 = Get<PixelCanvas>(w, "tileDisplay_oam").Image;
            for (int i = 1; i <= n + 1; i++)
            {
                w.AnimationTimer_Tick(null, EventArgs.Empty);
                Assert.Equal(i % n, frames.SelectedIndex);
                Assert.Equal(TimeSpan.FromMilliseconds(Math.Max(1, (int)(16.67f * oam.Frames[i % n].duration))), timer.Interval);
            }
            Assert.NotSame(img0, Get<PixelCanvas>(w, "tileDisplay_oam").Image);   // a new frame image was drawn

            Press(Get<Button>(w, "button_playAnimation"));
            Assert.False(timer.IsEnabled);
            Assert.True(Get<Border>(w, "groupBox_part").IsEnabled);
            w.Close();
        });
    }

    [AvaloniaFact]
    public void Oam_PartsAddRemoveReorderCopyPasteFrames()
    {
        var ui = new FakeUi();
        try
        {
            HeadlessTestHelper.WithRom(() =>
            {
                byte id = FindSprite(2, 3);
                var w = OpenOam(id);
                OAM oam = Field<OAM>(w, "oam");
                int parts = oam.Frames[0].parts.Count;
                var partCombo = Get<ComboBox>(w, "comboBox_part");

                // add part -> inserted at the front and selected
                Press(Get<Button>(w, "button_addPart"));
                Assert.Equal(parts + 1, oam.Frames[0].parts.Count);
                Assert.Equal(0, partCombo.SelectedIndex);
                Assert.Equal(0x200, oam.Frames[0].parts[0].tileNum);
                Assert.Equal(8, oam.Frames[0].parts[0].palRow);

                // reorder: send to back moves it to the last position and keeps it selected
                Invoke(w, "ReorderParts", Enum.ToObject(typeof(FormOam).GetNestedType("ReorderMode", BindingFlags.NonPublic), 3));
                Assert.Equal(0x200, oam.Frames[0].parts[parts].tileNum);
                Assert.Equal(new List<int> { parts }, Field<List<int>>(w, "selectedPartIndices"));

                // copy -> paste (clipboard text round trip)
                Invoke(w, "Copy");
                bool clipboardWorks = (bool)Invoke(w, "ClipboardHasParts");
                if (clipboardWorks)
                {
                    Invoke(w, "Paste", true, null);
                    Assert.Equal(parts + 2, oam.Frames[0].parts.Count);
                    Assert.Equal(0x200, oam.Frames[0].parts[0].tileNum);
                }

                // cut + undo
                int count = oam.Frames[0].parts.Count;
                Invoke(w, "Cut");
                Assert.Equal(count - 1, oam.Frames[0].parts.Count);
                Invoke(w, "Undo");
                Assert.Equal(count, oam.Frames[0].parts.Count);

                // delete selected through the button (undo leaves nothing selected, like the original)
                partCombo.SelectedIndex = 0;
                HeadlessTestHelper.Pump();
                Press(Get<Button>(w, "button_removePart"));
                Assert.True(oam.Frames[0].parts.Count < count);

                // frames: add, duplicate, move up, remove
                int frames = oam.NumFrames;
                Press(Get<Button>(w, "button_addFrame"));
                Assert.Equal(frames + 1, oam.NumFrames);
                Assert.Equal(frames, Get<ComboBox>(w, "comboBox_Frame").SelectedIndex);
                Assert.Empty(oam.Frames[frames].parts);
                Press(Get<Button>(w, "button_duplicate"));
                Assert.Equal(frames + 2, oam.NumFrames);
                Press(Get<Button>(w, "button_frameUp"));
                Assert.Equal(frames, Get<ComboBox>(w, "comboBox_Frame").SelectedIndex);
                Press(Get<Button>(w, "button_removeFrame"));
                Press(Get<Button>(w, "button_removeFrame"));
                Assert.Equal(frames, oam.NumFrames);
                Assert.Empty(ui.Messages);
                w.Close();   // unsaved changes -> the fake answers "Yes" (saves)
            });
        }
        finally { ui.Restore(); }
    }

    [AvaloniaFact]
    public void Oam_ImportExportAndGfxPaletteControls()
    {
        string mgo = Path.Combine(Path.GetTempPath(), "mage-oam-" + Guid.NewGuid().ToString("N") + ".mgo");
        string asm = Path.ChangeExtension(mgo, ".asm");
        string gif = Path.ChangeExtension(mgo, ".gif");
        var ui = new FakeUi();
        try
        {
            HeadlessTestHelper.WithRom(() =>
            {
                byte id = FindSprite(2, 2);
                var w = OpenOam(id);
                OAM oam = Field<OAM>(w, "oam");
                string json = OamSerializer.Serialize(oam);

                w.SaveFileOverride = () => mgo;
                Invoke(w, "button_exportOam_Click", null, null);
                Assert.Equal(json, File.ReadAllText(mgo));
                w.SaveFileOverride = () => asm;
                Invoke(w, "button_exportAssembly_Click", null, null);
                Assert.True(new FileInfo(asm).Length > 20);
                w.SaveFileOverride = () => gif;
                Invoke(w, "button_exportAnimation_Click", null, null);
                Assert.True(new FileInfo(gif).Length > 100);
                Assert.Equal((byte)'G', File.ReadAllBytes(gif)[0]);

                // import the .mgo again (writes it to the ROM and reloads) -> identical OAM
                byte[] before = Snapshot();
                w.OpenFileOverride = () => mgo;
                Invoke(w, "button_importOam_Click", null, null);
                Assert.Equal(json, OamSerializer.Serialize(Field<OAM>(w, "oam")));
                Assert.Empty(ui.Messages);
                Assert.Empty(Diff(before, Snapshot()));   // writing the identical data changes nothing

                // gfx zoom + view toggles + palette row
                var gfxView = Get<PixelCanvas>(w, "gfxView_gfx");
                int z = gfxView.Zoom;
                Press(Get<Button>(w, "button_gfxZoomIn"));
                Assert.Equal(Math.Min(16, z * 2), gfxView.Zoom);
                Assert.Equal($"{gfxView.Zoom}00%", Get<TextBlock>(w, "label_gfxZoom").Text);
                var vram = Get<ToggleButton>(w, "button_viewVram");
                vram.IsChecked = true; Invoke(w, "button_viewVram_Click", vram, null);
                HeadlessTestHelper.Pump();
                Assert.True(gfxView.Image.Height >= 256);   // whole VRAM (32 rows of tiles)
                vram.IsChecked = false; Invoke(w, "button_viewVram_Click", vram, null);
                Click(w, Get<PixelCanvas>(w, "paletteView"), 20, 17 * 3 + 5);
                Assert.Equal(3, Field<int>(w, "selectedPaletteRow"));
                w.Close();
            });
        }
        finally { ui.Restore(); foreach (string f in new[] { mgo, asm, gif }) try { File.Delete(f); } catch { } }
    }

    [AvaloniaFact]
    public void Oam_EmptyEditor_And_InvalidOffsets()
    {
        var ui = new FakeUi();
        try
        {
            HeadlessTestHelper.WithRom(() =>
            {
                var w = new FormOam(new FormMain(), null, null, null) { Width = 1100, Height = 740 };
                w.Show();
                HeadlessTestHelper.Pump();
                Assert.False(Get<Border>(w, "groupBox_oam").IsEnabled);
                Assert.False(Get<Border>(w, "groupBox_oamDisplay").IsEnabled);
                Assert.Equal("", Get<TextBox>(w, "textBox_oamOffset").Text);
                HeadlessTestHelper.Screenshot(w, ShotDir + "FormOam-empty.png");

                // Go with garbage -> errors, still empty
                Get<TextBox>(w, "textBox_imageOffset").Text = "ZZZ";
                Press(Get<Button>(w, "button_imageGo"));
                Assert.NotEmpty(ui.Messages);
                w.Close();
            });
        }
        finally { ui.Restore(); }
    }
}

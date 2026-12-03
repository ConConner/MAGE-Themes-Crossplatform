using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using mage.Data;
using mage.Platform;
using mage.UI;
using System;
using System.IO;
using System.Linq;
using Xunit;

namespace mage.Desktop.Tests.WpTools;

public class TestRoomHelpTests
{
    /// <summary>Points the Core <c>Test</c> class to a temp folder and a fake emulator (a script that does nothing) so nothing real is launched.</summary>
    private sealed class TestSetup : IDisposable
    {
        public string Dir = ToolsTestUtil.TempDir();
        private readonly string oldPath, oldEmu, oldTestPath;
        private readonly System.Collections.Generic.List<string> oldEmus;

        public TestSetup()
        {
            var cfg = AppState.Config;
            oldPath = cfg.TestRomPath; oldEmu = cfg.SelectedEmulatorPath; oldEmus = cfg.EmulatorPaths.ToList(); oldTestPath = cfg.TestRomPath;
            string emu = Path.Combine(Dir, "fake-emulator.sh");
            File.WriteAllText(emu, "#!/bin/sh\nexit 0\n");
            if (!OperatingSystem.IsWindows()) File.SetUnixFileMode(emu, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);
            cfg.TestRomPath = Dir;
            cfg.SelectedEmulatorPath = emu;
            cfg.EmulatorPaths = new() { emu };
        }

        public string TestRom => Path.Combine(Dir, "test.gba");

        public void Dispose()
        {
            var cfg = AppState.Config;
            cfg.TestRomPath = oldPath; cfg.SelectedEmulatorPath = oldEmu; cfg.EmulatorPaths = oldEmus;
            try { Directory.Delete(Dir, true); } catch { }
        }
    }

    private static FormMain MainFor(int area, int room, string romPath)
    {
        // the real window opens the ROM file like a user would (sets filename, loads the room)
        var main = new FormMain { SkipUnsavedChangesPrompt = true };
        main.Show();
        main.OpenROM(romPath);
        main.JumpToRoom(area, room);
        return main;
    }

    [AvaloniaFact]
    public void TestRoomWritesTheTestRomLikeCore()
    {
        HeadlessTestHelper.WithRom(romPath =>
        {
            TestUtil.CloseAllWindows();
            ToolsTestUtil.Light();
            using var setup = new TestSetup();
            byte[] original = ToolsTestUtil.Snapshot();
            FormMain main = MainFor(0, 1, romPath);

            var save = new sRamZm { CurrentEnergy = 150, MaxEnergy = 199, CurrentMissiles = 20, MaxMissiles = 30, xPos = 7, yPos = 5, DebugMenu = false };
            var form = new FormTestRoom(main, save);
            form.Show();
            HeadlessTestHelper.Pump();
            ToolsTestUtil.Shot(form, "FormTestRoom-light");
            ToolsTestUtil.Dark();
            ToolsTestUtil.Shot(form, "FormTestRoom-dark");
            ToolsTestUtil.Light();

            // values of the save are shown
            Assert.Equal("150", form.FindControl<TextBox>("txb_energy_cur").Text);
            Assert.Equal("199", form.FindControl<TextBox>("txb_energy_max").Text);
            Assert.Equal(Hex.ToString(7), form.FindControl<TextBox>("textBox_xPos").Text);
            Assert.False(form.FindControl<PictureBoxInterpolation>("chb_debug").Checked);
            Assert.False(form.FindControl<PictureBoxInterpolation>("chb_ice").Checked);

            // toggle some items by "clicking" them, change values
            form.FindControl<PictureBoxInterpolation>("chb_ice").PerformClick();
            form.FindControl<PictureBoxInterpolation>("chb_bombs").PerformClick();
            form.FindControl<PictureBoxInterpolation>("chb_morph").PerformClick();
            form.FindControl<PictureBoxInterpolation>("chb_gravity").PerformClick();
            form.FindControl<PictureBoxInterpolation>("chb_debug").PerformClick();
            form.FindControl<ComboBox>("cbb_suit_type").SelectedIndex = 1;   // fully powered suit
            form.FindControl<TextBox>("txb_supers_cur").Text = "4";
            form.FindControl<TextBox>("txb_power_max").Text = "9";
            form.FindControl<TextBox>("textBox_xPos").Text = Hex.ToString(9);
            HeadlessTestHelper.Pump();
            Assert.True(form.FindControl<PictureBoxInterpolation>("chb_ice").Checked);
            ToolsTestUtil.Shot(form, "FormTestRoom-items");

            // play: the test ROM is written (and the fake emulator started), the dialog closes
            Assert.False(File.Exists(setup.TestRom));
            form.button_go_Click(null, EventArgs.Empty);
            HeadlessTestHelper.Pump();
            Assert.Equal(DialogResult.OK, form.DialogResult);
            Assert.True(File.Exists(setup.TestRom), "test.gba was written");
            byte[] viaDialog = File.ReadAllBytes(setup.TestRom);
            string copy = Path.Combine(setup.Dir, "via-dialog.gba");
            File.Move(setup.TestRom, copy);

            // the ROM in memory is restored afterwards
            Assert.Equal(original, ToolsTestUtil.Snapshot());
            // the state of the save follows the toggles
            Assert.True(save.BeamBombs.HasFlag(BeamBombs.IceBeam) && save.BeamBombs.HasFlag(BeamBombs.Bombs));
            Assert.True(save.Items.HasFlag(Items.MorphBall) && save.Items.HasFlag(Items.GravitySuit));
            Assert.Equal(Suit.FullPower, save.Suit);
            Assert.Equal(4, save.CurrentSupers);
            Assert.Equal(9, save.MaxPowerBombs);

            // the same through Core
            var coreSave = new sRamZm
            {
                CurrentEnergy = 150, MaxEnergy = 199, CurrentMissiles = 20, MaxMissiles = 30, CurrentSupers = 4, MaxPowerBombs = 9,
                BeamBombs = BeamBombs.IceBeam | BeamBombs.Bombs, Items = Items.MorphBall | Items.GravitySuit, Suit = Suit.FullPower,
            };
            Test.Room(main, true, 9, 5, coreSave);
            Assert.True(File.Exists(setup.TestRom));
            Assert.Equal(File.ReadAllBytes(setup.TestRom), viaDialog);
            Assert.True(ToolsTestUtil.CountDifferences(original, viaDialog) > 0);
            Assert.Equal(original.Length, viaDialog.Length);
        });
    }

    [AvaloniaFact]
    public void TestRoomRejectsInvalidValuesWithoutWritingARom()
    {
        HeadlessTestHelper.WithRom(romPath =>
        {
            TestUtil.CloseAllWindows();
            using var setup = new TestSetup();
            FormMain main = MainFor(0, 1, romPath);
            var form = new FormTestRoom(main);
            form.Show();
            HeadlessTestHelper.Pump();
            form.FindControl<TextBox>("textBox_xPos").Text = "zz";

            string message = null;
            TestUtil.WhenShown<MessageBoxWindow>(w => { message = w.Title; MageDialog.Click(w.Buttons[0]); });
            form.button_go_Click(null, EventArgs.Empty);
            HeadlessTestHelper.Pump();
            Assert.Equal("Error", message);
            Assert.False(File.Exists(setup.TestRom));
            Assert.Equal(DialogResult.None, form.DialogResult);
            Assert.Equal(16, Hex.radix);
            form.Close();
        });
    }

    [AvaloniaFact]
    public void TestRoomFusionOpensAndTogglesItems()
    {
        HeadlessTestHelper.WithRom(() =>
        {
            TestUtil.CloseAllWindows();
            ToolsTestUtil.Light();
            FormMain main = ToolsTestUtil.MainWithRoom(0, 1);
            var save = new sRamMf { CurrentEnergy = 299, MaxEnergy = 399, SecurityHatchLevel = SecurityHatchLevel.Level2, EventCounter = 0x12, DebugMenu = true };
            save.BeamStatus |= BeamStatus.IceBeam;
            var form = new FormTestRoomFusion(main, save) { Width = 720, Height = 552 };
            form.Show();
            HeadlessTestHelper.Pump();
            ToolsTestUtil.Shot(form, "FormTestRoomFusion-light");
            ToolsTestUtil.Dark();
            ToolsTestUtil.Shot(form, "FormTestRoomFusion-dark");
            ToolsTestUtil.Light();

            Assert.Equal("299", form.FindControl<TextBox>("txb_energy_cur").Text);
            Assert.Equal(Hex.ToString(0x12), form.FindControl<TextBox>("textBox_event").Text);
            Assert.Equal(2, form.FindControl<ComboBox>("cbb_lock_level").SelectedIndex);
            Assert.True(form.FindControl<PictureBoxInterpolation>("chb_debug").Checked);
            Assert.True(form.FindControl<PictureBoxInterpolation>("chb_ice").Checked);

            // the value boxes keep their game colours (and so hide the values on the picture) while hovered or focused, and are 23 high
            var energy = form.FindControl<TextBox>("txb_energy_cur");
            var missile = form.FindControl<TextBox>("txb_missile_max");
            Assert.Equal(23, energy.Bounds.Height);
            energy.Focus();
            var hover = Avalonia.VisualExtensions.TranslatePoint(missile, new Avalonia.Point(missile.Bounds.Width - 4, 4), form)!.Value;
            Avalonia.Headless.HeadlessWindowExtensions.MouseMove(form, hover);
            byte[] px = RenderUtil.Capture(form, out int pw, out _);
            Assert.True(missile.IsPointerOver);
            var focusedPx = Avalonia.VisualExtensions.TranslatePoint(energy, new Avalonia.Point(4, 4), form)!.Value;
            Assert.Equal(System.Drawing.Color.FromArgb(0x21, 0x21, 0x4A), RenderUtil.PixelAt(px, pw, (int)focusedPx.X, (int)focusedPx.Y));
            Assert.Equal(System.Drawing.Color.FromArgb(0x21, 0x21, 0x4A), RenderUtil.PixelAt(px, pw, (int)hover.X, (int)hover.Y));

            form.FindControl<PictureBoxInterpolation>("chb_ice").PerformClick();
            Assert.False(save.BeamStatus.HasFlag(BeamStatus.IceBeam));
            form.FindControl<PictureBoxInterpolation>("chb_wave").PerformClick();
            form.FindControl<PictureBoxInterpolation>("chb_diffusion").PerformClick();
            form.FindControl<PictureBoxInterpolation>("chb_gravity").PerformClick();
            form.FindControl<PictureBoxInterpolation>("chb_debug").PerformClick();
            form.FindControl<ComboBox>("cbb_lock_level").SelectedIndex = 5;
            Assert.True(save.BeamStatus.HasFlag(BeamStatus.WaveBeam));
            Assert.True(save.MissileBombStatus.HasFlag(MissileBombStatus.DiffusionMissiles));
            Assert.True(save.SuitMiscStatus.HasFlag(SuitMiscStatus.GravitySuit));
            Assert.False(save.DebugMenu);
            Assert.Equal(SecurityHatchLevel.NoHatches, save.SecurityHatchLevel);
            form.Close();
        });
    }

    [AvaloniaFact]
    public void HelpViewerExtractsTheDocsAndOpensPagesAndAnchors()
    {
        TestUtil.CloseAllWindows();
        ToolsTestUtil.Light();
        string dir = ToolsTestUtil.TempDir();
        var oldCache = Tools.HelpViewer.CacheDirectory;
        var oldLaunch = Tools.HelpViewer.LaunchOverride;
        var urls = new System.Collections.Generic.List<string>();
        try
        {
            Tools.HelpViewer.CacheDirectory = dir;
            Tools.HelpViewer.LaunchOverride = u => { urls.Add(u); return true; };

            var viewer = new Tools.HelpViewer();
            viewer.Show();
            HeadlessTestHelper.Pump();
            ToolsTestUtil.Shot(viewer, "HelpViewer-light");

            // the constructor opened the main document
            Assert.Single(urls);
            Assert.EndsWith("/doc.html", urls[0]);
            foreach (string f in new[] { "doc.html", "technical.html", "legacy.html" })
            {
                string path = Path.Combine(dir, f);
                Assert.True(File.Exists(path), f);
                string html = File.ReadAllText(path);
                Assert.Contains("<style>", html);          // theme css injected
                Assert.Contains("</html>", html, StringComparison.OrdinalIgnoreCase);
                Assert.StartsWith(FormMain.LoadAssemblyResourceAsString("mage.Docs." + f).Substring(0, 200), html.Substring(0, 200));
            }
            Assert.Contains(Hex_(Tools.HelpViewer.CurrentTheme.BackgroundColor), File.ReadAllText(Path.Combine(dir, "doc.html")), StringComparison.OrdinalIgnoreCase);

            // a page + anchor
            urls.Clear();
            var viewer2 = new Tools.HelpViewer("technical.html", "graphics-format");
            Assert.Equal(new[] { new Uri(Path.Combine(dir, "technical.html")).AbsoluteUri + "#graphics-format" }, urls);
            Assert.Contains("id=\"graphics-format\"", File.ReadAllText(Path.Combine(dir, "technical.html")));

            // unknown pages can't escape the cache folder
            Assert.Equal(new Uri(Path.Combine(dir, "doc.html")).AbsoluteUri, Tools.HelpViewer.GetPageUrl("../../etc/passwd"));

            // menu / buttons
            urls.Clear();
            viewer.RaiseClick(viewer.FindControl<MenuItem>("technicalInformationToolStripMenuItem"));
            viewer.RaiseClick(viewer.FindControl<Button>("button_legacy"));
            Assert.Equal(2, urls.Count);
            Assert.EndsWith("/technical.html", urls[0]);
            Assert.EndsWith("/legacy.html", urls[1]);
            viewer.Close(); viewer2.Close();
        }
        finally
        {
            Tools.HelpViewer.CacheDirectory = oldCache;
            Tools.HelpViewer.LaunchOverride = oldLaunch;
            try { Directory.Delete(dir, true); } catch { }
        }
    }

    private static string Hex_(System.Drawing.Color c) => $"#{c.R:X2}{c.G:X2}{c.B:X2}";
}

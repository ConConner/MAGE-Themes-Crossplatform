using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using mage.Platform;
using mage.Tweaks;
using mage.Tweaks.ParameterControls;
using mage.UI;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Xunit;
using static mage.Desktop.Tests.WpOptions.OptionsTestUtil;

namespace mage.Desktop.Tests.WpOptions;

public class FormTweaksTests
{
    private const int PatchOffset = 0x7F0000;   // unused area of the Zero Mission ROM (free space)

    private const string TweakJson = """
    {
      "Name": "Test Tweak",
      "Author": "MAGE tests",
      "Description": "Writes the three parameter values.",
      "Parameters": [
        { "Name": "speed", "DisplayName": "Speed", "Description": "How fast", "Type": "Value", "Options": ["0", "255"] },
        { "Name": "mode", "DisplayName": "Mode", "Type": "Selection", "Options": ["Slow", "2", "Fast", "7"] },
        { "Name": "flag", "DisplayName": "Enabled", "Type": "Toggle", "Options": ["0", "1"] }
      ],
      "Patches": [
        { "Offset": "8323072", "Data": ["speed", "mode", "flag", "171"] }
      ]
    }
    """;

    private static byte[] Bytes(int offset, int len) => Enumerable.Range(0, len).Select(i => ROM.Stream.Read8(offset + i)).ToArray();

    [AvaloniaFact]
    public void ImportApplyAndRevertMatchTheCoreResult()
    {
        HeadlessTestHelper.WithRom(() =>
        {
            TestUtil.CloseAllWindows();
            var savedTweaks = TweakManager.ProjectTweaks;
            TweakManager.ProjectTweaks = new List<Tweak>();
            byte[] backup = ROM.BackupData();
            string dir = Path.Combine(Path.GetTempPath(), "mage-tweak-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(dir);
            string file = Path.Combine(dir, "test.mtw");
            File.WriteAllText(file, TweakJson);
            try
            {
                byte[] original = Bytes(PatchOffset, 4);

                // ---- Core: apply the same parameter values directly
                Tweak core = System.Text.Json.JsonSerializer.Deserialize<Tweak>(TweakJson);
                core.Parameters[0].Value = 0x1A;
                core.Parameters[1].Value = 7;
                core.Parameters[2].Value = 1;
                Assert.True(TweakValidation.Validate(core));
                core.Apply(ROM.Stream);
                Assert.True(core.Applied);
                byte[] expected = Bytes(PatchOffset, 4);
                Assert.Equal(new byte[] { 0x1A, 7, 1, 171 }, expected);
                ROM.RestoreData(backup);
                ROM.ResetEditedLists();
                Assert.Equal(original, Bytes(PatchOffset, 4));

                // ---- UI
                var form = new FormTweaks();
                form.OpenFilesOverride = () => new[] { file, Path.Combine(dir, "does-not-exist.mtw") };
                form.Show();
                HeadlessTestHelper.Pump();
                var list = Find<ListBox>(form, "lst_tweaks");
                Assert.Empty(list.Items);
                Assert.False(Find<Control>(form, "grp_properties").IsVisible);

                // import (the missing file shows an error message box that is dismissed)
                TestUtil.WhenShown<MessageBoxWindow>(w => MageDialog.Click(w.Buttons[0]));
                Click(Find<MenuItem>(form, "btn_import"));
                Assert.Single(TweakManager.ProjectTweaks);
                Assert.Single(list.Items);
                Light();
                Shot(form, "FormTweaks-list-light");

                list.SelectedIndex = 0;
                HeadlessTestHelper.Pump();
                Assert.True(Find<Control>(form, "grp_properties").IsVisible);
                Assert.Equal("Test Tweak", Find<TextBlock>(form, "lbl_name").Text);
                Assert.Equal("MAGE tests", Find<TextBlock>(form, "lbl_author").Text);
                Assert.Equal("Writes the three parameter values.", Find<TextBox>(form, "txb_description").Text);
                var panel = Find<StackPanel>(form, "pnl_parameters");
                Assert.IsType<TweakParameterValue>(panel.Children[0]);
                Assert.IsType<TweakParameterSelection>(panel.Children[1]);
                Assert.IsType<TweakParameterToggle>(panel.Children[2]);
                Assert.Equal("How fast", ToolTip.GetTip(panel.Children[0]));
                Assert.Equal("Apply", Find<Button>(form, "btn_applyRevert").Content);

                // applying without values is refused by the Core validation / "missing values" check: ROM stays unchanged
                var tweak = TweakManager.ProjectTweaks[0];
                TestUtil.WhenShown<MessageBoxWindow>(w => MageDialog.Click(w.Buttons[0]));
                Click(Find<Button>(form, "btn_applyRevert"));
                Assert.False(tweak.Applied);
                Assert.Equal(original, Bytes(PatchOffset, 4));
                TestUtil.CloseAllWindows();
                form = new FormTweaks();
                form.Show();
                HeadlessTestHelper.Pump();
                list = Find<ListBox>(form, "lst_tweaks");
                list.SelectedIndex = 0;
                HeadlessTestHelper.Pump();
                panel = Find<StackPanel>(form, "pnl_parameters");

                // fill the parameters like a user
                var valueBox = Find<TextBox>(panel.Children[0], "txb_value");
                valueBox.Text = Hex.ToString(0x1A);
                Assert.Equal(0x1A, tweak.Parameters[0].Value);
                valueBox.Text = "zz";   // invalid text clears the value
                Assert.Null(tweak.Parameters[0].Value);
                valueBox.Text = Hex.ToString(0x1A);
                Find<ComboBox>(panel.Children[1], "cbb_value").SelectedIndex = 1;   // "Fast" = 7
                Assert.Equal(7, tweak.Parameters[1].Value);
                Find<CheckBox>(panel.Children[2], "chb_value").IsChecked = true;
                Assert.Equal(1, tweak.Parameters[2].Value);
                Shot(form, "FormTweaks-parameters-light");
                Dark();
                Shot(form, "FormTweaks-parameters-dark");
                Light();

                // apply -> same bytes as the Core call
                Click(Find<Button>(form, "btn_applyRevert"));
                Assert.True(tweak.Applied);
                Assert.Equal(expected, Bytes(PatchOffset, 4));
                Assert.Equal("Revert", Find<Button>(form, "btn_applyRevert").Content);
                Assert.False(Find<StackPanel>(form, "pnl_parameters").IsEnabled);
                Shot(form, "FormTweaks-applied-light");

                // revert -> original bytes
                Click(Find<Button>(form, "btn_applyRevert"));
                Assert.False(tweak.Applied);
                Assert.Equal(original, Bytes(PatchOffset, 4));

                // delete (confirmed) removes it from the project
                TestUtil.WhenShown<MessageBoxWindow>(w => MageDialog.Click(w.Buttons[0]));
                Click(Find<Button>(form, "btn_delete"));
                Assert.Empty(TweakManager.ProjectTweaks);
                Assert.Empty(list.Items);
                form.Close();
            }
            finally
            {
                TestUtil.CloseAllWindows();
                ROM.RestoreData(backup);
                ROM.ResetEditedLists();
                TweakManager.ProjectTweaks = savedTweaks;
                Directory.Delete(dir, true);
            }
        });
    }

    [AvaloniaFact]
    public void MalformedSelectionParameterDoesNotThrow()
    {
        TestUtil.CloseAllWindows();
        TestUtil.WhenShown<MessageBoxWindow>(w => MageDialog.Click(w.Buttons[0]));
        var c = new TweakParameterSelection(new TweakParameter { Type = ParameterType.Selection, Options = new[] { "odd" } });
        Assert.False(c.IsEnabled);
        TestUtil.CloseAllWindows();
    }
}

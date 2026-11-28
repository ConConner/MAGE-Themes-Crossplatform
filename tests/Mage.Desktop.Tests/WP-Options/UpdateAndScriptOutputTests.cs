using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using mage.Compiling;
using mage.Platform;
using mage.Properties;
using mage.Updates;
using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading;
using Xunit;
using static mage.Desktop.Tests.WpOptions.OptionsTestUtil;

namespace mage.Desktop.Tests.WpOptions;

public class UpdateAndScriptOutputTests
{
    [AvaloniaFact]
    public void UpdateDialogShowsTheVersionAndOpensTheReleasePages()
    {
        TestUtil.CloseAllWindows();
        var opened = new System.Collections.Generic.List<string>();
        FormUpdateAvailable.OpenUrlOverride = opened.Add;
        var saved = Settings.Default.updateCheckIgnoreVersions;
        try
        {
            Settings.Default.updateCheckIgnoreVersions = new System.Collections.Specialized.StringCollection();
            var form = new FormUpdateAvailable("9.9.9", "https://example.invalid/mage.zip");
            form.Show();
            HeadlessTestHelper.Pump();
            Assert.Equal("MAGE X Themes 9.9.9", Find<TextBlock>(form, "label_mageVersion").Text);
            Assert.Contains("Version 9.9.9 of MAGE X Themes is now available", Find<TextBox>(form, "textBox_description").Text);
            Assert.True(Find<Button>(form, "button_skip").IsVisible);
            Light();
            Shot(form, "FormUpdateAvailable-light");
            Dark();
            Shot(form, "FormUpdateAvailable-dark");
            Light();

            Click(Find<Button>(form, "button_download"));
            Assert.Equal(new[] { "https://example.invalid/mage.zip" }, opened);
            Assert.False(form.IsVisible);

            form = new FormUpdateAvailable("9.9.9", "https://example.invalid/mage.zip");
            form.Show();
            Click(Find<Button>(form, "button_viewPage"));
            Assert.Equal("https://github.com/ConConner/MAGE-Themes-Crossplatform/releases/latest", opened.Last());

            form = new FormUpdateAvailable("9.9.9", "https://example.invalid/mage.zip");
            form.Show();
            Click(Find<Button>(form, "button_skip"));
            Assert.Contains("9.9.9", Settings.Default.updateCheckIgnoreVersions.Cast<string>());
            Assert.False(form.IsVisible);

            form = new FormUpdateAvailable("9.9.9", "u", hideSkip: true);
            form.Show();
            Assert.False(Find<Button>(form, "button_skip").IsVisible);
            Click(Find<Button>(form, "button_dismiss"));
            Assert.False(form.IsVisible);
        }
        finally
        {
            FormUpdateAvailable.OpenUrlOverride = null;
            Settings.Default.updateCheckIgnoreVersions = saved;
        }
    }

    private static string WriteScript(string dir, string name, string body)
    {
        string path = Path.Combine(dir, name);
        File.WriteAllText(path, "#!/bin/sh\n" + body);
        if (!OperatingSystem.IsWindows()) File.SetUnixFileMode(path, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);
        return path;
    }

    private static void WaitFor(FormScriptOutput form)
    {
        var sw = Stopwatch.StartNew();
        while (!form.ScriptTask.IsCompleted && sw.Elapsed < TimeSpan.FromSeconds(20))
        {
            Thread.Sleep(10);
            HeadlessTestHelper.Pump();
        }
        Assert.True(form.ScriptTask.IsCompleted, "script did not finish");
        HeadlessTestHelper.Pump();
    }

    [AvaloniaFact]
    public void ScriptOutputStreamsTheOutputAndReturnsTheNewRom()
    {
        if (OperatingSystem.IsWindows()) return;
        TestUtil.CloseAllWindows();
        string dir = Path.Combine(Path.GetTempPath(), "mage-script-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        try
        {
            string rom = Path.Combine(dir, "temp.gba");
            File.WriteAllBytes(rom, new byte[] { 1, 2, 3 });
            string output = Path.Combine(dir, "built.gba");
            string script = WriteScript(dir, "ok.sh", $"echo building \"$1\"\necho second line\ncp \"$1\" \"{output}\"\necho \"{output}\"\n");

            var form = new FormScriptOutput(script, rom);
            form.Show();   // Opened -> RunScript
            HeadlessTestHelper.Pump();
            WaitFor(form);
            string text = Find<TextBox>(form, "txb_output").Text;
            Assert.Contains($"> building {rom}", text);
            Assert.Contains("> second line", text);
            Assert.Equal(DialogResult.OK, form.DialogResult);
            Assert.Equal(output, form.NewOutputPath);
            Assert.False(form.IsVisible);
        }
        finally { TestUtil.CloseAllWindows(); Directory.Delete(dir, true); }
    }

    [AvaloniaFact]
    public void FailedScriptShowsTheErrorAndCanContinueWithTheOriginalRom()
    {
        if (OperatingSystem.IsWindows()) return;
        HeadlessTestHelper.WithRom(() =>
        {
            TestUtil.CloseAllWindows();
            string dir = Path.Combine(Path.GetTempPath(), "mage-script-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(dir);
            bool ignore = Version.ProjectConfig.CompilationIgnoreErrors;
            try
            {
                Version.ProjectConfig.CompilationIgnoreErrors = false;
                string script = WriteScript(dir, "fail.sh", "echo about to fail\necho boom 1>&2\nexit 3\n");
                var form = new FormScriptOutput(script, Path.Combine(dir, "temp.gba"));
                form.Show();
                HeadlessTestHelper.Pump();
                WaitFor(form);
                string text = Find<TextBox>(form, "txb_output").Text;
                Assert.Contains("> about to fail", text);
                Assert.Contains("[error] boom", text);
                Assert.Contains("[FAIL] exit 3: boom", text);
                Assert.True(Find<Border>(form, "pnl_error").IsVisible);
                Assert.True(form.IsVisible);   // waits for the user
                Light();
                Shot(form, "FormScriptOutput-failed-light");
                Dark();
                Shot(form, "FormScriptOutput-failed-dark");
                Light();
                Click(Find<Button>(form, "btn_launchAnyways"));
                Assert.Equal(DialogResult.OK, form.DialogResult);
                Assert.Null(form.NewOutputPath);

                // with "ignore errors" the dialog continues on its own
                Version.ProjectConfig.CompilationIgnoreErrors = true;
                form = new FormScriptOutput(script, Path.Combine(dir, "temp.gba"));
                form.Show();
                HeadlessTestHelper.Pump();
                WaitFor(form);
                Assert.Equal(DialogResult.OK, form.DialogResult);
                Assert.Null(form.NewOutputPath);

                // cancelling a running script kills it
                Version.ProjectConfig.CompilationIgnoreErrors = false;
                string slow = WriteScript(dir, "slow.sh", "echo started\nsleep 30\n");
                form = new FormScriptOutput(slow, Path.Combine(dir, "temp.gba"));
                form.Show();
                HeadlessTestHelper.Pump();
                var sw = Stopwatch.StartNew();
                while (!(Find<TextBox>(form, "txb_output").Text ?? "").Contains("started") && sw.Elapsed < TimeSpan.FromSeconds(10)) { Thread.Sleep(10); HeadlessTestHelper.Pump(); }
                Click(Find<Button>(form, "btn_cancel"));
                Assert.Equal(DialogResult.Cancel, form.DialogResult);
                WaitFor(form);
                Assert.Null(form.NewOutputPath);
            }
            finally { Version.ProjectConfig.CompilationIgnoreErrors = ignore; TestUtil.CloseAllWindows(); Directory.Delete(dir, true); }
        });
    }

    [AvaloniaFact]
    public void ScriptOutputHookReachesTheDialog()
    {
        // CoreHooks: ScriptOutputHook.Run(script, rom) shows FormScriptOutput modally and returns its result
        mage.UI.CoreHooks.Install();
        if (OperatingSystem.IsWindows() || ScriptOutputHook.ShowScriptOutput == null) return;
        TestUtil.CloseAllWindows();
        string dir = Path.Combine(Path.GetTempPath(), "mage-script-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        try
        {
            string rom = Path.Combine(dir, "temp.gba");
            File.WriteAllBytes(rom, new byte[] { 9 });
            string script = WriteScript(dir, "ok.sh", $"echo \"{rom}\"\n");
            ScriptOutputResult result = ScriptOutputHook.Run(script, rom);
            Assert.Equal(DialogResult.OK, result.Result);
            Assert.Equal(rom, result.NewOutputPath);
        }
        finally { TestUtil.CloseAllWindows(); Directory.Delete(dir, true); }
    }
}

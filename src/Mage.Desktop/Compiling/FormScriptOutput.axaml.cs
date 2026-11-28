using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Threading;
using mage.Platform;
using mage.UI;
using System;
using System.Threading;

namespace mage.Compiling;

/// <summary>
/// Shows the output of the project's compilation script while it runs (<see cref="ScriptExecutor"/>); closes with <c>OK</c> and
/// <see cref="NewOutputPath"/> when the script succeeded, offers "Continue with original ROM" when it failed
/// (port of <c>mage/Compiling/FormScriptOutput.cs</c>).
/// </summary>
public partial class FormScriptOutput : MageDialog
{
    public string NewOutputPath { get; private set; } = null;

    private CancellationTokenSource cts = new CancellationTokenSource();
    private string scriptPath;
    private string tempRomPath;
    private bool scriptFinished = false;

    public FormScriptOutput() : this("", "") { }

    public FormScriptOutput(string scriptPath, string tempRomPath)
    {
        InitializeComponent();

        this.scriptPath = scriptPath;
        this.tempRomPath = tempRomPath;

        btn_launchAnyways.Click += btn_launchAnyways_Click;
        btn_cancel.Click += btn_cancel_Click;
        Opened += FormScriptOutput_Shown;
        Closing += FormScriptOutput_FormClosing;
    }

    /// <summary>The task of the running script (tests await it).</summary>
    public System.Threading.Tasks.Task ScriptTask { get; private set; } = System.Threading.Tasks.Task.CompletedTask;

    public async void RunScript()
    {
        var tcs = new System.Threading.Tasks.TaskCompletionSource();
        ScriptTask = tcs.Task;
        try { await RunScriptCore(); }
        finally { tcs.TrySetResult(); }
    }

    private async System.Threading.Tasks.Task RunScriptCore()
    {
        using var scriptRunner = new ScriptExecutor(scriptPath, null, logFromAnyThread);

        ScriptResult result;
        try
        {
            result = await scriptRunner.ExecuteAsync(tempRomPath, cts.Token);
        }
        catch (OperationCanceledException)
        {
            return; // user cancelled / closed the window, nothing left to update
        }
        catch (Exception ex)
        {
            // PORT-NOTE: e.g. a script that cannot be started (missing interpreter / not executable); the original let the exception escape from the async void
            result = new ScriptResult { Success = false, ExitCode = -1, Error = ex.Message };
        }

        // let the lines that were posted from the process threads reach the output box before the result is evaluated (the dialog may close right away)
        await Dispatcher.UIThread.InvokeAsync(() => { }, DispatcherPriority.Background);

        scriptFinished = true;

        // The window may have been closed while the script was finishing
        if (IsDisposed) return;

        if (result.Success)
        {
            NewOutputPath = result.OutputRomPath;
            DialogResult = DialogResult.OK;
        }
        else
        {
            log($"[FAIL] exit {result.ExitCode}: {result.Error}");
            pnl_error.IsVisible = true;
            if (Version.ProjectConfig.CompilationIgnoreErrors) btn_launchAnyways_Click(null, null);
        }
    }

    private void log(string message)
    {
        if (IsDisposed) return;
        txb_output.Text = (txb_output.Text ?? "") + message + Environment.NewLine;
        txb_output.CaretIndex = txb_output.Text.Length;   // follow the output (AppendText scrolled to the end)
    }

    /// <summary>
    /// Called from process output threads. Posts to the UI thread without blocking
    /// and ignores lines that arrive after the window has been closed.
    /// </summary>
    private void logFromAnyThread(string message)
    {
        if (IsDisposed) return;
        Dispatcher.UIThread.Post(() => log(message));
    }

    private void Cancel()
    {
        cts.Cancel();
        DialogResult = DialogResult.Cancel;
    }

    private void btn_launchAnyways_Click(object sender, RoutedEventArgs e)
    {
        NewOutputPath = null;
        DialogResult = DialogResult.OK;
    }

    private void btn_cancel_Click(object sender, RoutedEventArgs e)
    {
        Cancel();
    }

    private void FormScriptOutput_Shown(object sender, EventArgs e) => RunScript();

    private void FormScriptOutput_FormClosing(object sender, WindowClosingEventArgs e)
    {
        // Only abort a script that is still running. Once it has finished, the
        // DialogResult set by RunScript (OK) must not be overwritten with Cancel.
        if (!scriptFinished) cts.Cancel();
    }
}

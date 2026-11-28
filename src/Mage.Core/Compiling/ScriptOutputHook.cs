using mage.Platform;
using System;
using System.Threading;

namespace mage.Compiling;

/// <summary>Result of running the project compilation script (what FormScriptOutput exposed in the original).</summary>
public readonly record struct ScriptOutputResult(DialogResult Result, string? NewOutputPath);

/// <summary>
/// UI hook: the desktop installs <see cref="ShowScriptOutput"/> to show its script output window
/// (FormScriptOutput(scriptPath, tempRomPath).ShowDialog(); returns DialogResult + NewOutputPath).
/// Without a UI the script is simply executed and its result evaluated.
/// </summary>
public static class ScriptOutputHook
{
    /// <summary>Parameters: scriptPath, tempRomPath. Must block until the dialog is closed.</summary>
    public static Func<string, string, ScriptOutputResult>? ShowScriptOutput { get; set; }

    public static ScriptOutputResult Run(string scriptPath, string tempRomPath)
    {
        if (ShowScriptOutput != null) return ShowScriptOutput(scriptPath, tempRomPath);

        // headless fallback
        using var runner = new ScriptExecutor(scriptPath, null, line => Console.Error.WriteLine(line));
        ScriptResult result = runner.ExecuteAsync(tempRomPath, CancellationToken.None).GetAwaiter().GetResult();
        if (result.Success) return new ScriptOutputResult(DialogResult.OK, result.OutputRomPath);
        Console.Error.WriteLine($"[FAIL] exit {result.ExitCode}: {result.Error}");
        return Version.ProjectConfig.CompilationIgnoreErrors
            ? new ScriptOutputResult(DialogResult.OK, null)
            : new ScriptOutputResult(DialogResult.Cancel, null);
    }
}

using Avalonia.Threading;
using mage.Platform;
using mage.UI;
using System;
using System.Reflection;
using Xunit.Sdk;

// Every test starts and ends with a clean slate (see CleanSlateAttribute).
[assembly: mage.Desktop.Tests.CleanSlate]

namespace mage.Desktop.Tests;

/// <summary>
/// xUnit v2 runs the test classes in a different (random) order every run, and the headless tests share process wide state (open windows, <c>Ui.Services</c>, the file
/// dialog hook). Without this attribute an editor window left open by one test is visible to the next one: <c>FormMain.UpdateEditors()</c> calls <c>UpdateEditor()</c> on it
/// (it may be an editor for a ROM state that no longer exists), and closing a dirty one asks "save changes?" through the real message box, which blocks the whole run forever.
/// Before and after each UI test: close every window (questions answered "No", see <see cref="TestUtil.CloseAllWindows"/>), put the real UI services and the file dialog hook back.
/// </summary>
[AttributeUsage(AttributeTargets.Assembly | AttributeTargets.Class | AttributeTargets.Method)]
public sealed class CleanSlateAttribute : BeforeAfterTestAttribute
{
    private static IUiServices realUi;

    public override void Before(MethodInfo methodUnderTest) => Reset();

    public override void After(MethodInfo methodUnderTest) => Reset();

    private static void Reset()
    {
        // plain [Fact]s run on a thread pool thread, the Avalonia ones on the UI thread; only the latter have windows
        if (!Dispatcher.UIThread.CheckAccess()) return;

        if (Ui.Services is AvaloniaUiServices) realUi ??= Ui.Services;
        else if (realUi != null) Ui.Services = realUi;     // a test that failed before it could restore its fake
        FileDialogs.TestHandler = null;

        if (WindowManager.OpenWindows.Count > 0) TestUtil.CloseAllWindows();
    }
}

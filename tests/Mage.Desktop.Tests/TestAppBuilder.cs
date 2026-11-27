using Avalonia;
using Avalonia.Headless;
using mage;
using mage.Desktop.Tests;

[assembly: AvaloniaTestApplication(typeof(TestAppBuilder))]

namespace mage.Desktop.Tests;

public class TestAppBuilder
{
    // Real Skia rendering (UseHeadlessDrawing = false) so Window.CaptureRenderedFrame() returns real pixels.
    public static AppBuilder BuildAvaloniaApp() => AppBuilder.Configure<App>()
        .WithInterFont()
        .UseSkia()
        .UseHeadless(new AvaloniaHeadlessPlatformOptions { UseHeadlessDrawing = false });
}

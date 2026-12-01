namespace EasyRedmineTool.Mobile.Tests;

using Avalonia;
using Avalonia.Headless;

public static class TestAppBuilder
{
    // The real mobile App: same styles and resources as on the phone. Skia renders frames for screenshots.
    public static AppBuilder BuildAvaloniaApp() => AppBuilder.Configure<App>()
        .UseSkia()
        .UseHeadless(new AvaloniaHeadlessPlatformOptions { UseHeadlessDrawing = false });
}

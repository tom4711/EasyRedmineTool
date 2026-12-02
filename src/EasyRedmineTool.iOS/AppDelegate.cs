namespace EasyRedmineTool.iOS;

using Avalonia;
using Avalonia.iOS;
using Avalonia.Logging;

using EasyRedmineTool.Mobile;

using Foundation;

[Register("AppDelegate")]
#pragma warning disable CA1711 // UIKit naming convention.
public partial class AppDelegate : AvaloniaAppDelegate<App>
#pragma warning restore CA1711
{
    protected override AppBuilder CustomizeAppBuilder(AppBuilder builder)
    {
        // Runs before the Avalonia application is initialized.
        App.Platform = new IosPlatform();
        // Binding and property errors go to the device console (xcrun devicectl ... --console), where they are the
        // only hint when a binding works in the simulator but not in the AOT-compiled device build.
        return base.CustomizeAppBuilder(builder)
            .WithInterFont()
            .LogToTextWriter(Console.Out, LogEventLevel.Warning, LogArea.Binding, LogArea.Property);
    }
}

namespace EasyRedmineTool.iOS;

using Avalonia;
using Avalonia.iOS;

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
        return base.CustomizeAppBuilder(builder).WithInterFont();
    }
}

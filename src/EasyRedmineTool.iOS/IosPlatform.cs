namespace EasyRedmineTool.iOS;

using EasyRedmineTool.Core.Configuration;
using EasyRedmineTool.Core.Services.Interfaces;
using EasyRedmineTool.Mobile;

using Foundation;

using UIKit;

internal sealed class IosPlatform : IMobilePlatform
{
    public IosPlatform()
    {
        // Library/Application Support: private to the app, not shown in the Files app, included in device backups.
        var support = NSFileManager.DefaultManager.GetUrls(NSSearchPathDirectory.ApplicationSupportDirectory, NSSearchPathDomain.User)[0].Path!;
        DataDirectory = Path.Combine(support, AppConstants.SettingsAppName);
    }

    public string DataDirectory { get; }

    public ISecretStore? SecretStore { get; } = new KeychainSecretStore();

    public void OpenUrl(string url)
    {
        if (!Uri.TryCreate(url, UriKind.Absolute, out var uri) || (uri.Scheme != Uri.UriSchemeHttps && uri.Scheme != Uri.UriSchemeHttp)) return;
        if (NSUrl.FromString(uri.AbsoluteUri) is not { } nsUrl) return;
        UIApplication.SharedApplication.OpenUrl(nsUrl, new UIApplicationOpenUrlOptions(), completion: null);
    }
}

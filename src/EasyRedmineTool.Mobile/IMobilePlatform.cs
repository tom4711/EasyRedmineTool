namespace EasyRedmineTool.Mobile;

using EasyRedmineTool.Core.Services.Interfaces;

/// <summary>What the native head (iOS) provides to the shared phone UI.</summary>
public interface IMobilePlatform
{
    /// <summary>Directory for the settings file and the ticket cache (not user-visible, backed up by the OS).</summary>
    string DataDirectory { get; }

    /// <summary>Protected storage for the API key. Null keeps it in the settings file (only for previews/tests).</summary>
    ISecretStore? SecretStore { get; }

    void OpenUrl(string url);
}

/// <summary>Fallback used by design-time previews and headless tests.</summary>
internal sealed class FallbackMobilePlatform : IMobilePlatform
{
    public string DataDirectory { get; } = Path.Combine(Path.GetTempPath(), "EasyRedmineTool.Mobile");
    public ISecretStore? SecretStore => null;
    public void OpenUrl(string url) { }
}

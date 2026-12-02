namespace EasyRedmineTool.Core.Api;

/// <summary>
/// The built-in demo: a connection with these values never leaves the device and is served by
/// <see cref="DemoRedmineApiClient"/>. Meant for App Store review and for trying the app without a Redmine server.
/// </summary>
public static class DemoMode
{
    /// <summary>Reserved top-level domain (RFC 2606), so it can never resolve to a real server.</summary>
    public const string BaseUrl = "https://demo.invalid";

    public const string ApiKey = "demo";

    private const string DemoHost = "demo.invalid";

    /// <summary>True for the demo address. Typing just "demo" as the address is accepted too.</summary>
    public static bool IsDemo(string? baseUrl)
    {
        var value = (baseUrl ?? string.Empty).Trim().TrimEnd('/');
        if (value.Length == 0)
        {
            return false;
        }

        if (string.Equals(value, "demo", StringComparison.OrdinalIgnoreCase))
        {
            return true;
        }

        return Uri.TryCreate(value, UriKind.Absolute, out var uri)
            && string.Equals(uri.Host, DemoHost, StringComparison.OrdinalIgnoreCase);
    }
}

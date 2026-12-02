namespace EasyRedmineTool.Core;

using System.Diagnostics;

public static class RedmineLinks
{
    /// <summary>
    /// Opens a URL with the platform's handler. Platforms without shell execution (iOS) replace this at startup.
    /// </summary>
    public static Action<string> UrlOpener { get; set; } = url => Process.Start(new ProcessStartInfo
    {
        FileName = url,
        UseShellExecute = true,
    });

    public static string BuildIssueUrl(string baseUrl, int issueId)
    {
        // The built-in demo has no web pages to open.
        if (string.IsNullOrWhiteSpace(baseUrl) || Api.DemoMode.IsDemo(baseUrl))
        {
            return string.Empty;
        }

        return $"{baseUrl.TrimEnd('/')}/issues/{issueId}";
    }

    public static void OpenIssueInBrowser(string baseUrl, int issueId)
    {
        var url = BuildIssueUrl(baseUrl, issueId);
        if (string.IsNullOrWhiteSpace(url))
        {
            return;
        }

        UrlOpener(url);
    }
}

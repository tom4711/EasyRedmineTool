namespace EasyRedmineTool.Core.Api;

using EasyRedmineTool.Core.Localization;

public sealed class RedmineApiException : Exception
{
    private readonly string? _reasonPhrase;
    private readonly string? _reasonKey;
    private readonly string? _responseBody;
    private readonly string? _detailKey;
    private readonly object[] _detailArgs;

    public RedmineApiException(string endpoint, int statusCode, string? reasonPhrase, string? responseBody = null)
        : this(endpoint, statusCode, reasonPhrase, reasonKey: null, responseBody, detailKey: null, detailArgs: null)
    {
    }

    internal RedmineApiException(
        string endpoint,
        int statusCode,
        string? reasonPhrase,
        string? reasonKey,
        string? responseBody,
        string? detailKey,
        object[]? detailArgs)
        : base(endpoint)
    {
        Endpoint = endpoint;
        StatusCode = statusCode;
        _reasonPhrase = reasonPhrase;
        _reasonKey = reasonKey;
        _responseBody = responseBody;
        _detailKey = detailKey;
        _detailArgs = detailArgs ?? [];
    }

    public string Endpoint { get; }

    public int StatusCode { get; }

    public override string Message
    {
        get
        {
            var reason = _reasonKey is not null ? UiText.Instance[_reasonKey] : _reasonPhrase;
            var body = _detailKey is not null ? UiText.Instance.Get(_detailKey, _detailArgs) : _responseBody;
            return FormatMessage(Endpoint, StatusCode, reason, body);
        }
    }

    private static string FormatMessage(string endpoint, int statusCode, string? reasonPhrase, string? responseBody)
    {
        var summary = $"{UiText.Instance[TextKeys.ApiRequestFailed]} ({statusCode}";
        if (!string.IsNullOrWhiteSpace(reasonPhrase))
        {
            summary += $" {reasonPhrase.Trim()}";
        }

        summary += $"): {endpoint}";

        if (string.IsNullOrWhiteSpace(responseBody))
        {
            return summary;
        }

        var snippet = responseBody.Trim();
        if (snippet.Length > 200)
        {
            snippet = snippet[..200] + "…";
        }

        return $"{summary} — {snippet}";
    }
}

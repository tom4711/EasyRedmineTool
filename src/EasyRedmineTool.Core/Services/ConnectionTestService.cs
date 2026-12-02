namespace EasyRedmineTool.Core.Services;

using EasyRedmineTool.Core.Api;
using EasyRedmineTool.Core.Localization;
using EasyRedmineTool.Core.Models;
using EasyRedmineTool.Core.Services.Interfaces;

using Microsoft.Extensions.Logging;

public class ConnectionTestService(IEasyRedmineApiClient apiClient, ILogger<ConnectionTestService> logger) : IConnectionTestService
{
    private readonly IEasyRedmineApiClient _apiClient = apiClient;
    private readonly ILogger<ConnectionTestService> _logger = logger;

    public async Task<ConnectionTestResult> TestConnectionAsync(ConnectionTestRequest request, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(request.BaseUrl))
        {
            return Result(false, TextKeys.ConnectionBaseUrlMissing);
        }

        if (string.IsNullOrWhiteSpace(request.ApiKey))
        {
            return Result(false, TextKeys.ConnectionApiKeyMissing);
        }

        try
        {
            using var response = await _apiClient.GetCurrentUserAsync(request.BaseUrl, request.ApiKey, cancellationToken);

            return !response.IsSuccessStatusCode
                ? Result(false, TextKeys.ConnectionFailed, (int)response.StatusCode, response.ReasonPhrase ?? string.Empty)
                : Result(true, TextKeys.ConnectionSuccess);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Verbindungstest fehlgeschlagen für {BaseUrl}.", request.BaseUrl);
            return Result(false, TextKeys.ConnectionError, ex.Message);
        }
    }

    private static ConnectionTestResult Result(bool success, string key, params object[] args) => new()
    {
        Success = success,
        Message = UiText.Instance.Get(key, args),
        MessageKey = key,
        MessageArgs = args
    };
}

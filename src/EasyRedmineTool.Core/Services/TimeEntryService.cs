namespace EasyRedmineTool.Core.Services;

using EasyRedmineTool.Core.Api;
using EasyRedmineTool.Core.Localization;
using EasyRedmineTool.Core.Models.TimeEntries;
using EasyRedmineTool.Core.Services.Interfaces;

using Microsoft.Extensions.Logging;

using System.Text.Json;

public class TimeEntryService(
    IEasyRedmineApiClient apiClient,
    ITicketService ticketService,
    ILogger<TimeEntryService> logger) : ITimeEntryService
{
    private readonly IEasyRedmineApiClient _apiClient = apiClient;
    private readonly ITicketService _ticketService = ticketService;
    private readonly ILogger<TimeEntryService> _logger = logger;
    private readonly TimeEntryFormDataCache _formDataCache = new();

    public Task<IReadOnlyList<TimeEntryCustomFieldValueDto>> GetRecentCustomFieldValuesAsync(
        string baseUrl,
        string apiKey,
        int? issueId = null,
        int? projectId = null,
        CancellationToken cancellationToken = default) =>
        _apiClient.GetRecentTimeEntryCustomFieldValuesAsync(baseUrl, apiKey, issueId, projectId, cancellationToken);

    public async Task<IReadOnlyList<TimeEntryActivityDto>> GetActivitiesAsync(
        string baseUrl,
        string apiKey,
        int? issueId = null,
        int? projectId = null,
        CancellationToken cancellationToken = default)
    {
        var cacheKey = TimeEntryFormDataCache.BuildActivitiesKey(baseUrl, apiKey, issueId, projectId);

        try
        {
            return await _formDataCache.GetOrLoadActivitiesAsync(
                cacheKey,
                token => _apiClient.GetTimeEntryActivitiesAsync(baseUrl, apiKey, issueId, projectId, token),
                cancellationToken);
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (RedmineApiException)
        {
            throw;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Zeiteintrag-Aktivitäten konnten nicht geladen werden (Issue {IssueId}, Projekt {ProjectId}).", issueId, projectId);
            return [];
        }
    }

    public async Task<TimeEntryLoadResult> GetMyTimeEntriesAsync(
        string baseUrl,
        string apiKey,
        DateTime from,
        DateTime to,
        CancellationToken cancellationToken = default)
    {
        try
        {
            var entries = await _apiClient.GetAllMyTimeEntriesAsync(baseUrl, apiKey, from, to, cancellationToken);
            return new TimeEntryLoadResult { Success = true, Entries = entries };
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Zeiteinträge konnten nicht geladen werden ({From:yyyy-MM-dd} bis {To:yyyy-MM-dd}).", from, to);
            return new TimeEntryLoadResult
            {
                Success = false,
                Localized = LocalizedMessage.FromKey(TextKeys.TimeEntriesLoadFailed, ex)
            };
        }
    }

    public Task<TimeEntryOperationResult> CreateTimeEntryAsync(
        string baseUrl,
        string apiKey,
        TimeEntryCreateRequest request,
        CancellationToken cancellationToken = default) =>
        ExecuteTimeEntryMutationAsync(
            () => _apiClient.CreateTimeEntryAsync(baseUrl, apiKey, request, cancellationToken),
            request.IssueId,
            TextKeys.TimeEntriesCreated,
            TextKeys.TimeEntriesCreateFailed);

    public Task<TimeEntryOperationResult> UpdateTimeEntryAsync(
        string baseUrl,
        string apiKey,
        int timeEntryId,
        TimeEntryUpdateRequest request,
        CancellationToken cancellationToken = default) =>
        ExecuteTimeEntryMutationAsync(
            () => _apiClient.UpdateTimeEntryAsync(baseUrl, apiKey, timeEntryId, request, cancellationToken),
            request.IssueId,
            TextKeys.TimeEntriesUpdated,
            TextKeys.TimeEntriesUpdateFailed);

    public Task<TimeEntryOperationResult> DeleteTimeEntryAsync(
        string baseUrl,
        string apiKey,
        int timeEntryId,
        CancellationToken cancellationToken = default) =>
        ExecuteTimeEntryMutationAsync(
            () => _apiClient.DeleteTimeEntryAsync(baseUrl, apiKey, timeEntryId, cancellationToken),
            issueId: null,
            successKey: TextKeys.TimeEntriesDeleted,
            failureKey: TextKeys.TimeEntriesDeleteFailed);

    private async Task<TimeEntryOperationResult> ExecuteTimeEntryMutationAsync(
        Func<Task<HttpResponseMessage>> sendRequest,
        int? issueId,
        string successKey,
        string failureKey)
    {
        try
        {
            using var response = await sendRequest();

            if (response.IsSuccessStatusCode)
            {
                _ticketService.InvalidateTimeEntryCache();
                _formDataCache.Invalidate();

                return new TimeEntryOperationResult
                {
                    Success = true,
                    Localized = LocalizedMessage.FromKey(successKey)
                };
            }

            var error = await response.Content.ReadAsStringAsync();
            if (issueId.HasValue)
            {
                _logger.LogWarning(
                    "Zeiteintrag für Issue {IssueId} fehlgeschlagen: {StatusCode} {ReasonPhrase}",
                    issueId.Value,
                    (int)response.StatusCode,
                    response.ReasonPhrase);
            }
            else
            {
                _logger.LogWarning(
                    "Zeiteintrag-Änderung fehlgeschlagen: {StatusCode} {ReasonPhrase}",
                    (int)response.StatusCode,
                    response.ReasonPhrase);
            }

            object detail = (object?)DemoValidationDetail.TryCreate(error)
                ?? $"{(int)response.StatusCode} {response.ReasonPhrase} {error}".Trim();
            return new TimeEntryOperationResult
            {
                Success = false,
                Localized = LocalizedMessage.FromKey(failureKey, detail)
            };
        }
        catch (Exception ex)
        {
            if (issueId.HasValue)
            {
                _logger.LogError(ex, "Zeiteintrag für Issue {IssueId} konnte nicht verarbeitet werden.", issueId.Value);
            }
            else
            {
                _logger.LogError(ex, "Zeiteintrag konnte nicht verarbeitet werden.");
            }

            return new TimeEntryOperationResult
            {
                Success = false,
                Localized = LocalizedMessage.FromKey(TextKeys.ConnectionError, ex)
            };
        }
    }

    /// <summary>
    /// Demo validation keys from a 422 body. <see cref="ToString"/> looks the sentences up when the failure line is rendered.
    /// </summary>
    private sealed class DemoValidationDetail
    {
        private readonly string[] _keys;

        private DemoValidationDetail(string[] keys) => _keys = keys;

        public static DemoValidationDetail? TryCreate(string body)
        {
            try
            {
                using var document = JsonDocument.Parse(body);
                if (!document.RootElement.TryGetProperty("errors", out var errors)
                    || errors.ValueKind != JsonValueKind.Array
                    || errors.GetArrayLength() == 0)
                {
                    return null;
                }

                var keys = new string[errors.GetArrayLength()];
                var index = 0;
                foreach (var item in errors.EnumerateArray())
                {
                    if (item.ValueKind != JsonValueKind.String)
                    {
                        return null;
                    }

                    if (item.GetString() is not string key || !IsDemoValidationKey(key))
                    {
                        return null;
                    }

                    keys[index++] = key;
                }

                return new DemoValidationDetail(keys);
            }
            catch (JsonException)
            {
                return null;
            }
        }

        public override string ToString()
        {
            var sentences = new string[_keys.Length];
            for (var i = 0; i < _keys.Length; i++)
            {
                sentences[i] = UiText.Instance[_keys[i]];
            }

            return string.Join(", ", sentences);
        }

        private static bool IsDemoValidationKey(string key) => key is TextKeys.DemoValidationTicket
            or TextKeys.DemoValidationHours
            or TextKeys.DemoValidationDate
            or TextKeys.DemoValidationActivity;
    }
}

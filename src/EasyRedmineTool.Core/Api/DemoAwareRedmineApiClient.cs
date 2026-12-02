namespace EasyRedmineTool.Core.Api;

using EasyRedmineTool.Core.Models.TimeEntries;
using EasyRedmineTool.Core.Models.Tickets;

using TicketAssigneeFilter = EasyRedmineTool.Core.Models.Tickets.TicketAssigneeFilter;
using TicketStatusFilterKind = EasyRedmineTool.Core.Models.Tickets.TicketStatusFilterKind;

/// <summary>Sends calls for the demo address to the in-memory demo and everything else to the real server.</summary>
public sealed class DemoAwareRedmineApiClient(IEasyRedmineApiClient server, IEasyRedmineApiClient demo) : IEasyRedmineApiClient
{
    private IEasyRedmineApiClient For(string baseUrl) => DemoMode.IsDemo(baseUrl) ? demo : server;

    public Task<HttpResponseMessage> GetCurrentUserAsync(string baseUrl, string apiKey, CancellationToken cancellationToken = default) =>
        For(baseUrl).GetCurrentUserAsync(baseUrl, apiKey, cancellationToken);

    public Task<int?> GetCurrentUserIdAsync(string baseUrl, string apiKey, CancellationToken cancellationToken = default) =>
        For(baseUrl).GetCurrentUserIdAsync(baseUrl, apiKey, cancellationToken);

    public Task<IReadOnlyList<StatusDto>> GetIssueStatusesAsync(string baseUrl, string apiKey, CancellationToken cancellationToken = default) =>
        For(baseUrl).GetIssueStatusesAsync(baseUrl, apiKey, cancellationToken);

    public Task<IReadOnlyList<IssueDto>> GetIssuesAsync(
        string baseUrl,
        string apiKey,
        TicketAssigneeFilter assigneeFilter,
        TicketStatusFilterKind statusKind,
        int? statusId = null,
        CancellationToken cancellationToken = default) =>
        For(baseUrl).GetIssuesAsync(baseUrl, apiKey, assigneeFilter, statusKind, statusId, cancellationToken);

    public Task<IReadOnlyList<IssueDto>> GetAllMyOpenIssuesAsync(string baseUrl, string apiKey, CancellationToken cancellationToken = default) =>
        For(baseUrl).GetAllMyOpenIssuesAsync(baseUrl, apiKey, cancellationToken);

    public Task<IssueResponse?> GetIssueByIdAsync(string baseUrl, string apiKey, int issueId, CancellationToken cancellationToken = default) =>
        For(baseUrl).GetIssueByIdAsync(baseUrl, apiKey, issueId, cancellationToken);

    public Task<IReadOnlyList<TimeEntryDto>> GetAllMyTimeEntriesAsync(
        string baseUrl,
        string apiKey,
        DateTime from,
        DateTime to,
        CancellationToken cancellationToken = default) =>
        For(baseUrl).GetAllMyTimeEntriesAsync(baseUrl, apiKey, from, to, cancellationToken);

    public Task<IReadOnlyList<IssueDto>> GetIssuesByIdsAsync(
        string baseUrl,
        string apiKey,
        IReadOnlyList<int> issueIds,
        CancellationToken cancellationToken = default) =>
        For(baseUrl).GetIssuesByIdsAsync(baseUrl, apiKey, issueIds, cancellationToken);

    public Task<IReadOnlyList<TimeEntryActivityDto>> GetTimeEntryActivitiesAsync(
        string baseUrl,
        string apiKey,
        int? issueId = null,
        int? projectId = null,
        CancellationToken cancellationToken = default) =>
        For(baseUrl).GetTimeEntryActivitiesAsync(baseUrl, apiKey, issueId, projectId, cancellationToken);

    public Task<IReadOnlyList<TimeEntryCustomFieldValueDto>> GetRecentTimeEntryCustomFieldValuesAsync(
        string baseUrl,
        string apiKey,
        int? issueId = null,
        int? projectId = null,
        CancellationToken cancellationToken = default) =>
        For(baseUrl).GetRecentTimeEntryCustomFieldValuesAsync(baseUrl, apiKey, issueId, projectId, cancellationToken);

    public Task<HttpResponseMessage> CreateTimeEntryAsync(
        string baseUrl,
        string apiKey,
        TimeEntryCreateRequest request,
        CancellationToken cancellationToken = default) =>
        For(baseUrl).CreateTimeEntryAsync(baseUrl, apiKey, request, cancellationToken);

    public Task<HttpResponseMessage> UpdateTimeEntryAsync(
        string baseUrl,
        string apiKey,
        int timeEntryId,
        TimeEntryUpdateRequest request,
        CancellationToken cancellationToken = default) =>
        For(baseUrl).UpdateTimeEntryAsync(baseUrl, apiKey, timeEntryId, request, cancellationToken);

    public Task<HttpResponseMessage> DeleteTimeEntryAsync(
        string baseUrl,
        string apiKey,
        int timeEntryId,
        CancellationToken cancellationToken = default) =>
        For(baseUrl).DeleteTimeEntryAsync(baseUrl, apiKey, timeEntryId, cancellationToken);
}

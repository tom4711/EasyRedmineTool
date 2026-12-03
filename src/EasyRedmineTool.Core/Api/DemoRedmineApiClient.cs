namespace EasyRedmineTool.Core.Api;

using EasyRedmineTool.Core.Localization;
using EasyRedmineTool.Core.Models.TimeEntries;
using EasyRedmineTool.Core.Models.Tickets;

using System.Net;
using System.Text;

using TicketAssigneeFilter = EasyRedmineTool.Core.Models.Tickets.TicketAssigneeFilter;
using TicketStatusFilterKind = EasyRedmineTool.Core.Models.Tickets.TicketStatusFilterKind;

/// <summary>
/// An in-memory Redmine with sample projects, tickets and time entries. Nothing leaves the device.
/// Bookings made in the demo live until the app is closed; each start begins with fresh sample data.
/// </summary>
public sealed class DemoRedmineApiClient : IEasyRedmineApiClient
{
    public const int DemoUserId = 1;

    private static readonly NamedEntityDto DemoUser = new() { Id = DemoUserId, Name = "Demo-Benutzer" };
    private static readonly NamedEntityDto Colleague = new() { Id = 2, Name = "Alex Beispiel" };

    private static readonly NamedEntityDto Website = new() { Id = 1, Name = "Website-Relaunch" };
    private static readonly NamedEntityDto MobileApp = new() { Id = 2, Name = "Mobile App" };
    private static readonly NamedEntityDto Internal = new() { Id = 3, Name = "Interne Organisation" };

    private static readonly NamedEntityDto Feature = new() { Id = 2, Name = "Feature" };
    private static readonly NamedEntityDto Bug = new() { Id = 1, Name = "Fehler" };
    private static readonly NamedEntityDto TaskTracker = new() { Id = 3, Name = "Aufgabe" };

    private static readonly NamedEntityDto Normal = new() { Id = 2, Name = "Normal" };
    private static readonly NamedEntityDto High = new() { Id = 3, Name = "Hoch" };

    private static readonly StatusDto New = new() { Id = 1, Name = "Neu" };
    private static readonly StatusDto InProgress = new() { Id = 2, Name = "In Bearbeitung" };
    private static readonly StatusDto Feedback = new() { Id = 4, Name = "Feedback" };
    private static readonly StatusDto Resolved = new() { Id = 5, Name = "Erledigt", Is_Closed = true };

    private static readonly IReadOnlyList<StatusDto> Statuses = [New, InProgress, Feedback, Resolved];

    private static readonly IReadOnlyList<TimeEntryActivityDto> Activities =
    [
        new() { Id = 9, Name = "Entwicklung" },
        new() { Id = 8, Name = "Design" },
        new() { Id = 10, Name = "Besprechung" },
        new() { Id = 11, Name = "Support" },
        new() { Id = 12, Name = "Dokumentation" },
    ];

    private readonly Lock _lock = new();
    private readonly List<IssueDto> _issues;
    private readonly List<TimeEntryDto> _timeEntries;
    private int _nextTimeEntryId = 1;

    public DemoRedmineApiClient()
        : this(DateTime.Today)
    {
    }

    /// <summary>Sample time entries are placed on the working days before <paramref name="today"/>.</summary>
    public DemoRedmineApiClient(DateTime today)
    {
        var dueSoon = RedmineDates.FormatSpentOn(today.AddDays(7));
        _issues =
        [
            Issue(1041, "Startseite: neues Hero-Banner umsetzen", Website, Feature, InProgress, High, DemoUser, dueSoon),
            Issue(1042, "Kontaktformular: Pflichtfelder prüfen", Website, Bug, New, Normal, DemoUser),
            Issue(1043, "Barrierefreiheit der Navigation verbessern", Website, TaskTracker, Feedback, Normal, DemoUser),
            Issue(2017, "Push-Benachrichtigungen für Erinnerungen", MobileApp, Feature, InProgress, Normal, DemoUser),
            Issue(2018, "Absturz beim Öffnen leerer Listen", MobileApp, Bug, New, High, DemoUser),
            Issue(2019, "Dunkles Design überarbeiten", MobileApp, TaskTracker, New, Normal, null),
            Issue(3005, "Team-Besprechungen", Internal, TaskTracker, InProgress, Normal, DemoUser),
            Issue(3006, "Dokumentation der Release-Abläufe", Internal, TaskTracker, New, Normal, Colleague),
            Issue(1038, "Impressum aktualisieren", Website, TaskTracker, Resolved, Normal, DemoUser),
        ];

        _timeEntries = [];
        SeedTimeEntries(today.Date);
    }

    public Task<HttpResponseMessage> GetCurrentUserAsync(string baseUrl, string apiKey, CancellationToken cancellationToken = default) =>
        Task.FromResult(Json(HttpStatusCode.OK, $"{{\"user\":{{\"id\":{DemoUserId},\"login\":\"demo\",\"firstname\":\"Demo\",\"lastname\":\"Benutzer\"}}}}"));

    public Task<int?> GetCurrentUserIdAsync(string baseUrl, string apiKey, CancellationToken cancellationToken = default) =>
        Task.FromResult<int?>(DemoUserId);

    public Task<IReadOnlyList<StatusDto>> GetIssueStatusesAsync(string baseUrl, string apiKey, CancellationToken cancellationToken = default) =>
        Task.FromResult<IReadOnlyList<StatusDto>>(Statuses.Select(CloneStatus).ToList());

    public Task<IReadOnlyList<IssueDto>> GetIssuesAsync(
        string baseUrl,
        string apiKey,
        TicketAssigneeFilter assigneeFilter,
        TicketStatusFilterKind statusKind,
        int? statusId = null,
        CancellationToken cancellationToken = default)
    {
        lock (_lock)
        {
            IReadOnlyList<IssueDto> result = _issues
                .Where(issue => assigneeFilter switch
                {
                    TicketAssigneeFilter.Me => issue.Assigned_To?.Id == DemoUserId,
                    TicketAssigneeFilter.Unassigned => issue.Assigned_To is null,
                    _ => true,
                })
                .Where(issue => statusKind switch
                {
                    TicketStatusFilterKind.Open => issue.Status?.Is_Closed != true,
                    TicketStatusFilterKind.Closed => issue.Status?.Is_Closed == true,
                    TicketStatusFilterKind.Specific => statusId is null || issue.Status?.Id == statusId,
                    _ => true,
                })
                .Select(CloneIssue)
                .ToList();
            return Task.FromResult(result);
        }
    }

    public Task<IReadOnlyList<IssueDto>> GetAllMyOpenIssuesAsync(string baseUrl, string apiKey, CancellationToken cancellationToken = default) =>
        GetIssuesAsync(baseUrl, apiKey, TicketAssigneeFilter.Me, TicketStatusFilterKind.Open, cancellationToken: cancellationToken);

    public Task<IssueResponse?> GetIssueByIdAsync(string baseUrl, string apiKey, int issueId, CancellationToken cancellationToken = default)
    {
        lock (_lock)
        {
            var issue = _issues.FirstOrDefault(i => i.Id == issueId);
            return Task.FromResult(issue is null ? null : new IssueResponse { Issue = CloneIssue(issue) });
        }
    }

    public Task<IReadOnlyList<TimeEntryDto>> GetAllMyTimeEntriesAsync(
        string baseUrl,
        string apiKey,
        DateTime from,
        DateTime to,
        CancellationToken cancellationToken = default)
    {
        lock (_lock)
        {
            IReadOnlyList<TimeEntryDto> result = _timeEntries
                .Where(entry => RedmineDates.TryParseSpentOn(entry.Spent_On, out var day) && day >= from.Date && day <= to.Date)
                .OrderByDescending(entry => entry.Spent_On, StringComparer.Ordinal)
                .ThenByDescending(entry => entry.Id)
                .Select(CloneTimeEntry)
                .ToList();
            return Task.FromResult(result);
        }
    }

    public Task<IReadOnlyList<IssueDto>> GetIssuesByIdsAsync(
        string baseUrl,
        string apiKey,
        IReadOnlyList<int> issueIds,
        CancellationToken cancellationToken = default)
    {
        lock (_lock)
        {
            IReadOnlyList<IssueDto> result = _issues.Where(i => issueIds.Contains(i.Id)).Select(CloneIssue).ToList();
            return Task.FromResult(result);
        }
    }

    public Task<IReadOnlyList<TimeEntryActivityDto>> GetTimeEntryActivitiesAsync(
        string baseUrl,
        string apiKey,
        int? issueId = null,
        int? projectId = null,
        CancellationToken cancellationToken = default) =>
        Task.FromResult<IReadOnlyList<TimeEntryActivityDto>>(
            Activities.Select(a => new TimeEntryActivityDto { Id = a.Id, Name = a.Name }).ToList());

    public Task<IReadOnlyList<TimeEntryCustomFieldValueDto>> GetRecentTimeEntryCustomFieldValuesAsync(
        string baseUrl,
        string apiKey,
        int? issueId = null,
        int? projectId = null,
        CancellationToken cancellationToken = default) =>
        Task.FromResult<IReadOnlyList<TimeEntryCustomFieldValueDto>>([]);

    public Task<HttpResponseMessage> CreateTimeEntryAsync(
        string baseUrl,
        string apiKey,
        TimeEntryCreateRequest request,
        CancellationToken cancellationToken = default)
    {
        lock (_lock)
        {
            if (Validate(request.IssueId, request.Hours, request.SpentOn, request.ActivityId) is { } error)
            {
                return Task.FromResult(error);
            }

            var entry = NewTimeEntry(request.IssueId, request.Hours, request.SpentOn, request.ActivityId, request.Comments);
            _timeEntries.Add(entry);
            return Task.FromResult(Json(HttpStatusCode.Created, $"{{\"time_entry\":{{\"id\":{entry.Id}}}}}"));
        }
    }

    public Task<HttpResponseMessage> UpdateTimeEntryAsync(
        string baseUrl,
        string apiKey,
        int timeEntryId,
        TimeEntryUpdateRequest request,
        CancellationToken cancellationToken = default)
    {
        lock (_lock)
        {
            var index = _timeEntries.FindIndex(e => e.Id == timeEntryId);
            if (index < 0)
            {
                return Task.FromResult(new HttpResponseMessage(HttpStatusCode.NotFound) { ReasonPhrase = "Not Found" });
            }

            if (Validate(request.IssueId, request.Hours, request.SpentOn, request.ActivityId) is { } error)
            {
                return Task.FromResult(error);
            }

            var updated = NewTimeEntry(request.IssueId, request.Hours, request.SpentOn, request.ActivityId, request.Comments, timeEntryId);
            _timeEntries[index] = updated;
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.NoContent));
        }
    }

    public Task<HttpResponseMessage> DeleteTimeEntryAsync(
        string baseUrl,
        string apiKey,
        int timeEntryId,
        CancellationToken cancellationToken = default)
    {
        lock (_lock)
        {
            var removed = _timeEntries.RemoveAll(e => e.Id == timeEntryId) > 0;
            return Task.FromResult(removed
                ? new HttpResponseMessage(HttpStatusCode.NoContent)
                : new HttpResponseMessage(HttpStatusCode.NotFound) { ReasonPhrase = "Not Found" });
        }
    }

    private void SeedTimeEntries(DateTime today)
    {
        // Roughly a normal working week per week: a main ticket, a meeting and some smaller work.
        (int IssueId, double Hours, int ActivityId, string Comment)[][] pattern =
        [
            [(1041, 4.5, 9, "Layout und Animation"), (3005, 1, 10, "Daily und Planung"), (1042, 2, 9, "Validierung angepasst")],
            [(2017, 5, 9, "Erinnerungen geplant"), (3005, 0.5, 10, "Daily"), (1043, 2, 8, "Fokus-Reihenfolge geprüft")],
            [(1041, 3, 9, "Responsive Varianten"), (2018, 2.5, 9, "Fehler nachgestellt"), (3005, 1.5, 10, "Sprint-Review")],
            [(2017, 6, 9, "Berechtigungsdialog"), (3005, 0.5, 10, "Daily"), (1038, 1, 12, "Texte abgestimmt")],
            [(1043, 3, 8, "Kontraste überarbeitet"), (1041, 3.5, 9, "Bilder optimiert"), (3005, 1, 10, "Retrospektive")],
        ];

        var day = today.AddDays(-1);
        var workdays = 0;
        while (workdays < 10)
        {
            if (day.DayOfWeek is not DayOfWeek.Saturday and not DayOfWeek.Sunday)
            {
                foreach (var (issueId, hours, activityId, comment) in pattern[workdays % pattern.Length])
                {
                    _timeEntries.Add(NewTimeEntry(issueId, hours, RedmineDates.FormatSpentOn(day), activityId, comment));
                }

                workdays++;
            }

            day = day.AddDays(-1);
        }

        // Today is started but not finished, so the progress bar has something to show.
        _timeEntries.Add(NewTimeEntry(3005, 0.5, RedmineDates.FormatSpentOn(today), 10, "Daily"));
        _timeEntries.Add(NewTimeEntry(1041, 2, RedmineDates.FormatSpentOn(today), 9, "Feinschliff Hero-Banner"));
    }

    private HttpResponseMessage? Validate(int issueId, double hours, string spentOn, int activityId)
    {
        var errors = new List<string>();
        if (_issues.All(i => i.Id != issueId))
        {
            errors.Add(UiText.Instance[TextKeys.DemoValidationTicket]);
        }

        if (hours <= 0 || hours > 24)
        {
            errors.Add(UiText.Instance[TextKeys.DemoValidationHours]);
        }

        if (!RedmineDates.TryParseSpentOn(spentOn, out _))
        {
            errors.Add(UiText.Instance[TextKeys.DemoValidationDate]);
        }

        if (Activities.All(a => a.Id != activityId))
        {
            errors.Add(UiText.Instance[TextKeys.DemoValidationActivity]);
        }

        if (errors.Count == 0)
        {
            return null;
        }

        var body = "{\"errors\":[" + string.Join(",", errors.Select(e => $"\"{e}\"")) + "]}";
        var response = Json((HttpStatusCode)422, body);
        response.ReasonPhrase = "Unprocessable Entity";
        return response;
    }

    private TimeEntryDto NewTimeEntry(int issueId, double hours, string spentOn, int activityId, string? comments, int? id = null)
    {
        var issue = _issues.First(i => i.Id == issueId);
        var activity = Activities.First(a => a.Id == activityId);
        return new TimeEntryDto
        {
            Id = id ?? _nextTimeEntryId++,
            Issue_Id = issueId,
            Issue = new TimeEntryIssueDto { Id = issueId, Subject = issue.Subject },
            Hours = Math.Round(hours, 2),
            Spent_On = spentOn,
            Activity_Id = activityId,
            Activity = new TimeEntryActivityDto { Id = activity.Id, Name = activity.Name },
            Comments = comments ?? string.Empty,
        };
    }

    private static IssueDto Issue(
        int id,
        string subject,
        NamedEntityDto project,
        NamedEntityDto tracker,
        StatusDto status,
        NamedEntityDto priority,
        NamedEntityDto? assignee,
        string? dueDate = null) => new()
        {
            Id = id,
            Subject = subject,
            Project = project,
            Tracker = tracker,
            Status = status,
            Priority = priority,
            Assigned_To = assignee,
            Due_Date = dueDate,
        };

    private static NamedEntityDto? CloneNamed(NamedEntityDto? value) =>
        value is null ? null : new NamedEntityDto { Id = value.Id, Name = value.Name };

    private static StatusDto CloneStatus(StatusDto value) => new() { Id = value.Id, Name = value.Name, Is_Closed = value.Is_Closed };

    private static IssueDto CloneIssue(IssueDto issue) => new()
    {
        Id = issue.Id,
        Subject = issue.Subject,
        Project = CloneNamed(issue.Project),
        Tracker = CloneNamed(issue.Tracker),
        Status = issue.Status is null ? null : CloneStatus(issue.Status),
        Priority = CloneNamed(issue.Priority),
        Assigned_To = CloneNamed(issue.Assigned_To),
        Due_Date = issue.Due_Date,
    };

    private static TimeEntryDto CloneTimeEntry(TimeEntryDto entry) => new()
    {
        Id = entry.Id,
        Issue_Id = entry.Issue_Id,
        Issue = entry.Issue is null ? null : new TimeEntryIssueDto { Id = entry.Issue.Id, Subject = entry.Issue.Subject, Name = entry.Issue.Name },
        Hours = entry.Hours,
        Spent_On = entry.Spent_On,
        Activity_Id = entry.Activity_Id,
        Activity = entry.Activity is null ? null : new TimeEntryActivityDto { Id = entry.Activity.Id, Name = entry.Activity.Name },
        Comments = entry.Comments,
    };

    private static HttpResponseMessage Json(HttpStatusCode status, string body) => new(status)
    {
        Content = new StringContent(body, Encoding.UTF8, "application/json"),
    };
}

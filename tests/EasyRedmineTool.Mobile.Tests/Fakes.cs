namespace EasyRedmineTool.Mobile.Tests;

using EasyRedmineTool.Core.Configuration;
using EasyRedmineTool.Core.Models;
using EasyRedmineTool.Core.Models.Tickets;
using EasyRedmineTool.Core.Models.TimeEntries;
using EasyRedmineTool.Core.Services.Interfaces;
using EasyRedmineTool.Core.ViewModels;
using EasyRedmineTool.Mobile.ViewModels;

internal sealed class MemorySettings(AppSettings settings) : IAppSettingsService
{
    public string SettingsFilePath => "in-memory";
    public bool IsApiKeyStoredSecurely => true;
    public AppSettings Load() => settings;
    public void Save(AppSettings value) => settings = value;
    public void Update(Action<AppSettings> configure) => configure(settings);
}

internal sealed class FakeConnectionTest : IConnectionTestService
{
    public Task<ConnectionTestResult> TestConnectionAsync(ConnectionTestRequest request, CancellationToken cancellationToken = default) =>
        Task.FromResult(new ConnectionTestResult { Success = true, Message = "Verbindung erfolgreich." });
}

internal sealed class FakeTickets(IReadOnlyList<IssueDto> tickets) : ITicketService
{
    public Task<IReadOnlyList<IssueDto>> GetMyOpenIssuesAsync(string baseUrl, string apiKey, CancellationToken cancellationToken = default) => Task.FromResult(tickets);
    public Task<TicketListLoadResult> GetTicketsForListAsync(string baseUrl, string apiKey, TicketLoadFilter filter, CancellationToken cancellationToken = default) =>
        Task.FromResult(new TicketListLoadResult { Tickets = tickets, OpenTicketCount = tickets.Count });
    public Task<IssueDto?> GetIssueByIdAsync(string baseUrl, string apiKey, int issueId, CancellationToken cancellationToken = default) =>
        Task.FromResult(tickets.FirstOrDefault(ticket => ticket.Id == issueId));
    public Task<IReadOnlyList<StatusDto>> GetIssueStatusesAsync(string baseUrl, string apiKey, CancellationToken cancellationToken = default) =>
        Task.FromResult<IReadOnlyList<StatusDto>>([new() { Id = 1, Name = "Neu" }, new() { Id = 2, Name = "In Bearbeitung" }]);
    public void InvalidateTimeEntryCache() { }
}

internal sealed class FakeTimeEntries : ITimeEntryService
{
    public List<TimeEntryDto> Today { get; } = [];
    public List<TimeEntryCreateRequest> Created { get; } = [];
    public List<int?> ActivityRequests { get; } = [];

    public Task<IReadOnlyList<TimeEntryActivityDto>> GetActivitiesAsync(string baseUrl, string apiKey, int? issueId = null, int? projectId = null, CancellationToken cancellationToken = default)
    {
        ActivityRequests.Add(issueId);
        return Task.FromResult<IReadOnlyList<TimeEntryActivityDto>>([new() { Id = 9, Name = "Entwicklung" }, new() { Id = 10, Name = "Besprechung" }]);
    }

    public Task<IReadOnlyList<TimeEntryCustomFieldValueDto>> GetRecentCustomFieldValuesAsync(string baseUrl, string apiKey, int? issueId = null, int? projectId = null, CancellationToken cancellationToken = default) =>
        Task.FromResult<IReadOnlyList<TimeEntryCustomFieldValueDto>>([]);

    public Task<TimeEntryLoadResult> GetMyTimeEntriesAsync(string baseUrl, string apiKey, DateTime from, DateTime to, CancellationToken cancellationToken = default) =>
        Task.FromResult(new TimeEntryLoadResult { Success = true, Entries = [.. Today] });

    public Task<TimeEntryOperationResult> CreateTimeEntryAsync(string baseUrl, string apiKey, TimeEntryCreateRequest request, CancellationToken cancellationToken = default)
    {
        Created.Add(request);
        Today.Add(new TimeEntryDto
        {
            Id = 1000 + Created.Count, Issue_Id = request.IssueId, Hours = request.Hours, Spent_On = request.SpentOn,
            Activity_Id = request.ActivityId, Activity = new() { Id = request.ActivityId, Name = "Entwicklung" }, Comments = request.Comments
        });
        return Task.FromResult(new TimeEntryOperationResult { Success = true, Message = "Zeit gebucht." });
    }

    public Task<TimeEntryOperationResult> UpdateTimeEntryAsync(string baseUrl, string apiKey, int timeEntryId, TimeEntryUpdateRequest request, CancellationToken cancellationToken = default) =>
        Task.FromResult(new TimeEntryOperationResult { Success = true, Message = "Gespeichert." });

    public Task<TimeEntryOperationResult> DeleteTimeEntryAsync(string baseUrl, string apiKey, int timeEntryId, CancellationToken cancellationToken = default) =>
        Task.FromResult(new TimeEntryOperationResult { Success = true, Message = "Gelöscht." });
}

internal static class ShellFactory
{
    public static List<IssueDto> SampleTickets() =>
    [
        new() { Id = 4711, Subject = "Kundenportal: Login über SSO", Project = new() { Id = 1, Name = "Kundenportal" }, Status = new() { Id = 2, Name = "In Bearbeitung" }, LastTimeEntryOn = DateTime.Today.AddDays(-1) },
        new() { Id = 4802, Subject = "Wöchentliches Team-Meeting", Project = new() { Id = 2, Name = "Intern" }, Status = new() { Id = 1, Name = "Neu" }, LastTimeEntryOn = DateTime.Today.AddDays(-3) },
        new() { Id = 4920, Subject = "Fehler beim CSV-Export großer Rechnungen", Project = new() { Id = 3, Name = "Abrechnung" }, Status = new() { Id = 1, Name = "Neu" } },
        new() { Id = 5013, Subject = "Code-Review Release 2.4", Project = new() { Id = 1, Name = "Kundenportal" }, Status = new() { Id = 2, Name = "In Bearbeitung" } },
    ];

    public static (MobileShellViewModel Shell, FakeTimeEntries TimeEntries, MemorySettings Settings) Create(bool configured = true, bool withFavorites = true)
    {
        var tickets = SampleTickets();
        var settings = new MemorySettings(new AppSettings
        {
            BaseUrl = "https://redmine.example.com",
            ApiKey = configured ? "fake-key" : string.Empty,
            CachedTickets = configured ? tickets : [],
            FavoriteTicketIds = configured && withFavorites ? [4711, 4802, 5013] : [],
            WeeklyTargetHours = 40
        });
        var timeEntries = new FakeTimeEntries();
        var shell = new MobileShellViewModel(
            new SettingsViewModel(new FakeConnectionTest(), settings, timeEntries),
            new TicketListViewModel(new FakeTickets(tickets), settings),
            new TimeEntriesViewModel(settings, timeEntries),
            settings);
        return (shell, timeEntries, settings);
    }
}

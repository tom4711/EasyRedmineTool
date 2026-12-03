namespace EasyRedmineTool.Tests;

using EasyRedmineTool.Core.Api;
using EasyRedmineTool.Core;
using EasyRedmineTool.Core.Configuration;
using EasyRedmineTool.Core.Localization;
using EasyRedmineTool.Core.Models.TimeEntries;
using EasyRedmineTool.Core.Models.Tickets;
using EasyRedmineTool.Core.Services;
using EasyRedmineTool.Core.Services.Interfaces;
using EasyRedmineTool.Core.ViewModels;

using Microsoft.Extensions.Logging.Abstractions;

using System.Globalization;

public class TimeEntriesViewModelTests
{
    [Fact]
    public void PrepareForIssue_focuses_existing_favorite()
    {
        using var context = TestContext.Create();
        context.SettingsService.Save(new AppSettings
        {
            BaseUrl = "https://redmine.example/",
            ApiKey = "secret",
            FavoriteTicketIds = [100, 200],
            CachedTickets =
            [
                new IssueDto { Id = 100, Subject = "Alpha" },
                new IssueDto { Id = 200, Subject = "Beta" }
            ]
        });

        var viewModel = new TimeEntriesViewModel(context.SettingsService, context.TimeEntryService);
        viewModel.PrepareForIssue(200);

        Assert.Equal(200, viewModel.FocusedIssueId);
        Assert.Single(viewModel.FilteredFavoriteRows);
        Assert.Equal(200, viewModel.FilteredFavoriteRows[0].Ticket.Id);
        Assert.True(viewModel.FilteredFavoriteRows[0].IsFocused);
    }

    [Fact]
    public void PrepareForIssue_switches_to_all_tickets_for_non_favorite()
    {
        using var context = TestContext.Create();
        context.SettingsService.Save(new AppSettings
        {
            BaseUrl = "https://redmine.example/",
            ApiKey = "secret",
            FavoriteTicketIds = [100],
            CachedTickets =
            [
                new IssueDto { Id = 100, Subject = "Alpha" },
                new IssueDto { Id = 200, Subject = "Beta" }
            ]
        });

        var viewModel = new TimeEntriesViewModel(context.SettingsService, context.TimeEntryService);
        viewModel.PrepareForIssue(200);

        Assert.False(viewModel.ShowFavoritesOnly);
        Assert.Equal(200, viewModel.FocusedIssueId);
        Assert.Single(viewModel.FilteredFavoriteRows);
        Assert.Equal(200, viewModel.FilteredFavoriteRows[0].Ticket.Id);
        Assert.True(viewModel.FilteredFavoriteRows[0].IsFocused);
    }

    [Fact]
    public void PrepareForIssue_shows_message_for_missing_ticket()
    {
        using var context = TestContext.Create();
        context.SettingsService.Save(new AppSettings
        {
            BaseUrl = "https://redmine.example/",
            ApiKey = "secret",
            FavoriteTicketIds = [100],
            CachedTickets = [new IssueDto { Id = 100, Subject = "Alpha" }]
        });

        var viewModel = new TimeEntriesViewModel(context.SettingsService, context.TimeEntryService);
        viewModel.PrepareForIssue(999);

        Assert.Null(viewModel.FocusedIssueId);
        Assert.Equal(UiText.Instance.Get(TextKeys.BookingNotInLocalList, 999), viewModel.StatusMessage);
    }

    [Fact]
    public void ShowAllTicketsView_lists_all_cached_tickets()
    {
        using var context = TestContext.Create();
        context.SettingsService.Save(new AppSettings
        {
            BaseUrl = "https://redmine.example/",
            ApiKey = "secret",
            FavoriteTicketIds = [100],
            CachedTickets =
            [
                new IssueDto { Id = 100, Subject = "Alpha" },
                new IssueDto { Id = 200, Subject = "Beta" },
                new IssueDto { Id = 300, Subject = "Gamma" }
            ]
        });

        var viewModel = new TimeEntriesViewModel(context.SettingsService, context.TimeEntryService);
        viewModel.ReloadFavorites();
        Assert.Single(viewModel.FavoriteRows);

        viewModel.ShowAllTicketsViewCommand.Execute(null);

        Assert.False(viewModel.ShowFavoritesOnly);
        Assert.Equal(3, viewModel.FavoriteRows.Count);
        Assert.Equal(3, viewModel.FilteredFavoriteRows.Count);
    }

    [Fact]
    public void FavoriteFilterText_searches_only_within_favorites_scope()
    {
        using var context = TestContext.Create();
        context.SettingsService.Save(new AppSettings
        {
            BaseUrl = "https://redmine.example/",
            ApiKey = "secret",
            FavoriteTicketIds = [100],
            CachedTickets =
            [
                new IssueDto { Id = 100, Subject = "Alpha Task" },
                new IssueDto { Id = 200, Subject = "Beta Task" }
            ]
        });

        var viewModel = new TimeEntriesViewModel(context.SettingsService, context.TimeEntryService);
        viewModel.ReloadFavorites();
        viewModel.FavoriteFilterText = "beta";

        Assert.Empty(viewModel.FilteredFavoriteRows);
        Assert.Equal(UiText.Instance.Get(TextKeys.BookingScopeFavoritesFiltered, 0, 1), viewModel.ListScopeSummary);

        viewModel.ShowAllTicketsViewCommand.Execute(null);
        viewModel.FavoriteFilterText = "beta";

        Assert.Single(viewModel.FilteredFavoriteRows);
        Assert.Equal(200, viewModel.FilteredFavoriteRows[0].Ticket.Id);
        Assert.Equal(UiText.Instance.Get(TextKeys.TicketsScopeFiltered, 1, 2), viewModel.ListScopeSummary);
    }

    [Fact]
    public void FavoriteFilterText_filters_by_subject()
    {
        using var context = TestContext.Create();
        context.SettingsService.Save(new AppSettings
        {
            BaseUrl = "https://redmine.example/",
            ApiKey = "secret",
            FavoriteTicketIds = [100, 200],
            CachedTickets =
            [
                new IssueDto { Id = 100, Subject = "Alpha Task" },
                new IssueDto { Id = 200, Subject = "Beta Task" }
            ]
        });

        var viewModel = new TimeEntriesViewModel(context.SettingsService, context.TimeEntryService);
        viewModel.ReloadFavorites();
        viewModel.FavoriteFilterText = "beta";

        Assert.Single(viewModel.FilteredFavoriteRows);
        Assert.Equal(200, viewModel.FilteredFavoriteRows[0].Ticket.Id);
    }

    [Fact]
    public async Task ReloadTodayBookedHoursAsync_sums_today_entries()
    {
        using var context = TestContext.Create();
        context.SettingsService.Save(new AppSettings
        {
            BaseUrl = "https://redmine.example/",
            ApiKey = "secret"
        });
        context.TimeEntryService.Entries =
        [
            new TimeEntryDto { Spent_On = RedmineDates.FormatSpentOn(DateTime.Today), Hours = 2.5 },
            new TimeEntryDto { Spent_On = RedmineDates.FormatSpentOn(DateTime.Today), Hours = 1.25 },
            new TimeEntryDto { Spent_On = RedmineDates.FormatSpentOn(DateTime.Today.AddDays(-1)), Hours = 8 }
        ];

        var viewModel = new TimeEntriesViewModel(context.SettingsService, context.TimeEntryService);
        await viewModel.ReloadTodayBookedHoursAsync();

        Assert.Equal(3.75, viewModel.TodayBookedHours);
        Assert.Equal(2, viewModel.TodayTimeEntries.Count);
        Assert.True(viewModel.HasTodayTimeEntries);
    }

    [Fact]
    public async Task ReloadTodayBookedHoursAsync_populates_today_entry_rows()
    {
        using var context = TestContext.Create();
        context.SettingsService.Save(new AppSettings
        {
            BaseUrl = "https://redmine.example/",
            ApiKey = "secret",
            CachedTickets = [new IssueDto { Id = 42, Subject = "Support Task" }]
        });
        context.TimeEntryService.Entries =
        [
            new TimeEntryDto
            {
                Id = 10,
                Issue_Id = 42,
                Spent_On = RedmineDates.FormatSpentOn(DateTime.Today),
                Hours = 1.5,
                Activity = new TimeEntryActivityDto { Id = 3, Name = "Entwicklung" },
                Comments = "Fix"
            }
        ];

        var viewModel = new TimeEntriesViewModel(context.SettingsService, context.TimeEntryService);
        await viewModel.ReloadTodayBookedHoursAsync();

        Assert.Single(viewModel.TodayTimeEntries);
        Assert.Equal(10, viewModel.TodayTimeEntries[0].EntryId);
        Assert.Contains("Support Task", viewModel.TodayTimeEntries[0].TicketLabel, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Booking_keeps_visible_row_and_reports_submitted_date()
    {
        using var context = TestContext.Create();
        context.SettingsService.Save(new AppSettings
        {
            ApiKey = "secret", FavoriteTicketIds = [42],
            CachedTickets = [new IssueDto { Id = 42, Subject = "Task" }]
        });
        var pending = new TaskCompletionSource<TimeEntryOperationResult>();
        context.TimeEntryService.PendingCreate = pending;
        var viewModel = new TimeEntriesViewModel(context.SettingsService, context.TimeEntryService);
        viewModel.ReloadFavorites();
        var row = Assert.Single(viewModel.FavoriteRows);
        var submittedDate = new DateTime(2026, 10, 20);
        row.SpentOn = submittedDate;
        row.SelectedActivity = new TimeEntryActivityDto { Id = 1 };
        var request = row.CreateTimeEntryCommand.ExecuteAsync(null);
        row.SpentOn = submittedDate.AddDays(1);
        pending.SetResult(new TimeEntryOperationResult { Success = true });
        await request;
        Assert.Same(row, Assert.Single(viewModel.FavoriteRows));
        Assert.Equal(UiText.Instance.Get(TextKeys.BookingBooked, UiFormats.Hours(1), UiFormats.Date(submittedDate)), row.RowStatusMessage);
        Assert.Equal(RedmineDates.FormatSpentOn(submittedDate), Assert.Single(context.TimeEntryService.CreatedRequests).SpentOn);
        Assert.False(row.IsSubmitting);
    }

    [Fact]
    public async Task Booking_result_status_follows_the_active_language()
    {
        using var context = TestContext.Create();
        context.SettingsService.Save(new AppSettings
        {
            ApiKey = "secret", FavoriteTicketIds = [42],
            CachedTickets = [new IssueDto { Id = 42, Subject = "Task" }]
        });
        var culture = CultureInfo.CurrentCulture;
        var uiCulture = CultureInfo.CurrentUICulture;
        var pending = new TaskCompletionSource<TimeEntryOperationResult>();
        context.TimeEntryService.PendingCreate = pending;
        var viewModel = new TimeEntriesViewModel(context.SettingsService, context.TimeEntryService);
        try
        {
            UiLanguages.Use("de");
            viewModel.ReloadFavorites();
            var row = Assert.Single(viewModel.FavoriteRows);
            row.SpentOn = new DateTime(2026, 10, 20);
            row.SelectedActivity = new TimeEntryActivityDto { Id = 1 };
            var request = row.CreateTimeEntryCommand.ExecuteAsync(null);
            pending.SetResult(new TimeEntryOperationResult
            {
                Success = true,
                Localized = LocalizedMessage.FromKey(TextKeys.TimeEntriesCreated)
            });
            await request;

            Assert.Equal("Zeiteintrag wurde erstellt.", viewModel.StatusMessage);
            UiLanguages.Use("en");
            Assert.Equal("Time entry was created.", viewModel.StatusMessage);
        }
        finally
        {
            UiLanguages.Use("de");
            CultureInfo.CurrentCulture = culture;
            CultureInfo.CurrentUICulture = uiCulture;
        }
    }

    [Fact]
    public async Task Booking_and_today_copy_follows_the_active_language()
    {
        using var context = TestContext.Create();
        context.SettingsService.Save(new AppSettings
        {
            BaseUrl = "https://redmine.example/", ApiKey = "secret", FavoriteTicketIds = [42],
            CachedTickets = [new IssueDto { Id = 42, Subject = "Task" }]
        });
        context.TimeEntryService.Entries =
        [
            new TimeEntryDto { Id = 10, Issue_Id = 42, Spent_On = RedmineDates.FormatSpentOn(DateTime.Today), Hours = 1.5, Activity_Id = 7 }
        ];
        var viewModel = new TimeEntriesViewModel(context.SettingsService, context.TimeEntryService);
        try
        {
            UiLanguages.Use("de");
            viewModel.ReloadFavorites();
            await viewModel.ReloadTodayBookedHoursAsync();
            var row = Assert.Single(viewModel.FavoriteRows);
            var entry = Assert.Single(viewModel.TodayTimeEntries);
            var date = new DateTime(2026, 3, 4);
            row.SpentOn = date;
            row.Hours = "1,5";
            var hoursEdit = entry.Hours;

            Assert.Equal("1,5 h", viewModel.TodayBookedHoursDisplay);
            Assert.Equal("1 Eintrag", viewModel.TodayEntriesSummary);
            Assert.Equal("1,5 h", entry.HoursDisplay);
            Assert.Equal("Aktivität #7", entry.ActivityName);
            Assert.Equal("Mittwoch, 04.03.2026", row.SelectedDateLabel);
            Assert.Equal("Mi, 04.03.", row.SpentOnShortLabel);
            Assert.Equal("1,5 h buchen", row.BookActionLabel);

            UiLanguages.Use("en");

            Assert.Equal("1.5 h", viewModel.TodayBookedHoursDisplay);
            Assert.Equal("1 entry", viewModel.TodayEntriesSummary);
            Assert.Equal("1.5 h", entry.HoursDisplay);
            Assert.Equal("Activity #7", entry.ActivityName);
            Assert.Equal("Wednesday, 4 Mar 2026", row.SelectedDateLabel);
            Assert.Equal("Wed, 4 Mar", row.SpentOnShortLabel);
            Assert.Equal("Book 1.5 h", row.BookActionLabel);
            Assert.Equal(hoursEdit, entry.Hours);

            row.SpentOn = null;
            Assert.Equal("No date", row.SelectedDateLabel);
        }
        finally
        {
            UiLanguages.Use("de");
        }
    }

    [Fact]
    public void Booking_date_picker_format_follows_the_ui_language()
    {
        using var context = TestContext.Create();
        context.SettingsService.Save(new AppSettings
        {
            BaseUrl = "https://redmine.example/", ApiKey = "secret", FavoriteTicketIds = [42],
            CachedTickets = [new IssueDto { Id = 42, Subject = "Task" }]
        });
        var culture = CultureInfo.CurrentCulture;
        var uiCulture = CultureInfo.CurrentUICulture;
        var viewModel = new TimeEntriesViewModel(context.SettingsService, context.TimeEntryService);
        try
        {
            UiLanguages.Use("en");
            viewModel.ReloadFavorites();
            var row = Assert.Single(viewModel.FavoriteRows);
            Assert.Equal("d MMM yyyy", row.DatePickerFormat);

            UiLanguages.Use("de");
            Assert.Equal("dd.MM.yyyy", row.DatePickerFormat);
        }
        finally
        {
            UiLanguages.Use("de");
            CultureInfo.CurrentCulture = culture;
            CultureInfo.CurrentUICulture = uiCulture;
        }
    }

    [Fact]
    public async Task Status_warnings_and_hour_suggestions_are_rebuilt_when_the_language_changes()
    {
        using var context = TestContext.Create();
        context.SettingsService.Save(new AppSettings
        {
            BaseUrl = "https://redmine.example/", ApiKey = "secret", FavoriteTicketIds = [42],
            CachedTickets = [new IssueDto { Id = 42, Subject = "Task" }]
        });
        var culture = CultureInfo.CurrentCulture;
        var uiCulture = CultureInfo.CurrentUICulture;
        var viewModel = new TimeEntriesViewModel(context.SettingsService, context.TimeEntryService);
        try
        {
            UiLanguages.Use("de");
            viewModel.ReloadFavorites();
            var row = Assert.Single(viewModel.FavoriteRows);
            row.Hours = "1,5";
            viewModel.PrepareForIssue(999);
            row.AddWarning(TextKeys.BookingFormLoadFailed);

            Assert.Equal("#999 ist nicht in der lokalen Ticketliste.", viewModel.StatusMessage);
            Assert.Equal(UiText.Instance[TextKeys.BookingFormLoadFailed], row.WarningMessage);
            Assert.Equal(["0,25 h", "0,5 h", "1 h", "2 h", "4 h", "8 h"], row.QuickHours.Select(chip => chip.Label));
            Assert.Equal(["0.25", "0.5", "1", "2", "4", "8"], row.QuickHours.Select(chip => chip.Value));
            Assert.Equal("1,5", row.HoursPlaceholder);
            Assert.Equal("z. B. 1,5", row.HoursExamplePlaceholder);

            UiLanguages.Use("en");

            Assert.Equal("#999 is not in the local ticket list.", viewModel.StatusMessage);
            Assert.Equal("The form data could not be loaded. Please reopen the card.", row.WarningMessage);
            Assert.Equal(["0.25 h", "0.5 h", "1 h", "2 h", "4 h", "8 h"], row.QuickHours.Select(chip => chip.Label));
            Assert.Equal(["0.25", "0.5", "1", "2", "4", "8"], row.QuickHours.Select(chip => chip.Value));
            Assert.Equal("1.5", row.HoursPlaceholder);
            Assert.Equal("e.g. 1.5", row.HoursExamplePlaceholder);
            Assert.Equal("1,5", row.Hours); // an open numeric edit field is not rewritten

            row.SetHoursCommand.Execute(row.QuickHours[0].Value);
            Assert.Equal("0.25", row.Hours);

            // A warning created in German is still removed by key after the switch.
            await row.EnsureFormLoadedAsync();
            Assert.False(row.HasWarningMessage);
            Assert.Equal(string.Empty, row.WarningMessage);
        }
        finally
        {
            UiLanguages.Use("de");
            CultureInfo.CurrentCulture = culture;
            CultureInfo.CurrentUICulture = uiCulture;
        }
    }

    private sealed class TestContext : IDisposable
    {
        private readonly string _settingsPath;

        private TestContext(string settingsPath, AppSettingsService settingsService, FakeTimeEntryService timeEntryService)
        {
            _settingsPath = settingsPath;
            SettingsService = settingsService;
            TimeEntryService = timeEntryService;
        }

        public AppSettingsService SettingsService { get; }
        public FakeTimeEntryService TimeEntryService { get; }

        public static TestContext Create()
        {
            var settingsPath = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N") + ".json");
            var settingsService = new AppSettingsService(settingsPath, NullLogger<AppSettingsService>.Instance);
            return new TestContext(settingsPath, settingsService, new FakeTimeEntryService());
        }

        public void Dispose()
        {
            SettingsService.FlushAsync().GetAwaiter().GetResult();
            foreach (var cache in Directory.EnumerateFiles(Path.GetDirectoryName(_settingsPath)!, Path.GetFileName(_settingsPath) + ".tickets.*.json")) File.Delete(cache);
            if (File.Exists(_settingsPath))
            {
                File.Delete(_settingsPath);
            }

            var tempPath = _settingsPath + ".tmp";
            if (File.Exists(tempPath))
            {
                File.Delete(tempPath);
            }
        }
    }

    private sealed class FakeTimeEntryService : ITimeEntryService
    {
        public IReadOnlyList<TimeEntryDto> Entries { get; set; } = [];

        public TaskCompletionSource<TimeEntryOperationResult>? PendingCreate { get; set; }

        public List<TimeEntryCreateRequest> CreatedRequests { get; } = [];

        public bool LoadSuccess { get; set; } = true;

        public Task<IReadOnlyList<TimeEntryActivityDto>> GetActivitiesAsync(
            string baseUrl,
            string apiKey,
            int? issueId = null,
            int? projectId = null,
            CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<TimeEntryActivityDto>>([]);

        public Task<IReadOnlyList<TimeEntryCustomFieldValueDto>> GetRecentCustomFieldValuesAsync(
            string baseUrl,
            string apiKey,
            int? issueId = null,
            int? projectId = null,
            CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<TimeEntryCustomFieldValueDto>>([]);

        public Task<TimeEntryLoadResult> GetMyTimeEntriesAsync(
            string baseUrl,
            string apiKey,
            DateTime from,
            DateTime to,
            CancellationToken cancellationToken = default) =>
            Task.FromResult(LoadSuccess
                ? new TimeEntryLoadResult { Success = true, Entries = Entries }
                : new TimeEntryLoadResult { Success = false, Message = "load failed" });

        public Task<TimeEntryOperationResult> CreateTimeEntryAsync(
            string baseUrl,
            string apiKey,
            TimeEntryCreateRequest request,
            CancellationToken cancellationToken = default)
        {
            CreatedRequests.Add(request);
            return PendingCreate?.Task ?? Task.FromResult(new TimeEntryOperationResult { Success = true });
        }

        public Task<TimeEntryOperationResult> UpdateTimeEntryAsync(
            string baseUrl,
            string apiKey,
            int timeEntryId,
            TimeEntryUpdateRequest request,
            CancellationToken cancellationToken = default) =>
            Task.FromResult(new TimeEntryOperationResult { Success = true });

        public Task<TimeEntryOperationResult> DeleteTimeEntryAsync(
            string baseUrl,
            string apiKey,
            int timeEntryId,
            CancellationToken cancellationToken = default) =>
            Task.FromResult(new TimeEntryOperationResult { Success = true });
    }
}

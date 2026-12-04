namespace EasyRedmineTool.Tests;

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

public class WeeklySummaryViewModelTests
{
    [Fact]
    public void PrepareView_does_not_request_time_entries()
    {
        using var context = TestContext.Create();
        context.SettingsService.Save(new AppSettings
        {
            BaseUrl = "https://redmine.example/",
            ApiKey = "secret"
        });

        var viewModel = new WeeklySummaryViewModel(context.SettingsService, context.TimeEntryService);
        viewModel.PrepareView();

        Assert.Equal(0, context.TimeEntryService.LoadCallCount);
        Assert.False(viewModel.HasLoadedData);
        Assert.Contains("Daten laden", viewModel.StatusMessage, StringComparison.Ordinal);
        Assert.Contains("Q", viewModel.CurrentQuarterLabel, StringComparison.Ordinal);
    }

    [Fact]
    public async Task ReloadWeeklySummaryAsync_shows_message_when_api_key_missing()
    {
        using var context = TestContext.Create();
        var viewModel = new WeeklySummaryViewModel(context.SettingsService, context.TimeEntryService);

        await viewModel.ReloadWeeklySummaryAsync();

        Assert.Contains("API-Key fehlt", viewModel.StatusMessage, StringComparison.Ordinal);
        Assert.Empty(viewModel.WeeklyHours);
        Assert.False(viewModel.IsBusy);
    }

    [Fact]
    public async Task ReloadWeeklySummaryAsync_uses_latest_request_when_called_twice()
    {
        using var context = TestContext.Create();
        context.SettingsService.Save(new AppSettings
        {
            BaseUrl = "https://redmine.example/",
            ApiKey = "secret"
        });
        context.TimeEntryService.FirstCallDelay = TimeSpan.FromMilliseconds(150);
        context.TimeEntryService.NextEntries =
        [
            new TimeEntryDto
            {
                Issue_Id = 1,
                Spent_On = RedmineDates.FormatSpentOn(DateTime.Today),
                Hours = 99
            }
        ];
        context.TimeEntryService.LatestEntries =
        [
            new TimeEntryDto
            {
                Issue_Id = 2,
                Spent_On = RedmineDates.FormatSpentOn(DateTime.Today),
                Hours = 2
            }
        ];

        var viewModel = new WeeklySummaryViewModel(context.SettingsService, context.TimeEntryService);

        var firstCall = viewModel.ReloadWeeklySummaryAsync();
        await viewModel.ReloadWeeklySummaryAsync();
        await firstCall;

        Assert.Equal(2, viewModel.WeeklyTotalHours);
        Assert.True(viewModel.HasLoadedData);
        Assert.Equal("Aktualisieren", viewModel.LoadActionLabel);
        Assert.False(viewModel.IsBusy);
    }

    [Fact]
    public async Task PrepareView_keeps_loaded_data_without_new_request()
    {
        using var context = TestContext.Create();
        context.SettingsService.Save(new AppSettings
        {
            BaseUrl = "https://redmine.example/",
            ApiKey = "secret"
        });
        context.TimeEntryService.NextEntries =
        [
            new TimeEntryDto
            {
                Issue_Id = 1,
                Spent_On = RedmineDates.FormatSpentOn(DateTime.Today),
                Hours = 4
            }
        ];

        var viewModel = new WeeklySummaryViewModel(context.SettingsService, context.TimeEntryService);
        await viewModel.ReloadWeeklySummaryAsync();
        var callsAfterLoad = context.TimeEntryService.LoadCallCount;

        viewModel.PrepareView();

        Assert.Equal(callsAfterLoad, context.TimeEntryService.LoadCallCount);
        Assert.True(viewModel.HasLoadedData);
        Assert.Equal(4, viewModel.WeeklyTotalHours);
    }

    [Fact]
    public void PrepareView_builds_one_bar_per_quarter_week_with_target_line()
    {
        using var context = TestContext.Create();
        context.SettingsService.Save(new AppSettings
        {
            BaseUrl = "https://redmine.example/",
            ApiKey = "secret",
            WeeklyTargetHours = 30
        });

        var viewModel = new WeeklySummaryViewModel(context.SettingsService, context.TimeEntryService);
        viewModel.PrepareView();

        Assert.InRange(viewModel.ChartWeeks.Count, 13, 15);
        Assert.Single(viewModel.ChartWeeks, bar => bar.IsCurrentWeek);
        Assert.Equal("Wochenziel 30 h", viewModel.WeeklyTargetLabel);
        Assert.Equal(Math.Round(30 / 33.0 * WeeklySummaryViewModel.ChartHeight, 1), viewModel.TargetLineOffset);
        Assert.Equal("–", viewModel.TotalHoursDisplay);
    }

    [Fact]
    public async Task Selecting_a_week_filters_ticket_shares_and_toggles_back()
    {
        using var context = TestContext.Create();
        context.SettingsService.Save(new AppSettings
        {
            BaseUrl = "https://redmine.example/",
            ApiKey = "secret"
        });
        context.TimeEntryService.NextEntries =
        [
            new TimeEntryDto { Issue_Id = 1, Spent_On = RedmineDates.FormatSpentOn(DateTime.Today), Hours = 3 },
            new TimeEntryDto { Issue_Id = 2, Spent_On = RedmineDates.FormatSpentOn(DateTime.Today), Hours = 1 }
        ];

        var viewModel = new WeeklySummaryViewModel(context.SettingsService, context.TimeEntryService);
        await viewModel.ReloadWeeklySummaryAsync();

        var current = Assert.Single(viewModel.ChartWeeks, bar => bar.IsCurrentWeek);
        Assert.Equal(4, current.Hours);
        Assert.Equal("4 h", viewModel.TotalHoursDisplay);
        Assert.Equal([1, 2], viewModel.DetailTickets.Select(t => t.IssueId));
        Assert.Equal(0.75, viewModel.DetailTickets[0].Share, 2);

        viewModel.SelectChartWeekCommand.Execute(current);
        Assert.Same(current, viewModel.SelectedChartWeek);
        Assert.True(current.IsSelected);

        viewModel.SelectChartWeekCommand.Execute(current);
        Assert.Null(viewModel.SelectedChartWeek);
        Assert.False(current.IsSelected);
    }

    [Fact]
    public async Task Summary_copy_and_hours_follow_the_active_language()
    {
        using var context = TestContext.Create();
        var culture = CultureInfo.CurrentCulture;
        var uiCulture = CultureInfo.CurrentUICulture;
        try
        {
            UiLanguages.Use("de");
            context.SettingsService.Save(new AppSettings
            {
                BaseUrl = "https://redmine.example/",
                ApiKey = "secret",
                WeeklyTargetHours = 37.5
            });
            context.TimeEntryService.NextEntries =
            [
                new TimeEntryDto { Issue_Id = 1, Spent_On = RedmineDates.FormatSpentOn(DateTime.Today), Hours = 3.5 },
                new TimeEntryDto { Issue_Id = 2, Spent_On = RedmineDates.FormatSpentOn(DateTime.Today), Hours = 1 }
            ];
            var viewModel = new WeeklySummaryViewModel(context.SettingsService, context.TimeEntryService);
            var quarterLabel = viewModel.CurrentQuarterLabel;
            var quarterNumber = ((DateTime.Today.Month - 1) / 3) + 1;
            var week = ISOWeek.GetWeekOfYear(DateTime.Today);
            var year = ISOWeek.GetYear(DateTime.Today);
            var quarterStart = new DateTime(DateTime.Today.Year, ((quarterNumber - 1) * 3) + 1, 1);
            var quarterEnd = quarterStart.AddMonths(3).AddDays(-1);
            var german = CultureInfo.GetCultureInfo("de-DE");
            var english = CultureInfo.GetCultureInfo("en-GB");

            var germanRange = $"{quarterStart.ToString("dd.MM.", german)} – {quarterEnd.ToString("dd.MM.yyyy", german)}";
            var englishRange = $"{quarterStart.ToString("d MMM", english)} – {quarterEnd.ToString("d MMM yyyy", english)}";
            Assert.Equal($"Q{quarterNumber} {DateTime.Today.Year} ({germanRange})", quarterLabel);
            Assert.Equal($"{quarterLabel}: Klicke auf „Daten laden“, um die Auswertung abzurufen.", viewModel.StatusMessage);
            Assert.Contains(germanRange, viewModel.StatusMessage, StringComparison.Ordinal);
            Assert.Equal("Daten laden", viewModel.LoadActionLabel);

            UiLanguages.Use("en");
            Assert.Equal($"Q{quarterNumber} {DateTime.Today.Year} ({englishRange})", viewModel.CurrentQuarterLabel);
            Assert.Contains(englishRange, viewModel.StatusMessage, StringComparison.Ordinal);
            Assert.DoesNotContain(germanRange, viewModel.StatusMessage, StringComparison.Ordinal);
            UiLanguages.Use("de");
            Assert.Contains(germanRange, viewModel.StatusMessage, StringComparison.Ordinal);

            await viewModel.ReloadWeeklySummaryAsync();
            var current = Assert.Single(viewModel.ChartWeeks, bar => bar.IsCurrentWeek);
            var ticket = viewModel.DetailTickets[0];
            var barRefreshed = false;
            var ticketRefreshed = false;
            current.PropertyChanged += (_, args) => barRefreshed |= string.IsNullOrEmpty(args.PropertyName);
            ticket.PropertyChanged += (_, args) => ticketRefreshed |= string.IsNullOrEmpty(args.PropertyName);
            viewModel.SelectChartWeekCommand.Execute(current);

            Assert.Equal(string.Empty, viewModel.StatusMessage);
            Assert.Equal("Aktualisieren", viewModel.LoadActionLabel);
            Assert.Equal($"Q{quarterNumber} {DateTime.Today.Year}", viewModel.QuarterName);
            Assert.Equal($"{quarterStart.ToString("dd.MM.", german)} – {quarterEnd.ToString("dd.MM.yyyy", german)}", viewModel.QuarterRangeLabel);
            Assert.Equal("Wochenziel 37,5 h", viewModel.WeeklyTargetLabel);
            Assert.Equal("4,5 h", viewModel.TotalHoursDisplay);
            Assert.Equal($"Diese Woche (KW {week})", viewModel.CurrentWeekTitle);
            Assert.Equal("4,5 h", viewModel.CurrentWeekDisplay);
            Assert.Equal("noch 33 h bis zum Ziel", viewModel.CurrentWeekCaption);
            Assert.Equal($"KW {week}", current.Label);
            Assert.Equal($"KW {week} / {year}: 4,5 h", current.ToolTip);
            Assert.Equal($"Tickets in KW {week}", viewModel.DetailTitle);
            Assert.Equal("Anteil an 4,5 h", viewModel.DetailCaption);
            Assert.Equal("3,5 h", ticket.HoursDisplay);
            Assert.Equal($"KW {week} / {year}", viewModel.WeeklyHours.Single().Label);
            Assert.Equal("3,5 h", viewModel.WeeklyHours.Single().Tickets[0].HoursDisplay);

            UiLanguages.Use("en");

            Assert.True(barRefreshed);
            Assert.True(ticketRefreshed);
            Assert.Equal("Refresh", viewModel.LoadActionLabel);
            Assert.Equal($"Q{quarterNumber} {DateTime.Today.Year}", viewModel.QuarterName);
            Assert.Equal("Weekly target 37.5 h", viewModel.WeeklyTargetLabel);
            Assert.Equal("4.5 h", viewModel.TotalHoursDisplay);
            Assert.Equal($"This week (W {week})", viewModel.CurrentWeekTitle);
            Assert.Equal("4.5 h", viewModel.CurrentWeekDisplay);
            Assert.Equal("33 h to go to the target", viewModel.CurrentWeekCaption);
            Assert.Equal($"W {week}", current.Label);
            Assert.Equal($"W {week} / {year}: 4.5 h", current.ToolTip);
            Assert.Equal($"Tickets in W {week}", viewModel.DetailTitle);
            Assert.Equal("Share of 4.5 h", viewModel.DetailCaption);
            Assert.Equal("3.5 h", ticket.HoursDisplay);
            Assert.Equal($"W {week} / {year}", viewModel.WeeklyHours.Single().Label);
            Assert.Equal("3.5 h", viewModel.WeeklyHours.Single().Tickets[0].HoursDisplay);
            Assert.Equal($"{quarterStart.ToString("d MMM", english)} – {quarterEnd.ToString("d MMM yyyy", english)}", viewModel.QuarterRangeLabel);

            viewModel.SelectChartWeekCommand.Execute(null);
            Assert.Equal("Tickets this quarter", viewModel.DetailTitle);
        }
        finally
        {
            UiLanguages.Use("de");
            CultureInfo.CurrentCulture = culture;
            CultureInfo.CurrentUICulture = uiCulture;
        }
    }

    [Fact]
    public void Summary_status_text_and_counts_of_one_use_singular_wording()
    {
        using var context = TestContext.Create();
        var culture = CultureInfo.CurrentCulture;
        var uiCulture = CultureInfo.CurrentUICulture;
        try
        {
            UiLanguages.Use("de");
            var viewModel = new WeeklySummaryViewModel(context.SettingsService, context.TimeEntryService);
            Assert.Contains("„Daten laden“", viewModel.StatusMessage, StringComparison.Ordinal);
            Assert.Equal("1 abgeschlossene Woche", UiText.Instance[TextKeys.SummaryCaptionCompletedWeeksOne]);
            Assert.Equal("3 abgeschlossene Wochen", UiText.Instance.Get(TextKeys.SummaryCaptionCompletedWeeks, 3));

            UiLanguages.Use("en");

            Assert.Contains("“Load data”", viewModel.StatusMessage, StringComparison.Ordinal);
            Assert.Equal("1 completed week", UiText.Instance[TextKeys.SummaryCaptionCompletedWeeksOne]);
            Assert.Equal("3 completed weeks", UiText.Instance.Get(TextKeys.SummaryCaptionCompletedWeeks, 3));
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

        private TestContext(string settingsPath, AppSettingsService settingsService, DelayedTimeEntryService timeEntryService)
        {
            _settingsPath = settingsPath;
            SettingsService = settingsService;
            TimeEntryService = timeEntryService;
        }

        public AppSettingsService SettingsService { get; }
        public DelayedTimeEntryService TimeEntryService { get; }

        public static TestContext Create()
        {
            var settingsPath = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N") + ".json");
            var settingsService = new AppSettingsService(settingsPath, NullLogger<AppSettingsService>.Instance);
            return new TestContext(settingsPath, settingsService, new DelayedTimeEntryService());
        }

        public void Dispose()
        {
            SettingsService.FlushAsync().GetAwaiter().GetResult();
            foreach (var cache in Directory.EnumerateFiles(Path.GetDirectoryName(_settingsPath)!, Path.GetFileName(_settingsPath) + ".tickets.*.json")) File.Delete(cache);
            if (File.Exists(_settingsPath))
            {
                File.Delete(_settingsPath);
            }
        }
    }

    private sealed class DelayedTimeEntryService : ITimeEntryService
    {
        private int _callCount;

        public int LoadCallCount => _callCount;

        public TimeSpan FirstCallDelay { get; set; }
        public IReadOnlyList<TimeEntryDto> NextEntries { get; set; } = [];
        public IReadOnlyList<TimeEntryDto> LatestEntries { get; set; } = [];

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

        public async Task<TimeEntryLoadResult> GetMyTimeEntriesAsync(
            string baseUrl,
            string apiKey,
            DateTime from,
            DateTime to,
            CancellationToken cancellationToken = default)
        {
            _callCount++;
            if (_callCount == 1 && FirstCallDelay > TimeSpan.Zero)
            {
                await Task.Delay(FirstCallDelay, cancellationToken);
            }

            cancellationToken.ThrowIfCancellationRequested();

            var entries = _callCount == 1 ? NextEntries : LatestEntries;
            return new TimeEntryLoadResult
            {
                Success = true,
                Entries = entries
            };
        }

        public Task<TimeEntryOperationResult> CreateTimeEntryAsync(
            string baseUrl,
            string apiKey,
            TimeEntryCreateRequest request,
            CancellationToken cancellationToken = default) =>
            Task.FromResult(new TimeEntryOperationResult { Success = true });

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

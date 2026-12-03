namespace EasyRedmineTool.Desktop.Tests;

using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Threading;
using Avalonia.VisualTree;
using EasyRedmineTool.Core.Configuration;
using EasyRedmineTool.Core.Localization;
using EasyRedmineTool.Core.Models.TimeEntries;
using EasyRedmineTool.Core.Models.Tickets;
using EasyRedmineTool.Core.Services.Interfaces;
using EasyRedmineTool.Core.ViewModels;
using EasyRedmineTool.Desktop.Views;
using System.Globalization;

public sealed class TimeEntriesViewVirtualizationTests
{
    [AvaloniaFact]
    public async Task Five_hundred_tickets_realize_viewport_only_and_selection_retains_draft()
    {
        var settings = new MemorySettings(new AppSettings
        {
            BaseUrl = "https://fake.example/", ApiKey = "fake-key",
            CachedTickets = Enumerable.Range(1, 500).Select(id => new IssueDto { Id = id, Subject = $"Ticket {id}" }).ToList()
        });
        var service = new FormService();
        using var vm = new TimeEntriesViewModel(settings, service) { ShowFavoritesOnly = false };
        vm.ReloadFavorites();
        Assert.Equal(500, vm.FilteredFavoriteRows.Count);
        Assert.Same(vm.FilteredFavoriteRows[0], vm.SelectedRow);
        Assert.Equal(0, service.ActivityCalls);
        Assert.Equal(0, service.FieldCalls);

        var view = new TimeEntriesView { DataContext = vm };
        var window = new Window { Width = 1100, Height = 900, Content = view };
        try
        {
            window.Show();
            // The form load starts from the card's Loaded event; under CPU contention (parallel test
            // assemblies in CI) that takes more than a fixed number of dispatcher passes.
            await SettleUntilAsync(window, () => service.ActivityCalls > 0);
            var list = view.FindControl<ListBox>("BookingRows")!;
            Assert.NotNull(list);
            Assert.InRange(list.GetRealizedContainers().Count(), 1, 30);

            // Only the ticket shown in the booking form loads its form data.
            Assert.Equal(1, service.ActivityCalls);
            Assert.Equal(1, service.MaxConcurrentActivities);
            service.ReleaseActivities();
            await SettleUntilAsync(window, () => service.FieldCalls > 0);
            Assert.Equal(1, service.FieldCalls);
            Assert.Equal([1], service.LoadedIssueIds);

            var row = vm.FilteredFavoriteRows[0];
            var detail = view.FindControl<Border>("BookingDetail")!;
            Assert.Same(row, detail.DataContext);
            var hoursInput = detail.GetVisualDescendants().OfType<TextBox>().Single(box => box.Classes.Contains("hours-input"));
            hoursInput.Text = "3,75";
            row.Comments = "draft survives switching tickets";
            row.SpentOn = new DateTime(2026, 10, 27);
            var activity = row.Activities[0];
            row.SelectedActivity = activity;
            var field = Assert.Single(row.CustomFields);
            field.Value = "draft field";
            await SettleAsync(window);
            Assert.Equal("3,75", row.Hours);

            var last = vm.FilteredFavoriteRows[^1];
            list.ScrollIntoView(last);
            vm.SelectedRow = last;
            await SettleUntilAsync(window, () => service.LoadedIssueIds.Contains(500));
            Assert.InRange(list.GetRealizedContainers().Count(), 1, 30);
            Assert.Null(list.ContainerFromItem(row));
            Assert.Same(last, detail.DataContext);
            Assert.Contains(500, service.LoadedIssueIds);

            list.ScrollIntoView(row);
            vm.SelectedRow = row;
            await SettleAsync(window);
            Assert.Same(row, detail.DataContext);
            Assert.Equal("3,75", hoursInput.Text);
            Assert.Equal("3,75", row.Hours);
            Assert.Equal("draft survives switching tickets", row.Comments);
            Assert.Equal(new DateTime(2026, 10, 27), row.SpentOn);
            Assert.Same(activity, row.SelectedActivity);
            Assert.Same(field, Assert.Single(row.CustomFields));
            Assert.Equal("draft field", field.Value);
            Assert.Equal(1, service.LoadedIssueIds.Count(id => id == 1));
            Assert.Equal(2, service.ActivityCalls);
            Assert.Equal(1, service.MaxConcurrentActivities);
        }
        finally { window.Close(); }
    }

    [AvaloniaFact]
    public async Task Quick_hour_chips_follow_the_active_language_and_pass_unitless_numbers()
    {
        var culture = CultureInfo.CurrentCulture;
        var uiCulture = CultureInfo.CurrentUICulture;
        UiLanguages.Use("de");
        var settings = new MemorySettings(new AppSettings
        {
            BaseUrl = "https://fake.example/", ApiKey = "fake-key",
            CachedTickets = [new IssueDto { Id = 1, Subject = "Ticket 1" }]
        });
        var service = new FormService();
        service.ReleaseActivities();
        using var vm = new TimeEntriesViewModel(settings, service) { ShowFavoritesOnly = false };
        vm.ReloadFavorites();

        var view = new TimeEntriesView { DataContext = vm };
        var window = new Window { Width = 1100, Height = 900, Content = view };
        try
        {
            window.Show();
            await SettleAsync(window);
            var detail = view.FindControl<Border>("BookingDetail")!;

            var deChips = detail.GetVisualDescendants().OfType<Button>()
                .Where(button => button.Classes.Contains("chip"))
                .ToList();
            Assert.Equal(["0,25 h", "0,5 h", "1 h", "2 h", "4 h", "8 h"], deChips.Select(button => button.Content?.ToString()));
            Assert.Equal(["0,25", "0,5", "1", "2", "4", "8"], deChips.Select(button => button.CommandParameter?.ToString()));

            UiLanguages.Use("en");
            await SettleAsync(window);

            var enChips = detail.GetVisualDescendants().OfType<Button>()
                .Where(button => button.Classes.Contains("chip"))
                .ToList();
            Assert.Equal(["0.25 h", "0.5 h", "1 h", "2 h", "4 h", "8 h"], enChips.Select(button => button.Content?.ToString()));
            Assert.Equal(["0.25", "0.5", "1", "2", "4", "8"], enChips.Select(button => button.CommandParameter?.ToString()));

            enChips[0].Command!.Execute(enChips[0].CommandParameter);
            await SettleAsync(window);
            Assert.Equal("0.25", vm.SelectedRow!.Hours);
            Assert.Contains("active", enChips[0].Classes);
        }
        finally
        {
            UiLanguages.Use("de");
            CultureInfo.CurrentCulture = culture;
            CultureInfo.CurrentUICulture = uiCulture;
            window.Close();
        }
    }

    private static async Task SettleUntilAsync(Window window, Func<bool> condition)
    {
        var deadline = DateTime.UtcNow.AddSeconds(10);
        await SettleAsync(window);
        while (!condition() && DateTime.UtcNow < deadline)
        {
            await Task.Delay(10);
            await SettleAsync(window);
        }
    }

    private static async Task SettleAsync(Window window)
    {
        for (var pass = 0; pass < 8; pass++)
        {
            window.UpdateLayout();
            await Dispatcher.UIThread.InvokeAsync(() => { }, DispatcherPriority.Background);
        }
    }

    private sealed class MemorySettings(AppSettings settings) : IAppSettingsService
    {
        public string SettingsFilePath => "in-memory";
        public AppSettings Load() => settings;
        public void Save(AppSettings value) => settings = value;
        public void Update(Action<AppSettings> configure) => configure(settings);
    }

    private sealed class FormService : ITimeEntryService
    {
        private readonly TaskCompletionSource _activitiesReady = new(TaskCreationOptions.RunContinuationsAsynchronously);
        private int _active;
        public int ActivityCalls { get; private set; }
        public int FieldCalls { get; private set; }
        public int MaxConcurrentActivities { get; private set; }
        public List<int> LoadedIssueIds { get; } = [];
        public void ReleaseActivities() => _activitiesReady.TrySetResult();

        public async Task<IReadOnlyList<TimeEntryActivityDto>> GetActivitiesAsync(string baseUrl, string apiKey, int? issueId = null, int? projectId = null, CancellationToken cancellationToken = default)
        {
            ActivityCalls++;
            LoadedIssueIds.Add(issueId!.Value);
            MaxConcurrentActivities = Math.Max(MaxConcurrentActivities, ++_active);
            try
            {
                await _activitiesReady.Task.WaitAsync(cancellationToken);
                return [new() { Id = 1, Name = "Development" }];
            }
            finally { _active--; }
        }

        public Task<IReadOnlyList<TimeEntryCustomFieldValueDto>> GetRecentCustomFieldValuesAsync(string baseUrl, string apiKey, int? issueId = null, int? projectId = null, CancellationToken cancellationToken = default)
        {
            FieldCalls++;
            return Task.FromResult<IReadOnlyList<TimeEntryCustomFieldValueDto>>([new() { Id = 17, Name = "Reference", Value = "initial" }]);
        }

        public Task<TimeEntryLoadResult> GetMyTimeEntriesAsync(string baseUrl, string apiKey, DateTime from, DateTime to, CancellationToken cancellationToken = default) =>
            Task.FromResult(new TimeEntryLoadResult { Success = true });
        public Task<TimeEntryOperationResult> CreateTimeEntryAsync(string baseUrl, string apiKey, TimeEntryCreateRequest request, CancellationToken cancellationToken = default) => throw new InvalidOperationException("No writes permitted in this test.");
        public Task<TimeEntryOperationResult> UpdateTimeEntryAsync(string baseUrl, string apiKey, int timeEntryId, TimeEntryUpdateRequest request, CancellationToken cancellationToken = default) => throw new InvalidOperationException("No writes permitted in this test.");
        public Task<TimeEntryOperationResult> DeleteTimeEntryAsync(string baseUrl, string apiKey, int timeEntryId, CancellationToken cancellationToken = default) => throw new InvalidOperationException("No writes permitted in this test.");
    }
}

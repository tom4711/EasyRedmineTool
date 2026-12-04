namespace EasyRedmineTool.Mobile.ViewModels;

using Avalonia.Threading;

using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

using EasyRedmineTool.Core.Configuration;
using EasyRedmineTool.Core.Localization;
using EasyRedmineTool.Core.Services.Interfaces;
using EasyRedmineTool.Core.ViewModels;

using System.ComponentModel;

public enum MobileTab
{
    Book,
    Today,
    Tickets,
    Settings
}

/// <summary>
/// Phone navigation: a bottom tab bar plus one pushed page (the booking form for a ticket).
/// All business logic stays in the shared Core view models.
/// </summary>
public partial class MobileShellViewModel : ViewModelBase, IDisposable
{
    private readonly IAppSettingsService _appSettingsService;
    private CancellationTokenSource? _detailFormCts;
    private bool _disposed;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsBookTab), nameof(IsTodayTab), nameof(IsTicketsTab), nameof(IsSettingsTab), nameof(PageTitle))]
    private MobileTab selectedTab;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(PageTitle), nameof(IsListPageVisible))]
    private bool isDetailOpen;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasPersistenceWarning))]
    private string persistenceWarning = string.Empty;

    [ObservableProperty]
    private double dailyTargetHours = WorkTargets.DailyTargetHours(WorkTargets.DefaultWeeklyTargetHours);

    public MobileShellViewModel(
        SettingsViewModel settingsViewModel,
        TicketListViewModel ticketListViewModel,
        TimeEntriesViewModel timeEntriesViewModel,
        IAppSettingsService appSettingsService)
    {
        Settings = settingsViewModel;
        Tickets = ticketListViewModel;
        TimeEntries = timeEntriesViewModel;
        _appSettingsService = appSettingsService;

        PersistenceWarning = _appSettingsService.LastPersistenceError ?? string.Empty;
        _appSettingsService.PersistenceFailed += OnPersistenceFailed;
        _appSettingsService.PersistenceSucceeded += OnPersistenceSucceeded;
        Settings.SettingsSaved += OnSettingsSaved;
        Settings.DemoStarted += OnDemoStarted;
        Settings.WorkPreferencesChanged += OnWorkPreferencesChanged;
        Tickets.BookTicketRequested += OnBookTicketRequested;
        TimeEntries.PropertyChanged += OnTimeEntriesPropertyChanged;

        RefreshDailyTarget();
        ShowInitialTab();
    }

    public SettingsViewModel Settings { get; }
    public TicketListViewModel Tickets { get; }
    public TimeEntriesViewModel TimeEntries { get; }

    public bool IsBookTab => SelectedTab == MobileTab.Book;
    public bool IsTodayTab => SelectedTab == MobileTab.Today;
    public bool IsTicketsTab => SelectedTab == MobileTab.Tickets;
    public bool IsSettingsTab => SelectedTab == MobileTab.Settings;
    public bool IsListPageVisible => !IsDetailOpen;
    public bool HasPersistenceWarning => !string.IsNullOrWhiteSpace(PersistenceWarning);

    public string PageTitle => IsDetailOpen ? UiText.Instance[TextKeys.ShellNavBookTime] : SelectedTab switch
    {
        MobileTab.Book => UiText.Instance[TextKeys.ShellTabBook],
        MobileTab.Today => UiText.Instance[TextKeys.ShellTabToday],
        MobileTab.Tickets => UiText.Instance[TextKeys.ShellNavTickets],
        _ => UiText.Instance[TextKeys.ShellNavSettings]
    };

    public string TodayProgressLabel =>
        UiText.Instance.Get(
            TextKeys.ShellProgressLabel,
            WorkTargets.FormatHours(TimeEntries.TodayBookedHours),
            WorkTargets.FormatHours(DailyTargetHours));

    public double TodayProgressValue => Math.Min(TimeEntries.TodayBookedHours, DailyTargetHours);

    public string TodayProgressSummary
    {
        get
        {
            var remaining = DailyTargetHours - TimeEntries.TodayBookedHours;
            var entries = TimeEntries.TodayEntriesSummary;
            return remaining > 0
                ? UiText.Instance.Get(TextKeys.ShellProgressRemaining, entries, WorkTargets.FormatHours(Math.Round(remaining, 2)))
                : UiText.Instance.Get(TextKeys.ShellProgressReached, entries);
        }
    }

    [RelayCommand]
    private void ShowBook()
    {
        CloseDetail();
        TimeEntries.ClearFocusedIssue();
        TimeEntries.ReloadFavorites();
        _ = TimeEntries.ReloadTodayBookedHoursAsync();
        SelectedTab = MobileTab.Book;
    }

    [RelayCommand]
    private void ShowToday()
    {
        CloseDetail();
        _ = TimeEntries.ReloadTodayBookedHoursAsync();
        SelectedTab = MobileTab.Today;
    }

    [RelayCommand]
    private void ShowTickets()
    {
        CloseDetail();
        Tickets.ReloadSettings();
        SelectedTab = MobileTab.Tickets;
    }

    [RelayCommand]
    private void ShowSettings()
    {
        CloseDetail();
        Settings.PrepareView();
        SelectedTab = MobileTab.Settings;
    }

    [RelayCommand]
    private void OpenRow(FavoriteTimeEntryRowViewModel? row)
    {
        if (row is null) return;
        CancelDetailFormLoad();
        TimeEntries.SelectedRow = row;
        _detailFormCts = new CancellationTokenSource();
        _ = row.EnsureFormLoadedAsync(_detailFormCts.Token);
        SelectedTab = MobileTab.Book;
        IsDetailOpen = true;
    }

    [RelayCommand]
    private void CloseDetail()
    {
        CancelDetailFormLoad();
        IsDetailOpen = false;
    }

    /// <summary>Called when the app returns to the foreground: "today" may have changed meanwhile.</summary>
    public void OnResumed() => _ = TimeEntries.ReloadTodayBookedHoursAsync();

    private void ShowInitialTab()
    {
        var settings = _appSettingsService.Load();
        if (string.IsNullOrWhiteSpace(settings.ApiKey))
        {
            ShowSettings();
            return;
        }

        var favorites = settings.FavoriteTicketIds.ToHashSet();
        if (settings.CachedTickets.Any(ticket => favorites.Contains(ticket.Id)))
        {
            ShowBook();
            return;
        }

        ShowTickets();
        _ = TimeEntries.ReloadTodayBookedHoursAsync();
    }

    private void OnBookTicketRequested(object? sender, int issueId)
    {
        TimeEntries.PrepareForIssue(issueId);
        _ = TimeEntries.ReloadTodayBookedHoursAsync();
        var row = TimeEntries.FilteredFavoriteRows.FirstOrDefault(item => item.Ticket.Id == issueId);
        if (row is null)
        {
            SelectedTab = MobileTab.Book;
            return;
        }

        OpenRow(row);
    }

    private void OnSettingsSaved(object? sender, EventArgs e)
    {
        PersistenceWarning = _appSettingsService.LastPersistenceError ?? string.Empty;
        Tickets.ReloadSettings();
        TimeEntries.ClearFocusedIssue();
        TimeEntries.ReloadFavorites();
        _ = TimeEntries.ReloadTodayBookedHoursAsync();
    }

    private void OnDemoStarted(object? sender, EventArgs e)
    {
        ShowTickets();
        _ = Tickets.LoadTicketsCommand.ExecuteAsync(null);
    }

    private void OnWorkPreferencesChanged(object? sender, EventArgs e) => RefreshDailyTarget();

    private void RefreshDailyTarget() =>
        DailyTargetHours = WorkTargets.DailyTargetHours(_appSettingsService.Load().WeeklyTargetHours);

    partial void OnDailyTargetHoursChanged(double value) => NotifyTodayProgress();

    private void OnTimeEntriesPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName is nameof(TimeEntriesViewModel.TodayBookedHours)
            or nameof(TimeEntriesViewModel.TodayEntriesSummary))
        {
            NotifyTodayProgress();
        }
    }

    private void NotifyTodayProgress()
    {
        OnPropertyChanged(nameof(TodayProgressLabel));
        OnPropertyChanged(nameof(TodayProgressValue));
        OnPropertyChanged(nameof(TodayProgressSummary));
    }

    private void OnPersistenceFailed(object? sender, PersistenceFailedEventArgs e) =>
        Dispatcher.UIThread.Post(() =>
        {
            if (!_disposed && _appSettingsService.LastPersistenceError == e.Message) PersistenceWarning = e.Message;
        });

    private void OnPersistenceSucceeded(object? sender, EventArgs e) =>
        Dispatcher.UIThread.Post(() =>
        {
            if (!_disposed && _appSettingsService.LastPersistenceError is null) PersistenceWarning = string.Empty;
        });

    private void CancelDetailFormLoad()
    {
        _detailFormCts?.Cancel();
        _detailFormCts?.Dispose();
        _detailFormCts = null;
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        CancelDetailFormLoad();
        _appSettingsService.PersistenceFailed -= OnPersistenceFailed;
        _appSettingsService.PersistenceSucceeded -= OnPersistenceSucceeded;
        Settings.SettingsSaved -= OnSettingsSaved;
        Settings.DemoStarted -= OnDemoStarted;
        Settings.WorkPreferencesChanged -= OnWorkPreferencesChanged;
        Tickets.BookTicketRequested -= OnBookTicketRequested;
        TimeEntries.PropertyChanged -= OnTimeEntriesPropertyChanged;
        Settings.Dispose();
        Tickets.Dispose();
        TimeEntries.Dispose();
        GC.SuppressFinalize(this);
    }
}

namespace EasyRedmineTool.Desktop.ViewModels;

using Avalonia;
using Avalonia.Styling;
using Avalonia.Threading;

using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

using EasyRedmineTool.Core;
using EasyRedmineTool.Core.Configuration;
using EasyRedmineTool.Core.Localization;
using EasyRedmineTool.Core.Services.Interfaces;
using EasyRedmineTool.Core.ViewModels;

using System;
using System.Diagnostics;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

public partial class MainWindowViewModel : ViewModelBase, IDisposable
{
    private readonly IAppSettingsService _appSettingsService;
    private readonly IUpdateCheckService _updateCheckService;
    private CancellationTokenSource? _updateCheckCts;
    private bool _isApplyingThemeFromSettings;
    private bool _disposed;
    private string _connectionIdentity = string.Empty;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasPersistenceWarning))]
    private string persistenceWarning = string.Empty;
    public bool HasPersistenceWarning => !string.IsNullOrWhiteSpace(PersistenceWarning);

    [ObservableProperty]
    private bool isSettingsVisible;

    [ObservableProperty]
    private bool isTicketListVisible;

    [ObservableProperty]
    private bool isTimeEntriesVisible;

    [ObservableProperty]
    private bool isAboutVisible;

    [ObservableProperty]
    private bool isWeeklySummaryVisible;

    [ObservableProperty]
    private bool isSeriesBookingVisible;

    [ObservableProperty]
    private bool isUpdateAvailable;

    [ObservableProperty]
    private string? latestUpdateVersion;

    [ObservableProperty]
    private string? updateReleaseUrl;

    [ObservableProperty]
    private bool updateOpenFailed;

    public string UpdateBannerMessage =>
        UpdateOpenFailed
            ? UiText.Instance[TextKeys.ShellUpdateOpenFailed]
            : UpdateAvailableMessage;

    public string UpdateAvailableMessage =>
        string.IsNullOrWhiteSpace(LatestUpdateVersion)
            ? UiText.Instance[TextKeys.ShellUpdateAvailable]
            : UiText.Instance.Get(TextKeys.ShellUpdateAvailableVersion, LatestUpdateVersion);

    public string WindowTitle => AppInfo.WindowTitle;

    public MainWindowViewModel(
        SettingsViewModel settingsViewModel,
        TicketListViewModel ticketListViewModel,
        TimeEntriesViewModel timeEntriesViewModel,
        WeeklySummaryViewModel weeklySummaryViewModel,
        SeriesBookingViewModel seriesBookingViewModel,
        AboutViewModel aboutViewModel,
        IAppSettingsService appSettingsService,
        IUpdateCheckService updateCheckService)
    {
        SettingsViewModel = settingsViewModel;
        TicketListViewModel = ticketListViewModel;
        TimeEntriesViewModel = timeEntriesViewModel;
        WeeklySummaryViewModel = weeklySummaryViewModel;
        SeriesBookingViewModel = seriesBookingViewModel;
        AboutViewModel = aboutViewModel;
        _appSettingsService = appSettingsService;
        _updateCheckService = updateCheckService;
        var settings = _appSettingsService.Load();
        _connectionIdentity = ConnectionIdentity.Get(settings.BaseUrl, settings.ApiKey);
        PersistenceWarning = _appSettingsService.LastPersistenceError ?? string.Empty;
        _appSettingsService.PersistenceFailed += OnPersistenceFailed;
        _appSettingsService.PersistenceSucceeded += OnPersistenceSucceeded;

        SettingsViewModel.SettingsSaved += OnSettingsSaved;
        SettingsViewModel.WorkPreferencesChanged += OnWorkPreferencesChanged;
        WeeklySummaryViewModel.OpenTimeEntryRequested += OnOpenTimeEntryFromSummary;
        TicketListViewModel.BookTicketRequested += OnOpenTimeEntryFromSummary;
        TimeEntriesViewModel.PropertyChanged += OnTimeEntriesPropertyChanged;
        RefreshDailyTarget();

        ApplyThemeFromSettings();
        ShowInitialView();
        _ = CheckForUpdatesOnStartupAsync();
    }

    public SettingsViewModel SettingsViewModel { get; }
    public TicketListViewModel TicketListViewModel { get; }
    public TimeEntriesViewModel TimeEntriesViewModel { get; }
    public WeeklySummaryViewModel WeeklySummaryViewModel { get; }
    public SeriesBookingViewModel SeriesBookingViewModel { get; }
    public AboutViewModel AboutViewModel { get; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsLightMode))]
    private bool _isDarkMode;

    public bool IsLightMode => !IsDarkMode;

    [ObservableProperty]
    private double dailyTargetHours = WorkTargets.DailyTargetHours(WorkTargets.DefaultWeeklyTargetHours);

    public string DailyTargetDisplay => UiText.Instance.Get(TextKeys.ShellDailyTarget, WorkTargets.FormatHours(DailyTargetHours));

    public string TodayBookedDisplay => TimeEntriesViewModel.TodayBookedHoursDisplay;

    public double TodayProgressValue => Math.Min(TimeEntriesViewModel.TodayBookedHours, DailyTargetHours);

    public string TodayProgressSummary
    {
        get
        {
            var remaining = DailyTargetHours - TimeEntriesViewModel.TodayBookedHours;
            var entries = TimeEntriesViewModel.TodayEntriesSummary;
            return remaining > 0
                ? UiText.Instance.Get(TextKeys.ShellProgressRemaining, entries, WorkTargets.FormatHours(Math.Round(remaining, 2)))
                : UiText.Instance.Get(TextKeys.ShellProgressReached, entries);
        }
    }

    public string ConnectionLabel
    {
        get
        {
            var baseUrl = _appSettingsService.Load().BaseUrl;
            return Uri.TryCreate(baseUrl, UriKind.Absolute, out var uri) ? uri.Host : UiText.Instance[TextKeys.ShellNotConnected];
        }
    }

    partial void OnDailyTargetHoursChanged(double value)
    {
        OnPropertyChanged(nameof(DailyTargetDisplay));
        NotifyTodayProgress();
    }

    private void RefreshDailyTarget() =>
        DailyTargetHours = WorkTargets.DailyTargetHours(_appSettingsService.Load().WeeklyTargetHours);

    private void NotifyTodayProgress()
    {
        OnPropertyChanged(nameof(TodayBookedDisplay));
        OnPropertyChanged(nameof(TodayProgressValue));
        OnPropertyChanged(nameof(TodayProgressSummary));
    }

    private void OnTimeEntriesPropertyChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs e)
    {
        if (e.PropertyName is nameof(TimeEntriesViewModel.TodayBookedHours)
            or nameof(TimeEntriesViewModel.TodayBookedHoursDisplay)
            or nameof(TimeEntriesViewModel.TodayEntriesSummary))
        {
            NotifyTodayProgress();
        }
    }

    private void OnWorkPreferencesChanged(object? sender, EventArgs e)
    {
        RefreshDailyTarget();
        WeeklySummaryViewModel.RefreshTargets();
    }

    [RelayCommand]
    private void UseLightTheme() => IsDarkMode = false;

    [RelayCommand]
    private void UseDarkTheme() => IsDarkMode = true;

    partial void OnIsDarkModeChanged(bool value)
    {
        if (Application.Current is { } app)
        {
            app.RequestedThemeVariant = value ? ThemeVariant.Dark : ThemeVariant.Light;
        }

        if (!_isApplyingThemeFromSettings)
        {
            _appSettingsService.Update(settings => settings.IsDarkMode = value);
        }
    }

    partial void OnLatestUpdateVersionChanged(string? value)
    {
        OnPropertyChanged(nameof(UpdateAvailableMessage));
        OnPropertyChanged(nameof(UpdateBannerMessage));
    }

    partial void OnUpdateOpenFailedChanged(bool value) =>
        OnPropertyChanged(nameof(UpdateBannerMessage));

    [RelayCommand]
    private void OpenUpdateRelease()
    {
        if (string.IsNullOrWhiteSpace(UpdateReleaseUrl))
        {
            return;
        }

        try
        {
            Process.Start(new ProcessStartInfo
            {
                FileName = UpdateReleaseUrl,
                UseShellExecute = true,
            });
            UpdateOpenFailed = false;
        }
        catch (Exception)
        {
            UpdateOpenFailed = true;
        }
    }

    [RelayCommand]
    private void DismissUpdateNotice()
    {
        IsUpdateAvailable = false;
    }

    [RelayCommand]
    private void OpenSettings()
    {
        ShowSettings();
    }

    [RelayCommand]
    private void OpenTicketList()
    {
        TicketListViewModel.ReloadSettings();
        ShowTicketList();
    }

    [RelayCommand]
    private void OpenTimeEntries()
    {
        TimeEntriesViewModel.ClearFocusedIssue();
        TimeEntriesViewModel.ShowFavoritesOnly = true;
        TimeEntriesViewModel.ReloadFavorites();
        _ = TimeEntriesViewModel.ReloadTodayBookedHoursAsync();
        ShowTimeEntries();
    }

    [RelayCommand]
    private void OpenWeeklySummary()
    {
        WeeklySummaryViewModel.PrepareView();
        ShowWeeklySummary();
    }

    [RelayCommand]
    private void OpenSeriesBooking()
    {
        SeriesBookingViewModel.PrepareView();
        ShowSeriesBooking();
    }

    [RelayCommand]
    private void OpenAbout()
    {
        ShowAbout();
    }

    private async Task CheckForUpdatesOnStartupAsync()
    {
        CancelUpdateCheck();
        var updateCheckCts = new CancellationTokenSource();
        _updateCheckCts = updateCheckCts;

        try
        {
            var result = await _updateCheckService.CheckForUpdateAsync(updateCheckCts.Token);
            if (updateCheckCts.IsCancellationRequested || !result.IsUpdateAvailable)
            {
                return;
            }

            IsUpdateAvailable = true;
            LatestUpdateVersion = result.LatestVersion;
            UpdateReleaseUrl = result.ReleaseUrl;
            UpdateOpenFailed = false;
            OnPropertyChanged(nameof(UpdateAvailableMessage));
            OnPropertyChanged(nameof(UpdateBannerMessage));
        }
        catch (OperationCanceledException)
        {
            // App shutdown or a newer check superseded this request.
        }
        finally
        {
            if (_updateCheckCts == updateCheckCts)
            {
                _updateCheckCts = null;
            }

            updateCheckCts.Dispose();
        }
    }

    private void CancelUpdateCheck()
    {
        _updateCheckCts?.Cancel();
        _updateCheckCts?.Dispose();
        _updateCheckCts = null;
    }

    private void OnPersistenceFailed(object? sender, PersistenceFailedEventArgs e)
    {
        Dispatcher.UIThread.Post(() =>
        {
            if (!_disposed && _appSettingsService.LastPersistenceError == e.Message)
            {
                PersistenceWarning = e.Message;
            }
        });
    }

    private void OnPersistenceSucceeded(object? sender, EventArgs e)
    {
        Dispatcher.UIThread.Post(() =>
        {
            if (!_disposed && _appSettingsService.LastPersistenceError is null)
            {
                PersistenceWarning = string.Empty;
            }
        });
    }

    private void OnSettingsSaved(object? sender, EventArgs e)
    {
        var settings = _appSettingsService.Load();
        var identity = ConnectionIdentity.Get(settings.BaseUrl, settings.ApiKey);
        if (identity != _connectionIdentity)
        {
            _connectionIdentity = identity;
            WeeklySummaryViewModel.ResetForConnectionChange();
            SeriesBookingViewModel.ResetForConnectionChange();
        }
        PersistenceWarning = _appSettingsService.LastPersistenceError ?? string.Empty;
        OnPropertyChanged(nameof(ConnectionLabel));
        TicketListViewModel.ReloadSettings();
        TimeEntriesViewModel.ClearFocusedIssue();
        TimeEntriesViewModel.ReloadFavorites();
        _ = TimeEntriesViewModel.ReloadTodayBookedHoursAsync();
        ShowInitialView();
    }

    private void OnOpenTimeEntryFromSummary(object? sender, int issueId)
    {
        TimeEntriesViewModel.PrepareForIssue(issueId);
        _ = TimeEntriesViewModel.ReloadTodayBookedHoursAsync();
        ShowTimeEntries();
    }

    private void ShowInitialView()
    {
        var settings = _appSettingsService.Load();
        if (string.IsNullOrWhiteSpace(settings.ApiKey))
        {
            ShowSettings();
            return;
        }

        if (HasUsableFavorites(settings))
        {
            TimeEntriesViewModel.ReloadFavorites();
            _ = TimeEntriesViewModel.ReloadTodayBookedHoursAsync();
            ShowTimeEntries();
            return;
        }

        ShowTicketList();
        _ = TimeEntriesViewModel.ReloadTodayBookedHoursAsync();
    }

    private static bool HasUsableFavorites(AppSettings settings) =>
        settings.FavoriteTicketIds.Count > 0 &&
        settings.CachedTickets.Any(t => settings.FavoriteTicketIds.Contains(t.Id));

    private void ApplyThemeFromSettings()
    {
        var settings = _appSettingsService.Load();

        _isApplyingThemeFromSettings = true;
        IsDarkMode = settings.IsDarkMode;
        _isApplyingThemeFromSettings = false;
    }

    private void HideAllViews()
    {
        IsSettingsVisible = false;
        IsTicketListVisible = false;
        IsTimeEntriesVisible = false;
        IsWeeklySummaryVisible = false;
        IsSeriesBookingVisible = false;
        IsAboutVisible = false;
    }

    private void ShowSettings()
    {
        HideAllViews();
        SettingsViewModel.PrepareView();
        IsSettingsVisible = true;
    }

    private void ShowTicketList()
    {
        HideAllViews();
        IsTicketListVisible = true;
    }

    private void ShowTimeEntries()
    {
        HideAllViews();
        IsTimeEntriesVisible = true;
    }

    private void ShowWeeklySummary()
    {
        HideAllViews();
        IsWeeklySummaryVisible = true;
    }

    private void ShowSeriesBooking()
    {
        HideAllViews();
        IsSeriesBookingVisible = true;
    }

    private void ShowAbout()
    {
        HideAllViews();
        IsAboutVisible = true;
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        _appSettingsService.PersistenceFailed -= OnPersistenceFailed;
        _appSettingsService.PersistenceSucceeded -= OnPersistenceSucceeded;
        CancelUpdateCheck();
        SettingsViewModel.SettingsSaved -= OnSettingsSaved;
        SettingsViewModel.WorkPreferencesChanged -= OnWorkPreferencesChanged;
        WeeklySummaryViewModel.OpenTimeEntryRequested -= OnOpenTimeEntryFromSummary;
        TicketListViewModel.BookTicketRequested -= OnOpenTimeEntryFromSummary;
        TimeEntriesViewModel.PropertyChanged -= OnTimeEntriesPropertyChanged;

        SettingsViewModel.Dispose();
        TicketListViewModel.Dispose();
        TimeEntriesViewModel.Dispose();
        WeeklySummaryViewModel.Dispose();
        SeriesBookingViewModel.Dispose();
        GC.SuppressFinalize(this);
    }
}

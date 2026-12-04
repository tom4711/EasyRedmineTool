namespace EasyRedmineTool.Core.ViewModels;

using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

using EasyRedmineTool.Core;
using EasyRedmineTool.Core.Configuration;
using EasyRedmineTool.Core.Localization;
using EasyRedmineTool.Core.Models.TimeEntries;
using EasyRedmineTool.Core.Models.Tickets;
using EasyRedmineTool.Core.Services.Interfaces;

using System.Collections.ObjectModel;
using System.Globalization;

public partial class TimeEntriesViewModel : ViewModelBase, IDisposable
{
    private readonly IAppSettingsService _appSettingsService;
    private readonly ITimeEntryService _timeEntryService;
    private CancellationTokenSource? _todayHoursCts;
    private CancellationTokenSource? _bookingWeekCts;
    private CancellationTokenSource? _rowLoadCts;
    private int _bookingWeekRequest;
    private DateTime _bookingDate = DateTime.Today;
    private bool _applyingBookingDate;
    private DateTime? _loadedWeekMonday;
    private string? _loadedWeekIdentity;
    private DateTime? _projectedDate;
    private List<TimeEntryDto> _weekEntries = [];
    private bool _weekReady;
    private LocalizedMessage _weekError;
    private readonly Dictionary<int, FavoriteTimeEntryRowViewModel> _rows = [];
    private readonly Dictionary<int, TodayTimeEntryRowViewModel> _todayRows = [];
    private readonly HashSet<int> _deletedEntryIds = [];
    private readonly SemaphoreSlim _formLoadSlots = new(4);
    private string? _connectionIdentity;
    internal int ConnectionVersion { get; private set; }

    // Status and warning lines are kept as state and rendered on read, so a language switch re-renders them.
    private LocalizedMessage _status;
    private LocalizedMessage _warning;

    public string StatusMessage => _status.Render();
    internal LocalizedMessage Status => _status;

    internal void SetStatus(LocalizedMessage message)
    {
        _status = message;
        OnPropertyChanged(nameof(StatusMessage));
    }

    public string WarningMessage => _warning.Render();
    public bool HasWarningMessage => !string.IsNullOrWhiteSpace(WarningMessage);

    internal void SetWarningMessage(LocalizedMessage message)
    {
        _warning = message;
        OnPropertyChanged(nameof(WarningMessage));
        OnPropertyChanged(nameof(HasWarningMessage));
    }

    [ObservableProperty]
    private string favoriteFilterText = string.Empty;

    [ObservableProperty]
    private bool showFavoritesOnly = true;

    [ObservableProperty]
    private string listScopeSummary = string.Empty;

    [ObservableProperty]
    private double todayBookedHours;

    [ObservableProperty]
    private bool isTodayOverviewExpanded;

    [ObservableProperty]
    private int? focusedIssueId;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasSelectedRow))]
    private FavoriteTimeEntryRowViewModel? selectedRow;

    /// <summary>Form data (activities, custom fields) is loaded by the view once the detail panel shows the row.</summary>
    public bool HasSelectedRow => SelectedRow is not null;

    public ObservableCollection<FavoriteTimeEntryRowViewModel> FavoriteRows { get; } = [];
    public ObservableCollection<FavoriteTimeEntryRowViewModel> FilteredFavoriteRows { get; } = [];
    public ObservableCollection<TodayTimeEntryRowViewModel> TodayTimeEntries { get; } = [];

    public TimeEntriesViewModel(IAppSettingsService appSettingsService, ITimeEntryService timeEntryService)
    {
        _appSettingsService = appSettingsService;
        _timeEntryService = timeEntryService;
        var settings = _appSettingsService.Load();
        _connectionIdentity = ConnectionIdentity.Get(settings.BaseUrl, settings.ApiKey);
    }

    public string TodayBookedHoursDisplay => UiFormats.Hours(TodayBookedHours);

    public bool HasTodayTimeEntries => TodayTimeEntries.Count > 0;

    public string TodayEntriesSummary => TodayTimeEntries.Count switch
    {
        0 => UiText.Instance[TextKeys.BookingTodayNone],
        1 => UiText.Instance[TextKeys.BookingTodayOne],
        _ => UiText.Instance.Get(TextKeys.BookingTodayMany, TodayTimeEntries.Count)
    };

    public ObservableCollection<BookingWeekdayCell> BookingWeekdays { get; } = [];

    public ObservableCollection<BookingDayLine> BookingDayLines { get; } = [];

    public string BookingDayTitle { get; private set; } = string.Empty;

    public string BookingDayTotal { get; private set; } = string.Empty;

    public string BookingWeekendHint { get; private set; } = string.Empty;

    public bool HasBookingWeekendHint => !string.IsNullOrWhiteSpace(BookingWeekendHint);

    public string BookingWeekError => _weekError.Render();

    public bool HasBookingWeekError => !_weekError.IsEmpty;

    public bool BookingDayIsEmpty =>
        _weekReady &&
        !HasBookingWeekError &&
        BookingDayLines.Count == 0 &&
        SelectedRow?.SpentOn is { } selected &&
        _loadedWeekMonday == BookingWeek.MondayOf(selected);

    internal Task BookingWeekTask { get; private set; } = Task.CompletedTask;

    public string BookingSectionTitle => UiText.Instance[ShowFavoritesOnly ? TextKeys.BookingTitleFavorites : TextKeys.BookingTitleTickets];

    public string SearchPlaceholder => UiText.Instance[ShowFavoritesOnly ? TextKeys.BookingSearchFavorites : TextKeys.BookingSearchTickets];

    partial void OnTodayBookedHoursChanged(double value)
    {
        OnPropertyChanged(nameof(TodayBookedHoursDisplay));
    }

    partial void OnShowFavoritesOnlyChanged(bool value)
    {
        OnPropertyChanged(nameof(BookingSectionTitle));
        OnPropertyChanged(nameof(SearchPlaceholder));
    }

    public override void RefreshLocalized()
    {
        base.RefreshLocalized();

        // ListScopeSummary is stored text, so rebuild it from the row counts, filter and scope that produced it.
        UpdateListScopeSummary();
        PublishBookingWeek();
        OnPropertyChanged(nameof(BookingWeekError));
        OnPropertyChanged(nameof(HasBookingWeekError));
    }

    internal void EnsureTodayOverviewExpanded()
    {
        IsTodayOverviewExpanded = true;
    }

    internal async Task HandleEntryCreatedAsync(
        FavoriteTimeEntryRowViewModel row,
        DateTime spentOn)
    {
        if (!row.IsCurrentConnection) return;
        try
        {
            UpdateCachedTicketLastTimeEntry(row.Ticket.Id, spentOn);
            await _appSettingsService.FlushAsync();
        }
        catch (Exception)
        {
            row.AddWarning(TextKeys.BookingSavedCacheWarning);
        }
        if (!row.IsCurrentConnection) return;
        foreach (var favoriteRow in FavoriteRows.Where(item => item.Ticket.Id == row.Ticket.Id))
        {
            if (favoriteRow.Ticket.LastTimeEntryOn is null || spentOn >= favoriteRow.Ticket.LastTimeEntryOn)
            {
                favoriteRow.Ticket.LastTimeEntryOn = spentOn;
            }
        }

        var orderedRows = FavoriteRows
            .OrderByDescending(item => item.Ticket.LastTimeEntryOn.HasValue)
            .ThenByDescending(item => item.Ticket.LastTimeEntryOn)
            .ThenBy(item => item.Ticket.Id)
            .ToList();
        for (var index = 0; index < orderedRows.Count; index++)
        {
            FavoriteRows.Move(FavoriteRows.IndexOf(orderedRows[index]), index);
        }

        ApplyFavoriteFilter();
        RequestBookingWeek(force: true);
        try
        {
            await BookingWeekTask;
        }
        catch (Exception)
        {
            row.AddWarning(TextKeys.BookingSavedOverviewWarning);
        }

        var commitMessage = Status;
        if (!await RefreshTodayCoreAsync() && row.IsCurrentConnection)
        {
            SetStatus(commitMessage);
            row.AddWarning(TextKeys.BookingSavedOverviewWarning);
        }
    }

    [RelayCommand]
    public void ReloadFavorites()
    {
        var settings = _appSettingsService.Load();
        var identity = SynchronizeConnection(settings);
        _rowLoadCts ??= new CancellationTokenSource();
        var favorites = settings.FavoriteTicketIds.ToHashSet();
        var tickets = (ShowFavoritesOnly
                ? settings.CachedTickets.Where(t => favorites.Contains(t.Id))
                : settings.CachedTickets)
            .OrderByDescending(t => t.LastTimeEntryOn.HasValue)
            .ThenByDescending(t => t.LastTimeEntryOn)
            .ThenBy(t => t.Id).ToList();
        FavoriteRows.Clear();
        foreach (var ticket in tickets)
        {
            if (!_rows.TryGetValue(ticket.Id, out var row))
            {
                row = new FavoriteTimeEntryRowViewModel(this, ticket, _appSettingsService, _timeEntryService, identity);
                _rows.Add(ticket.Id, row);
            }
            else row.UpdateTicket(ticket);
            FavoriteRows.Add(row);
        }

        ApplyFavoriteFilter();

        if (FavoriteRows.Count == 0)
        {
            SetStatus(LocalizedMessage.FromKey(ShowFavoritesOnly ? TextKeys.BookingEmptyFavorites : TextKeys.BookingEmptyTickets));
        }
        else if (string.IsNullOrWhiteSpace(FavoriteFilterText) && FocusedIssueId is null)
        {
            SetStatus(LocalizedMessage.None);
        }
    }

    [RelayCommand]
    private void ShowFavoritesOnlyView()
    {
        if (ShowFavoritesOnly)
        {
            return;
        }

        ShowFavoritesOnly = true;
        ReloadFavorites();
    }

    [RelayCommand]
    private void ShowAllTicketsView()
    {
        if (!ShowFavoritesOnly)
        {
            return;
        }

        ShowFavoritesOnly = false;
        ReloadFavorites();
    }

    private string SynchronizeConnection(AppSettings settings)
    {
        var identity = ConnectionIdentity.Get(settings.BaseUrl, settings.ApiKey);
        if (_connectionIdentity != identity)
        {
            CancelRowLoads();
            CancelTodayHoursLoad();
            _connectionIdentity = identity;
            ConnectionVersion++;
            _rows.Clear();
            _bookingDate = DateTime.Today;
            SelectedRow = null;
            FavoriteRows.Clear();
            FilteredFavoriteRows.Clear();
            _todayRows.Clear();
            _deletedEntryIds.Clear();
            ClearBookingWeek();
            SetWarningMessage(LocalizedMessage.None);
            TodayTimeEntries.Clear();
            TodayBookedHours = 0;
            FocusedIssueId = null;
            OnPropertyChanged(nameof(HasTodayTimeEntries));
            OnPropertyChanged(nameof(TodayEntriesSummary));
        }
        return identity;
    }

    internal async Task LoadRowFormAsync(FavoriteTimeEntryRowViewModel row, CancellationToken cancellationToken)
    {
        using var linked = CancellationTokenSource.CreateLinkedTokenSource(
            cancellationToken, _rowLoadCts?.Token ?? CancellationToken.None);
        await _formLoadSlots.WaitAsync(linked.Token);
        try
        {
            linked.Token.ThrowIfCancellationRequested();
            if (row.IsCurrentConnection) await row.LoadActivitiesAsync(linked.Token);
            linked.Token.ThrowIfCancellationRequested();
        }
        finally { _formLoadSlots.Release(); }
    }

    [RelayCommand]
    public async Task ReloadTodayBookedHoursAsync() => await RefreshTodayCoreAsync();

    internal async Task<bool> RefreshTodayCoreAsync()
    {
        var settings = _appSettingsService.Load();
        var requestIdentity = SynchronizeConnection(settings);
        CancelTodayHoursLoad();
        var cancellationToken = BeginTodayHoursLoad();

        try
        {
            if (string.IsNullOrWhiteSpace(settings.ApiKey))
            {
                TodayBookedHours = 0;
                TodayTimeEntries.Clear();
                OnPropertyChanged(nameof(HasTodayTimeEntries));
                OnPropertyChanged(nameof(TodayEntriesSummary));
                return false;
            }

            var monday = BookingWeek.MondayOf(DateTime.Today);
            var result = await _timeEntryService.GetMyTimeEntriesAsync(
                settings.BaseUrl,
                settings.ApiKey,
                monday,
                monday.AddDays(6),
                cancellationToken);

            if (cancellationToken.IsCancellationRequested ||
                requestIdentity != CurrentConnectionIdentity())
            {
                return false;
            }

            if (!result.Success)
            {
                SetStatus(result.Localized);
                return false;
            }

            PublishTodayEntries(result.Entries, settings);
            return true;
        }
        catch (OperationCanceledException)
        {
            return false;
        }
    }

    internal void RemoveCommittedEntry(TodayTimeEntryRowViewModel row)
    {
        _deletedEntryIds.Add(row.EntryId);
        _todayRows.Remove(row.EntryId);
        TodayTimeEntries.Remove(row);
        TodayBookedHours = Math.Max(0, TodayBookedHours - row.BookedHours);
        OnPropertyChanged(nameof(HasTodayTimeEntries));
        OnPropertyChanged(nameof(TodayEntriesSummary));
    }

    partial void OnFavoriteFilterTextChanged(string value)
    {
        if (!string.IsNullOrWhiteSpace(value))
        {
            FocusedIssueId = null;
        }

        ApplyFavoriteFilter();
    }

    public void PrepareForIssue(int issueId)
    {
        var settings = _appSettingsService.Load();
        var ticket = settings.CachedTickets.FirstOrDefault(t => t.Id == issueId);

        if (ticket is null)
        {
            ReloadFavorites();
            FocusedIssueId = null;
            FavoriteFilterText = string.Empty;
            ApplyFavoriteFilter();
            SetStatus(LocalizedMessage.FromKey(TextKeys.BookingNotInLocalList, issueId));
            return;
        }

        if (!settings.FavoriteTicketIds.Contains(issueId))
        {
            ShowFavoritesOnly = false;
        }

        ReloadFavorites();
        FocusedIssueId = issueId;
        FavoriteFilterText = string.Empty;
        ApplyFavoriteFilter();
        SetStatus(LocalizedMessage.None);
    }

    public void ClearFocusedIssue()
    {
        if (FocusedIssueId is null)
        {
            return;
        }

        FocusedIssueId = null;
        UpdateRowFocusStates();
    }

    private void ApplyFavoriteFilter()
    {
        var previousSelection = SelectedRow;
        FilteredFavoriteRows.Clear();
        foreach (var row in FavoriteRows.Where(row => MatchesFavoriteFilter(row.Ticket)))
        {
            FilteredFavoriteRows.Add(row);
        }

        var focused = FocusedIssueId is int focusedId
            ? FilteredFavoriteRows.FirstOrDefault(row => row.Ticket.Id == focusedId)
            : null;
        SelectedRow = focused
            ?? (previousSelection is not null && FilteredFavoriteRows.Contains(previousSelection) ? previousSelection : FilteredFavoriteRows.FirstOrDefault());

        UpdateRowFocusStates();
        UpdateListScopeSummary();
    }

    partial void OnSelectedRowChanged(FavoriteTimeEntryRowViewModel? value)
    {
        if (value is not null && value.SpentOn?.Date != _bookingDate.Date)
        {
            _applyingBookingDate = true;
            try
            {
                value.SpentOn = _bookingDate;
            }
            finally
            {
                _applyingBookingDate = false;
            }
        }

        RequestBookingWeek(force: false);
    }

    private void UpdateListScopeSummary()
    {
        var total = FavoriteRows.Count;
        var filtered = FilteredFavoriteRows.Count;
        var hasSearch = !string.IsNullOrWhiteSpace(FavoriteFilterText);

        ListScopeSummary = total switch
        {
            0 => UiText.Instance[ShowFavoritesOnly ? TextKeys.BookingScopeNoFavorites : TextKeys.TicketsScopeNone],
            _ when hasSearch && filtered != total => UiText.Instance.Get(
                ShowFavoritesOnly ? TextKeys.BookingScopeFavoritesFiltered : TextKeys.TicketsScopeFiltered, filtered, total),
            1 => UiText.Instance[ShowFavoritesOnly ? TextKeys.BookingScopeFavoritesOne : TextKeys.TicketsScopeOne],
            _ => UiText.Instance.Get(ShowFavoritesOnly ? TextKeys.BookingScopeFavoritesMany : TextKeys.TicketsScopeMany, total)
        };
    }

    private void UpdateRowFocusStates()
    {
        foreach (var row in FavoriteRows)
        {
            row.IsFocused = FocusedIssueId == row.Ticket.Id;
        }
    }

    private bool MatchesFavoriteFilter(IssueDto ticket)
    {
        if (FocusedIssueId.HasValue && ticket.Id != FocusedIssueId.Value)
        {
            return false;
        }

        if (string.IsNullOrWhiteSpace(FavoriteFilterText))
        {
            return true;
        }

        var query = FavoriteFilterText.Trim();
        return ticket.Id.ToString(CultureInfo.InvariantCulture).Contains(query, StringComparison.OrdinalIgnoreCase)
            || ticket.Subject.Contains(query, StringComparison.OrdinalIgnoreCase)
            || (ticket.Project?.Name?.Contains(query, StringComparison.OrdinalIgnoreCase) ?? false);
    }

    private void UpdateCachedTicketLastTimeEntry(int issueId, DateTime spentOn)
    {
        _appSettingsService.Update(settings =>
        {
            var ticket = settings.CachedTickets.FirstOrDefault(t => t.Id == issueId);
            if (ticket is null)
            {
                return;
            }

            if (ticket.LastTimeEntryOn is null || spentOn >= ticket.LastTimeEntryOn)
            {
                ticket.LastTimeEntryOn = spentOn;
            }
        });
    }

    internal string CurrentConnectionIdentity()
    {
        var settings = _appSettingsService.Load();
        return ConnectionIdentity.Get(settings.BaseUrl, settings.ApiKey);
    }

    private void CancelTodayHoursLoad()
    {
        _todayHoursCts?.Cancel();
        _todayHoursCts?.Dispose();
        _todayHoursCts = null;
    }

    private CancellationToken BeginTodayHoursLoad()
    {
        _todayHoursCts = new CancellationTokenSource();
        return _todayHoursCts.Token;
    }

    private void CancelRowLoads()
    {
        _rowLoadCts?.Cancel();
        _rowLoadCts?.Dispose();
        _rowLoadCts = null;
    }

    public void Dispose()
    {
        CancelTodayHoursLoad();
        CancelBookingWeekLoad();
        CancelRowLoads();
        GC.SuppressFinalize(this);
    }

    internal void BookingDateChanged(FavoriteTimeEntryRowViewModel row)
    {
        if (_applyingBookingDate || row != SelectedRow)
        {
            return;
        }

        if (row.SpentOn is { } date)
        {
            _bookingDate = date.Date;
        }

        RequestBookingWeek(force: false);
    }

    internal void RequestBookingWeek(bool force)
    {
        var request = ++_bookingWeekRequest;
        BookingWeekTask = LoadBookingWeekAsync(request, force);
    }

    [RelayCommand]
    private void ShowPreviousBookingWeek() => ShiftBookingDate(-7);

    [RelayCommand]
    private void ShowNextBookingWeek() => ShiftBookingDate(7);

    [RelayCommand]
    private void SelectBookingDate(DateTime date)
    {
        if (SelectedRow is not null)
        {
            SelectedRow.SpentOn = date;
        }
    }

    private void ShiftBookingDate(int days)
    {
        if (SelectedRow?.SpentOn is not { } date)
        {
            return;
        }

        SelectedRow.SpentOn = date.Date.AddDays(days);
    }

    private async Task LoadBookingWeekAsync(int request, bool force)
    {
        var selected = SelectedRow?.SpentOn?.Date;
        if (selected is null)
        {
            return;
        }

        var settings = _appSettingsService.Load();
        var identity = ConnectionIdentity.Get(settings.BaseUrl, settings.ApiKey);
        var monday = BookingWeek.MondayOf(selected.Value);
        if (!force &&
            _weekReady &&
            _loadedWeekMonday == monday &&
            _loadedWeekIdentity == identity)
        {
            _projectedDate = selected;
            _weekError = LocalizedMessage.None;
            PublishBookingWeek();
            return;
        }

        if (string.IsNullOrWhiteSpace(settings.ApiKey))
        {
            return;
        }

        CancelBookingWeekLoad();
        var cancellationToken = BeginBookingWeekLoad();
        try
        {
            var result = await _timeEntryService.GetMyTimeEntriesAsync(
                settings.BaseUrl,
                settings.ApiKey,
                monday,
                monday.AddDays(6),
                cancellationToken);
            if (request != _bookingWeekRequest ||
                cancellationToken.IsCancellationRequested ||
                identity != CurrentConnectionIdentity())
            {
                return;
            }

            if (!result.Success)
            {
                _weekError = result.Localized;
                NotifyBookingWeek();
                return;
            }

            _weekEntries = result.Entries.ToList();
            _loadedWeekMonday = monday;
            _loadedWeekIdentity = identity;
            _projectedDate = selected;
            _weekReady = true;
            _weekError = LocalizedMessage.None;
            PublishBookingWeek();
        }
        catch (OperationCanceledException)
        {
        }
        catch (Exception ex)
        {
            if (request != _bookingWeekRequest)
            {
                return;
            }

            _weekError = LocalizedMessage.FromKey(TextKeys.TimeEntriesLoadFailed, ex.Message);
            NotifyBookingWeek();
        }
    }

    private void PublishBookingWeek()
    {
        var selected = _projectedDate;
        if (!_weekReady || selected is null || _loadedWeekMonday != BookingWeek.MondayOf(selected.Value))
        {
            return;
        }

        var subjects = _appSettingsService.Load().CachedTickets
            .GroupBy(ticket => ticket.Id)
            .ToDictionary(group => group.Key, group => group.First().Subject);
        var projection = BookingWeek.Project(selected.Value, _weekEntries, id => subjects.GetValueOrDefault(id));
        BookingWeekdays.Clear();
        foreach (var day in projection.Weekdays)
        {
            BookingWeekdays.Add(day);
        }

        BookingDayLines.Clear();
        foreach (var line in projection.Lines)
        {
            BookingDayLines.Add(line);
        }

        BookingDayTitle = projection.DayTitle;
        BookingDayTotal = projection.DayTotal;
        BookingWeekendHint = projection.WeekendHint;
        if (_loadedWeekMonday is { } monday &&
            DateTime.Today >= monday &&
            DateTime.Today <= monday.AddDays(6))
        {
            PublishTodayEntries(_weekEntries, _appSettingsService.Load());
        }

        NotifyBookingWeek();
    }

    private void PublishTodayEntries(IReadOnlyList<TimeEntryDto> entries, AppSettings settings)
    {
        var todayKey = RedmineDates.TodayKey();
        var todayEntries = entries
            .Where(entry => !_deletedEntryIds.Contains(entry.Id) && string.Equals(entry.Spent_On, todayKey, StringComparison.Ordinal))
            .OrderByDescending(entry => entry.Hours)
            .ThenBy(entry => entry.GetIssueId())
            .ToList();
        var currentEntryIds = todayEntries.Select(entry => entry.Id).ToHashSet();
        foreach (var staleEntryId in _todayRows
                     .Where(pair => !currentEntryIds.Contains(pair.Key) && !pair.Value.HasPendingUserState)
                     .Select(pair => pair.Key)
                     .ToList())
        {
            _todayRows.Remove(staleEntryId);
        }

        TodayTimeEntries.Clear();
        foreach (var entry in todayEntries)
        {
            var cachedTicket = settings.CachedTickets.FirstOrDefault(ticket => ticket.Id == entry.GetIssueId());
            if (!_todayRows.TryGetValue(entry.Id, out var row))
            {
                row = new TodayTimeEntryRowViewModel(this, entry, cachedTicket, _appSettingsService, _timeEntryService);
                _todayRows.Add(entry.Id, row);
            }
            else row.UpdateEntry(entry, cachedTicket);
            TodayTimeEntries.Add(row);
        }

        foreach (var pendingRow in _todayRows.Values.Where(row =>
                     !currentEntryIds.Contains(row.EntryId) && row.HasPendingUserState))
        {
            TodayTimeEntries.Add(pendingRow);
        }

        TodayBookedHours = Math.Round(todayEntries.Sum(entry =>
            _todayRows.TryGetValue(entry.Id, out var row) && row.IsBusy ? row.BookedHours : entry.Hours), 2);
        OnPropertyChanged(nameof(HasTodayTimeEntries));
        OnPropertyChanged(nameof(TodayEntriesSummary));
    }

    private void ClearBookingWeek()
    {
        CancelBookingWeekLoad();
        _bookingWeekRequest++;
        _loadedWeekMonday = null;
        _loadedWeekIdentity = null;
        _projectedDate = null;
        _weekEntries = [];
        _weekReady = false;
        _weekError = LocalizedMessage.None;
        BookingWeekdays.Clear();
        BookingDayLines.Clear();
        BookingDayTitle = string.Empty;
        BookingDayTotal = string.Empty;
        BookingWeekendHint = string.Empty;
        NotifyBookingWeek();
    }

    private void NotifyBookingWeek()
    {
        OnPropertyChanged(nameof(BookingDayTitle));
        OnPropertyChanged(nameof(BookingDayTotal));
        OnPropertyChanged(nameof(BookingWeekendHint));
        OnPropertyChanged(nameof(HasBookingWeekendHint));
        OnPropertyChanged(nameof(BookingWeekError));
        OnPropertyChanged(nameof(HasBookingWeekError));
        OnPropertyChanged(nameof(BookingDayIsEmpty));
    }

    private void CancelBookingWeekLoad()
    {
        _bookingWeekCts?.Cancel();
        _bookingWeekCts?.Dispose();
        _bookingWeekCts = null;
    }

    private CancellationToken BeginBookingWeekLoad()
    {
        _bookingWeekCts = new CancellationTokenSource();
        return _bookingWeekCts.Token;
    }
}

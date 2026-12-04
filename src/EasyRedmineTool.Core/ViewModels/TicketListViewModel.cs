namespace EasyRedmineTool.Core.ViewModels;

using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

using EasyRedmineTool.Core;
using EasyRedmineTool.Core.Api;
using EasyRedmineTool.Core.Configuration;
using EasyRedmineTool.Core.Localization;
using EasyRedmineTool.Core.Models.Tickets;
using EasyRedmineTool.Core.Services.Interfaces;

using System.Collections.ObjectModel;
using System.Globalization;

public partial class TicketListViewModel : ViewModelBase, IDisposable
{
    private readonly ITicketService _ticketService;
    private readonly IAppSettingsService _appSettingsService;
    private readonly HashSet<int> _favoriteTicketIds = [];
    private readonly HashSet<int> _lastLoadedTicketIds = [];
    private CancellationTokenSource? _operationCts;
    private TicketStatusFilterKind _pendingStatusFilterKind = TicketStatusFilterKind.Open;
    private int? _pendingStatusId;
    private string? _pendingStatusName;
    private bool _isRestoringStatusFilter;
    private bool _isReloadingSettings;
    private long _statusLoadVersion;
    private Func<string> _statusBuilder = static () => string.Empty;

    [ObservableProperty]
    private string statusMessage = string.Empty;

    [ObservableProperty]
    private bool isBusy;

    [ObservableProperty]
    private string ticketIdToAdd = string.Empty;

    [ObservableProperty]
    private TicketListItemViewModel? selectedTicket;

    [ObservableProperty]
    private TicketFilterOption<TicketAssigneeFilter>? selectedAssigneeFilter;

    [ObservableProperty]
    private TicketFilterOption<TicketStatusFilterSelection>? selectedStatusFilter;

    [ObservableProperty]
    private bool onlyTimeEntryTickets;

    [ObservableProperty]
    private int timeEntryLookbackMonths = TicketLoadFilterDefaults.DefaultTimeEntryLookbackMonths;

    [ObservableProperty]
    private string ticketFilterText = string.Empty;

    [ObservableProperty]
    private string listScopeSummary = string.Empty;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsViewAll), nameof(IsViewFavorites), nameof(IsViewBooked))]
    private TicketViewFilter viewFilter = TicketViewFilter.All;

    [ObservableProperty]
    private int favoriteTicketCount;

    [ObservableProperty]
    private int bookedTicketCount;

    [ObservableProperty]
    private int allTicketCount;

    public bool IsViewAll => ViewFilter == TicketViewFilter.All;

    public bool IsViewFavorites => ViewFilter == TicketViewFilter.Favorites;

    public bool IsViewBooked => ViewFilter == TicketViewFilter.Booked;

    /// <summary>Raised when the user wants to book time on a ticket from the list.</summary>
    public event EventHandler<int>? BookTicketRequested;

    partial void OnViewFilterChanged(TicketViewFilter value) => ApplyTicketFilter();

    [RelayCommand]
    private void ShowAllTickets() => ViewFilter = TicketViewFilter.All;

    [RelayCommand]
    private void ShowFavoriteTickets() => ViewFilter = TicketViewFilter.Favorites;

    [RelayCommand]
    private void ShowBookedTickets() => ViewFilter = TicketViewFilter.Booked;

    [RelayCommand]
    private void BookTicket(TicketListItemViewModel? ticketItem)
    {
        if (ticketItem is null || !Tickets.Contains(ticketItem))
        {
            return;
        }

        BookTicketRequested?.Invoke(this, ticketItem.Ticket.Id);
    }

    private void UpdateViewFilterCounts()
    {
        AllTicketCount = Tickets.Count;
        FavoriteTicketCount = Tickets.Count(item => item.IsFavorite);
        BookedTicketCount = Tickets.Count(item => item.Ticket.LastTimeEntryOn.HasValue);
    }

    public ObservableCollection<TicketListItemViewModel> Tickets { get; } = [];

    public ObservableCollection<TicketListItemViewModel> FilteredTickets { get; } = [];

    public ObservableCollection<TicketFilterOption<TicketStatusFilterSelection>> StatusFilterOptions { get; } = [];

    public IReadOnlyList<TicketFilterOption<TicketAssigneeFilter>> AssigneeFilterOptions { get; } =
    [
        new(() => UiText.Instance[TextKeys.TicketsAssigneeMe], TicketAssigneeFilter.Me),
        new(() => UiText.Instance[TextKeys.TicketsAssigneeUnassigned], TicketAssigneeFilter.Unassigned),
        new(() => UiText.Instance[TextKeys.TicketsAssigneeAll], TicketAssigneeFilter.All)
    ];

    public TicketListViewModel(ITicketService ticketService, IAppSettingsService appSettingsService)
    {
        _ticketService = ticketService;
        _appSettingsService = appSettingsService;

        ReloadSettings();
    }

    public bool IsTimeEntryLookback3Months => TimeEntryLookbackMonths == 3;

    public bool IsTimeEntryLookback6Months => TimeEntryLookbackMonths == 6;

    public bool IsTimeEntryLookback9Months => TimeEntryLookbackMonths == 9;

    public bool IsTimeEntryLookback12Months => TimeEntryLookbackMonths == 12;

    public bool AreTicketFiltersEnabled => !OnlyTimeEntryTickets;

    public string SearchPlaceholder => UiText.Instance[TextKeys.TicketsSearchPlaceholder];

    public override void RefreshLocalized()
    {
        base.RefreshLocalized();

        foreach (var option in AssigneeFilterOptions)
        {
            option.RefreshLabel();
        }

        foreach (var option in StatusFilterOptions)
        {
            option.RefreshLabel();
        }

        UpdateListScopeSummary();
        StatusMessage = _statusBuilder();
    }

    // The status line holds a rendered sentence, so keep how to build it and rebuild it on a language change.
    private void SetStatus(Func<string> builder)
    {
        _statusBuilder = builder;
        StatusMessage = builder();
    }

    partial void OnTicketFilterTextChanged(string value) =>
        ApplyTicketFilter();

    partial void OnSelectedAssigneeFilterChanged(TicketFilterOption<TicketAssigneeFilter>? value) =>
        PersistFilterSettings();

    partial void OnSelectedStatusFilterChanged(TicketFilterOption<TicketStatusFilterSelection>? value)
    {
        if (_isRestoringStatusFilter || value is null)
        {
            return;
        }

        PersistFilterSettings();
    }

    partial void OnOnlyTimeEntryTicketsChanged(bool value)
    {
        OnPropertyChanged(nameof(AreTicketFiltersEnabled));
        PersistFilterSettings();
    }

    partial void OnTimeEntryLookbackMonthsChanged(int value)
    {
        var normalized = TicketLoadFilterDefaults.NormalizeTimeEntryLookbackMonths(value);
        if (normalized != value)
        {
            TimeEntryLookbackMonths = normalized;
            return;
        }

        OnPropertyChanged(nameof(IsTimeEntryLookback3Months));
        OnPropertyChanged(nameof(IsTimeEntryLookback6Months));
        OnPropertyChanged(nameof(IsTimeEntryLookback9Months));
        OnPropertyChanged(nameof(IsTimeEntryLookback12Months));
        PersistFilterSettings();
    }

    [RelayCommand]
    private void SelectTimeEntryLookback3Months() => TimeEntryLookbackMonths = 3;

    [RelayCommand]
    private void SelectTimeEntryLookback6Months() => TimeEntryLookbackMonths = 6;

    [RelayCommand]
    private void SelectTimeEntryLookback9Months() => TimeEntryLookbackMonths = 9;

    [RelayCommand]
    private void SelectTimeEntryLookback12Months() => TimeEntryLookbackMonths = 12;

    public void ReloadSettings()
    {
        CancelOperation();
        var settings = _appSettingsService.Load();

        _favoriteTicketIds.Clear();
        foreach (var id in settings.FavoriteTicketIds)
        {
            _favoriteTicketIds.Add(id);
        }

        _isReloadingSettings = true;
        try
        {
            SelectedAssigneeFilter = AssigneeFilterOptions.First(option => option.Value == settings.TicketLoadAssigneeFilter);
            _pendingStatusFilterKind = settings.TicketLoadStatusFilterKind;
            _pendingStatusId = settings.TicketLoadStatusId;
            _pendingStatusName = settings.TicketLoadStatusName;
            OnlyTimeEntryTickets = settings.TicketLoadIncludeTimeEntryTickets;
            TimeEntryLookbackMonths = TicketLoadFilterDefaults.NormalizeTimeEntryLookbackMonths(
                settings.TicketLoadTimeEntryLookbackMonths);
            OnPropertyChanged(nameof(IsTimeEntryLookback3Months));
            OnPropertyChanged(nameof(IsTimeEntryLookback6Months));
            OnPropertyChanged(nameof(IsTimeEntryLookback9Months));
            OnPropertyChanged(nameof(IsTimeEntryLookback12Months));
            RestoreSelectedStatusFilter();
        }
        finally
        {
            _isReloadingSettings = false;
        }

        Tickets.Clear();
        _lastLoadedTicketIds.Clear();
        if (settings.LastLoadedTicketIds.Count > 0)
        {
            foreach (var id in settings.LastLoadedTicketIds)
            {
                _lastLoadedTicketIds.Add(id);
            }
        }
        else if (!settings.TicketLoadIncludeTimeEntryTickets)
        {
            foreach (var ticket in settings.CachedTickets)
            {
                _lastLoadedTicketIds.Add(ticket.Id);
            }
        }

        foreach (var ticket in settings.CachedTickets.Where(ticket =>
                     _lastLoadedTicketIds.Contains(ticket.Id) || _favoriteTicketIds.Contains(ticket.Id)))
        {
            Tickets.Add(CreateTicketItem(ticket));
        }

        ApplyTicketFilter();
        _ = ReloadStatusFilterOptionsAsync();
    }

    [RelayCommand]
    private async Task LoadTicketsAsync()
    {
        var operationCts = BeginOperation();
        var cancellationToken = operationCts.Token;

        try
        {
            IsBusy = true;
            SetStatus(static () => UiText.Instance[TextKeys.TicketsStatusLoading]);
            Tickets.Clear();
            ApplyTicketFilter();

            SyncPendingFromSelection();
            var filter = BuildCurrentFilter();
            var (baseUrl, apiKey) = LoadCredentials();
            var result = await _ticketService.GetTicketsForListAsync(baseUrl, apiKey, filter, cancellationToken);

            if (cancellationToken.IsCancellationRequested || !IsCurrentConnection(baseUrl, apiKey))
            {
                return;
            }

            _lastLoadedTicketIds.Clear();
            foreach (var ticket in result.Tickets)
            {
                _lastLoadedTicketIds.Add(ticket.Id);
                Tickets.Add(CreateTicketItem(ticket));
            }

            AppendCachedFavorites();
            PersistCurrentState();
            RestoreSelectedStatusFilter(SelectedStatusFilter?.Value);
            var loadedCount = result.Tickets.Count;
            var selectedStatus = SelectedStatusFilter?.Value;
            SetStatus(() => BuildLoadStatusMessage(loadedCount, filter, selectedStatus));
        }
        catch (OperationCanceledException)
        {
            // A newer operation superseded this request.
        }
        catch (Exception ex)
        {
            if (cancellationToken.IsCancellationRequested) return;
            var message = ex.Message;
            SetStatus(() => UiText.Instance.Get(TextKeys.TicketsStatusLoadFailed, message));
        }
        finally
        {
            var isCurrentOperation = _operationCts == operationCts;
            CompleteOperation(operationCts);
            if (isCurrentOperation)
            {
                ApplyTicketFilter();
            }
        }
    }

    [RelayCommand]
    private async Task AddTicketByIdAsync()
    {
        if (IsBusy)
            return;

        if (!int.TryParse(TicketIdToAdd, out var ticketId) || ticketId <= 0)
        {
            SetStatus(static () => UiText.Instance[TextKeys.TicketsStatusInvalidId]);
            return;
        }

        if (Tickets.Any(t => t.Ticket.Id == ticketId))
        {
            SetStatus(static () => UiText.Instance[TextKeys.TicketsStatusAlreadyListed]);
            return;
        }

        var operationCts = BeginOperation();
        var cancellationToken = operationCts.Token;

        try
        {
            IsBusy = true;
            var (baseUrl, apiKey) = LoadCredentials();
            var ticket = await _ticketService.GetIssueByIdAsync(baseUrl, apiKey, ticketId, cancellationToken);

            if (cancellationToken.IsCancellationRequested || !IsCurrentConnection(baseUrl, apiKey))
            {
                return;
            }

            if (ticket is null)
            {
                SetStatus(static () => UiText.Instance[TextKeys.TicketsStatusNotFound]);
                return;
            }

            _lastLoadedTicketIds.Add(ticket.Id);
            Tickets.Add(CreateTicketItem(ticket));
            TicketIdToAdd = string.Empty;
            PersistCurrentState();
            var addedId = ticket.Id;
            SetStatus(() => UiText.Instance.Get(TextKeys.TicketsStatusAdded, addedId));
            ApplyTicketFilter();
        }
        catch (OperationCanceledException)
        {
            // A newer operation superseded this request.
        }
        catch (Exception ex)
        {
            if (cancellationToken.IsCancellationRequested) return;
            var message = ex.Message;
            SetStatus(() => UiText.Instance.Get(TextKeys.TicketsStatusAddFailed, message));
        }
        finally
        {
            CompleteOperation(operationCts);
        }
    }

    [RelayCommand]
    private void ToggleFavoriteForTicket(TicketListItemViewModel? ticketItem)
    {
        if (ticketItem is null || !Tickets.Contains(ticketItem))
        {
            return;
        }

        ToggleFavorite(ticketItem);
    }

    [RelayCommand]
    private void OpenTicketInBrowser(TicketListItemViewModel? ticketItem)
    {
        if (ticketItem is null || !Tickets.Contains(ticketItem))
        {
            return;
        }

        var (baseUrl, _) = LoadCredentials();
        RedmineLinks.OpenIssueInBrowser(baseUrl, ticketItem.Ticket.Id);
    }

    internal async Task ReloadStatusFilterOptionsAsync(CancellationToken cancellationToken = default)
    {
        var version = ++_statusLoadVersion;
        var (baseUrl, apiKey) = LoadCredentials();
        bool IsCurrent() => version == _statusLoadVersion && !cancellationToken.IsCancellationRequested && IsCurrentConnection(baseUrl, apiKey);
        if (string.IsNullOrWhiteSpace(baseUrl) || string.IsNullOrWhiteSpace(apiKey))
        {
            ApplyDefaultStatusFilterOptions();
            RestoreSelectedStatusFilter();
            return;
        }

        try
        {
            var statuses = await _ticketService.GetIssueStatusesAsync(baseUrl, apiKey, cancellationToken);
            if (!IsCurrent())
            {
                return;
            }

            RebuildStatusFilterOptions(statuses);
            RestoreSelectedStatusFilter();
        }
        catch (OperationCanceledException)
        {
            // Superseded/canceled metadata loads must not change current filters.
        }
        catch (RedmineApiException ex)
        {
            if (!IsCurrent()) return;
            ApplyDefaultStatusFilterOptions();
            RestoreSelectedStatusFilter();
            var message = ex.Message;
            SetStatus(() => message);
        }
        catch
        {
            if (!IsCurrent()) return;
            ApplyDefaultStatusFilterOptions();
            RestoreSelectedStatusFilter();
        }
    }

    private void RebuildStatusFilterOptions(IReadOnlyList<StatusDto> statuses)
    {
        var preservedSelection = SelectedStatusFilter?.Value;
        PopulateStatusFilterOptions(statuses);
        RestoreSelectedStatusFilter(preservedSelection);
    }

    private void ApplyDefaultStatusFilterOptions()
    {
        var preservedSelection = SelectedStatusFilter?.Value;
        PopulateStatusFilterOptions([]);
        RestoreSelectedStatusFilter(preservedSelection);
    }

    private void PopulateStatusFilterOptions(IReadOnlyList<StatusDto> statuses)
    {
        _isRestoringStatusFilter = true;
        try
        {
            StatusFilterOptions.Clear();
            StatusFilterOptions.Add(new TicketFilterOption<TicketStatusFilterSelection>(
                () => TicketStatusFilterSelection.All.Label,
                TicketStatusFilterSelection.All));
            StatusFilterOptions.Add(new TicketFilterOption<TicketStatusFilterSelection>(
                () => TicketStatusFilterSelection.Open.Label,
                TicketStatusFilterSelection.Open));
            StatusFilterOptions.Add(new TicketFilterOption<TicketStatusFilterSelection>(
                () => TicketStatusFilterSelection.Closed.Label,
                TicketStatusFilterSelection.Closed));

            foreach (var status in statuses.OrderBy(status => status.Is_Closed).ThenBy(status => status.Name))
            {
                StatusFilterOptions.Add(new TicketFilterOption<TicketStatusFilterSelection>(
                    status.Name,
                    TicketStatusFilterSelection.FromStatus(status)));
            }
        }
        finally
        {
            _isRestoringStatusFilter = false;
        }
    }

    private void RestoreSelectedStatusFilter(TicketStatusFilterSelection? preservedSelection = null)
    {
        var selection = preservedSelection
            ?? TicketStatusFilterSelection.TryCreate(_pendingStatusFilterKind, _pendingStatusId, _pendingStatusName);

        _isRestoringStatusFilter = true;
        try
        {
            SelectedStatusFilter = selection is null
                ? FindStatusFilterOption(TicketStatusFilterSelection.Open)
                : FindStatusFilterOption(selection)
                  ?? FindStatusFilterOption(TicketStatusFilterSelection.Open)
                  ?? StatusFilterOptions.FirstOrDefault();
        }
        finally
        {
            _isRestoringStatusFilter = false;
        }
    }

    private TicketFilterOption<TicketStatusFilterSelection>? FindStatusFilterOption(TicketStatusFilterSelection selection) =>
        StatusFilterOptions.FirstOrDefault(option => MatchesStatusSelection(option.Value, selection));

    private static bool MatchesStatusSelection(
        TicketStatusFilterSelection left,
        TicketStatusFilterSelection right) =>
        left.Kind == right.Kind
        && left.StatusId == right.StatusId;

    private void SyncPendingFromSelection()
    {
        var selection = SelectedStatusFilter?.Value;
        if (selection is null)
        {
            return;
        }

        _pendingStatusFilterKind = selection.Kind;
        _pendingStatusId = selection.StatusId;
        _pendingStatusName = selection.Kind == TicketStatusFilterKind.Specific ? selection.Label : null;
    }

    private void ToggleFavorite(TicketListItemViewModel ticketItem)
    {
        if (ticketItem.IsFavorite)
        {
            _favoriteTicketIds.Remove(ticketItem.Ticket.Id);
            ticketItem.IsFavorite = false;
            var removedId = ticketItem.Ticket.Id;
            SetStatus(() => UiText.Instance.Get(TextKeys.TicketsStatusFavoriteRemoved, removedId));
        }
        else
        {
            _favoriteTicketIds.Add(ticketItem.Ticket.Id);
            ticketItem.IsFavorite = true;
            var markedId = ticketItem.Ticket.Id;
            SetStatus(() => UiText.Instance.Get(TextKeys.TicketsStatusFavoriteAdded, markedId));
        }

        UpdateViewFilterCounts();
        PersistCurrentState();
    }

    private TicketListItemViewModel CreateTicketItem(IssueDto ticket) =>
        new(ticket, _favoriteTicketIds.Contains(ticket.Id));

    private void AppendCachedFavorites()
    {
        var present = Tickets.Select(ticket => ticket.Ticket.Id).ToHashSet();
        foreach (var ticket in _appSettingsService.Load().CachedTickets)
        {
            if (_favoriteTicketIds.Contains(ticket.Id) && present.Add(ticket.Id))
            {
                Tickets.Add(CreateTicketItem(ticket));
            }
        }
    }

    private void ApplyTicketFilter()
    {
        FilteredTickets.Clear();
        foreach (var ticket in Tickets.Where(ticket => MatchesViewFilter(ticket) && MatchesTicketFilter(ticket.Ticket)))
        {
            FilteredTickets.Add(ticket);
        }

        UpdateViewFilterCounts();
        UpdateListScopeSummary();
    }

    private void UpdateListScopeSummary()
    {
        var total = Tickets.Count;
        var filtered = FilteredTickets.Count;
        var hasSearch = !string.IsNullOrWhiteSpace(TicketFilterText) || ViewFilter != TicketViewFilter.All;

        ListScopeSummary = total switch
        {
            0 => UiText.Instance[TextKeys.TicketsScopeNone],
            _ when hasSearch && filtered != total => UiText.Instance.Get(TextKeys.TicketsScopeFiltered, filtered, total),
            1 => UiText.Instance[TextKeys.TicketsScopeOne],
            _ => UiText.Instance.Get(TextKeys.TicketsScopeMany, total)
        };
    }

    private bool MatchesViewFilter(TicketListItemViewModel item) => ViewFilter switch
    {
        TicketViewFilter.Favorites => item.IsFavorite,
        TicketViewFilter.Booked => item.Ticket.LastTimeEntryOn.HasValue,
        _ => true
    };

    private bool MatchesTicketFilter(IssueDto ticket)
    {
        if (string.IsNullOrWhiteSpace(TicketFilterText))
        {
            return true;
        }

        var query = TicketFilterText.Trim();
        return ticket.Id.ToString(CultureInfo.InvariantCulture).Contains(query, StringComparison.OrdinalIgnoreCase)
            || (ticket.Subject?.Contains(query, StringComparison.OrdinalIgnoreCase) ?? false)
            || (ticket.Project?.Name?.Contains(query, StringComparison.OrdinalIgnoreCase) ?? false);
    }

    private TicketLoadFilter BuildCurrentFilter()
    {
        var statusSelection = SelectedStatusFilter?.Value
            ?? TicketStatusFilterSelection.TryCreate(_pendingStatusFilterKind, _pendingStatusId, _pendingStatusName)
            ?? TicketStatusFilterSelection.Open;
        return new TicketLoadFilter
        {
            Assignee = SelectedAssigneeFilter?.Value ?? TicketAssigneeFilter.Me,
            StatusKind = statusSelection.Kind,
            StatusId = statusSelection.StatusId,
            OnlyTimeEntryTickets = OnlyTimeEntryTickets,
            TimeEntryLookbackMonths = TimeEntryLookbackMonths
        };
    }

    private static string BuildLoadStatusMessage(
        int ticketCount,
        TicketLoadFilter filter,
        TicketStatusFilterSelection? statusSelection)
    {
        var filterSummary = BuildFilterSummary(filter, statusSelection);
        if (filter.OnlyTimeEntryTickets)
        {
            return UiText.Instance.Get(
                ticketCount == 1 ? TextKeys.TicketsStatusLoadedTimeEntriesOne : TextKeys.TicketsStatusLoadedTimeEntriesMany,
                ticketCount,
                filter.TimeEntryLookbackMonths);
        }

        return UiText.Instance.Get(
            ticketCount == 1 ? TextKeys.TicketsStatusLoadedFilterOne : TextKeys.TicketsStatusLoadedFilterMany,
            ticketCount,
            filterSummary);
    }

    private static string BuildFilterSummary(
        TicketLoadFilter filter,
        TicketStatusFilterSelection? statusSelection)
    {
        var parts = new List<string>
        {
            DescribeAssigneeFilter(filter.Assignee),
            DescribeStatusFilter(filter, statusSelection)
        };

        return UiText.Instance.Get(TextKeys.TicketsFilterSummary, string.Join(", ", parts));
    }

    private static string DescribeAssigneeFilter(TicketAssigneeFilter filter) =>
        filter switch
        {
            TicketAssigneeFilter.Me => UiText.Instance[TextKeys.TicketsFilterAssigneeMe],
            TicketAssigneeFilter.Unassigned => UiText.Instance[TextKeys.TicketsFilterAssigneeUnassigned],
            TicketAssigneeFilter.All => UiText.Instance[TextKeys.TicketsFilterAssigneeAll],
            _ => filter.ToString()
        };

    private static string DescribeStatusFilter(
        TicketLoadFilter filter,
        TicketStatusFilterSelection? statusSelection) =>
        filter.StatusKind switch
        {
            TicketStatusFilterKind.Open => UiText.Instance[TextKeys.TicketsFilterStatusOpen],
            TicketStatusFilterKind.Closed => UiText.Instance[TextKeys.TicketsFilterStatusClosed],
            TicketStatusFilterKind.Specific => statusSelection?.Label ?? UiText.Instance.Get(TextKeys.TicketsStatusNumber, filter.StatusId),
            _ => UiText.Instance[TextKeys.TicketsFilterStatusAll]
        };

    private bool IsCurrentConnection(string baseUrl, string apiKey)
    {
        var current = LoadCredentials();
        return ConnectionIdentity.Get(baseUrl, apiKey) == ConnectionIdentity.Get(current.BaseUrl, current.ApiKey);
    }

    private (string BaseUrl, string ApiKey) LoadCredentials()
    {
        var settings = _appSettingsService.Load();
        return (settings.BaseUrl, settings.ApiKey);
    }

    private void PersistCurrentState()
    {
        _appSettingsService.Update(settings =>
        {
            var loadedTickets = Tickets.Select(ticket => ticket.Ticket).ToList();
            settings.CachedTickets = TicketCacheMerger.Merge(
                loadedTickets,
                settings.CachedTickets,
                _favoriteTicketIds);
            settings.FavoriteTicketIds = _favoriteTicketIds.ToList();
            settings.LastLoadedTicketIds = _lastLoadedTicketIds.ToList();
        });
    }

    private void PersistFilterSettings()
    {
        if (_isReloadingSettings || _isRestoringStatusFilter)
        {
            return;
        }

        var statusSelection = SelectedStatusFilter?.Value ?? TicketStatusFilterSelection.Open;
        _pendingStatusFilterKind = statusSelection.Kind;
        _pendingStatusId = statusSelection.StatusId;
        _pendingStatusName = statusSelection.Kind == TicketStatusFilterKind.Specific ? statusSelection.Label : null;

        _appSettingsService.Update(settings =>
        {
            settings.TicketLoadAssigneeFilter = SelectedAssigneeFilter?.Value ?? TicketAssigneeFilter.Me;
            settings.TicketLoadStatusFilterKind = statusSelection.Kind;
            settings.TicketLoadStatusId = statusSelection.StatusId;
            settings.TicketLoadStatusName = _pendingStatusName;
            settings.TicketLoadIncludeTimeEntryTickets = OnlyTimeEntryTickets;
            settings.TicketLoadTimeEntryLookbackMonths = TimeEntryLookbackMonths;
        });
    }

    private CancellationTokenSource BeginOperation()
    {
        CancelOperation();
        var operationCts = new CancellationTokenSource();
        _operationCts = operationCts;
        return operationCts;
    }

    private void CompleteOperation(CancellationTokenSource operationCts)
    {
        if (_operationCts != operationCts)
        {
            return;
        }

        IsBusy = false;
        _operationCts = null;
    }

    private void CancelOperation()
    {
        _operationCts?.Cancel();
        _operationCts?.Dispose();
        _operationCts = null;
        IsBusy = false;
    }

    public void Dispose()
    {
        CancelOperation();
        GC.SuppressFinalize(this);
    }
}

public enum TicketViewFilter
{
    All,
    Favorites,
    Booked
}

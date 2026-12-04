namespace EasyRedmineTool.Core.ViewModels;

using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

using EasyRedmineTool.Core;
using EasyRedmineTool.Core.Api;
using EasyRedmineTool.Core.Configuration;
using EasyRedmineTool.Core.Localization;
using EasyRedmineTool.Core.Models.TimeEntries;
using EasyRedmineTool.Core.Models.Tickets;
using EasyRedmineTool.Core.Services.Interfaces;

using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Globalization;

public partial class SeriesBookingViewModel : ViewModelBase, IDisposable
{
    private readonly IAppSettingsService _appSettingsService;
    private readonly ITimeEntryService _timeEntryService;
    private CancellationTokenSource? _ticketDetailsCts;
    private CancellationTokenSource? _ticketFilterCts;
    private CancellationTokenSource? _previewCts;
    private string _connectionIdentity;
    private int _connectionVersion;
    private string _confirmedConnectionIdentity = string.Empty;
    private int _confirmedConnectionVersion;
    private int _previewVersion;
    private int _previewLoadVersion;
    private List<DateTime> _confirmedDates = [];
    private IssueDto? _confirmedTicket;
    private TimeEntryActivityDto? _confirmedActivity;
    private double _confirmedHours;
    private string _confirmedComments = string.Empty;
    private IReadOnlyList<TimeEntryCustomFieldValue> _confirmedCustomFields = [];
    private LocalizedMessage _status;
    private readonly List<LocalizedMessage> _warnings = [];
    private int? _scopeTotal;
    private int _scopeFiltered;
    private bool _scopeHasSearch;
    private BookingConfirmation? _confirmation;

    [ObservableProperty]
    private IssueDto? selectedTicket;

    [ObservableProperty]
    private string ticketFilterText = string.Empty;

    [ObservableProperty]
    private bool showFavoritesOnly = true;

    [ObservableProperty]
    private DateTimeOffset? fromDate = DateTime.Today.AddDays(-20);

    [ObservableProperty]
    private DateTimeOffset? toDate = DateTime.Today;

    [ObservableProperty]
    private bool includeMonday = true;

    [ObservableProperty]
    private bool includeTuesday = true;

    [ObservableProperty]
    private bool includeWednesday = true;

    [ObservableProperty]
    private bool includeThursday = true;

    [ObservableProperty]
    private bool includeFriday = true;

    [ObservableProperty]
    private bool includeSaturday;

    [ObservableProperty]
    private bool includeSunday;

    [ObservableProperty]
    private string hours = "2";

    [ObservableProperty]
    private TimeEntryActivityDto? selectedActivity;

    [ObservableProperty]
    private string comments = string.Empty;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CanBook))]
    private bool isLoadingPreview;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CanBook))]
    private bool isBooking;

    [ObservableProperty]
    private bool hasPreview;

    [ObservableProperty]
    private bool showBookingConfirmation;

    /// <summary>Status line, kept as state so it is rendered in the active language each time it is read.</summary>
    public string StatusMessage
    {
        get => _status.Render();
        set => SetStatus(LocalizedMessage.Literal(value));
    }

    public string WarningMessage
    {
        get => string.Join(" ", _warnings.Select(warning => warning.Render()));
        set
        {
            _warnings.Clear();
            if (!string.IsNullOrEmpty(value))
            {
                _warnings.Add(LocalizedMessage.Literal(value));
            }

            NotifyWarningChanged();
        }
    }

    public string BookingConfirmationText => _confirmation?.Render() ?? string.Empty;

    public string TicketListScopeSummary
    {
        get
        {
            if (_scopeTotal is not { } total)
            {
                return string.Empty;
            }

            return total switch
            {
                0 => UiText.Instance[ShowFavoritesOnly ? TextKeys.BookingScopeNoFavorites : TextKeys.TicketsScopeNone],
                _ when _scopeHasSearch && _scopeFiltered != total => UiText.Instance.Get(
                    ShowFavoritesOnly ? TextKeys.BookingScopeFavoritesFiltered : TextKeys.TicketsScopeFiltered, _scopeFiltered, total),
                1 => UiText.Instance[ShowFavoritesOnly ? TextKeys.BookingScopeFavoritesOne : TextKeys.TicketsScopeOne],
                _ => UiText.Instance.Get(ShowFavoritesOnly ? TextKeys.BookingScopeFavoritesMany : TextKeys.TicketsScopeMany, total)
            };
        }
    }

    /// <summary>Example text for the hours box, e.g. "z. B. 2" or "e.g. 2". The typed value is never rewritten.</summary>
    public string HoursExamplePlaceholder => UiText.Instance.Get(TextKeys.BookingHoursExample, UiFormats.HoursInput(2));

    public SeriesBookingViewModel(IAppSettingsService appSettingsService, ITimeEntryService timeEntryService)
    {
        _appSettingsService = appSettingsService;
        _timeEntryService = timeEntryService;
        _connectionIdentity = CurrentConnectionIdentity();
    }

    public ObservableCollection<IssueDto> Tickets { get; } = [];

    public ObservableCollection<TimeEntryActivityDto> Activities { get; } = [];

    public ObservableCollection<TimeEntryCustomFieldRowViewModel> CustomFields { get; } = [];

    public ObservableCollection<SeriesBookingPreviewRowViewModel> PreviewRows { get; } = [];

    /// <summary>Preview laid out as whole weeks (Monday to Sunday) for the calendar view.</summary>
    public ObservableCollection<SeriesCalendarCellViewModel> PreviewCalendarCells { get; } = [];

    public int SelectedPreviewCount => PreviewRows.Count(row => row.IsSelected);

    public int ConflictPreviewCount => PreviewRows.Count(row => row.HasConflict);

    public string PreviewTotalLabel
    {
        get
        {
            var selected = PreviewRows.Where(row => row.IsSelected).ToList();
            var hours = UiFormats.Hours(selected.Sum(row => row.Hours));
            return selected.Count == 1
                ? UiText.Instance.Get(TextKeys.SeriesTotalOne, hours)
                : UiText.Instance.Get(TextKeys.SeriesTotalMany, selected.Count, hours);
        }
    }

    public string PreviewConflictLabel
    {
        get
        {
            var skipped = PreviewRows.Count(row => row.HasConflict && !row.IsSelected);
            var doubled = PreviewRows.Count(row => row.HasConflict && row.IsSelected);
            var parts = new List<string>();
            if (skipped > 0)
            {
                parts.Add(skipped == 1
                    ? UiText.Instance[TextKeys.SeriesConflictSkippedOne]
                    : UiText.Instance.Get(TextKeys.SeriesConflictSkippedMany, skipped));
            }

            if (doubled > 0)
            {
                parts.Add(doubled == 1
                    ? UiText.Instance[TextKeys.SeriesConflictDoubledOne]
                    : UiText.Instance.Get(TextKeys.SeriesConflictDoubledMany, doubled));
            }

            return parts.Count == 0 ? UiText.Instance[TextKeys.SeriesConflictNone] : string.Join(" ", parts);
        }
    }

    public string BookSeriesActionLabel => SelectedPreviewCount == 1
        ? UiText.Instance[TextKeys.SeriesBookOne]
        : UiText.Instance.Get(TextKeys.SeriesBookMany, SelectedPreviewCount);

    private void RebuildPreviewCalendar()
    {
        foreach (var cell in PreviewCalendarCells)
        {
            cell.Detach();
        }

        PreviewCalendarCells.Clear();
        if (PreviewRows.Count == 0)
        {
            return;
        }

        var rowsByDate = PreviewRows.GroupBy(row => row.Date.Date).ToDictionary(g => g.Key, g => g.First());
        var first = rowsByDate.Keys.Min();
        var last = rowsByDate.Keys.Max();
        var start = first.AddDays(-(((int)first.DayOfWeek + 6) % 7));
        var end = last.AddDays(6 - (((int)last.DayOfWeek + 6) % 7));
        for (var day = start; day <= end; day = day.AddDays(1))
        {
            rowsByDate.TryGetValue(day, out var row);
            PreviewCalendarCells.Add(new SeriesCalendarCellViewModel(day, row));
        }
    }

    public string DatePickerDayFormat => UiLanguages.Current.DatePickerDayFormat;

    public string DatePickerMonthFormat => UiLanguages.Current.DatePickerMonthFormat;

    public string DatePickerYearFormat => UiLanguages.Current.DatePickerYearFormat;

    public bool HasCustomFields => CustomFields.Count > 0;

    public bool HasWarningMessage => !string.IsNullOrWhiteSpace(WarningMessage);

    public string TicketSearchPlaceholder =>
        UiText.Instance[ShowFavoritesOnly ? TextKeys.BookingSearchFavorites : TextKeys.BookingSearchTickets];

    public string PreviewSummary
    {
        get
        {
            var selected = PreviewRows.Where(row => row.IsSelected).ToList();
            if (selected.Count == 0)
            {
                return UiText.Instance[TextKeys.SeriesSummaryNone];
            }

            var totalHours = UiFormats.Hours(selected.Sum(row => row.Hours));
            var conflictCount = PreviewRows.Count(row => row.HasConflict);
            var summary = selected.Count == 1
                ? UiText.Instance.Get(TextKeys.SeriesSummaryOne, totalHours)
                : UiText.Instance.Get(TextKeys.SeriesSummaryMany, selected.Count, totalHours);
            if (conflictCount > 0)
            {
                summary += UiText.Instance.Get(TextKeys.SeriesSummaryConflicts, conflictCount);
            }

            return summary;
        }
    }

    public bool CanBook => HasPreview && PreviewRows.Any(row => row.IsSelected) && !IsLoadingPreview && !IsBooking;

    public string BookingConfirmationActionLabel => _confirmedDates.Count == 1
        ? UiText.Instance[TextKeys.SeriesConfirmOne]
        : UiText.Instance.Get(TextKeys.SeriesConfirmMany, _confirmedDates.Count);

    public void PrepareView()
    {
        if (_connectionIdentity != CurrentConnectionIdentity())
        {
            ResetForConnectionChange();
        }

        ReloadTickets();
        SetStatus(LocalizedMessage.None);

        if (SelectedTicket is not null)
        {
            _ = LoadTicketDetailsAsync();
        }
    }

    public void ResetForConnectionChange()
    {
        _connectionVersion++;
        _connectionIdentity = CurrentConnectionIdentity();
        CancelTicketDetailsLoad();
        CancelTicketFilterLoad();
        ClearPreview();
        Tickets.Clear();
        SelectedTicket = null;
        Activities.Clear();
        CustomFields.Clear();
        SelectedActivity = null;
        _confirmedDates.Clear();
        _confirmedTicket = null;
        _confirmedActivity = null;
        _confirmedCustomFields = [];
        _confirmedComments = string.Empty;
        _confirmedHours = 0;
        _confirmedConnectionIdentity = string.Empty;
        SetConfirmation(null);
        Comments = string.Empty;
        TicketFilterText = string.Empty;
        CancelTicketFilterLoad();
        SetScopeSummary(null, 0, false);
        SetStatus(LocalizedMessage.None);
        ClearWarnings();
        OnPropertyChanged(nameof(HasCustomFields));
    }

    private string CurrentConnectionIdentity()
    {
        var settings = _appSettingsService.Load();
        return ConnectionIdentity.Get(settings.BaseUrl, settings.ApiKey);
    }

    private bool IsCurrentConnection(string identity, int version) =>
        version == _connectionVersion && identity == _connectionIdentity && identity == CurrentConnectionIdentity();

    partial void OnSelectedTicketChanged(IssueDto? value)
    {
        ClearPreview();
        _ = LoadTicketDetailsAsync();
    }

    partial void OnFromDateChanged(DateTimeOffset? value) => ClearPreview();
    partial void OnToDateChanged(DateTimeOffset? value) => ClearPreview();
    partial void OnHoursChanged(string value) => ClearPreview();
    partial void OnSelectedActivityChanged(TimeEntryActivityDto? value) => InvalidateBookingConfirmation();
    partial void OnCommentsChanged(string value) => InvalidateBookingConfirmation();

    partial void OnShowFavoritesOnlyChanged(bool value)
    {
        OnPropertyChanged(nameof(TicketSearchPlaceholder));
        ReloadTickets();
    }

    partial void OnTicketFilterTextChanged(string value)
    {
        _ = ReloadTicketsDebouncedAsync();
    }

    private async Task ReloadTicketsDebouncedAsync()
    {
        _ticketFilterCts?.Cancel();
        _ticketFilterCts?.Dispose();
        _ticketFilterCts = new CancellationTokenSource();
        var token = _ticketFilterCts.Token;

        try
        {
            await Task.Delay(250, token);
        }
        catch (OperationCanceledException)
        {
            return;
        }

        if (!token.IsCancellationRequested)
        {
            ReloadTickets();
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
    }

    [RelayCommand]
    private void ShowAllTicketsView()
    {
        if (!ShowFavoritesOnly)
        {
            return;
        }

        ShowFavoritesOnly = false;
    }

    partial void OnIncludeMondayChanged(bool value) => ClearPreview();
    partial void OnIncludeTuesdayChanged(bool value) => ClearPreview();
    partial void OnIncludeWednesdayChanged(bool value) => ClearPreview();
    partial void OnIncludeThursdayChanged(bool value) => ClearPreview();
    partial void OnIncludeFridayChanged(bool value) => ClearPreview();
    partial void OnIncludeSaturdayChanged(bool value) => ClearPreview();
    partial void OnIncludeSundayChanged(bool value) => ClearPreview();

    [RelayCommand]
    private void ApplyLastWeekPreset() => ApplyPreset(days: 7);

    [RelayCommand]
    private void ApplyLast2WeeksPreset() => ApplyPreset(days: 14);

    [RelayCommand]
    private void ApplyLast3WeeksPreset() => ApplyPreset(days: 21);

    [RelayCommand]
    private void SelectWeekdaysOnly()
    {
        IncludeMonday = true;
        IncludeTuesday = true;
        IncludeWednesday = true;
        IncludeThursday = true;
        IncludeFriday = true;
        IncludeSaturday = false;
        IncludeSunday = false;
    }

    [RelayCommand]
    private void SelectAllWeekdays()
    {
        IncludeMonday = true;
        IncludeTuesday = true;
        IncludeWednesday = true;
        IncludeThursday = true;
        IncludeFriday = true;
        IncludeSaturday = true;
        IncludeSunday = true;
    }

    private void ApplyPreset(int days)
    {
        ToDate = DateTime.Today;
        FromDate = DateTime.Today.AddDays(-days);
        SelectWeekdaysOnly();
        SetStatus(LocalizedMessage.FromKey(TextKeys.SeriesStatusPreset, days));
    }

    [RelayCommand]
    private async Task RefreshPreviewAsync()
    {
        await RefreshPreviewCoreAsync();
    }

    private async Task<bool> RefreshPreviewCoreAsync(
        IReadOnlySet<DateTime>? bookedDates = null,
        HashSet<DateTime>? selectedDates = null)
    {
        var connectionIdentity = _connectionIdentity;
        var connectionVersion = _connectionVersion;
        if (!IsCurrentConnection(connectionIdentity, connectionVersion) || IsLoadingPreview || IsBooking)
        {
            return false;
        }

        if (SelectedTicket is null)
        {
            SetStatus(LocalizedMessage.FromKey(TextKeys.SeriesStatusNoTicket));
            return false;
        }

        if (!FromDate.HasValue || !ToDate.HasValue)
        {
            SetStatus(LocalizedMessage.FromKey(TextKeys.SeriesStatusNoDates));
            return false;
        }

        if (ToDate.Value.Date < FromDate.Value.Date)
        {
            SetStatus(LocalizedMessage.FromKey(TextKeys.SeriesStatusEndBeforeStart));
            return false;
        }

        if (!TimeEntryHours.TryParsePositive(Hours, out var parsedHours))
        {
            SetStatus(LocalizedMessage.FromKey(TextKeys.BookingValidationHours));
            return false;
        }

        if (SelectedActivity is null)
        {
            SetStatus(LocalizedMessage.FromKey(TextKeys.BookingValidationActivity));
            return false;
        }

        var settings = _appSettingsService.Load();
        if (string.IsNullOrWhiteSpace(settings.ApiKey))
        {
            SetStatus(LocalizedMessage.FromKey(TextKeys.BookingApiKeyMissing));
            return false;
        }

        var selectedWeekdays = GetSelectedWeekdays();
        if (selectedWeekdays.Count == 0)
        {
            SetStatus(LocalizedMessage.FromKey(TextKeys.SeriesStatusNoWeekday));
            return false;
        }

        var customFieldError = TimeEntryCustomFieldSupport.Validate(CustomFields);
        if (customFieldError is not null)
        {
            SetStatus(customFieldError.Value);
            return false;
        }

        var plannedDates = SeriesBookingPlanner.GenerateDates(FromDate.Value.Date, ToDate.Value.Date, selectedWeekdays);
        if (plannedDates.Count == 0)
        {
            HasPreview = false;
            PreviewRows.Clear();
            NotifyPreviewChanged();
            SetStatus(LocalizedMessage.FromKey(TextKeys.SeriesStatusNoMatchingDays));
            return false;
        }

        _previewLoadVersion++;
        var previewCts = new CancellationTokenSource();
        _previewCts = previewCts;
        var previewToken = previewCts.Token;
        try
        {
            IsLoadingPreview = true;
            SetStatus(LocalizedMessage.FromKey(TextKeys.SeriesStatusChecking));
            var previewVersion = _previewVersion;
            var ticketId = SelectedTicket.Id;

            var loadResult = await _timeEntryService.GetMyTimeEntriesAsync(
                settings.BaseUrl,
                settings.ApiKey,
                FromDate.Value.Date,
                ToDate.Value.Date,
                previewToken);

            if (!IsCurrentConnection(connectionIdentity, connectionVersion) || previewToken.IsCancellationRequested)
            {
                return false;
            }

            if (previewVersion != _previewVersion)
            {
                SetStatus(LocalizedMessage.FromKey(TextKeys.SeriesStatusInputsChanged));
                return false;
            }

            if (!loadResult.Success)
            {
                SetStatus(loadResult.Localized);
                return false;
            }

            var conflictDates = SeriesBookingPlanner.FindConflictDates(ticketId, loadResult.Entries).ToHashSet();
            if (bookedDates is not null)
            {
                conflictDates.UnionWith(bookedDates);
            }

            PreviewRows.Clear();
            foreach (var date in plannedDates)
            {
                var row = new SeriesBookingPreviewRowViewModel(
                    date,
                    parsedHours,
                    conflictDates.Contains(date.Date),
                    NotifyPreviewChanged);
                if (selectedDates is not null)
                {
                    row.IsSelected = selectedDates.Contains(date.Date) && !row.HasConflict;
                }

                PreviewRows.Add(row);
            }

            HasPreview = true;
            RebuildPreviewCalendar();
            NotifyPreviewChanged();
            SetStatus(LocalizedMessage.FromKey(TextKeys.SeriesStatusPreview, PreviewRows.Count, PreviewRows.Count(row => row.HasConflict)));
            return true;
        }
        catch (OperationCanceledException) when (previewToken.IsCancellationRequested)
        {
            return false;
        }
        finally
        {
            if (ReferenceEquals(_previewCts, previewCts))
            {
                _previewCts = null;
                IsLoadingPreview = false;
            }
            previewCts.Dispose();
        }
    }

    [RelayCommand]
    private void SelectAllPreviewRows()
    {
        foreach (var row in PreviewRows)
        {
            row.IsSelected = true;
        }

        NotifyPreviewChanged();
    }

    [RelayCommand]
    private void DeselectAllPreviewRows()
    {
        foreach (var row in PreviewRows)
        {
            row.IsSelected = false;
        }

        NotifyPreviewChanged();
    }

    [RelayCommand]
    private void DeselectConflictRows()
    {
        foreach (var row in PreviewRows.Where(row => row.HasConflict))
        {
            row.IsSelected = false;
        }

        NotifyPreviewChanged();
    }

    [RelayCommand]
    private void RequestBookSeries()
    {
        if (!IsCurrentConnection(_connectionIdentity, _connectionVersion) || !CanBook || SelectedTicket is null || SelectedActivity is null)
        {
            return;
        }

        var customFieldError = TimeEntryCustomFieldSupport.Validate(CustomFields);
        if (customFieldError is not null)
        {
            SetStatus(customFieldError.Value);
            return;
        }

        var selectedRows = PreviewRows.Where(row => row.IsSelected).OrderBy(row => row.Date).ToList();
        var selectedCount = selectedRows.Count;
        if (selectedCount == 0)
        {
            SetStatus(LocalizedMessage.FromKey(TextKeys.SeriesStatusNoDaysToBook));
            return;
        }

        if (!TimeEntryHours.TryParsePositive(Hours, out var parsedHours))
        {
            SetStatus(LocalizedMessage.FromKey(TextKeys.BookingValidationHours));
            return;
        }

        _confirmedConnectionIdentity = _connectionIdentity;
        _confirmedConnectionVersion = _connectionVersion;
        _confirmedDates = selectedRows.Select(row => row.Date).ToList();
        _confirmedTicket = SelectedTicket;
        _confirmedActivity = SelectedActivity;
        _confirmedHours = parsedHours;
        _confirmedComments = Comments;
        _confirmedCustomFields = TimeEntryCustomFieldSupport.BuildValues(CustomFields).ToList();
        OnPropertyChanged(nameof(BookingConfirmationActionLabel));
        SetConfirmation(new BookingConfirmation(
            selectedCount,
            parsedHours,
            selectedRows[0].Date,
            selectedRows[^1].Date,
            SelectedTicket.Id,
            SelectedTicket.Subject,
            selectedRows.Count(row => row.HasConflict)));
        ShowBookingConfirmation = true;
    }

    [RelayCommand]
    private void CancelBookSeriesConfirmation() => ShowBookingConfirmation = false;

    [RelayCommand]
    private async Task ConfirmBookSeriesAsync()
    {
        if (!IsCurrentConnection(_confirmedConnectionIdentity, _confirmedConnectionVersion) ||
            !ShowBookingConfirmation || IsBooking || _confirmedTicket is null || _confirmedActivity is null)
        {
            return;
        }

        var confirmedDates = _confirmedDates.ToHashSet();
        var selectedRows = PreviewRows
            .Where(row => row.IsSelected && confirmedDates.Contains(row.Date))
            .OrderBy(row => row.Date)
            .ToList();
        if (selectedRows.Count == 0 || selectedRows.Count != _confirmedDates.Count)
        {
            ShowBookingConfirmation = false;
            SetStatus(LocalizedMessage.FromKey(
                selectedRows.Count == 0 ? TextKeys.SeriesStatusNoDaysToBook : TextKeys.SeriesStatusPreviewChanged));
            return;
        }

        var settings = _appSettingsService.Load();
        if (string.IsNullOrWhiteSpace(settings.ApiKey))
        {
            ShowBookingConfirmation = false;
            SetStatus(LocalizedMessage.FromKey(TextKeys.BookingApiKeyMissing));
            return;
        }

        var customFieldError = TimeEntryCustomFieldSupport.Validate(CustomFields);
        if (customFieldError is not null)
        {
            ShowBookingConfirmation = false;
            SetStatus(customFieldError.Value);
            return;
        }

        var bookingIdentity = _confirmedConnectionIdentity;
        var bookingVersion = _confirmedConnectionVersion;
        var bookingPreviewVersion = _previewVersion;
        var bookingPreviewLoadVersion = _previewLoadVersion;

        bool IsBookingPreviewCurrent() =>
            IsCurrentConnection(bookingIdentity, bookingVersion) &&
            bookingPreviewVersion == _previewVersion && bookingPreviewLoadVersion == _previewLoadVersion;

        var bookingTicket = _confirmedTicket;
        var bookingActivity = _confirmedActivity;
        var parsedHours = _confirmedHours;
        var comments = _confirmedComments;
        var customFieldValues = _confirmedCustomFields;
        ShowBookingConfirmation = false;

        var successCount = 0;
        var failureMessages = new List<LocalizedMessage>();
        var bookedDates = new HashSet<DateTime>();
        ClearWarnings();

        try
        {
            IsBooking = true;

            for (var index = 0; index < selectedRows.Count; index++)
            {
                if (!IsCurrentConnection(bookingIdentity, bookingVersion))
                {
                    return;
                }

                var row = selectedRows[index];
                SetStatus(LocalizedMessage.FromKey(TextKeys.SeriesStatusBooking, index + 1, selectedRows.Count, row.Date));

                var result = await _timeEntryService.CreateTimeEntryAsync(
                    settings.BaseUrl,
                    settings.ApiKey,
                    new TimeEntryCreateRequest
                    {
                        IssueId = bookingTicket.Id,
                        Hours = parsedHours,
                        SpentOn = RedmineDates.FormatSpentOn(row.Date),
                        ActivityId = bookingActivity.Id,
                        Comments = comments,
                        CustomFields = customFieldValues.ToList()
                    });

                if (!IsCurrentConnection(bookingIdentity, bookingVersion))
                {
                    return;
                }

                if (result.Success)
                {
                    successCount++;
                    bookedDates.Add(row.Date.Date);
                    row.MarkBooked();
                }
                else
                {
                    failureMessages.Add(LocalizedMessage.FromKey(TextKeys.SeriesStatusRowFailed, row.Date, result.Localized));
                }
            }
        }
        finally
        {
            IsBooking = false;
        }

        if (!IsBookingPreviewCurrent())
        {
            return;
        }

        var bookingSummary = failureMessages.Count == 0
            ? successCount == 1
                ? LocalizedMessage.FromKey(TextKeys.SeriesStatusCreatedOne)
                : LocalizedMessage.FromKey(TextKeys.SeriesStatusCreated, successCount)
            : LocalizedMessage.FromKey(TextKeys.SeriesStatusCreatedPartial, successCount, failureMessages.Count, failureMessages[0]);
        SetStatus(bookingSummary);

        if (successCount > 0)
        {
            try
            {
                TimeEntryCustomFieldSupport.SaveDefaults(_appSettingsService, CustomFields);
                await _appSettingsService.FlushAsync();
            }
            catch (Exception ex)
            {
                if (!IsBookingPreviewCurrent())
                {
                    return;
                }
                AddWarning(LocalizedMessage.FromKey(TextKeys.SeriesWarningDefaultsNotSaved, ex.Message));
            }

            if (!IsBookingPreviewCurrent())
            {
                return;
            }

            var remainingDates = PreviewRows.Where(row => row.IsSelected).Select(row => row.Date.Date).ToHashSet();
            try
            {
                var refreshTask = RefreshPreviewCoreAsync(bookedDates, remainingDates);
                bookingPreviewLoadVersion = _previewLoadVersion;
                var refreshed = await refreshTask;
                if (!IsBookingPreviewCurrent())
                {
                    return;
                }
                if (!refreshed)
                {
                    AddWarning(LocalizedMessage.FromKey(TextKeys.SeriesWarningPreviewNotRefreshed, _status));
                }
            }
            catch (Exception ex)
            {
                if (!IsBookingPreviewCurrent())
                {
                    return;
                }
                AddWarning(LocalizedMessage.FromKey(TextKeys.SeriesWarningPreviewNotRefreshed, ex.Message));
            }
        }

        if (!IsBookingPreviewCurrent())
        {
            return;
        }

        if (failureMessages.Count == 0)
        {
            Comments = string.Empty;
        }

        SetStatus(bookingSummary);
        NotifyPreviewChanged();
    }

    private void SetStatus(LocalizedMessage message)
    {
        _status = message;
        OnPropertyChanged(nameof(StatusMessage));
    }

    private void AddWarning(LocalizedMessage message)
    {
        _warnings.Add(message);
        NotifyWarningChanged();
    }

    private void ClearWarnings()
    {
        _warnings.Clear();
        NotifyWarningChanged();
    }

    private void NotifyWarningChanged()
    {
        OnPropertyChanged(nameof(WarningMessage));
        OnPropertyChanged(nameof(HasWarningMessage));
    }

    private void SetConfirmation(BookingConfirmation? confirmation)
    {
        _confirmation = confirmation;
        OnPropertyChanged(nameof(BookingConfirmationText));
    }

    private void SetScopeSummary(int? total, int filtered, bool hasSearch)
    {
        _scopeTotal = total;
        _scopeFiltered = filtered;
        _scopeHasSearch = hasSearch;
        OnPropertyChanged(nameof(TicketListScopeSummary));
    }

    private sealed record BookingConfirmation(
        int Count, double Hours, DateTime From, DateTime To, int TicketId, string? Subject, int ConflictCount)
    {
        public string Render()
        {
            var hours = UiFormats.Hours(Hours);
            var total = UiFormats.Hours(Count * Hours);
            var entriesLine = Count == 1
                ? UiText.Instance.Get(TextKeys.SeriesConfirmEntriesOne, hours, total)
                : UiText.Instance.Get(TextKeys.SeriesConfirmEntries, Count, hours, total);
            return string.Join(
                "\n",
                entriesLine,
                UiText.Instance.Get(TextKeys.SeriesConfirmPeriod, UiFormats.Date(From), UiFormats.Date(To)),
                UiText.Instance.Get(TextKeys.SeriesConfirmTicket, TicketId, Subject ?? string.Empty),
                ConflictCount == 0
                    ? UiText.Instance[TextKeys.SeriesConfirmNoConflicts]
                    : UiText.Instance.Get(TextKeys.SeriesConfirmConflicts, ConflictCount));
        }
    }

    private void ReloadTickets()
    {
        var settings = _appSettingsService.Load();
        var favoriteIds = settings.FavoriteTicketIds.ToHashSet();

        var scopedTickets = (ShowFavoritesOnly
                ? settings.CachedTickets.Where(ticket => favoriteIds.Contains(ticket.Id))
                : settings.CachedTickets)
            .ToList();

        var orderedTickets = scopedTickets
            .OrderByDescending(ticket => favoriteIds.Contains(ticket.Id))
            .ThenBy(ticket => ticket.Id)
            .ToList();

        var filteredTickets = orderedTickets
            .Where(ticket => MatchesTicketFilter(ticket))
            .ToList();

        Tickets.Clear();
        foreach (var ticket in filteredTickets)
        {
            Tickets.Add(ticket);
        }

        if (SelectedTicket is null || Tickets.All(ticket => ticket.Id != SelectedTicket.Id))
        {
            SelectedTicket = Tickets.FirstOrDefault(ticket => favoriteIds.Contains(ticket.Id))
                ?? Tickets.FirstOrDefault();
        }

        UpdateTicketScopeSummary(total: orderedTickets.Count, filtered: Tickets.Count);
    }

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

    private void UpdateTicketScopeSummary(int total, int filtered) =>
        SetScopeSummary(total, filtered, hasSearch: !string.IsNullOrWhiteSpace(TicketFilterText));

    private async Task LoadTicketDetailsAsync()
    {
        var ticket = SelectedTicket;
        CancelTicketDetailsLoad();

        Activities.Clear();
        CustomFields.Clear();
        SelectedActivity = null;
        OnPropertyChanged(nameof(HasCustomFields));
        ClearPreview();

        if (ticket is null)
        {
            return;
        }

        var loadToken = BeginTicketDetailsLoad();
        var ticketId = ticket.Id;
        var connectionIdentity = _connectionIdentity;
        var connectionVersion = _connectionVersion;

        var settings = _appSettingsService.Load();
        if (!IsCurrentConnection(connectionIdentity, connectionVersion) || string.IsNullOrWhiteSpace(settings.ApiKey))
        {
            return;
        }

        try
        {
            var loadedActivities = await _timeEntryService.GetActivitiesAsync(
                settings.BaseUrl,
                settings.ApiKey,
                ticketId,
                ticket.Project?.Id,
                loadToken);

            if (ShouldIgnoreTicketDetailsResult(ticketId, connectionIdentity, connectionVersion, loadToken))
            {
                return;
            }

            Activities.Clear();
            foreach (var activity in loadedActivities.OrderBy(activity => activity.Name))
            {
                Activities.Add(activity);
            }

            SelectedActivity = DefaultActivitySelector.Pick(Activities, settings.DefaultActivityName);

            var recentValues = await _timeEntryService.GetRecentCustomFieldValuesAsync(
                settings.BaseUrl,
                settings.ApiKey,
                ticketId,
                ticket.Project?.Id,
                loadToken);

            if (ShouldIgnoreTicketDetailsResult(ticketId, connectionIdentity, connectionVersion, loadToken))
            {
                return;
            }

            CustomFields.Clear();
            foreach (var row in TimeEntryCustomFieldSupport.CreateRows(recentValues, settings))
            {
                CustomFields.Add(row);
            }

            OnPropertyChanged(nameof(HasCustomFields));
            InvalidateBookingConfirmation();
        }
        catch (OperationCanceledException) when (loadToken.IsCancellationRequested)
        {
        }
        catch (RedmineApiException ex)
        {
            if (IsCurrentConnection(connectionIdentity, connectionVersion))
            {
                SetStatus(LocalizedMessage.FromException(ex));
            }
        }
    }

    private bool ShouldIgnoreTicketDetailsResult(int ticketId, string connectionIdentity, int connectionVersion, CancellationToken loadToken) =>
        loadToken.IsCancellationRequested || SelectedTicket?.Id != ticketId || !IsCurrentConnection(connectionIdentity, connectionVersion);

    private void CancelTicketDetailsLoad()
    {
        _ticketDetailsCts?.Cancel();
        _ticketDetailsCts?.Dispose();
        _ticketDetailsCts = null;
    }

    private void CancelTicketFilterLoad()
    {
        _ticketFilterCts?.Cancel();
        _ticketFilterCts?.Dispose();
        _ticketFilterCts = null;
    }

    private CancellationToken BeginTicketDetailsLoad()
    {
        _ticketDetailsCts = new CancellationTokenSource();
        return _ticketDetailsCts.Token;
    }

    public void Dispose()
    {
        CancelTicketDetailsLoad();
        CancelTicketFilterLoad();
        CancelPreviewLoad();
        GC.SuppressFinalize(this);
    }

    private IReadOnlySet<DayOfWeek> GetSelectedWeekdays() =>
        SeriesBookingWeekdays.FromFlags(
            IncludeMonday,
            IncludeTuesday,
            IncludeWednesday,
            IncludeThursday,
            IncludeFriday,
            IncludeSaturday,
            IncludeSunday);

    private void CancelPreviewLoad()
    {
        var pending = _previewCts;
        _previewCts = null;
        pending?.Cancel();
        pending?.Dispose();
        IsLoadingPreview = false;
    }

    private void ClearPreview()
    {
        CancelPreviewLoad();
        _previewVersion++;
        HasPreview = false;
        PreviewRows.Clear();
        InvalidateBookingConfirmation();
        NotifyPreviewChanged();
    }

    private void NotifyPreviewChanged()
    {
        InvalidateBookingConfirmation();
        if (PreviewRows.Count == 0 && PreviewCalendarCells.Count > 0)
        {
            RebuildPreviewCalendar();
        }

        OnPropertyChanged(nameof(PreviewSummary));
        OnPropertyChanged(nameof(CanBook));
        OnPropertyChanged(nameof(SelectedPreviewCount));
        OnPropertyChanged(nameof(ConflictPreviewCount));
        OnPropertyChanged(nameof(PreviewTotalLabel));
        OnPropertyChanged(nameof(PreviewConflictLabel));
        OnPropertyChanged(nameof(BookSeriesActionLabel));
    }

    private void InvalidateBookingConfirmation()
    {
        if (ShowBookingConfirmation)
        {
            ShowBookingConfirmation = false;
        }
    }
}

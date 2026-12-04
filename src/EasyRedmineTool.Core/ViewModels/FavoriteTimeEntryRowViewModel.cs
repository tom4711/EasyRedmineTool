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
using System.ComponentModel;
using System.Globalization;

public partial class FavoriteTimeEntryRowViewModel : ViewModelBase
{
    private readonly TimeEntriesViewModel _parent;
    private readonly IAppSettingsService _appSettingsService;
    private readonly ITimeEntryService _timeEntryService;
    private readonly string _connectionIdentity;
    private readonly int _connectionVersion;
    private Task? _formLoadTask;
    private bool _formReady;

    // Warnings are kept as catalog keys and rendered on read, so they follow the language and can be removed by key.
    private readonly List<string> _warningKeys = [];

    public string WarningMessage =>
        string.Join(" ", _warningKeys.Select(key => UiText.Instance[key]));

    public bool HasWarningMessage => _warningKeys.Count > 0;

    // Status lines are state too: a catalog key with raw arguments, or literal service text.
    private LocalizedMessage _rowStatus;
    private LocalizedMessage _validation;

    public string RowStatusMessage => _rowStatus.Render();

    public string ValidationMessage => _validation.Render();

    private void SetRowStatus(LocalizedMessage message)
    {
        _rowStatus = message;
        OnPropertyChanged(nameof(RowStatusMessage));
        OnPropertyChanged(nameof(HasRowStatusMessage));
    }

    private void SetValidation(LocalizedMessage message)
    {
        _validation = message;
        OnPropertyChanged(nameof(ValidationMessage));
        OnPropertyChanged(nameof(HasValidationMessage));
    }

    public bool IsCurrentConnection => _connectionVersion == _parent.ConnectionVersion && _connectionIdentity == _parent.CurrentConnectionIdentity();

    /// <summary>Adds the warning for a catalog key; adding a key that is already shown has no effect.</summary>
    internal void AddWarning(string key)
    {
        if (_warningKeys.Contains(key, StringComparer.Ordinal)) return;
        _warningKeys.Add(key);
        NotifyWarningsChanged();
    }

    private void RemoveWarning(string key)
    {
        if (_warningKeys.RemoveAll(existing => string.Equals(existing, key, StringComparison.Ordinal)) > 0)
        {
            NotifyWarningsChanged();
        }
    }

    private void ClearWarnings()
    {
        if (_warningKeys.Count == 0) return;
        _warningKeys.Clear();
        NotifyWarningsChanged();
    }

    private void NotifyWarningsChanged()
    {
        OnPropertyChanged(nameof(WarningMessage));
        OnPropertyChanged(nameof(HasWarningMessage));
    }

    [ObservableProperty]
    private string hours = AppConstants.DefaultHours;

    [ObservableProperty]
    private DateTime? spentOn = DateTime.Today;

    [ObservableProperty]
    private DateTime calendarDisplayDate = DateTime.Today;

    [ObservableProperty]
    private TimeEntryActivityDto? selectedActivity;

    [ObservableProperty]
    private string comments = string.Empty;

    [ObservableProperty]
    private bool areDetailsExpanded;

    [ObservableProperty]
    private bool isSubmitting;

    public bool HasValidationMessage => !string.IsNullOrWhiteSpace(ValidationMessage);

    public bool HasRowStatusMessage => !string.IsNullOrWhiteSpace(RowStatusMessage);

    public bool HasEntryDetails =>
        !string.IsNullOrWhiteSpace(Comments) || CustomFields.Any(customField => !string.IsNullOrWhiteSpace(customField.Value));

    public string EntryDetailsHeader =>
        UiText.Instance[HasEntryDetails ? TextKeys.BookingDetailsFilled : TextKeys.BookingDetailsOptional];

    [ObservableProperty]
    private bool isFocused;

    public FavoriteTimeEntryRowViewModel(
        TimeEntriesViewModel parent,
        IssueDto ticket,
        IAppSettingsService appSettingsService,
        ITimeEntryService timeEntryService,
        string? connectionIdentity = null)
    {
        _parent = parent;
        Ticket = ticket;
        _appSettingsService = appSettingsService;
        _timeEntryService = timeEntryService;
        _connectionVersion = parent.ConnectionVersion;
        var settings = connectionIdentity is null ? appSettingsService.Load() : null;
        _connectionIdentity = connectionIdentity ?? ConnectionIdentity.Get(settings!.BaseUrl, settings.ApiKey);
    }

    public IssueDto Ticket { get; private set; }

    internal void UpdateTicket(IssueDto ticket)
    {
        Ticket = ticket;
        OnPropertyChanged(nameof(Ticket));
    }

    public async Task EnsureFormLoadedAsync(CancellationToken cancellationToken = default)
    {
        while (!_formReady && IsCurrentConnection && !cancellationToken.IsCancellationRequested)
        {
            var task = _formLoadTask ??= _parent.LoadRowFormAsync(this, cancellationToken);
            try
            {
                await task.WaitAsync(cancellationToken);
                if (IsCurrentConnection && !cancellationToken.IsCancellationRequested)
                {
                    _formReady = true;
                    RemoveWarning(TextKeys.BookingFormLoadFailed);
                }
                return;
            }
            catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested && task.IsCompleted)
            {
                // A newly visible container may have joined the previous container's canceled load.
            }
            catch (OperationCanceledException) { return; }
            catch (Exception)
            {
                AddWarning(TextKeys.BookingFormLoadFailed);
                return;
            }
            finally { if (task.IsCompleted && _formLoadTask == task) _formLoadTask = null; }
        }
    }

    public ObservableCollection<TimeEntryActivityDto> Activities { get; } = [];

    public ObservableCollection<TimeEntryCustomFieldRowViewModel> CustomFields { get; } = [];

    public bool HasCustomFields => CustomFields.Count > 0;

    public string SelectedDateLabel =>
        SpentOn is { } date ? UiFormats.DateWithWeekday(date) : UiText.Instance[TextKeys.BookingNoDate];

    /// <summary>Date pattern of the active UI language for the booking date picker's custom format.</summary>
    public string DatePickerFormat => UiLanguages.Current.DatePattern;

    public bool IsSpentOnToday => SpentOn?.Date == DateTime.Today;

    public bool IsSpentOnYesterday => SpentOn?.Date == DateTime.Today.AddDays(-1);

    public bool IsSpentOnOtherDate => SpentOn.HasValue && !IsSpentOnToday && !IsSpentOnYesterday;

    public string SpentOnShortLabel =>
        IsSpentOnOtherDate
            ? UiFormats.ShortWeekday(SpentOn!.Value)
            : UiText.Instance[TextKeys.BookingDatePlaceholder];

    public string BookActionLabel =>
        TimeEntryHours.TryParsePositive(Hours, out var parsed)
            ? UiText.Instance.Get(TextKeys.BookingActionBook, UiFormats.Hours(parsed))
            : UiText.Instance[TextKeys.BookingActionBookPlain];

    private static readonly double[] QuickHourValues = [0.25, 0.5, 1, 2, 4, 8];

    /// <summary>Quick-pick durations offered as chips; <see cref="QuickHourChip.Label"/> uses <see cref="UiFormats.Hours"/> while <see cref="QuickHourChip.Value"/> stays unitless for the hours field.</summary>
    public IReadOnlyList<QuickHourChip> QuickHours =>
        QuickHourValues.Select(hours => new QuickHourChip(
            hours.ToString("0.##", CultureInfo.InvariantCulture),
            UiFormats.Hours(hours))).ToList();

    /// <summary>Example value for the hours field placeholder (1,5 in German, 1.5 in English).</summary>
    public string HoursPlaceholder => UiFormats.HoursInput(1.5);

    /// <summary>Prefixed example for the hours field placeholder (z. B. 1,5 in German, e.g. 1.5 in English).</summary>
    public string HoursExamplePlaceholder => UiText.Instance.Get(TextKeys.BookingHoursExample, HoursPlaceholder);

    [RelayCommand]
    private void SetHours(string? value)
    {
        if (!string.IsNullOrWhiteSpace(value))
        {
            Hours = value;
        }
    }

    partial void OnSpentOnChanged(DateTime? value)
    {
        OnPropertyChanged(nameof(IsSpentOnToday));
        OnPropertyChanged(nameof(IsSpentOnYesterday));
        OnPropertyChanged(nameof(IsSpentOnOtherDate));
        OnPropertyChanged(nameof(SpentOnShortLabel));
        if (value.HasValue)
        {
            CalendarDisplayDate = value.Value;
        }

        OnPropertyChanged(nameof(SelectedDateLabel));
        SetValidation(LocalizedMessage.None);
        _parent.BookingDateChanged(this);
    }

    partial void OnHoursChanged(string value)
    {
        OnPropertyChanged(nameof(BookActionLabel));
        SetValidation(LocalizedMessage.None);
        SetRowStatus(LocalizedMessage.None);
    }

    partial void OnCommentsChanged(string value) =>
        OnPropertyChanged(nameof(EntryDetailsHeader));

    partial void OnSelectedActivityChanged(TimeEntryActivityDto? value)
    {
        SetValidation(LocalizedMessage.None);
        SetRowStatus(LocalizedMessage.None);
    }

    public async Task LoadActivitiesAsync(CancellationToken cancellationToken = default)
    {
        var settings = _appSettingsService.Load();
        if (string.IsNullOrWhiteSpace(settings.ApiKey))
        {
            return;
        }

        var loadedActivities = await _timeEntryService.GetActivitiesAsync(
            settings.BaseUrl,
            settings.ApiKey,
            Ticket.Id,
            Ticket.Project?.Id,
            cancellationToken);

        if (cancellationToken.IsCancellationRequested || !IsCurrentConnection)
        {
            return;
        }

        Activities.Clear();
        foreach (var activity in loadedActivities.OrderBy(a => a.Name))
        {
            Activities.Add(activity);
        }

        if (SelectedActivity is null || Activities.All(a => a.Id != SelectedActivity.Id))
        {
            SelectedActivity = DefaultActivitySelector.Pick(Activities, settings.DefaultActivityName);
        }

        CustomFields.Clear();
        var recentValues = await _timeEntryService.GetRecentCustomFieldValuesAsync(
            settings.BaseUrl,
            settings.ApiKey,
            Ticket.Id,
            Ticket.Project?.Id,
            cancellationToken);

        if (cancellationToken.IsCancellationRequested || !IsCurrentConnection)
        {
            return;
        }

        foreach (var row in TimeEntryCustomFieldSupport.CreateRows(recentValues, settings))
        {
            row.PropertyChanged += OnCustomFieldChanged;
            CustomFields.Add(row);
        }

        OnPropertyChanged(nameof(HasCustomFields));
        OnPropertyChanged(nameof(HasEntryDetails));
        OnPropertyChanged(nameof(EntryDetailsHeader));
        if (CustomFields.Any(field => field.IsRequired && string.IsNullOrWhiteSpace(field.Value)))
        {
            AreDetailsExpanded = true;
        }
    }

    private void OnCustomFieldChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName is nameof(TimeEntryCustomFieldRowViewModel.Value) or nameof(TimeEntryCustomFieldRowViewModel.SelectedValue))
        {
            OnPropertyChanged(nameof(HasEntryDetails));
            OnPropertyChanged(nameof(EntryDetailsHeader));
        }
    }

    [RelayCommand]
    private void SetSpentOnToday()
    {
        SetSpentOnDate(DateTime.Today);
    }

    [RelayCommand]
    private void SetSpentOnYesterday()
    {
        SetSpentOnDate(DateTime.Today.AddDays(-1));
    }

    private void SetSpentOnDate(DateTime date)
    {
        SpentOn = date;
        CalendarDisplayDate = date;
    }

    [RelayCommand]
    private void OpenInBrowser()
    {
        var settings = _appSettingsService.Load();
        RedmineLinks.OpenIssueInBrowser(settings.BaseUrl, Ticket.Id);
    }

    [RelayCommand]
    private async Task CreateTimeEntryAsync()
    {
        if (!IsCurrentConnection) return;
        if (IsSubmitting)
        {
            return;
        }

        if (!TimeEntryHours.TryParsePositive(Hours, out var parsedHours))
        {
            SetValidation(LocalizedMessage.FromKey(TextKeys.BookingValidationHours));
            return;
        }

        if (SelectedActivity is null)
        {
            SetValidation(LocalizedMessage.FromKey(TextKeys.BookingValidationActivity));
            return;
        }

        if (SpentOn is null)
        {
            SetValidation(LocalizedMessage.FromKey(TextKeys.BookingValidationDate));
            return;
        }

        var customFieldError = TimeEntryCustomFieldSupport.Validate(CustomFields);
        if (customFieldError is not null)
        {
            SetValidation(customFieldError.Value);
            return;
        }

        var settings = _appSettingsService.Load();
        if (string.IsNullOrWhiteSpace(settings.ApiKey))
        {
            _parent.SetStatus(LocalizedMessage.FromKey(TextKeys.BookingApiKeyMissing));
            return;
        }

        var submittedDate = SpentOn.Value;
        var submittedComments = Comments;
        var submittedFields = CustomFields.Select(field => new TimeEntryCustomFieldRowViewModel(
            field.Id, field.Name, field.IsRequired, field.HasPossibleValues, field.PossibleValues.ToList(), field.Value)).ToList();
        try
        {
            IsSubmitting = true;
            ClearWarnings();
            SetValidation(LocalizedMessage.None);
            SetRowStatus(LocalizedMessage.FromKey(TextKeys.BookingCreating));

            var result = await _timeEntryService.CreateTimeEntryAsync(
                settings.BaseUrl,
                settings.ApiKey,
                new TimeEntryCreateRequest
                {
                    IssueId = Ticket.Id,
                    Hours = parsedHours,
                    SpentOn = RedmineDates.FormatSpentOn(submittedDate),
                    ActivityId = SelectedActivity.Id,
                    Comments = submittedComments,
                    CustomFields = TimeEntryCustomFieldSupport.BuildValues(submittedFields).ToList()
                });

            if (!IsCurrentConnection) return;
            SetRowStatus(result.Success
                ? LocalizedMessage.FromKey(TextKeys.BookingBooked, parsedHours, submittedDate)
                : result.Localized);
            _parent.SetStatus(result.Localized);
            if (!result.Success && TimeEntryCustomFieldSupport.MentionsField(result.Message, CustomFields))
            {
                AreDetailsExpanded = true;
            }

            if (result.Success)
            {
                if (Comments == submittedComments) Comments = string.Empty;
                try
                {
                    TimeEntryCustomFieldSupport.SaveDefaults(_appSettingsService, submittedFields);
                    await _appSettingsService.FlushAsync();
                }
                catch (Exception)
                {
                    AddWarning(TextKeys.BookingSavedDefaultsWarning);
                }
                if (!IsCurrentConnection) return;
                try { await _parent.HandleEntryCreatedAsync(this, submittedDate); }
                catch (Exception)
                {
                    AddWarning(TextKeys.BookingSavedOverviewWarning);
                }
            }
        }
        catch (Exception ex)
        {
            if (!IsCurrentConnection) return;
            SetRowStatus(LocalizedMessage.FromException(ex));
            _parent.SetStatus(LocalizedMessage.FromKey(TextKeys.BookingTicketError, Ticket.Id, ex));
        }
        finally
        {
            IsSubmitting = false;
        }
    }
}

/// <summary>A quick-pick duration chip: <see cref="Value"/> is the unitless hours input and <see cref="Label"/> is the formatted display with unit.</summary>
public sealed record QuickHourChip(string Value, string Label);

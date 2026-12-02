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

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasWarningMessage))]
    private string warningMessage = string.Empty;

    public bool HasWarningMessage => !string.IsNullOrWhiteSpace(WarningMessage);

    public bool IsCurrentConnection => _connectionVersion == _parent.ConnectionVersion && _connectionIdentity == _parent.CurrentConnectionIdentity();
    internal void AddWarning(string message) => WarningMessage = string.IsNullOrEmpty(WarningMessage) ? message : WarningMessage + " " + message;
    private void RemoveWarning(string message)
    {
        var remaining = WarningMessage.Replace(message, string.Empty, StringComparison.Ordinal).Trim();
        WarningMessage = string.Join(" ", remaining.Split(' ', StringSplitOptions.RemoveEmptyEntries));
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

    [ObservableProperty]
    private string rowStatusMessage = string.Empty;

    [ObservableProperty]
    private string validationMessage = string.Empty;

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
                    RemoveWarning(UiText.Instance[TextKeys.BookingFormLoadFailed]);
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
                AddWarning(UiText.Instance[TextKeys.BookingFormLoadFailed]);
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

    /// <summary>Quick-pick durations offered as chips in the booking form.</summary>
    public static IReadOnlyList<string> QuickHours { get; } = ["0,25", "0,5", "1", "2", "4", "8"];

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
        ValidationMessage = string.Empty;
    }

    partial void OnHoursChanged(string value)
    {
        OnPropertyChanged(nameof(BookActionLabel));
        ValidationMessage = string.Empty;
        RowStatusMessage = string.Empty;
    }

    partial void OnCommentsChanged(string value) =>
        OnPropertyChanged(nameof(EntryDetailsHeader));

    partial void OnSelectedActivityChanged(TimeEntryActivityDto? value)
    {
        ValidationMessage = string.Empty;
        RowStatusMessage = string.Empty;
    }

    partial void OnValidationMessageChanged(string value) =>
        OnPropertyChanged(nameof(HasValidationMessage));

    partial void OnRowStatusMessageChanged(string value) =>
        OnPropertyChanged(nameof(HasRowStatusMessage));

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
            ValidationMessage = UiText.Instance[TextKeys.BookingValidationHours];
            return;
        }

        if (SelectedActivity is null)
        {
            ValidationMessage = UiText.Instance[TextKeys.BookingValidationActivity];
            return;
        }

        if (SpentOn is null)
        {
            ValidationMessage = UiText.Instance[TextKeys.BookingValidationDate];
            return;
        }

        var customFieldError = TimeEntryCustomFieldSupport.Validate(CustomFields);
        if (customFieldError is not null)
        {
            ValidationMessage = customFieldError;
            return;
        }

        var settings = _appSettingsService.Load();
        if (string.IsNullOrWhiteSpace(settings.ApiKey))
        {
            _parent.SetStatusMessage(UiText.Instance[TextKeys.BookingApiKeyMissing]);
            return;
        }

        var submittedDate = SpentOn.Value;
        var submittedComments = Comments;
        var submittedFields = CustomFields.Select(field => new TimeEntryCustomFieldRowViewModel(
            field.Id, field.Name, field.IsRequired, field.HasPossibleValues, field.PossibleValues.ToList(), field.Value)).ToList();
        try
        {
            IsSubmitting = true;
            WarningMessage = string.Empty;
            ValidationMessage = string.Empty;
            RowStatusMessage = UiText.Instance[TextKeys.BookingCreating];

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
            RowStatusMessage = result.Success
                ? UiText.Instance.Get(TextKeys.BookingBooked, UiFormats.Hours(parsedHours), UiFormats.Date(submittedDate))
                : result.Message;
            _parent.SetStatusMessage(result.Message);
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
                    AddWarning(UiText.Instance[TextKeys.BookingSavedDefaultsWarning]);
                }
                if (!IsCurrentConnection) return;
                try { await _parent.HandleEntryCreatedAsync(this, submittedDate); }
                catch (Exception)
                {
                    AddWarning(UiText.Instance[TextKeys.BookingSavedOverviewWarning]);
                }
            }
        }
        catch (Exception ex)
        {
            if (!IsCurrentConnection) return;
            RowStatusMessage = ex.Message;
            _parent.SetStatusMessage(UiText.Instance.Get(TextKeys.BookingTicketError, Ticket.Id, ex.Message));
        }
        finally
        {
            IsSubmitting = false;
        }
    }
}

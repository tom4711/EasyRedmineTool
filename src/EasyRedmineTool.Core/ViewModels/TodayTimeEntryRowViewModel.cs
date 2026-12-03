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

public partial class TodayTimeEntryRowViewModel : ViewModelBase
{
    private readonly TimeEntriesViewModel _parent;
    private readonly IAppSettingsService _appSettingsService;
    private readonly ITimeEntryService _timeEntryService;
    private TimeEntryDto _entry;
    private bool _isDeleted;
    private long _editSession;
    private readonly string _connectionIdentity;
    private readonly int _connectionVersion;
    private bool IsCurrentConnection => _connectionVersion == _parent.ConnectionVersion && _connectionIdentity == _parent.CurrentConnectionIdentity();

    // The warning is kept as state and rendered on read, so it follows the active language.
    private LocalizedMessage _warning;
    public string WarningMessage => _warning.Render();
    public bool HasWarningMessage => !string.IsNullOrWhiteSpace(WarningMessage);

    private void SetWarning(LocalizedMessage message)
    {
        _warning = message;
        OnPropertyChanged(nameof(WarningMessage));
        OnPropertyChanged(nameof(HasWarningMessage));
    }

    [ObservableProperty]
    private string hours = string.Empty;

    [ObservableProperty]
    private string comments = string.Empty;

    [ObservableProperty]
    private TimeEntryActivityDto? selectedActivity;

    [ObservableProperty]
    private bool isEditing;

    [ObservableProperty]
    private bool isDeleteConfirmationVisible;

    [ObservableProperty]
    private bool isBusy;

    public TodayTimeEntryRowViewModel(
        TimeEntriesViewModel parent,
        TimeEntryDto entry,
        IssueDto? cachedTicket,
        IAppSettingsService appSettingsService,
        ITimeEntryService timeEntryService)
    {
        _parent = parent;
        _entry = entry;
        CachedTicket = cachedTicket;
        _appSettingsService = appSettingsService;
        _timeEntryService = timeEntryService;
        _connectionVersion = parent.ConnectionVersion;
        var settings = appSettingsService.Load();
        _connectionIdentity = ConnectionIdentity.Get(settings.BaseUrl, settings.ApiKey);

        Hours = entry.Hours.ToString("0.##", CultureInfo.InvariantCulture);
        Comments = entry.Comments;
    }

    internal double BookedHours => _entry.Hours;
    internal bool HasPendingUserState => IsEditing || IsBusy || IsDeleteConfirmationVisible;
    internal void UpdateEntry(TimeEntryDto entry, IssueDto? ticket)
    {
        if (IsBusy || IsEditing) return;
        _entry = entry;
        CachedTicket = ticket;
        NotifyCommittedValues();
    }

    private void NotifyCommittedValues()
    {
        OnPropertyChanged(nameof(TicketLabel));
        OnPropertyChanged(nameof(HoursDisplay));
        OnPropertyChanged(nameof(ActivityName));
        OnPropertyChanged(nameof(CommentsDisplay));
    }

    public int EntryId => _entry.Id;

    public int IssueId => _entry.GetIssueId();

    public IssueDto? CachedTicket { get; private set; }

    public ObservableCollection<TimeEntryActivityDto> Activities { get; } = [];

    public ObservableCollection<TimeEntryCustomFieldRowViewModel> CustomFields { get; } = [];

    public bool HasCustomFields => CustomFields.Count > 0;

    public string TicketLabel
    {
        get
        {
            var subject = CachedTicket?.Subject;
            if (string.IsNullOrWhiteSpace(subject))
            {
                subject = _entry.Issue?.GetDisplaySubject();
            }

            return string.IsNullOrWhiteSpace(subject)
                ? $"#{IssueId}"
                : $"#{IssueId} · {subject}";
        }
    }

    public string HoursDisplay => UiFormats.Hours(_entry.Hours);

    public string ActivityName =>
        _entry.Activity?.Name ?? UiText.Instance.Get(TextKeys.BookingActivityFallback, _entry.Activity_Id);

    public string CommentsDisplay =>
        string.IsNullOrWhiteSpace(_entry.Comments) ? "—" : _entry.Comments;

    partial void OnIsEditingChanged(bool value)
    {
        var editSession = ++_editSession;
        if (value)
        {
            Hours = _entry.Hours.ToString("0.##", CultureInfo.InvariantCulture);
            Comments = _entry.Comments;
            _ = LoadEditFormDataAsync(editSession);
        }
        else
        {
            IsDeleteConfirmationVisible = false;
            CustomFields.Clear();
            OnPropertyChanged(nameof(HasCustomFields));
        }
    }

    [RelayCommand]
    private void BeginEdit()
    {
        _parent.EnsureTodayOverviewExpanded();
        IsDeleteConfirmationVisible = false;
        IsEditing = true;
    }

    [RelayCommand]
    private void CancelEdit()
    {
        IsEditing = false;
    }

    [RelayCommand]
    private void RequestDelete()
    {
        _parent.EnsureTodayOverviewExpanded();
        IsEditing = false;
        IsDeleteConfirmationVisible = true;
    }

    [RelayCommand]
    private void CancelDelete()
    {
        IsDeleteConfirmationVisible = false;
    }

    [RelayCommand]
    private async Task SaveEditAsync()
    {
        if (!IsCurrentConnection || _isDeleted) return;
        if (IsBusy)
        {
            return;
        }

        if (!TimeEntryHours.TryParsePositive(Hours, out var parsedHours))
        {
            _parent.SetStatus(LocalizedMessage.FromKey(TextKeys.BookingEntryHoursInvalid, EntryId));
            return;
        }

        if (SelectedActivity is null)
        {
            _parent.SetStatus(LocalizedMessage.FromKey(TextKeys.BookingEntryActivityMissing, EntryId));
            return;
        }

        var customFieldError = TimeEntryCustomFieldSupport.Validate(CustomFields);
        if (customFieldError is not null)
        {
            _parent.SetStatus(LocalizedMessage.FromKey(TextKeys.BookingEntryError, EntryId, customFieldError.Value));
            return;
        }

        var settings = _appSettingsService.Load();
        if (string.IsNullOrWhiteSpace(settings.ApiKey))
        {
            _parent.SetStatus(LocalizedMessage.FromKey(TextKeys.BookingApiKeyMissing));
            return;
        }

        var submittedComments = Comments;
        var submittedActivity = SelectedActivity;
        var submittedFields = CustomFields.Select(field => new TimeEntryCustomFieldRowViewModel(
            field.Id, field.Name, field.IsRequired, field.HasPossibleValues, field.PossibleValues.ToList(), field.Value)).ToList();
        try
        {
            IsBusy = true;
            _parent.SetStatus(LocalizedMessage.FromKey(TextKeys.BookingEntryUpdating, EntryId));

            var result = await _timeEntryService.UpdateTimeEntryAsync(
                settings.BaseUrl,
                settings.ApiKey,
                EntryId,
                new TimeEntryUpdateRequest
                {
                    IssueId = IssueId,
                    Hours = parsedHours,
                    SpentOn = _entry.Spent_On,
                    ActivityId = submittedActivity.Id,
                    Comments = submittedComments,
                    CustomFields = TimeEntryCustomFieldSupport.BuildValues(submittedFields).ToList()
                });

            if (!IsCurrentConnection || _isDeleted) return;
            _parent.SetStatusMessage(result.Message);
            if (result.Success)
            {
                _entry.Hours = parsedHours;
                _entry.Comments = submittedComments;
                _entry.Activity = submittedActivity;
                _entry.Activity_Id = submittedActivity.Id;
                _entry.Custom_Fields = submittedFields.Select(field => new TimeEntryCustomFieldValueDto
                {
                    Id = field.Id, Name = field.Name, Value = field.Value.Trim()
                }).ToList();
                NotifyCommittedValues();
                IsEditing = false;
                try
                {
                    TimeEntryCustomFieldSupport.SaveDefaults(_appSettingsService, submittedFields);
                    await _appSettingsService.FlushAsync();
                }
                catch (Exception)
                {
                    SetWarning(LocalizedMessage.FromKey(TextKeys.BookingEntryDefaultsWarning));
                    if (IsCurrentConnection) _parent.SetWarningMessage(_warning);
                }
                if (IsCurrentConnection) await RefreshAfterCommitAsync();
            }
        }
        finally
        {
            IsBusy = false;
        }
    }

    [RelayCommand]
    private async Task ConfirmDeleteAsync()
    {
        if (!IsCurrentConnection || _isDeleted) return;
        if (IsBusy)
        {
            return;
        }

        var settings = _appSettingsService.Load();
        if (string.IsNullOrWhiteSpace(settings.ApiKey))
        {
            _parent.SetStatus(LocalizedMessage.FromKey(TextKeys.BookingApiKeyMissing));
            return;
        }

        try
        {
            IsBusy = true;
            _parent.SetStatus(LocalizedMessage.FromKey(TextKeys.BookingEntryDeleting, EntryId));

            var result = await _timeEntryService.DeleteTimeEntryAsync(
                settings.BaseUrl,
                settings.ApiKey,
                EntryId);

            if (!IsCurrentConnection || _isDeleted) return;
            _parent.SetStatusMessage(result.Message);
            if (result.Success)
            {
                IsDeleteConfirmationVisible = false;
                _isDeleted = true;
                _parent.RemoveCommittedEntry(this);
                await RefreshAfterCommitAsync();
            }
        }
        finally
        {
            IsBusy = false;
        }
    }

    private async Task RefreshAfterCommitAsync()
    {
        var commitMessage = _parent.Status;
        try
        {
            if (await _parent.RefreshTodayCoreAsync()) return;
        }
        catch (Exception) { }
        if (IsCurrentConnection)
        {
            _parent.SetStatus(commitMessage);
            SetWarning(LocalizedMessage.FromKey(TextKeys.BookingEntryOverviewWarning));
            _parent.SetWarningMessage(_warning);
        }
    }

    private async Task LoadEditFormDataAsync(long editSession)
    {
        try { await LoadEditFormCoreAsync(editSession); }
        catch (Exception)
        {
            if (IsCurrentEditSession(editSession)) SetWarning(LocalizedMessage.FromKey(TextKeys.BookingEntryFormLoadFailed));
        }
    }

    private async Task LoadEditFormCoreAsync(long editSession)
    {
        var settings = _appSettingsService.Load();
        if (string.IsNullOrWhiteSpace(settings.ApiKey))
        {
            return;
        }

        var projectId = CachedTicket?.Project?.Id;

        var loadedActivities = await _timeEntryService.GetActivitiesAsync(
            settings.BaseUrl,
            settings.ApiKey,
            IssueId,
            projectId);

        if (!IsCurrentEditSession(editSession)) return;
        Activities.Clear();
        foreach (var activity in loadedActivities.OrderBy(activity => activity.Name))
        {
            Activities.Add(activity);
        }

        SelectedActivity = Activities.FirstOrDefault(activity => activity.Id == _entry.Activity_Id)
            ?? Activities.FirstOrDefault(activity => activity.Id == _entry.Activity?.Id)
            ?? Activities.FirstOrDefault();

        var recentValues = await _timeEntryService.GetRecentCustomFieldValuesAsync(
            settings.BaseUrl,
            settings.ApiKey,
            IssueId,
            projectId);

        if (!IsCurrentEditSession(editSession)) return;
        CustomFields.Clear();
        foreach (var row in TimeEntryCustomFieldSupport.CreateRows(
                     recentValues,
                     settings,
                     _entry.Custom_Fields))
        {
            CustomFields.Add(row);
        }

        OnPropertyChanged(nameof(HasCustomFields));
    }

    private bool IsCurrentEditSession(long editSession) =>
        editSession == _editSession && IsCurrentConnection && IsEditing;
}

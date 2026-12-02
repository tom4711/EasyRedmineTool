namespace EasyRedmineTool.Core.ViewModels;

using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

using EasyRedmineTool.Core.Api;
using EasyRedmineTool.Core.Configuration;
using EasyRedmineTool.Core.Localization;
using EasyRedmineTool.Core.Models;
using EasyRedmineTool.Core.Services.Interfaces;

using System.Collections.ObjectModel;

public partial class SettingsViewModel : ViewModelBase, IDisposable
{
    private readonly IConnectionTestService _connectionTestService;
    private readonly IAppSettingsService _appSettingsService;
    private readonly ITimeEntryService? _timeEntryService;
    private CancellationTokenSource? _connectionTestCts;
    private CancellationTokenSource? _activityOptionsCts;
    private bool _isApplyingWorkPreferences;
    private string _savedBaseUrl = string.Empty;
    private string _savedApiKey = string.Empty;
    private string? _lastTestedBaseUrl;
    private string? _lastTestedApiKey;
    private ConnectionTestResult? _lastTestResult;
    private SaveStatusKind _saveStatusKind = SaveStatusKind.Saved;
    private ConnectionStatusKind _connectionStatusKind = ConnectionStatusKind.None;
    private bool _isInitializing;

    private enum SaveStatusKind { Saved, Unsaved, SaveFailed, Persistence }

    private enum ConnectionStatusKind { None, Testing, InputChangedRetest, Stale, StaleDuringTest, Result }

    [ObservableProperty]
    private string baseUrl = string.Empty;

    [ObservableProperty]
    private string apiKey = string.Empty;

    [ObservableProperty]
    private string saveStatusMessage = string.Empty;

    [ObservableProperty]
    private string connectionStatusMessage = string.Empty;

    [ObservableProperty]
    private bool isBusy;

    [ObservableProperty]
    private bool isApiKeyVisible;

    [ObservableProperty]
    private bool hasUnsavedChanges;

    [ObservableProperty]
    private decimal? weeklyTargetHours = (decimal)WorkTargets.DefaultWeeklyTargetHours;

    [ObservableProperty]
    private string? selectedDefaultActivity;

    /// <summary>null = not tested yet, true = last test succeeded, false = last test failed.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasConnectionState), nameof(IsConnectionOk), nameof(IsConnectionFailed), nameof(ConnectionStateLabel))]
    private bool? connectionState;

    /// <summary>Stable in-memory marker for "no default activity"; never persisted. The UI shows <see cref="TextKeys.SettingsFirstActivity"/> for it.</summary>
    public const string FirstAvailableActivityOption = "Erste verf\u00fcgbare";

    public ObservableCollection<string> DefaultActivityOptions { get; } = [FirstAvailableActivityOption];

    public bool HasConnectionState => ConnectionState.HasValue;

    /// <summary>True while the saved connection is the built-in demo.</summary>
    public bool IsDemoActive => DemoMode.IsDemo(_savedBaseUrl);

    /// <summary>True while the demo is on and no previous connection is waiting to be restored.</summary>
    public bool IsDemoWithoutPreviousConnection => IsDemoActive && !CanRestorePreviousConnection;

    /// <summary>True when the demo replaced a saved connection that can be written back.</summary>
    public bool CanRestorePreviousConnection
    {
        get
        {
            if (!IsDemoActive) return false;
            var parked = _appSettingsService.Load();
            return !string.IsNullOrWhiteSpace(parked.SuspendedBaseUrl) || !string.IsNullOrEmpty(parked.SuspendedApiKey);
        }
    }

    public bool IsConnectionOk => ConnectionState == true;

    public bool IsConnectionFailed => ConnectionState == false;

    public string ConnectionStateLabel => ConnectionState switch
    {
        true => UiText.Instance[TextKeys.SettingsConnected],
        false => UiText.Instance[TextKeys.SettingsNotConnected],
        _ => string.Empty
    };

    public string DailyTargetHint =>
        UiText.Instance.Get(TextKeys.SettingsDailyHint, WorkTargets.FormatHours(WorkTargets.DailyTargetHours((double)(WeeklyTargetHours ?? 0))));

    public event EventHandler? SettingsSaved;

    /// <summary>Raised after the built-in demo was connected, so the shell can show its tickets.</summary>
    public event EventHandler? DemoStarted;

    /// <summary>Raised after the weekly target or the default activity was changed and stored.</summary>
    public event EventHandler? WorkPreferencesChanged;

    public string ApiKeyStorageWarning => _appSettingsService.IsApiKeyStoredSecurely
        ? UiText.Instance[TextKeys.SettingsKeychain]
        : UiText.Instance[TextKeys.SettingsPlaintext];

    public string ApiKeyStoragePath => _appSettingsService.SettingsFilePath;

    public char ApiKeyPasswordChar => IsApiKeyVisible ? '\0' : '*';

    public string ApiKeyVisibilityActionLabel => IsApiKeyVisible
        ? UiText.Instance[TextKeys.SettingsHideKey]
        : UiText.Instance[TextKeys.SettingsShowKey];

    public SettingsViewModel(
        IConnectionTestService connectionTestService,
        IAppSettingsService appSettingsService,
        ITimeEntryService? timeEntryService = null)
    {
        _connectionTestService = connectionTestService;
        _appSettingsService = appSettingsService;
        _timeEntryService = timeEntryService;

        var settings = _appSettingsService.Load();
        _isInitializing = true;
        BaseUrl = settings.BaseUrl;
        ApiKey = settings.ApiKey;
        _savedBaseUrl = BaseUrl;
        _savedApiKey = ApiKey;
        ApplyWorkPreferences(settings);
        _isInitializing = false;
        SetSaveStatus(SaveStatusKind.Saved);

        _isApplyingLanguage = true;
        SelectedLanguage = UiLanguages.Current;
        _isApplyingLanguage = false;
    }

    public IReadOnlyList<UiLanguage> LanguageOptions => UiLanguages.All;

    /// <summary>
    /// Re-adds the activity options so the combo's item template runs again and shows the sentinel in the new language.
    /// </summary>
    public override void RefreshLocalized()
    {
        base.RefreshLocalized();

        // The status lines hold rendered sentences, so rebuild them from the state that produced them.
        SetSaveStatus(_saveStatusKind);
        SetConnectionStatus(_connectionStatusKind);

        var selected = SelectedDefaultActivity;
        var others = DefaultActivityOptions.Where(o => o != FirstAvailableActivityOption).ToList();

        _isApplyingWorkPreferences = true;
        try
        {
            DefaultActivityOptions.Clear();
            DefaultActivityOptions.Add(FirstAvailableActivityOption);
            foreach (var option in others)
            {
                DefaultActivityOptions.Add(option);
            }

            SelectedDefaultActivity = selected;
        }
        finally
        {
            _isApplyingWorkPreferences = false;
        }
    }

    [ObservableProperty]
    private UiLanguage? selectedLanguage;

    private bool _isApplyingLanguage;

    partial void OnSelectedLanguageChanged(UiLanguage? value)
    {
        if (_isApplyingLanguage || value is null || value.Id == UiLanguages.Current.Id) return;
        UiLanguages.Apply(value.Id, persist: true, _appSettingsService);
    }

    partial void OnBaseUrlChanged(string value) => OnConnectionInputsChanged();

    partial void OnApiKeyChanged(string value) => OnConnectionInputsChanged();

    partial void OnIsApiKeyVisibleChanged(bool value)
    {
        OnPropertyChanged(nameof(ApiKeyPasswordChar));
        OnPropertyChanged(nameof(ApiKeyVisibilityActionLabel));
    }

    public void PrepareView()
    {
        IsApiKeyVisible = false;
        if (_appSettingsService.LastPersistenceError is not null) SetSaveStatus(SaveStatusKind.Persistence);
        ApplyWorkPreferences(_appSettingsService.Load());
        _ = LoadDefaultActivityOptionsAsync();
    }

    private void ApplyWorkPreferences(AppSettings settings)
    {
        _isApplyingWorkPreferences = true;
        try
        {
            WeeklyTargetHours = (decimal)WorkTargets.NormalizeWeeklyTargetHours(settings.WeeklyTargetHours);
            var activity = settings.DefaultActivityName;
            if (!string.IsNullOrWhiteSpace(activity) && !DefaultActivityOptions.Contains(activity))
            {
                DefaultActivityOptions.Add(activity);
            }

            SelectedDefaultActivity = string.IsNullOrWhiteSpace(activity) ? FirstAvailableActivityOption : activity;
        }
        finally
        {
            _isApplyingWorkPreferences = false;
        }
    }

    partial void OnWeeklyTargetHoursChanged(decimal? value)
    {
        OnPropertyChanged(nameof(DailyTargetHint));
        if (_isApplyingWorkPreferences || _isInitializing || value is null)
        {
            return;
        }

        var normalized = WorkTargets.NormalizeWeeklyTargetHours((double)value.Value);
        if ((double)value.Value != normalized)
        {
            return;
        }

        _appSettingsService.Update(settings => settings.WeeklyTargetHours = normalized);
        WorkPreferencesChanged?.Invoke(this, EventArgs.Empty);
    }

    partial void OnSelectedDefaultActivityChanged(string? value)
    {
        if (_isApplyingWorkPreferences || _isInitializing || value is null)
        {
            return;
        }

        var stored = value == FirstAvailableActivityOption ? null : value;
        _appSettingsService.Update(settings => settings.DefaultActivityName = stored);
        WorkPreferencesChanged?.Invoke(this, EventArgs.Empty);
    }

    internal async Task LoadDefaultActivityOptionsAsync()
    {
        if (_timeEntryService is null)
        {
            return;
        }

        var settings = _appSettingsService.Load();
        if (string.IsNullOrWhiteSpace(settings.ApiKey) || string.IsNullOrWhiteSpace(settings.BaseUrl))
        {
            return;
        }

        _activityOptionsCts?.Cancel();
        _activityOptionsCts?.Dispose();
        var cts = new CancellationTokenSource();
        _activityOptionsCts = cts;
        try
        {
            var activities = await _timeEntryService.GetActivitiesAsync(settings.BaseUrl, settings.ApiKey, cancellationToken: cts.Token);
            if (cts.IsCancellationRequested)
            {
                return;
            }

            _isApplyingWorkPreferences = true;
            try
            {
                var selected = SelectedDefaultActivity;
                foreach (var name in activities.Select(a => a.Name).Where(n => !string.IsNullOrWhiteSpace(n)).Distinct().OrderBy(n => n))
                {
                    if (!DefaultActivityOptions.Contains(name))
                    {
                        DefaultActivityOptions.Add(name);
                    }
                }

                SelectedDefaultActivity = selected;
            }
            finally
            {
                _isApplyingWorkPreferences = false;
            }
        }
        catch (OperationCanceledException)
        {
            // Superseded by a newer load.
        }
        catch (Exception)
        {
            // The list stays usable with the stored value; activities are optional here.
        }
    }

    private void OnConnectionInputsChanged()
    {
        if (_isInitializing)
        {
            return;
        }

        HasUnsavedChanges = BaseUrl != _savedBaseUrl || ApiKey != _savedApiKey;
        SetSaveStatus(HasUnsavedChanges ? SaveStatusKind.Unsaved : SaveStatusKind.Saved);

        if (_connectionTestCts is not null)
        {
            CancelConnectionTest();
            SetConnectionStatus(ConnectionStatusKind.InputChangedRetest);
        }
        else if (_lastTestedBaseUrl is not null)
        {
            var isStale = BaseUrl != _lastTestedBaseUrl || ApiKey != _lastTestedApiKey;
            if (isStale) ConnectionState = null;
            SetConnectionStatus(isStale ? ConnectionStatusKind.Stale : ConnectionStatusKind.Result);
        }
    }

    private void SetSaveStatus(SaveStatusKind kind)
    {
        _saveStatusKind = kind;
        SaveStatusMessage = kind switch
        {
            SaveStatusKind.Unsaved => UiText.Instance[TextKeys.SettingsUnsaved],
            SaveStatusKind.SaveFailed => UiText.Instance[TextKeys.SettingsSaveFailed],
            SaveStatusKind.Persistence => _appSettingsService.LastPersistenceError ?? SavedStateMessage(),
            _ => SavedStateMessage()
        };
    }

    private void SetConnectionStatus(ConnectionStatusKind kind)
    {
        _connectionStatusKind = kind;
        ConnectionStatusMessage = kind switch
        {
            ConnectionStatusKind.Testing => UiText.Instance[TextKeys.SettingsTesting],
            ConnectionStatusKind.InputChangedRetest => UiText.Instance[TextKeys.SettingsInputChangedRetest],
            ConnectionStatusKind.Stale => UiText.Instance[TextKeys.SettingsResultStale],
            ConnectionStatusKind.StaleDuringTest => UiText.Instance[TextKeys.SettingsResultStaleDuringTest],
            ConnectionStatusKind.Result => RenderTestResult(_lastTestResult),
            _ => string.Empty
        };
    }

    private static string RenderTestResult(ConnectionTestResult? result) =>
        result is null
            ? string.Empty
            : result.MessageKey is { } key
                ? UiText.Instance.Get(key, result.MessageArgs)
                : result.Message;

    // Nothing has been saved yet on a fresh install, so don't claim otherwise.
    private string SavedStateMessage() =>
        string.IsNullOrWhiteSpace(_savedBaseUrl) && string.IsNullOrWhiteSpace(_savedApiKey)
            ? string.Empty
            : UiText.Instance[TextKeys.SettingsSaved];

    [RelayCommand]
    private async Task SaveSettingsAsync() => await PersistConnectionAsync();

    /// <summary>Returns false when the new connection could not be flushed.</summary>
    private async Task<bool> PersistConnectionAsync()
    {
        var savedUrl = BaseUrl;
        var savedKey = ApiKey;
        try
        {
            _appSettingsService.Update(settings =>
            {
                settings.BaseUrl = savedUrl;
                settings.ApiKey = savedKey;
            });
            // The active in-memory identity changes immediately, even if disk persistence later fails.
            SettingsSaved?.Invoke(this, EventArgs.Empty);
            await _appSettingsService.FlushAsync();
            _savedBaseUrl = savedUrl;
            _savedApiKey = savedKey;
            HasUnsavedChanges = BaseUrl != savedUrl || ApiKey != savedKey;
            SetSaveStatus(HasUnsavedChanges ? SaveStatusKind.Unsaved : SaveStatusKind.Saved);
            OnPropertyChanged(nameof(IsDemoActive));
            OnPropertyChanged(nameof(CanRestorePreviousConnection));
            OnPropertyChanged(nameof(IsDemoWithoutPreviousConnection));
            return true;
        }
        catch (Exception)
        {
            SetSaveStatus(SaveStatusKind.SaveFailed);
            HasUnsavedChanges = true;
            return false;
        }
    }

    /// <summary>Connects to the built-in demo with sample data, so the app can be tried without a Redmine server.</summary>
    [RelayCommand]
    private async Task UseDemoAsync()
    {
        BaseUrl = DemoMode.BaseUrl;
        ApiKey = DemoMode.ApiKey;
        if (!await PersistConnectionAsync()) return;
        await TestConnectionAsync();
        if (ConnectionState != true) return;
        _ = LoadDefaultActivityOptionsAsync();
        DemoStarted?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>Writes the connection that was parked when the demo started.</summary>
    [RelayCommand]
    private async Task RestorePreviousConnectionAsync()
    {
        var parked = _appSettingsService.Load();
        if (string.IsNullOrWhiteSpace(parked.SuspendedBaseUrl) && string.IsNullOrEmpty(parked.SuspendedApiKey))
        {
            return;
        }

        BaseUrl = parked.SuspendedBaseUrl;
        ApiKey = parked.SuspendedApiKey;
        if (!await PersistConnectionAsync()) return;
        await TestConnectionAsync();
    }

    [RelayCommand]
    private void ToggleApiKeyVisibility() => IsApiKeyVisible = !IsApiKeyVisible;

    [RelayCommand]
    private async Task TestConnectionAsync()
    {
        CancelConnectionTest();
        var testCts = BeginConnectionTest();
        var cancellationToken = testCts.Token;
        var testedBaseUrl = BaseUrl;
        var testedApiKey = ApiKey;

        try
        {
            IsBusy = true;
            SetConnectionStatus(ConnectionStatusKind.Testing);

            var result = await _connectionTestService.TestConnectionAsync(
                new ConnectionTestRequest
                {
                    BaseUrl = BaseUrl,
                    ApiKey = ApiKey
                },
                cancellationToken);

            if (cancellationToken.IsCancellationRequested)
            {
                return;
            }

            if (BaseUrl != testedBaseUrl || ApiKey != testedApiKey)
            {
                SetConnectionStatus(ConnectionStatusKind.StaleDuringTest);
                return;
            }

            _lastTestedBaseUrl = testedBaseUrl;
            _lastTestedApiKey = testedApiKey;
            _lastTestResult = result;
            SetConnectionStatus(ConnectionStatusKind.Result);
            ConnectionState = result.Success;
        }
        catch (OperationCanceledException)
        {
            // A newer connection test superseded this request.
        }
        finally
        {
            CompleteConnectionTest(testCts);
        }
    }

    private void CancelConnectionTest()
    {
        var testCts = _connectionTestCts;
        _connectionTestCts = null;
        if (testCts is not null)
        {
            IsBusy = false;
            testCts.Cancel();
            testCts.Dispose();
        }
    }

    private CancellationTokenSource BeginConnectionTest()
    {
        var testCts = new CancellationTokenSource();
        _connectionTestCts = testCts;
        return testCts;
    }

    private void CompleteConnectionTest(CancellationTokenSource testCts)
    {
        if (_connectionTestCts != testCts)
        {
            return;
        }

        IsBusy = false;
        _connectionTestCts = null;
    }

    public void Dispose()
    {
        CancelConnectionTest();
        _activityOptionsCts?.Cancel();
        _activityOptionsCts?.Dispose();
        _activityOptionsCts = null;
        IsApiKeyVisible = false;
        GC.SuppressFinalize(this);
    }
}

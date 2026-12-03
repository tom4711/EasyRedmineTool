namespace EasyRedmineTool.Core.ViewModels;

using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

using EasyRedmineTool.Core;
using EasyRedmineTool.Core.Configuration;
using EasyRedmineTool.Core.Localization;
using EasyRedmineTool.Core.Services.Interfaces;

using System.Collections.ObjectModel;

public partial class WeeklySummaryViewModel : ViewModelBase, IDisposable
{
    private readonly IAppSettingsService _appSettingsService;
    private readonly ITimeEntryService _timeEntryService;
    private CancellationTokenSource? _reloadCts;

    private LocalizedMessage _status;
    private Func<string> _weeklyTargetLabel = Empty;
    private Func<string> _totalHoursDisplay = Dash;
    private Func<string> _totalHoursCaption = Empty;
    private Func<string> _averageWeekDisplay = Dash;
    private Func<string> _averageWeekCaption = Empty;
    private Func<string> _currentWeekTitle = static () => UiText.Instance[TextKeys.SummaryKpiThisWeek];
    private Func<string> _currentWeekDisplay = Dash;
    private Func<string> _currentWeekCaption = Empty;
    private Func<string> _weeksBelowTargetDisplay = Dash;
    private Func<string> _weeksBelowTargetCaption = Empty;
    private Func<string> _detailCaption = Empty;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(QuarterName), nameof(QuarterRangeLabel), nameof(CurrentQuarterLabel))]
    private DateTime selectedQuarterStart = GetStartOfQuarter(DateTime.Today);

    [ObservableProperty]
    private bool isBusy;

    [ObservableProperty]
    private double weeklyTotalHours;

    [ObservableProperty]
    private double maxWeeklyHours = 1;

    public ObservableCollection<WeeklyHoursRowViewModel> WeeklyHours { get; } = [];

    /// <summary>Pixel height of the bar area in the chart; bar heights are computed against it.</summary>
    public const double ChartHeight = 160;

    public ObservableCollection<WeeklyChartBarViewModel> ChartWeeks { get; } = [];

    public ObservableCollection<TicketShareRowViewModel> DetailTickets { get; } = [];

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(DetailTitle), nameof(HasSelectedChartWeek))]
    private WeeklyChartBarViewModel? selectedChartWeek;

    [ObservableProperty]
    private double targetLineOffset;

    /// <summary>Status line, kept as state so it is rendered in the active language each time it is read.</summary>
    public string StatusMessage => _status.Render();

    public string CurrentQuarterLabel => GetSelectedQuarterRange(SelectedQuarterStart).Label;

    public string QuarterName => GetQuarterName(GetStartOfQuarter(SelectedQuarterStart));

    public string QuarterRangeLabel
    {
        get
        {
            var (from, to, _) = GetSelectedQuarterRange(SelectedQuarterStart);
            return $"{UiFormats.ShortDate(from)} – {UiFormats.Date(to)}";
        }
    }

    public string WeeklyTargetLabel => _weeklyTargetLabel();

    public string TotalHoursDisplay => _totalHoursDisplay();

    public string TotalHoursCaption => _totalHoursCaption();

    public string AverageWeekDisplay => _averageWeekDisplay();

    public string AverageWeekCaption => _averageWeekCaption();

    public string CurrentWeekTitle => _currentWeekTitle();

    public string CurrentWeekDisplay => _currentWeekDisplay();

    public string CurrentWeekCaption => _currentWeekCaption();

    public string WeeksBelowTargetDisplay => _weeksBelowTargetDisplay();

    public string WeeksBelowTargetCaption => _weeksBelowTargetCaption();

    public string DetailCaption => _detailCaption();

    public bool HasSelectedChartWeek => SelectedChartWeek is not null;

    public string DetailTitle => SelectedChartWeek is null
        ? UiText.Instance[TextKeys.SummaryDetailQuarter]
        : UiText.Instance.Get(TextKeys.SummaryDetailWeek, WeekText(SelectedChartWeek.Week)());

    public bool HasDetailTickets => DetailTickets.Count > 0;

    public bool HasLoadedData { get; private set; }

    public bool IsCurrentQuarter => SelectedQuarterStart == GetStartOfQuarter(DateTime.Today);

    public string LoadActionLabel => UiText.Instance[HasLoadedData ? TextKeys.SummaryRefresh : TextKeys.SummaryLoad];

    public WeeklySummaryViewModel(IAppSettingsService appSettingsService, ITimeEntryService timeEntryService)
    {
        _appSettingsService = appSettingsService;
        _timeEntryService = timeEntryService;

        PrepareView();
    }

    public event EventHandler<int>? OpenTimeEntryRequested;

    public void PrepareView()
    {
        if (!HasLoadedData) RebuildChart([]);
        OnPropertyChanged(nameof(IsCurrentQuarter));

        if (!HasLoadedData)
        {
            SetStatus(NotLoadedStatus());
        }
    }

    partial void OnSelectedQuarterStartChanged(DateTime value)
    {
        var normalized = GetStartOfQuarter(value);
        if (normalized != value)
        {
            SelectedQuarterStart = normalized;
            return;
        }

        OnPropertyChanged(nameof(IsCurrentQuarter));
        CancelReload();
        ClearLoadedData();
        SetStatus(NotLoadedStatus());
    }

    [RelayCommand]
    public async Task ReloadWeeklySummaryAsync()
    {
        CancelReload();
        var reloadCts = BeginReload();
        var cancellationToken = reloadCts.Token;

        var settings = _appSettingsService.Load();
        if (string.IsNullOrWhiteSpace(settings.ApiKey))
        {
            SetStatus(LocalizedMessage.FromKey(TextKeys.SummaryStatusApiKeyMissing, GetQuarterName(SelectedQuarterStart)));
            ClearLoadedData();
            CompleteReload(reloadCts);
            return;
        }

        try
        {
            IsBusy = true;
            SetStatus(LocalizedMessage.FromKey(TextKeys.SummaryStatusLoading));

            var requestedIdentity = CurrentIdentity();
            var requestedQuarter = SelectedQuarterStart;
            var (from, to, _) = GetSelectedQuarterRange(requestedQuarter);

            var result = await _timeEntryService.GetMyTimeEntriesAsync(
                settings.BaseUrl,
                settings.ApiKey,
                from,
                to,
                cancellationToken);

            if (cancellationToken.IsCancellationRequested || requestedQuarter != SelectedQuarterStart || requestedIdentity != CurrentIdentity())
            {
                return;
            }

            if (!result.Success)
            {
                SetStatus(LocalizedMessage.FromKey(TextKeys.SummaryStatusFailed, GetQuarterName(requestedQuarter), result.Localized));
                ClearLoadedData();
                return;
            }

            var ticketSubjectsById = settings.CachedTickets.ToDictionary(
                ticket => ticket.Id,
                ticket => ticket.Subject);

            var grouped = WeeklySummaryBuilder.Build(result.Entries, ticketSubjectsById);

            WeeklyHours.Clear();
            foreach (var item in grouped)
            {
                WeeklyHours.Add(item);
            }

            WeeklyTotalHours = grouped.Sum(x => x.Hours);
            MaxWeeklyHours = grouped.Count == 0 ? 1 : Math.Max(1, grouped.Max(x => x.Hours));
            HasLoadedData = true;
            RebuildChart(grouped);
            OnPropertyChanged(nameof(LoadActionLabel));
            SetStatus(grouped.Count == 0
                ? LocalizedMessage.FromKey(TextKeys.SummaryStatusNoEntries, GetQuarterName(requestedQuarter))
                : LocalizedMessage.None);
        }
        catch (OperationCanceledException)
        {
            // A newer reload superseded this request.
        }
        finally
        {
            CompleteReload(reloadCts);
        }
    }

    public void ResetForConnectionChange()
    {
        CancelReload();
        ClearLoadedData();
        PrepareView();
    }

    private string CurrentIdentity()
    {
        var settings = _appSettingsService.Load();
        return ConnectionIdentity.Get(settings.BaseUrl, settings.ApiKey);
    }

    [RelayCommand]
    private void PreviousQuarter() => SelectedQuarterStart = SelectedQuarterStart.AddMonths(-3);

    [RelayCommand]
    private void NextQuarter()
    {
        if (!IsCurrentQuarter)
        {
            SelectedQuarterStart = SelectedQuarterStart.AddMonths(3);
        }
    }

    [RelayCommand]
    private void SelectCurrentQuarter() => SelectedQuarterStart = GetStartOfQuarter(DateTime.Today);

    private LocalizedMessage NotLoadedStatus() =>
        LocalizedMessage.FromKey(TextKeys.SummaryStatusNotLoaded, new QuarterLabelArgument(SelectedQuarterStart));

    private void SetStatus(LocalizedMessage message)
    {
        _status = message;
        OnPropertyChanged(nameof(StatusMessage));
    }

    private static (DateTime From, DateTime To, string Label) GetSelectedQuarterRange(DateTime quarterStart)
    {
        var from = GetStartOfQuarter(quarterStart);
        var to = from.AddMonths(3).AddDays(-1);

        return (from, to, $"{GetQuarterName(from)} ({UiFormats.ShortDate(from)} – {UiFormats.Date(to)})");
    }

    /// <summary>Message argument whose text is formatted in the active language each time it is rendered.</summary>
    private sealed class QuarterLabelArgument(DateTime quarterStart)
    {
        public override string ToString() => GetSelectedQuarterRange(quarterStart).Label;
    }

    private static string GetQuarterName(DateTime quarterStart) =>
        UiText.Instance.Get(TextKeys.SummaryQuarterName, ((quarterStart.Month - 1) / 3) + 1, quarterStart.Year);

    private static Func<string> Empty { get; } = static () => string.Empty;

    private static Func<string> Dash { get; } = static () => "–";

    private static Func<string> WeekText(int week) =>
        () => UiText.Instance.Get(TextKeys.WeekLabel, week);

    private static Func<string> HoursText(double hours) =>
        () => UiFormats.Hours(hours);

    private static Func<string> CountText(int count) =>
        () => count.ToString(UiLanguages.Current.Culture);

    /// <summary>A catalog line rendered on read; <see cref="double"/> arguments become hours and nested texts are rendered lazily.</summary>
    private static Func<string> Message(string key, params object[] args) =>
        () => UiText.Instance.Get(key, args.Select(RenderArgument).ToArray());

    private static object RenderArgument(object argument) => argument switch
    {
        double hours => UiFormats.Hours(hours),
        Func<string> text => text(),
        _ => argument
    };

    private static DateTime GetStartOfQuarter(DateTime date) =>
        new(date.Year, (((date.Month - 1) / 3) * 3) + 1, 1);

    private void ClearLoadedData()
    {
        WeeklyHours.Clear();
        WeeklyTotalHours = 0;
        MaxWeeklyHours = 1;
        HasLoadedData = false;
        OnPropertyChanged(nameof(LoadActionLabel));
        RebuildChart([]);
    }

    /// <summary>Re-reads the weekly target from the settings and recomputes chart and key figures.</summary>
    public void RefreshTargets() => RebuildChart(WeeklyHours.ToList());

    [RelayCommand]
    private void SelectChartWeek(WeeklyChartBarViewModel? bar)
    {
        SelectedChartWeek = bar is null || bar == SelectedChartWeek || bar.IsFuture ? null : bar;
    }

    partial void OnSelectedChartWeekChanged(WeeklyChartBarViewModel? value)
    {
        foreach (var bar in ChartWeeks)
        {
            bar.IsSelected = bar == value;
        }

        RebuildDetailTickets();
    }

    internal static DateTime MondayOf(DateTime date)
    {
        var offset = ((int)date.DayOfWeek + 6) % 7;
        return date.Date.AddDays(-offset);
    }

    internal static int CountWorkDays(DateTime from, DateTime to)
    {
        var count = 0;
        for (var day = from.Date; day <= to.Date; day = day.AddDays(1))
        {
            if (day.DayOfWeek is not DayOfWeek.Saturday and not DayOfWeek.Sunday) count++;
        }

        return count;
    }

    private void RebuildChart(IReadOnlyList<WeeklyHoursRowViewModel> grouped)
    {
        var weeklyTarget = WorkTargets.NormalizeWeeklyTargetHours(_appSettingsService.Load().WeeklyTargetHours);
        var dailyTarget = WorkTargets.DailyTargetHours(weeklyTarget);
        var (from, to, _) = GetSelectedQuarterRange(SelectedQuarterStart);
        var today = DateTime.Today;
        var currentMonday = MondayOf(today);
        var byWeek = grouped.ToDictionary(row => (row.Year, row.Week));

        _weeklyTargetLabel = Message(TextKeys.SummaryWeeklyTarget, weeklyTarget);

        var weeks = new List<(int Year, int Week, DateTime Monday, double Hours, WeeklyHoursRowViewModel? Row)>();
        for (var monday = MondayOf(from); monday <= to; monday = monday.AddDays(7))
        {
            var year = System.Globalization.ISOWeek.GetYear(monday);
            var week = System.Globalization.ISOWeek.GetWeekOfYear(monday);
            byWeek.TryGetValue((year, week), out var row);
            weeks.Add((year, week, monday, row?.Hours ?? 0, row));
        }

        var scale = Math.Max(weeklyTarget, weeks.Count == 0 ? 0 : weeks.Max(w => w.Hours)) * 1.1;
        if (scale <= 0) scale = 1;
        TargetLineOffset = Math.Round(weeklyTarget / scale * ChartHeight, 1);

        var previousSelection = SelectedChartWeek;
        SelectedChartWeek = null;
        ChartWeeks.Clear();
        foreach (var w in weeks)
        {
            var isFuture = w.Monday > today;
            var isCurrent = w.Monday == currentMonday;
            var isComplete = !isFuture && !isCurrent && w.Monday >= from && w.Monday.AddDays(6) <= to;
            ChartWeeks.Add(new WeeklyChartBarViewModel(w.Year, w.Week, w.Monday, w.Hours, w.Row)
            {
                BarHeight = isFuture ? 4 : Math.Max(w.Hours > 0 ? 4 : 2, Math.Round(w.Hours / scale * ChartHeight, 1)),
                IsCurrentWeek = isCurrent,
                IsFuture = isFuture,
                IsBelowTarget = isComplete && w.Hours < weeklyTarget
            });
        }

        var completed = weeks.Where(w => w.Monday >= from && w.Monday.AddDays(6) <= to && w.Monday.AddDays(6) < today).ToList();
        var targetSoFar = CountWorkDays(from, today < to ? today : to) * dailyTarget;
        var total = grouped.Sum(row => row.Hours);

        if (!HasLoadedData)
        {
            _totalHoursDisplay = _averageWeekDisplay = _currentWeekDisplay = _weeksBelowTargetDisplay = Dash;
            _totalHoursCaption = Message(TextKeys.SummaryCaptionNotLoaded);
            _averageWeekCaption = _currentWeekCaption = _weeksBelowTargetCaption = Empty;
            _currentWeekTitle = Message(TextKeys.SummaryKpiThisWeek);
        }
        else
        {
            _totalHoursDisplay = HoursText(total);
            _totalHoursCaption = targetSoFar > 0
                ? Message(TextKeys.SummaryCaptionOfTarget, targetSoFar, (int)Math.Round(total / targetSoFar * 100))
                : Message(TextKeys.SummaryCaptionNotStarted);

            _averageWeekDisplay = completed.Count == 0 ? Dash : HoursText(Math.Round(completed.Average(w => w.Hours), 1));
            _averageWeekCaption = completed.Count switch
            {
                0 => Message(TextKeys.SummaryCaptionNoCompletedWeek),
                1 => Message(TextKeys.SummaryCaptionCompletedWeeksOne),
                _ => Message(TextKeys.SummaryCaptionCompletedWeeks, completed.Count)
            };

            var current = weeks.FirstOrDefault(w => w.Monday == currentMonday);
            if (current.Row is not null || (current.Monday == currentMonday && current.Monday != default))
            {
                _currentWeekTitle = Message(TextKeys.SummaryKpiThisWeekNumbered, WeekText(current.Week));
                _currentWeekDisplay = HoursText(current.Hours);
                var remaining = weeklyTarget - current.Hours;
                _currentWeekCaption = remaining > 0
                    ? Message(TextKeys.SummaryCaptionRemaining, remaining)
                    : Message(TextKeys.SummaryCaptionTargetReached, -remaining);
            }
            else
            {
                _currentWeekTitle = Message(TextKeys.SummaryKpiThisWeek);
                _currentWeekDisplay = Dash;
                _currentWeekCaption = Message(TextKeys.SummaryCaptionNotInQuarter);
            }

            var below = completed.Where(w => w.Hours < weeklyTarget).ToList();
            _weeksBelowTargetDisplay = CountText(below.Count);
            var shown = below.Take(3).Select(w => Message(TextKeys.SummaryCaptionWeekHours, WeekText(w.Week), w.Hours)).ToList();
            _weeksBelowTargetCaption = below.Count == 0
                ? Message(TextKeys.SummaryCaptionAllOnTarget)
                : () => string.Join(", ", shown.Select(text => text()));
        }

        if (previousSelection is not null)
        {
            SelectedChartWeek = ChartWeeks.FirstOrDefault(b => b.Year == previousSelection.Year && b.Week == previousSelection.Week && !b.IsFuture);
        }

        RebuildDetailTickets();
        NotifyFiguresChanged();
    }

    private void NotifyFiguresChanged()
    {
        OnPropertyChanged(nameof(WeeklyTargetLabel));
        OnPropertyChanged(nameof(TotalHoursDisplay));
        OnPropertyChanged(nameof(TotalHoursCaption));
        OnPropertyChanged(nameof(AverageWeekDisplay));
        OnPropertyChanged(nameof(AverageWeekCaption));
        OnPropertyChanged(nameof(CurrentWeekTitle));
        OnPropertyChanged(nameof(CurrentWeekDisplay));
        OnPropertyChanged(nameof(CurrentWeekCaption));
        OnPropertyChanged(nameof(WeeksBelowTargetDisplay));
        OnPropertyChanged(nameof(WeeksBelowTargetCaption));
    }

    private void RebuildDetailTickets()
    {
        IEnumerable<Models.TimeEntries.WeeklyTicketHoursDto> source = SelectedChartWeek is { } bar
            ? bar.Source?.Tickets ?? []
            : WeeklyHours.SelectMany(row => row.Tickets);

        var tickets = source
            .GroupBy(t => t.IssueId)
            .Select(g => (
                IssueId: g.Key,
                Subject: g.First().StoredSubject,
                Unknown: g.First().IsUnknownSubject,
                Hours: Math.Round(g.Sum(t => t.Hours), 2)))
            .OrderByDescending(t => t.Hours)
            .ThenBy(t => t.IssueId)
            .ToList();
        var total = tickets.Sum(t => t.Hours);

        DetailTickets.Clear();
        foreach (var t in tickets)
        {
            DetailTickets.Add(new TicketShareRowViewModel
            {
                IssueId = t.IssueId,
                Subject = t.Subject,
                IsUnknownSubject = t.Unknown,
                Hours = t.Hours,
                Share = total > 0 ? t.Hours / total : 0
            });
        }

        _detailCaption = total > 0 ? Message(TextKeys.SummaryDetailShare, total) : Empty;
        OnPropertyChanged(nameof(DetailCaption));
        OnPropertyChanged(nameof(HasDetailTickets));
    }

    [RelayCommand]
    private void OpenTimeEntryForTicket(int issueId)
    {
        if (issueId <= 0)
        {
            return;
        }

        OpenTimeEntryRequested?.Invoke(this, issueId);
    }

    private void CancelReload()
    {
        var reloadCts = _reloadCts;
        _reloadCts = null;
        if (reloadCts is not null)
        {
            IsBusy = false;
            reloadCts.Cancel();
            reloadCts.Dispose();
        }
    }

    private CancellationTokenSource BeginReload()
    {
        var reloadCts = new CancellationTokenSource();
        _reloadCts = reloadCts;
        return reloadCts;
    }

    private void CompleteReload(CancellationTokenSource reloadCts)
    {
        if (_reloadCts != reloadCts)
        {
            return;
        }

        IsBusy = false;
        _reloadCts = null;
    }

    public void Dispose()
    {
        CancelReload();
        GC.SuppressFinalize(this);
    }
}

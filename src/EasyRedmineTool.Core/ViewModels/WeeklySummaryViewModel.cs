namespace EasyRedmineTool.Core.ViewModels;

using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

using EasyRedmineTool.Core;
using EasyRedmineTool.Core.Configuration;
using EasyRedmineTool.Core.Services.Interfaces;

using System.Collections.ObjectModel;

public partial class WeeklySummaryViewModel : ViewModelBase, IDisposable
{
    private readonly IAppSettingsService _appSettingsService;
    private readonly ITimeEntryService _timeEntryService;
    private CancellationTokenSource? _reloadCts;

    [ObservableProperty]
    private string currentQuarterLabel = string.Empty;

    [ObservableProperty]
    private DateTime selectedQuarterStart = GetStartOfQuarter(DateTime.Today);

    [ObservableProperty]
    private string statusMessage = string.Empty;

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

    [ObservableProperty]
    private string quarterName = string.Empty;

    [ObservableProperty]
    private string quarterRangeLabel = string.Empty;

    [ObservableProperty]
    private string totalHoursDisplay = "–";

    [ObservableProperty]
    private string totalHoursCaption = string.Empty;

    [ObservableProperty]
    private string averageWeekDisplay = "–";

    [ObservableProperty]
    private string averageWeekCaption = string.Empty;

    [ObservableProperty]
    private string currentWeekTitle = "Diese Woche";

    [ObservableProperty]
    private string currentWeekDisplay = "–";

    [ObservableProperty]
    private string currentWeekCaption = string.Empty;

    [ObservableProperty]
    private string weeksBelowTargetDisplay = "–";

    [ObservableProperty]
    private string weeksBelowTargetCaption = string.Empty;

    [ObservableProperty]
    private string detailCaption = string.Empty;

    [ObservableProperty]
    private string weeklyTargetLabel = string.Empty;

    public bool HasSelectedChartWeek => SelectedChartWeek is not null;

    public string DetailTitle => SelectedChartWeek is null ? "Tickets im Quartal" : $"Tickets in KW {SelectedChartWeek.Week}";

    public bool HasDetailTickets => DetailTickets.Count > 0;

    public bool HasLoadedData { get; private set; }

    public bool IsCurrentQuarter => SelectedQuarterStart == GetStartOfQuarter(DateTime.Today);

    public string LoadActionLabel => HasLoadedData ? "Aktualisieren" : "Daten laden";

    public WeeklySummaryViewModel(IAppSettingsService appSettingsService, ITimeEntryService timeEntryService)
    {
        _appSettingsService = appSettingsService;
        _timeEntryService = timeEntryService;

        PrepareView();
    }

    public event EventHandler<int>? OpenTimeEntryRequested;

    public void PrepareView()
    {
        UpdateQuarterLabel();
        if (!HasLoadedData) RebuildChart([]);
        OnPropertyChanged(nameof(IsCurrentQuarter));

        if (!HasLoadedData)
        {
            StatusMessage = $"{CurrentQuarterLabel}: Klicke auf „Daten laden“, um die Auswertung abzurufen.";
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
        UpdateQuarterLabel();
        CancelReload();
        ClearLoadedData();
        StatusMessage = $"{CurrentQuarterLabel}: Klicke auf „Daten laden“, um die Auswertung abzurufen.";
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
            StatusMessage = $"{GetQuarterName(SelectedQuarterStart)}: API-Key fehlt. Bitte zuerst Einstellungen speichern.";
            ClearLoadedData();
            CompleteReload(reloadCts);
            return;
        }

        try
        {
            IsBusy = true;
            StatusMessage = "Auswertung wird geladen …";

            var requestedIdentity = CurrentIdentity();
            var requestedQuarter = SelectedQuarterStart;
            var (from, to, label) = GetSelectedQuarterRange(requestedQuarter);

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
                StatusMessage = $"{GetQuarterName(requestedQuarter)}: {result.Message}";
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
            StatusMessage = grouped.Count == 0
                ? $"Keine Zeiteinträge im {GetQuarterName(requestedQuarter)}."
                : string.Empty;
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

    private void UpdateQuarterLabel() => CurrentQuarterLabel = GetSelectedQuarterRange(SelectedQuarterStart).Label;

    private static (DateTime From, DateTime To, string Label) GetSelectedQuarterRange(DateTime quarterStart)
    {
        var from = GetStartOfQuarter(quarterStart);
        var to = from.AddMonths(3).AddDays(-1);

        return (from, to, $"{GetQuarterName(from)} ({RedmineDates.FormatSpentOn(from)} – {RedmineDates.FormatSpentOn(to)})");
    }

    private static string GetQuarterName(DateTime quarterStart) =>
        $"Q{((quarterStart.Month - 1) / 3) + 1} {quarterStart.Year}";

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
        var culture = System.Globalization.CultureInfo.GetCultureInfo("de-DE");
        var weeklyTarget = WorkTargets.NormalizeWeeklyTargetHours(_appSettingsService.Load().WeeklyTargetHours);
        var dailyTarget = WorkTargets.DailyTargetHours(weeklyTarget);
        var (from, to, _) = GetSelectedQuarterRange(SelectedQuarterStart);
        var today = DateTime.Today;
        var currentMonday = MondayOf(today);
        var byWeek = grouped.ToDictionary(row => (row.Year, row.Week));

        QuarterName = GetQuarterName(from);
        QuarterRangeLabel = $"{from:dd.MM.} – {to:dd.MM.yyyy}";
        WeeklyTargetLabel = $"Wochenziel {WorkTargets.FormatHours(weeklyTarget)}";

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
            TotalHoursDisplay = AverageWeekDisplay = CurrentWeekDisplay = WeeksBelowTargetDisplay = "–";
            TotalHoursCaption = "Noch nicht geladen";
            AverageWeekCaption = CurrentWeekCaption = WeeksBelowTargetCaption = string.Empty;
        }
        else
        {
            TotalHoursDisplay = WorkTargets.FormatHours(total);
            TotalHoursCaption = targetSoFar > 0
                ? $"von {WorkTargets.FormatHours(targetSoFar)} Soll bis heute ({Math.Round(total / targetSoFar * 100):0} %)"
                : "Quartal hat noch nicht begonnen";

            AverageWeekDisplay = completed.Count == 0 ? "–" : WorkTargets.FormatHours(Math.Round(completed.Average(w => w.Hours), 1));
            AverageWeekCaption = completed.Count switch
            {
                0 => "Noch keine abgeschlossene Woche",
                1 => "1 abgeschlossene Woche",
                _ => $"{completed.Count} abgeschlossene Wochen"
            };

            var current = weeks.FirstOrDefault(w => w.Monday == currentMonday);
            if (current.Row is not null || (current.Monday == currentMonday && current.Monday != default))
            {
                CurrentWeekTitle = $"Diese Woche (KW {current.Week})";
                CurrentWeekDisplay = WorkTargets.FormatHours(current.Hours);
                var remaining = weeklyTarget - current.Hours;
                CurrentWeekCaption = remaining > 0
                    ? $"noch {WorkTargets.FormatHours(remaining)} bis zum Ziel"
                    : $"Ziel erreicht (+{WorkTargets.FormatHours(-remaining)})";
            }
            else
            {
                CurrentWeekTitle = "Diese Woche";
                CurrentWeekDisplay = "–";
                CurrentWeekCaption = "Liegt nicht in diesem Quartal";
            }

            var below = completed.Where(w => w.Hours < weeklyTarget).ToList();
            WeeksBelowTargetDisplay = below.Count.ToString(culture);
            WeeksBelowTargetCaption = below.Count == 0
                ? "Alle abgeschlossenen Wochen im Ziel"
                : string.Join(", ", below.Take(3).Select(w => $"KW {w.Week} · {WorkTargets.FormatHours(w.Hours)}"));
        }

        if (previousSelection is not null)
        {
            SelectedChartWeek = ChartWeeks.FirstOrDefault(b => b.Year == previousSelection.Year && b.Week == previousSelection.Week && !b.IsFuture);
        }

        RebuildDetailTickets();
    }

    private void RebuildDetailTickets()
    {
        IEnumerable<Models.TimeEntries.WeeklyTicketHoursDto> source = SelectedChartWeek is { } bar
            ? bar.Source?.Tickets ?? []
            : WeeklyHours.SelectMany(row => row.Tickets);

        var tickets = source
            .GroupBy(t => t.IssueId)
            .Select(g => (IssueId: g.Key, Subject: g.First().Subject, Hours: Math.Round(g.Sum(t => t.Hours), 2)))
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
                Hours = t.Hours,
                Share = total > 0 ? t.Hours / total : 0
            });
        }

        DetailCaption = total > 0 ? $"Anteil an {WorkTargets.FormatHours(total)}" : string.Empty;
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

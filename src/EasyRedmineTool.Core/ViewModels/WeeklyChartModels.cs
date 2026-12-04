namespace EasyRedmineTool.Core.ViewModels;

using CommunityToolkit.Mvvm.ComponentModel;

using EasyRedmineTool.Core.Configuration;
using EasyRedmineTool.Core.Localization;

using System.ComponentModel;

/// <summary>One bar of the weekly hours chart in the summary view.</summary>
public partial class WeeklyChartBarViewModel : ObservableObject, ILocalizedRefresh
{
    public WeeklyChartBarViewModel(int year, int week, DateTime monday, double hours, WeeklyHoursRowViewModel? source)
    {
        Year = year;
        Week = week;
        Monday = monday;
        Hours = hours;
        Source = source;
        UiText.Track(this);
    }

    public int Year { get; }

    public int Week { get; }

    public DateTime Monday { get; }

    public double Hours { get; }

    public WeeklyHoursRowViewModel? Source { get; }

    public string Label => UiText.Instance.Get(TextKeys.WeekLabel, Week);

    public string HoursLabel => IsFuture ? string.Empty : WorkTargets.FormatHours(Hours);

    public string ToolTip => $"{Label} / {Year}: {WorkTargets.FormatHours(Hours)}";

    public bool HasTickets => Source?.HasTickets == true;

    public double BarHeight { get; init; }

    public bool IsCurrentWeek { get; init; }

    public bool IsFuture { get; init; }

    public bool IsBelowTarget { get; init; }

    public bool IsRegular => !IsCurrentWeek && !IsFuture && !IsBelowTarget;

    [ObservableProperty]
    private bool isSelected;

    public void RefreshLocalized() => OnPropertyChanged(string.Empty);
}

/// <summary>A ticket with its hours and its share of the shown total.</summary>
public sealed class TicketShareRowViewModel : INotifyPropertyChanged, ILocalizedRefresh
{
    public TicketShareRowViewModel() => UiText.Track(this);

    public event PropertyChangedEventHandler? PropertyChanged;

    private readonly string _subject = string.Empty;

    public required int IssueId { get; init; }

    public required string Subject
    {
        get => IsUnknownSubject ? UiText.Instance[TextKeys.SummaryUnknownTicket] : _subject;
        init => _subject = value;
    }

    public bool IsUnknownSubject { get; init; }

    public required double Hours { get; init; }

    public required double Share { get; init; }

    public string IdLabel => $"#{IssueId}";

    public string HoursDisplay => UiFormats.Hours(Hours);

    public void RefreshLocalized() =>
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(string.Empty));
}

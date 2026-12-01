namespace EasyRedmineTool.Core.ViewModels;

using CommunityToolkit.Mvvm.ComponentModel;

using EasyRedmineTool.Core.Configuration;

/// <summary>One bar of the weekly hours chart in the summary view.</summary>
public partial class WeeklyChartBarViewModel : ObservableObject
{
    public WeeklyChartBarViewModel(int year, int week, DateTime monday, double hours, WeeklyHoursRowViewModel? source)
    {
        Year = year;
        Week = week;
        Monday = monday;
        Hours = hours;
        Source = source;
    }

    public int Year { get; }

    public int Week { get; }

    public DateTime Monday { get; }

    public double Hours { get; }

    public WeeklyHoursRowViewModel? Source { get; }

    public string Label => $"KW {Week}";

    public string HoursLabel => IsFuture ? string.Empty : WorkTargets.FormatHours(Hours);

    public string ToolTip => $"KW {Week} / {Year}: {WorkTargets.FormatHours(Hours)}";

    public bool HasTickets => Source?.HasTickets == true;

    public double BarHeight { get; init; }

    public bool IsCurrentWeek { get; init; }

    public bool IsFuture { get; init; }

    public bool IsBelowTarget { get; init; }

    public bool IsRegular => !IsCurrentWeek && !IsFuture && !IsBelowTarget;

    [ObservableProperty]
    private bool isSelected;
}

/// <summary>A ticket with its hours and its share of the shown total.</summary>
public sealed class TicketShareRowViewModel
{
    public required int IssueId { get; init; }

    public required string Subject { get; init; }

    public required double Hours { get; init; }

    public required double Share { get; init; }

    public string IdLabel => $"#{IssueId}";

    public string HoursDisplay => WorkTargets.FormatHours(Hours);
}

namespace EasyRedmineTool.Core.ViewModels;

using CommunityToolkit.Mvvm.ComponentModel;

using EasyRedmineTool.Core.Localization;
using EasyRedmineTool.Core.Models.TimeEntries;

using System.Collections.ObjectModel;

public partial class WeeklyHoursRowViewModel : ViewModelBase
{
    public WeeklyHoursRowViewModel(int year, int week, double hours, IEnumerable<WeeklyTicketHoursDto> tickets)
    {
        Year = year;
        Week = week;
        Hours = hours;

        foreach (var ticket in tickets)
        {
            Tickets.Add(ticket);
        }
    }

    public int Year { get; }

    public int Week { get; }

    public double Hours { get; }

    public string Label => $"{UiText.Instance.Get(TextKeys.WeekLabel, Week)} / {Year}";

    public string HoursDisplay => UiFormats.Hours(Hours);

    public bool HasTickets => Tickets.Count > 0;

    public ObservableCollection<WeeklyTicketHoursDto> Tickets { get; } = [];

    [ObservableProperty]
    private bool isExpanded;
}

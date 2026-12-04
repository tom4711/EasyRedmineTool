namespace EasyRedmineTool.Core.ViewModels;

using EasyRedmineTool.Core;
using EasyRedmineTool.Core.Localization;
using EasyRedmineTool.Core.Models.TimeEntries;

public static class BookingWeek
{
    public static DateTime MondayOf(DateTime date)
    {
        var offset = ((int)date.DayOfWeek + 6) % 7;
        return date.Date.AddDays(-offset);
    }

    public static BookingWeekProjection Project(
        DateTime selected,
        IReadOnlyList<TimeEntryDto> entries,
        Func<int, string?> subjectFor)
    {
        var monday = MondayOf(selected);
        var byDay = new Dictionary<DateTime, List<TimeEntryDto>>();
        foreach (var entry in entries)
        {
            var spentOn = RedmineDates.TryParseSpentOn(entry.Spent_On);
            if (spentOn is not { } day)
            {
                continue;
            }

            var date = day.Date;
            if (date < monday || date > monday.AddDays(6))
            {
                continue;
            }

            if (!byDay.TryGetValue(date, out var list))
            {
                list = [];
                byDay[date] = list;
            }

            list.Add(entry);
        }

        var culture = UiLanguages.Current.Culture;
        var weekdays = new List<BookingWeekdayCell>(5);
        for (var index = 0; index < 5; index++)
        {
            var date = monday.AddDays(index);
            var hours = HoursOn(byDay, date);
            weekdays.Add(new BookingWeekdayCell(
                date,
                $"{date.ToString("ddd", culture)} {UiFormats.Hours(hours)}",
                date == selected.Date));
        }

        var weekend = new List<string>();
        for (var index = 5; index <= 6; index++)
        {
            var date = monday.AddDays(index);
            var hours = HoursOn(byDay, date);
            if (hours > 0)
            {
                weekend.Add($"{date.ToString("ddd", culture)} {UiFormats.Hours(hours)}");
            }
        }

        var lines = (byDay.TryGetValue(selected.Date, out var selectedEntries) ? selectedEntries : [])
            .OrderByDescending(entry => entry.Hours)
            .ThenBy(entry => entry.GetIssueId())
            .Select(entry => new BookingDayLine(TicketLabel(entry, subjectFor), UiFormats.Hours(entry.Hours)))
            .ToList();

        return new BookingWeekProjection
        {
            Weekdays = weekdays,
            WeekendHint = string.Join(" · ", weekend),
            DayTitle = UiFormats.DateWithWeekday(selected),
            DayTotal = UiFormats.Hours(HoursOn(byDay, selected.Date)),
            Lines = lines
        };
    }

    private static double HoursOn(Dictionary<DateTime, List<TimeEntryDto>> byDay, DateTime date) =>
        byDay.TryGetValue(date.Date, out var entries) ? entries.Sum(entry => entry.Hours) : 0;

    private static string TicketLabel(TimeEntryDto entry, Func<int, string?> subjectFor)
    {
        var issueId = entry.GetIssueId();
        var subject = subjectFor(issueId);
        if (string.IsNullOrWhiteSpace(subject))
        {
            subject = entry.Issue?.GetDisplaySubject();
        }

        return string.IsNullOrWhiteSpace(subject) ? $"#{issueId}" : $"#{issueId} · {subject}";
    }
}

public sealed class BookingWeekProjection
{
    public IReadOnlyList<BookingWeekdayCell> Weekdays { get; init; } = [];

    public string WeekendHint { get; init; } = string.Empty;

    public string DayTitle { get; init; } = string.Empty;

    public string DayTotal { get; init; } = string.Empty;

    public IReadOnlyList<BookingDayLine> Lines { get; init; } = [];
}

public sealed class BookingWeekdayCell
{
    public BookingWeekdayCell(DateTime date, string label, bool isSelected)
    {
        Date = date;
        Label = label;
        IsSelected = isSelected;
    }

    public DateTime Date { get; }

    public string Label { get; }

    public bool IsSelected { get; }
}

public sealed class BookingDayLine
{
    public BookingDayLine(string ticketLabel, string hoursDisplay)
    {
        TicketLabel = ticketLabel;
        HoursDisplay = hoursDisplay;
    }

    public string TicketLabel { get; }

    public string HoursDisplay { get; }
}

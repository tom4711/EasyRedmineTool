namespace EasyRedmineTool.Core.Models.TimeEntries;

using EasyRedmineTool.Core.Localization;

using System.ComponentModel;

public class WeeklyTicketHoursDto : INotifyPropertyChanged, ILocalizedRefresh
{
    public WeeklyTicketHoursDto() => UiText.Track(this);

    public event PropertyChangedEventHandler? PropertyChanged;

    public int IssueId { get; init; }

    public string Subject { get; init; } = string.Empty;

    public double Hours { get; init; }

    public string Label => $"#{IssueId}  {Subject}";

    public string HoursDisplay => UiFormats.Hours(Hours);

    public void RefreshLocalized() =>
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(string.Empty));
}

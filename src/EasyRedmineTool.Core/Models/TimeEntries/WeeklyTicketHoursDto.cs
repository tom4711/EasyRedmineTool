namespace EasyRedmineTool.Core.Models.TimeEntries;

using EasyRedmineTool.Core.Localization;

using System.ComponentModel;

public class WeeklyTicketHoursDto : INotifyPropertyChanged, ILocalizedRefresh
{
    public WeeklyTicketHoursDto() => UiText.Track(this);

    public event PropertyChangedEventHandler? PropertyChanged;

    private readonly string _subject = string.Empty;

    public int IssueId { get; init; }

    public string Subject
    {
        get => IsUnknownSubject ? UiText.Instance[TextKeys.SummaryUnknownTicket] : _subject;
        init => _subject = value;
    }

    public bool IsUnknownSubject { get; init; }

    internal string StoredSubject => _subject;

    public double Hours { get; init; }

    public string Label => $"#{IssueId}  {Subject}";

    public string HoursDisplay => UiFormats.Hours(Hours);

    public void RefreshLocalized() =>
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(string.Empty));
}

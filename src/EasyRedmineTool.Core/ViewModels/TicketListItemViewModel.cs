namespace EasyRedmineTool.Core.ViewModels;

using CommunityToolkit.Mvvm.ComponentModel;

using EasyRedmineTool.Core;
using EasyRedmineTool.Core.Localization;
using EasyRedmineTool.Core.Models.Tickets;

public partial class TicketListItemViewModel : ObservableObject, ILocalizedRefresh
{
    public IssueDto Ticket { get; }

    [ObservableProperty]
    private bool isFavorite;

    public TicketListItemViewModel(IssueDto ticket, bool isFavorite)
    {
        Ticket = ticket;
        IsFavorite = isFavorite;
        UiText.Track(this);
    }

    public void RefreshLocalized() => OnPropertyChanged(string.Empty);

    public string DetailsLine
    {
        get
        {
            var parts = new List<string>();

            if (!string.IsNullOrWhiteSpace(Ticket.Project?.Name))
            {
                parts.Add(Ticket.Project.Name);
            }

            if (!string.IsNullOrWhiteSpace(Ticket.Status?.Name))
            {
                parts.Add(Ticket.Status.Name);
            }

            if (!string.IsNullOrWhiteSpace(Ticket.Priority?.Name))
            {
                parts.Add(Ticket.Priority.Name);
            }

            if (!string.IsNullOrWhiteSpace(Ticket.Tracker?.Name))
            {
                parts.Add(Ticket.Tracker.Name);
            }

            return string.Join(" · ", parts);
        }
    }

    public string IdLabel => $"#{Ticket.Id}";

    public string StatusLabel => Ticket.Status?.Name ?? string.Empty;

    public bool HasStatus => !string.IsNullOrWhiteSpace(StatusLabel);

    public bool IsClosed => Ticket.Status?.Is_Closed == true;

    /// <summary>Project, tracker and priority for the compact second line of a ticket row.</summary>
    public string SecondaryLine
    {
        get
        {
            var parts = new List<string>();
            if (!string.IsNullOrWhiteSpace(Ticket.Project?.Name)) parts.Add(Ticket.Project.Name);
            if (!string.IsNullOrWhiteSpace(Ticket.Tracker?.Name)) parts.Add(Ticket.Tracker.Name);
            if (!string.IsNullOrWhiteSpace(Ticket.Priority?.Name)) parts.Add(Ticket.Priority.Name);
            if (TryGetDueDate(out var due)) parts.Add(UiText.Instance.Get(TextKeys.TicketsRowDue, UiFormats.Date(due)));
            return string.Join(" · ", parts);
        }
    }

    public string LastBookedShort =>
        Ticket.LastTimeEntryOn is { } last
            ? last.Date == DateTime.Today ? UiText.Instance[TextKeys.TicketsRowLastBookedToday]
            : last.Date == DateTime.Today.AddDays(-1) ? UiText.Instance[TextKeys.TicketsRowLastBookedYesterday]
            : UiFormats.Date(last)
            : "–";

    public string FavoriteToggleLabel => UiText.Instance[IsFavorite ? TextKeys.TicketsRowFavoriteRemove : TextKeys.TicketsRowFavoriteAdd];

    partial void OnIsFavoriteChanged(bool value) => OnPropertyChanged(nameof(FavoriteToggleLabel));

    public bool HasDueDate => TryGetDueDate(out _);

    public string DueDateLabel
    {
        get
        {
            if (!TryGetDueDate(out var dueDate))
            {
                return string.Empty;
            }

            return UiText.Instance.Get(TextKeys.TicketsRowDueLabel, UiFormats.Date(dueDate));
        }
    }

    public string LastTimeEntryLabel =>
        Ticket.LastTimeEntryOn.HasValue
            ? UiText.Instance.Get(TextKeys.TicketsRowLastBookedLabel, UiFormats.Date(Ticket.LastTimeEntryOn.Value))
            : UiText.Instance[TextKeys.TicketsRowNotBooked];

    private bool TryGetDueDate(out DateTime dueDate)
    {
        dueDate = default;

        if (string.IsNullOrWhiteSpace(Ticket.Due_Date))
        {
            return false;
        }

        return RedmineDates.TryParseSpentOn(Ticket.Due_Date, out dueDate);
    }
}

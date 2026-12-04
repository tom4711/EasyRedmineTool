namespace EasyRedmineTool.Core.Models.Tickets;

using EasyRedmineTool.Core.Localization;

public sealed class TicketStatusFilterSelection
{
    private readonly string? _label;
    private readonly string? _labelKey;

    private TicketStatusFilterSelection(TicketStatusFilterKind kind, int? statusId, string? label, string? labelKey = null)
    {
        Kind = kind;
        StatusId = statusId;
        _label = label;
        _labelKey = labelKey;
    }

    public TicketStatusFilterKind Kind { get; }

    public int? StatusId { get; }

    /// <summary>Server status name for a specific status; the three built-in choices follow the UI language.</summary>
    public string Label => _labelKey is { } key ? UiText.Instance[key] : _label ?? string.Empty;

    public static TicketStatusFilterSelection All { get; } =
        new(TicketStatusFilterKind.All, null, null, TextKeys.TicketsStatusOptionAll);

    public static TicketStatusFilterSelection Open { get; } =
        new(TicketStatusFilterKind.Open, null, null, TextKeys.TicketsStatusOptionOpen);

    public static TicketStatusFilterSelection Closed { get; } =
        new(TicketStatusFilterKind.Closed, null, null, TextKeys.TicketsStatusOptionClosed);

    public static TicketStatusFilterSelection FromStatus(StatusDto status) =>
        new(TicketStatusFilterKind.Specific, status.Id, status.Name);

    public static TicketStatusFilterSelection? TryCreate(TicketStatusFilterKind kind, int? statusId, string? statusName)
    {
        return kind switch
        {
            TicketStatusFilterKind.All => All,
            TicketStatusFilterKind.Open => Open,
            TicketStatusFilterKind.Closed => Closed,
            TicketStatusFilterKind.Specific when statusId.HasValue && !string.IsNullOrWhiteSpace(statusName) =>
                new(TicketStatusFilterKind.Specific, statusId.Value, statusName),
            TicketStatusFilterKind.Specific when statusId.HasValue =>
                new(TicketStatusFilterKind.Specific, statusId.Value, UiText.Instance.Get(TextKeys.TicketsStatusNumber, statusId.Value)),
            _ => null
        };
    }
}

namespace EasyRedmineTool.Core.Configuration;

using EasyRedmineTool.Core.Models.Tickets;

using TicketAssigneeFilter = EasyRedmineTool.Core.Models.Tickets.TicketAssigneeFilter;
using TicketStatusFilterKind = EasyRedmineTool.Core.Models.Tickets.TicketStatusFilterKind;

public class AppSettings
{
    public string BaseUrl { get; set; } = string.Empty;
    public string ApiKey { get; set; } = string.Empty;

    /// <summary>Connection replaced by the built-in demo. Empty unless a demo session is parked over a real server.</summary>
    public string SuspendedBaseUrl { get; set; } = string.Empty;
    public string SuspendedApiKey { get; set; } = string.Empty;
    public List<int> SuspendedFavoriteTicketIds { get; set; } = [];
    public List<int> SuspendedLastLoadedTicketIds { get; set; } = [];
    public List<TimeEntryCustomFieldDefault> SuspendedTimeEntryCustomFieldDefaults { get; set; } = [];
    public bool IsDarkMode { get; set; }
    public string UiLanguage { get; set; } = string.Empty;
    public List<IssueDto> CachedTickets { get; set; } = [];
    public List<int> FavoriteTicketIds { get; set; } = [];
    public List<int> LastLoadedTicketIds { get; set; } = [];
    public TicketAssigneeFilter TicketLoadAssigneeFilter { get; set; } = TicketAssigneeFilter.Me;
    public TicketStatusFilterKind TicketLoadStatusFilterKind { get; set; } = TicketStatusFilterKind.Open;
    public int? TicketLoadStatusId { get; set; }
    public string? TicketLoadStatusName { get; set; }
    public bool TicketLoadIncludeTimeEntryTickets { get; set; }

    public int TicketLoadTimeEntryLookbackMonths { get; set; } = TicketLoadFilterDefaults.DefaultTimeEntryLookbackMonths;

    public List<TimeEntryCustomFieldDefault> TimeEntryCustomFieldDefaults { get; set; } = [];

    public double WeeklyTargetHours { get; set; } = WorkTargets.DefaultWeeklyTargetHours;

    public string? DefaultActivityName { get; set; }
}

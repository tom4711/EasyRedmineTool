namespace EasyRedmineTool.Core;

using EasyRedmineTool.Core.Models.TimeEntries;

/// <summary>Picks the activity to preselect when a booking form is opened.</summary>
public static class DefaultActivitySelector
{
    public static TimeEntryActivityDto? Pick(IEnumerable<TimeEntryActivityDto> activities, string? preferredName)
    {
        var list = activities as IReadOnlyList<TimeEntryActivityDto> ?? activities.ToList();
        if (!string.IsNullOrWhiteSpace(preferredName))
        {
            var preferred = list.FirstOrDefault(a => string.Equals(a.Name, preferredName.Trim(), StringComparison.OrdinalIgnoreCase));
            if (preferred is not null)
            {
                return preferred;
            }
        }

        return list.FirstOrDefault();
    }
}

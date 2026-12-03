namespace EasyRedmineTool.Core;

using EasyRedmineTool.Core.Configuration;
using EasyRedmineTool.Core.Localization;
using EasyRedmineTool.Core.Models.TimeEntries;
using EasyRedmineTool.Core.Services.Interfaces;
using EasyRedmineTool.Core.ViewModels;

public static class TimeEntryCustomFieldSupport
{
    public static IReadOnlyList<TimeEntryCustomFieldRowViewModel> CreateRows(
        IReadOnlyList<TimeEntryCustomFieldValueDto> recentValues,
        AppSettings settings,
        IReadOnlyList<TimeEntryCustomFieldValueDto>? existingValues = null)
    {
        var fields = new Dictionary<int, (string Name, string Value)>();

        foreach (var field in settings.TimeEntryCustomFieldDefaults)
        {
            fields[field.Id] = (field.Name, field.Value);
        }

        foreach (var recentValue in recentValues)
        {
            UpsertField(fields, recentValue);
        }

        if (existingValues is not null)
        {
            foreach (var existingValue in existingValues)
            {
                UpsertField(fields, existingValue);
            }
        }

        if (fields.Count == 0)
        {
            return [];
        }

        return fields
            .OrderBy(field => field.Value.Name)
            .Select(field => new TimeEntryCustomFieldRowViewModel(
                field.Key,
                field.Value.Name,
                // The time entry API does not tell us whether a field is required for this
                // ticket, so fields are optional here and Redmine validates on submit.
                isRequired: false,
                hasPossibleValues: false,
                possibleValues: [],
                value: field.Value.Value))
            .ToList();
    }

    public static LocalizedMessage? Validate(IEnumerable<TimeEntryCustomFieldRowViewModel> rows)
    {
        foreach (var row in rows)
        {
            if (row.IsRequired && string.IsNullOrWhiteSpace(row.Value))
            {
                return LocalizedMessage.FromKey(TextKeys.CustomFieldRequired, row.Name);
            }
        }

        return null;
    }

    /// <summary>True when a server error message names one of the custom fields.</summary>
    public static bool MentionsField(string? message, IEnumerable<TimeEntryCustomFieldRowViewModel> rows) =>
        !string.IsNullOrWhiteSpace(message)
        && rows.Any(row => !string.IsNullOrWhiteSpace(row.Name) && message.Contains(row.Name, StringComparison.OrdinalIgnoreCase));

    public static IReadOnlyList<TimeEntryCustomFieldValue> BuildValues(IEnumerable<TimeEntryCustomFieldRowViewModel> rows) =>
        rows
            .Where(row => !string.IsNullOrWhiteSpace(row.Value))
            .Select(row => new TimeEntryCustomFieldValue
            {
                Id = row.Id,
                Value = row.Value.Trim()
            })
            .ToList();

    public static void SaveDefaults(IAppSettingsService settingsService, IEnumerable<TimeEntryCustomFieldRowViewModel> rows)
    {
        var defaults = rows
            .Where(row => !string.IsNullOrWhiteSpace(row.Value))
            .Select(row => new TimeEntryCustomFieldDefault
            {
                Id = row.Id,
                Name = row.Name,
                Value = row.Value.Trim()
            })
            .ToList();

        if (defaults.Count == 0)
        {
            return;
        }

        settingsService.Update(settings => settings.TimeEntryCustomFieldDefaults = defaults);
    }

    private static void UpsertField(
        Dictionary<int, (string Name, string Value)> fields,
        TimeEntryCustomFieldValueDto value)
    {
        if (!fields.TryGetValue(value.Id, out var current))
        {
            fields[value.Id] = (value.Name, value.Value ?? string.Empty);
            return;
        }

        var name = string.IsNullOrWhiteSpace(value.Name) ? current.Name : value.Name;
        if (!string.IsNullOrWhiteSpace(value.Value))
        {
            fields[value.Id] = (name, value.Value);
            return;
        }

        fields[value.Id] = (name, current.Value);
    }
}

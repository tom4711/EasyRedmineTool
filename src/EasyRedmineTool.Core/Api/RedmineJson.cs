namespace EasyRedmineTool.Core.Api;

using EasyRedmineTool.Core.Models.Tickets;
using EasyRedmineTool.Core.Models.TimeEntries;
using EasyRedmineTool.Core.Models.Users;

using System.Text.Json.Serialization;

internal static class RedmineJson
{
    /// <summary>Source-generated metadata keeps (de)serialization working under trimming and AOT (iOS).</summary>
    public static RedmineJsonContext Context => RedmineJsonContext.Default;

}

[JsonSourceGenerationOptions(PropertyNameCaseInsensitive = true)]
[JsonSerializable(typeof(UserResponse))]
[JsonSerializable(typeof(IssueStatusListResponse))]
[JsonSerializable(typeof(IssueListResponse))]
[JsonSerializable(typeof(IssueResponse))]
[JsonSerializable(typeof(TimeEntriesListResponse))]
[JsonSerializable(typeof(TimeEntryPayload))]
internal sealed partial class RedmineJsonContext : JsonSerializerContext;

/// <summary>Request body for creating or updating a time entry (<c>{"time_entry": {...}}</c>).</summary>
internal sealed class TimeEntryPayload
{
    [JsonPropertyName("time_entry")]
    public required TimeEntryPayloadBody TimeEntry { get; init; }
}

internal sealed class TimeEntryPayloadBody
{
    [JsonPropertyName("issue_id")]
    public int IssueId { get; init; }

    [JsonPropertyName("hours")]
    public double Hours { get; init; }

    [JsonPropertyName("spent_on")]
    public required string SpentOn { get; init; }

    [JsonPropertyName("activity_id")]
    public int ActivityId { get; init; }

    [JsonPropertyName("comments")]
    public required string Comments { get; init; }

    /// <summary>Omitted entirely when no custom fields are sent.</summary>
    [JsonPropertyName("custom_fields")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public TimeEntryPayloadCustomField[]? CustomFields { get; init; }
}

internal sealed class TimeEntryPayloadCustomField
{
    [JsonPropertyName("id")]
    public int Id { get; init; }

    [JsonPropertyName("value")]
    public string? Value { get; init; }
}

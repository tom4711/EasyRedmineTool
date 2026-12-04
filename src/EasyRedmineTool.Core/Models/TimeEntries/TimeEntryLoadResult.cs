namespace EasyRedmineTool.Core.Models.TimeEntries;

using EasyRedmineTool.Core.Localization;

public class TimeEntryLoadResult
{
    private readonly string _message = string.Empty;
    private readonly LocalizedMessage _localized;

    public bool Success { get; init; }
    public IReadOnlyList<TimeEntryDto> Entries { get; init; } = [];

    /// <summary>The result text in the active language. Initializing it stores a literal (untranslated) text.</summary>
    public string Message
    {
        get => _localized.IsEmpty ? _message : _localized.Render();
        init => _message = value;
    }

    /// <summary>The result as a catalog key plus arguments (or a literal) that renders in the language active at read time.</summary>
    public LocalizedMessage Localized
    {
        get => _localized.IsEmpty ? LocalizedMessage.Literal(_message) : _localized;
        init => _localized = value;
    }
}

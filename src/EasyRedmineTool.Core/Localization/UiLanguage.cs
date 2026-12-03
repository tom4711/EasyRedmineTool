namespace EasyRedmineTool.Core.Localization;

using System.Globalization;

public sealed class UiLanguage
{
    public required string Id { get; init; }
    public required string Endonym { get; init; }
    public required CultureInfo Culture { get; init; }
    public required string DatePattern { get; init; }
    public required string DatePickerDayFormat { get; init; }
    public required string DatePickerMonthFormat { get; init; }
    public required string DatePickerYearFormat { get; init; }
    public required string ShortDatePattern { get; init; }
    public required string DateWithWeekdayPattern { get; init; }
    public required string ShortWeekdayPattern { get; init; }
}

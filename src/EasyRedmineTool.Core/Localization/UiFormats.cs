namespace EasyRedmineTool.Core.Localization;

public static class UiFormats
{
    public static string Date(DateTime date) => Format(date, UiLanguages.Current.DatePattern);
    public static string ShortDate(DateTime date) => Format(date, UiLanguages.Current.ShortDatePattern);
    public static string DateWithWeekday(DateTime date) => Format(date, UiLanguages.Current.DateWithWeekdayPattern);
    public static string ShortWeekday(DateTime date) => Format(date, UiLanguages.Current.ShortWeekdayPattern);
    public static string Hours(double hours) =>
        hours.ToString("0.##", UiLanguages.Current.Culture) + " h";

    /// <summary>Hours as typed into a numeric field or shown as an example (no unit), e.g. 1,5 in German and 1.5 in English.</summary>
    public static string HoursInput(double hours) =>
        hours.ToString("0.##", UiLanguages.Current.Culture);

    private static string Format(DateTime date, string pattern) =>
        date.ToString(pattern, UiLanguages.Current.Culture);
}

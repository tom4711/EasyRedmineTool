namespace EasyRedmineTool.Core.Localization;

using System.Globalization;

using EasyRedmineTool.Core.Services.Interfaces;

public static class UiLanguages
{
    public static UiLanguage German { get; } = new()
    {
        Id = "de",
        Endonym = "Deutsch",
        Culture = CultureInfo.GetCultureInfo("de-DE"),
        DatePattern = "dd.MM.yyyy",
        DatePickerDayFormat = "dd",
        DatePickerMonthFormat = "MM",
        DatePickerYearFormat = "yyyy",
        ShortDatePattern = "dd.MM.",
        DateWithWeekdayPattern = "dddd, dd.MM.yyyy",
        ShortWeekdayPattern = "ddd, dd.MM."
    };

    public static UiLanguage English { get; } = new()
    {
        Id = "en",
        Endonym = "English",
        Culture = CultureInfo.GetCultureInfo("en-GB"),
        DatePattern = "d MMM yyyy",
        DatePickerDayFormat = "%d", // a lone "d" is the standard short-date specifier, not the day number
        DatePickerMonthFormat = "MMM",
        DatePickerYearFormat = "yyyy",
        ShortDatePattern = "d MMM",
        DateWithWeekdayPattern = "dddd, d MMM yyyy",
        ShortWeekdayPattern = "ddd, d MMM"
    };

    public static IReadOnlyList<UiLanguage> All { get; } = [German, English];

    public static UiLanguage Current { get; private set; } = German;

    public static string Resolve(CultureInfo systemCulture, string? savedId)
    {
        if (savedId == German.Id || savedId == English.Id)
        {
            return savedId;
        }

        if (string.IsNullOrEmpty(savedId))
        {
            return systemCulture.TwoLetterISOLanguageName.Equals("en", StringComparison.OrdinalIgnoreCase)
                ? English.Id
                : German.Id;
        }

        return German.Id;
    }

    public static void Use(string? languageId)
    {
        Current = ForId(languageId);
        CultureInfo.CurrentCulture = Current.Culture;
        CultureInfo.CurrentUICulture = Current.Culture;
        UiText.Instance.Notify();
    }

    public static void Apply(string? languageId, bool persist, IAppSettingsService? settings)
    {
        Use(languageId);
        if (!persist)
        {
            return;
        }

        ArgumentNullException.ThrowIfNull(settings);
        var id = Current.Id;
        settings.Update(value => value.UiLanguage = id);
    }

    internal static UiLanguage ForId(string? languageId) =>
        languageId == English.Id ? English : German;
}

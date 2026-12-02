namespace EasyRedmineTool.Tests;

using System.Globalization;
using EasyRedmineTool.Core.Configuration;
using EasyRedmineTool.Core.Localization;

public sealed class UiFormatsTests
{
    public UiFormatsTests()
    {
        _culture = CultureInfo.CurrentCulture;
        _ui = CultureInfo.CurrentUICulture;
    }

    private readonly CultureInfo _culture;
    private readonly CultureInfo _ui;

    [Fact]
    public void Formats_follow_the_active_language()
    {
        var day = new DateTime(2026, 12, 2);
        try
        {
            UiLanguages.Use("de");
            Assert.Equal("02.12.2026", UiFormats.Date(day));
            Assert.Equal("02.12.", UiFormats.ShortDate(day));
            Assert.Equal("Mittwoch, 02.12.2026", UiFormats.DateWithWeekday(day));
            Assert.Equal("Mi, 02.12.", UiFormats.ShortWeekday(day));
            Assert.Equal("7,5 h", UiFormats.Hours(7.5));
            Assert.Equal("6,5 h", WorkTargets.FormatHours(6.5));

            UiLanguages.Use("en");
            Assert.Equal("2 Dec 2026", UiFormats.Date(day));
            Assert.Equal("2 Dec", UiFormats.ShortDate(day));
            Assert.Equal("Wednesday, 2 Dec 2026", UiFormats.DateWithWeekday(day));
            Assert.Equal("Wed, 2 Dec", UiFormats.ShortWeekday(day));
            Assert.Equal("7.5 h", UiFormats.Hours(7.5));
            Assert.Equal("en-GB", CultureInfo.CurrentCulture.Name);
            Assert.Equal("en-GB", CultureInfo.CurrentUICulture.Name);
        }
        finally
        {
            UiLanguages.Use("de");
            CultureInfo.CurrentCulture = _culture;
            CultureInfo.CurrentUICulture = _ui;
        }
    }
}

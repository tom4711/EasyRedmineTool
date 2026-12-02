namespace EasyRedmineTool.Tests;

using System.Globalization;
using EasyRedmineTool.Core.Localization;

public sealed class UiLanguageTests
{
    [Theory]
    [InlineData("en-US", "", "en")]
    [InlineData("en-GB", null, "en")]
    [InlineData("de-AT", "", "de")]
    [InlineData("de-CH", "", "de")]
    [InlineData("fr-FR", "", "de")]
    [InlineData("fr-FR", "en", "en")]
    [InlineData("en-US", "de", "de")]
    [InlineData("de-DE", "fr", "de")]
    public void Resolve_prefers_a_known_saved_id(string system, string? saved, string expected)
    {
        Assert.Equal(expected, UiLanguages.Resolve(CultureInfo.GetCultureInfo(system), saved));
    }

    [Fact]
    public void Resolve_falls_back_to_german_for_invariant_culture_when_unsaved()
    {
        Assert.Equal("de", UiLanguages.Resolve(CultureInfo.InvariantCulture, null));
    }

    [Fact]
    public void Registry_uses_the_agreed_cultures_and_endonyms()
    {
        Assert.Equal("de", UiLanguages.German.Id);
        Assert.Equal("Deutsch", UiLanguages.German.Endonym);
        Assert.Equal("de-DE", UiLanguages.German.Culture.Name);
        Assert.Equal("dd.MM.yyyy", UiLanguages.German.DatePattern);
        Assert.Equal("dd.MM.", UiLanguages.German.ShortDatePattern);
        Assert.Equal("dddd, dd.MM.yyyy", UiLanguages.German.DateWithWeekdayPattern);
        Assert.Equal("ddd, dd.MM.", UiLanguages.German.ShortWeekdayPattern);

        Assert.Equal("en", UiLanguages.English.Id);
        Assert.Equal("English", UiLanguages.English.Endonym);
        Assert.Equal("en-GB", UiLanguages.English.Culture.Name);
        Assert.Equal("d MMM yyyy", UiLanguages.English.DatePattern);
        Assert.Equal("d MMM", UiLanguages.English.ShortDatePattern);
        Assert.Equal("dddd, d MMM yyyy", UiLanguages.English.DateWithWeekdayPattern);
        Assert.Equal("ddd, d MMM", UiLanguages.English.ShortWeekdayPattern);

        Assert.Equal(UiLanguages.German, UiLanguages.Current);
    }

    [Fact]
    public void Registry_exposes_same_instances_in_all_and_for_id()
    {
        Assert.Equal(2, UiLanguages.All.Count);
        Assert.Same(UiLanguages.German, UiLanguages.All[0]);
        Assert.Same(UiLanguages.English, UiLanguages.All[1]);

        Assert.Same(UiLanguages.English, UiLanguages.ForId("en"));
        Assert.Same(UiLanguages.German, UiLanguages.ForId("de"));
        Assert.Same(UiLanguages.German, UiLanguages.ForId(null));
        Assert.Same(UiLanguages.German, UiLanguages.ForId("fr"));
    }
}

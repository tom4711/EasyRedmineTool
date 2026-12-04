namespace EasyRedmineTool.Tests;

using System.Globalization;
using EasyRedmineTool.Core;
using EasyRedmineTool.Core.Localization;
using EasyRedmineTool.Core.Configuration;
using EasyRedmineTool.Core.Models.TimeEntries;

public class TimeEntryCustomFieldSupportTests
{
    [Fact]
    public void Fields_from_recent_entries_are_optional_and_do_not_block_booking()
    {
        var rows = TimeEntryCustomFieldSupport.CreateRows(
            [
                new TimeEntryCustomFieldValueDto
                {
                    Id = 5,
                    Name = "Produktdaten Hierarchie",
                    Value = string.Empty
                }
            ],
            new AppSettings());

        Assert.False(Assert.Single(rows).IsRequired);
        Assert.Null(TimeEntryCustomFieldSupport.Validate(rows));
        Assert.Empty(TimeEntryCustomFieldSupport.BuildValues(rows));
    }

    [Fact]
    public void Validate_still_reports_explicitly_required_field()
    {
        var rows = new[]
        {
            new EasyRedmineTool.Core.ViewModels.TimeEntryCustomFieldRowViewModel(5, "Produktdaten Hierarchie", isRequired: true, hasPossibleValues: false, possibleValues: [], value: string.Empty)
        };

        var culture = CultureInfo.CurrentCulture;
        var uiCulture = CultureInfo.CurrentUICulture;
        try
        {
            UiLanguages.Use("de");
            var message = TimeEntryCustomFieldSupport.Validate(rows);
            Assert.NotNull(message);
            Assert.Contains("Produktdaten Hierarchie", message.Value.Render(), StringComparison.Ordinal);
            Assert.Equal("Bitte „Produktdaten Hierarchie“ ausfüllen.", message.Value.Render());

            UiLanguages.Use("en");
            Assert.Equal("Please fill in “Produktdaten Hierarchie”.", message.Value.Render());
        }
        finally
        {
            UiLanguages.Use("de");
            CultureInfo.CurrentCulture = culture;
            CultureInfo.CurrentUICulture = uiCulture;
        }
    }

    [Fact]
    public void MentionsField_detects_field_name_in_server_error()
    {
        var rows = TimeEntryCustomFieldSupport.CreateRows(
            [new TimeEntryCustomFieldValueDto { Id = 5, Name = "Produktdaten Hierarchie", Value = string.Empty }],
            new AppSettings());

        Assert.True(TimeEntryCustomFieldSupport.MentionsField("Zeiteintrag fehlgeschlagen: 422 Produktdaten hierarchie muss ausgefüllt werden", rows));
        Assert.False(TimeEntryCustomFieldSupport.MentionsField("Zeiteintrag fehlgeschlagen: 403 Forbidden", rows));
        Assert.False(TimeEntryCustomFieldSupport.MentionsField(null, rows));
    }

    [Fact]
    public void CreateRows_prefers_existing_entry_values_over_defaults()
    {
        var rows = TimeEntryCustomFieldSupport.CreateRows(
            [],
            new AppSettings
            {
                TimeEntryCustomFieldDefaults =
                [
                    new TimeEntryCustomFieldDefault { Id = 5, Name = "Produktdaten Hierarchie", Value = "A" }
                ]
            },
            existingValues:
            [
                new TimeEntryCustomFieldValueDto { Id = 5, Name = "Produktdaten Hierarchie", Value = "B" }
            ]);

        Assert.Single(rows);
        Assert.Equal("B", rows[0].Value);
    }

    [Fact]
    public void CreateRows_uses_recent_values_without_defaults()
    {
        var rows = TimeEntryCustomFieldSupport.CreateRows(
            [
                new TimeEntryCustomFieldValueDto
                {
                    Id = 5,
                    Name = "Produktdaten Hierarchie",
                    Value = "Projekt A"
                }
            ],
            new AppSettings());

        Assert.Single(rows);
        Assert.Equal("Projekt A", rows[0].Value);
    }

    [Fact]
    public void BuildValues_includes_only_filled_fields()
    {
        var rows = TimeEntryCustomFieldSupport.CreateRows(
            [
                new TimeEntryCustomFieldValueDto { Id = 1, Name = "A", Value = "x" },
                new TimeEntryCustomFieldValueDto { Id = 2, Name = "B", Value = string.Empty }
            ],
            new AppSettings());

        var values = TimeEntryCustomFieldSupport.BuildValues(rows);

        Assert.Single(values);
        Assert.Equal(1, values[0].Id);
        Assert.Equal("x", values[0].Value);
    }
}

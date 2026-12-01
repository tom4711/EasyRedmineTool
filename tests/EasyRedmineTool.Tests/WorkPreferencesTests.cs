namespace EasyRedmineTool.Tests;

using EasyRedmineTool.Core;
using EasyRedmineTool.Core.Configuration;
using EasyRedmineTool.Core.Models.TimeEntries;
using EasyRedmineTool.Core.Services;

public class WorkPreferencesTests
{
    [Theory]
    [InlineData(40, 40)]
    [InlineData(32.5, 32.5)]
    [InlineData(168, 168)]
    [InlineData(0, 40)]
    [InlineData(-5, 40)]
    [InlineData(200, 40)]
    [InlineData(double.NaN, 40)]
    public void NormalizeWeeklyTargetHours_falls_back_to_default_for_invalid_values(double input, double expected)
    {
        Assert.Equal(expected, WorkTargets.NormalizeWeeklyTargetHours(input));
    }

    [Fact]
    public void DailyTargetHours_divides_weekly_target_by_five_workdays()
    {
        Assert.Equal(8, WorkTargets.DailyTargetHours(40));
        Assert.Equal(6.5, WorkTargets.DailyTargetHours(32.5));
        Assert.Equal(8, WorkTargets.DailyTargetHours(0));
        Assert.Equal("6,5 h", WorkTargets.FormatHours(6.5));
    }

    [Fact]
    public void DefaultActivitySelector_prefers_named_activity_case_insensitive()
    {
        var activities = new List<TimeEntryActivityDto>
        {
            new() { Id = 1, Name = "Besprechung" },
            new() { Id = 2, Name = "Entwicklung" }
        };

        Assert.Equal(2, DefaultActivitySelector.Pick(activities, " entwicklung ")!.Id);
        Assert.Equal(1, DefaultActivitySelector.Pick(activities, "Support")!.Id);
        Assert.Equal(1, DefaultActivitySelector.Pick(activities, null)!.Id);
        Assert.Null(DefaultActivitySelector.Pick([], "Entwicklung"));
    }

    [Fact]
    public void Normalize_sanitizes_weekly_target_and_default_activity()
    {
        var normalized = AppSettingsService.Normalize(new AppSettings
        {
            WeeklyTargetHours = -1,
            DefaultActivityName = "   "
        });

        Assert.Equal(WorkTargets.DefaultWeeklyTargetHours, normalized.WeeklyTargetHours);
        Assert.Null(normalized.DefaultActivityName);

        var kept = AppSettingsService.Normalize(new AppSettings
        {
            WeeklyTargetHours = 30,
            DefaultActivityName = " Entwicklung "
        });

        Assert.Equal(30, kept.WeeklyTargetHours);
        Assert.Equal("Entwicklung", kept.DefaultActivityName);
    }
}

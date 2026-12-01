namespace EasyRedmineTool.Core.Configuration;

using System.Globalization;

/// <summary>Weekly and daily working-time targets used by the progress displays.</summary>
public static class WorkTargets
{
    public const double DefaultWeeklyTargetHours = 40;
    public const double MaxWeeklyTargetHours = 168;
    public const int WorkDaysPerWeek = 5;

    public static double NormalizeWeeklyTargetHours(double value) =>
        double.IsFinite(value) && value > 0 && value <= MaxWeeklyTargetHours
            ? Math.Round(value, 2)
            : DefaultWeeklyTargetHours;

    public static double DailyTargetHours(double weeklyTargetHours) =>
        Math.Round(NormalizeWeeklyTargetHours(weeklyTargetHours) / WorkDaysPerWeek, 2);

    public static string FormatHours(double hours) =>
        $"{hours.ToString("0.##", CultureInfo.GetCultureInfo("de-DE"))} h";
}

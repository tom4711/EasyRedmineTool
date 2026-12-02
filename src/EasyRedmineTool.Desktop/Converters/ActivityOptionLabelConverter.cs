namespace EasyRedmineTool.Desktop.Converters;

using Avalonia.Data.Converters;

using EasyRedmineTool.Core.Localization;
using EasyRedmineTool.Core.ViewModels;

using System;
using System.Globalization;

/// <summary>Shows the localized label for the "first available" sentinel; server activity names pass through unchanged.</summary>
public sealed class ActivityOptionLabelConverter : IValueConverter
{
    public static ActivityOptionLabelConverter Instance { get; } = new();

    public object? Convert(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        value is string text && text == SettingsViewModel.FirstAvailableActivityOption
            ? UiText.Instance[TextKeys.SettingsFirstActivity]
            : value;

    public object? ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        throw new NotSupportedException();
}

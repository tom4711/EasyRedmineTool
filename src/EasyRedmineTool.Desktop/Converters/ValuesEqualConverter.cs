namespace EasyRedmineTool.Desktop.Converters;

using Avalonia.Data.Converters;

using System;
using System.Collections.Generic;
using System.Globalization;

/// <summary>Returns true when all bound values are equal as strings (e.g. current hours vs. a quick-pick chip).</summary>
public sealed class ValuesEqualConverter : IMultiValueConverter
{
    public static ValuesEqualConverter Instance { get; } = new();

    public object? Convert(IList<object?> values, Type targetType, object? parameter, CultureInfo culture)
    {
        if (values.Count < 2)
        {
            return false;
        }

        var first = values[0]?.ToString()?.Trim();
        for (var i = 1; i < values.Count; i++)
        {
            if (!string.Equals(first, values[i]?.ToString()?.Trim(), StringComparison.Ordinal))
            {
                return false;
            }
        }

        return true;
    }
}

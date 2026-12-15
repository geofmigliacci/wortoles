using System.Globalization;

using Avalonia.Data.Converters;

namespace Wortoles.App.Converters;

/// <summary>Formats a play time like the game does: "Play time: 30h20".</summary>
public sealed class PlayTimeConverter : IValueConverter
{
    public object? Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        return value is TimeSpan t ? $"Play time: {(int)t.TotalHours}h{t.Minutes:00}" : null;
    }

    public object? ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        throw new NotSupportedException();
    }
}
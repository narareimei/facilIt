using System.Globalization;
using System.Windows.Data;
using System.Windows.Media;

namespace FacilIt.App.Converters;

/// <summary>
/// 16進数カラー文字列（#RRGGBB / #AARRGGBB）を WPF の Brush に変換するコンバータ。
/// </summary>
public sealed class HexColorToBrushConverter : IValueConverter
{
    public Brush DefaultBrush { get; set; } = Brushes.Transparent;

    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        if (value is string hex && !string.IsNullOrWhiteSpace(hex))
        {
            try
            {
                var color = (Color)ColorConverter.ConvertFromString(hex);
                var brush = new SolidColorBrush(color);
                brush.Freeze();
                return brush;
            }
            catch
            {
                return DefaultBrush;
            }
        }

        return DefaultBrush;
    }

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        throw new NotSupportedException();
    }
}

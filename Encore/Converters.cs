using System;
using System.Globalization;
using System.Windows.Data;

namespace Encore;

/// <summary>Binds an enum property to a group of RadioButtons (ConverterParameter = enum name).</summary>
public sealed class EnumBoolConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
        => value?.ToString() == parameter?.ToString();

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
        => value is true && parameter is string p ? Enum.Parse(targetType, p) : Binding.DoNothing;
}

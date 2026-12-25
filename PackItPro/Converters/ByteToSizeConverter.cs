// PackItPro/Converters/ByteToSizeConverter.cs
using PackItPro.Localization;
using System;
using System.Globalization;
using Avalonia.Data.Converters;

namespace PackItPro.Converters
{
    /// <summary>
    /// Converts byte count to human-readable size string (e.g., "1.5 MB").
    /// FIX: Uses static array to avoid allocation on every call.
    /// </summary>
    public class ByteToSizeConverter : IValueConverter
    {
        public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture) =>
            L.FormatBytes(value is long bytes ? bytes : 0);

        public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture)
        {
            throw new NotSupportedException("ByteToSizeConverter is one-way only.");
        }
    }
}
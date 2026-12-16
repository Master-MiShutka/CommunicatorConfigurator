namespace TMP.Work.CommunicatorPSDTU.UI.Wpf.Converters;

using System;
using System.Globalization;
using System.Windows;
using System.Windows.Data;

public sealed class ObjectToVisibilityConverter : IValueConverter
{
    public bool IsNegative { get; set; }

    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        bool isHidden = value switch
        {
            null => true,
            bool boolValue => boolValue == false,
            string stringValue => string.IsNullOrWhiteSpace(stringValue),
            _ => false,
        };

        if (this.IsNegative)
        {
            isHidden = !isHidden;
        }

        return isHidden ? Visibility.Collapsed : Visibility.Visible;
    }

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        return Binding.DoNothing;
    }
}

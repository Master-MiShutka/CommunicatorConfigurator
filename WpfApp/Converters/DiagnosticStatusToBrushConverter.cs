namespace TMP.Work.CommunicatorPSDTU.UI.Wpf.Converters;

using System;
using System.Globalization;
using System.Windows.Data;
using System.Windows.Media;
using TMP.Work.CommunicatorPSDTU.Common.Model;

/// <summary>
/// Цвет значения в таблице диагностики.
/// </summary>
public sealed class DiagnosticStatusToBrushConverter : IValueConverter
{
    private static readonly Brush NormalBrush = new SolidColorBrush(Color.FromRgb(31, 41, 55));
    private static readonly Brush GoodBrush = new SolidColorBrush(Color.FromRgb(31, 157, 99));
    private static readonly Brush WarningBrush = new SolidColorBrush(Color.FromRgb(217, 130, 43));
    private static readonly Brush ErrorBrush = new SolidColorBrush(Color.FromRgb(214, 69, 69));

    public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
    {
        return value switch
        {
            DiagnosticValueStatus.Good => GoodBrush,
            DiagnosticValueStatus.Warning => WarningBrush,
            DiagnosticValueStatus.Error => ErrorBrush,
            _ => NormalBrush,
        };
    }

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
    {
        return Binding.DoNothing;
    }
}

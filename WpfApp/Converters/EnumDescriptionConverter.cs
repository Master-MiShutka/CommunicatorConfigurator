using System.ComponentModel;
using System.Globalization;
using System.Reflection;
using System.Windows;
using System.Windows.Data;

namespace TMP.Work.CommunicatorPSDTU.UI.Wpf.Converters
{
    /// <summary>
    /// Возвращает <see cref="DescriptionAttribute.Description"/> для значения enum.
    /// </summary>
    public sealed class EnumDescriptionConverter : IValueConverter
    {
        private static string? GetEnumDescription(Enum enumObj)
        {
            FieldInfo? fieldInfo = enumObj.GetType().GetField(enumObj.ToString());

            if (fieldInfo is null)
            {
                return null;
            }

            return fieldInfo.GetCustomAttribute<DescriptionAttribute>()?.Description ?? enumObj.ToString();
        }

        public object? Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
        {
            return value is Enum enumValue ? GetEnumDescription(enumValue) : value;
        }

        public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture)
        {
            return Binding.DoNothing;
        }
    }
}

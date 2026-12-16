using System;
using System.Collections.Concurrent;
using System.ComponentModel;
using System.Globalization;
using System.Reflection;
using System.Windows;
using System.Windows.Data;
using System.Windows.Markup;

namespace TMP.Work.CommunicatorPSDTU.UI.Wpf.Converters
{
    /// <summary>
    /// Конвертер для отображения enum в ComboBox: описание берётся из <see cref="DescriptionAttribute"/>,
    /// а обратное преобразование — из строки описания в значение enum.
    /// </summary>
    public sealed class EnumBindingConverter : MarkupExtension, IValueConverter
    {
        private sealed class Dictionaries
        {
            public Dictionary<object, string> Descriptions { get; } = [];

            public Dictionary<string, object> IntValues { get; } = [];

            public IEnumerable<string>? ItemsSource { get; set; }
        }

        private static readonly ConcurrentDictionary<Type, Dictionaries> LocalDictionaries = new();

        public object? Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
        {
            if (value is null || value == DependencyProperty.UnsetValue || value.GetType().IsEnum == false)
            {
                return value;
            }

            Type enumType = value.GetType();
            Dictionaries dictionaries = LocalDictionaries.GetOrAdd(enumType, CreateDictionaries);

            // This is for the ItemsSource
            if (targetType == typeof(System.Collections.IEnumerable))
            {
                return dictionaries.ItemsSource;
            }

            string? description = dictionaries.Descriptions.TryGetValue(value, out string? value1) ? value1 : null;

            // Normal SelectedItem case where it exists
            if (description is not null)
            {
                return GetValue(description, parameter);
            }

            // Have to handle 0 case, else an issue: enum value 0 may legitimately have no description.
            if (System.Convert.ToInt64(value, CultureInfo.InvariantCulture) == 0)
            {
                return DependencyProperty.UnsetValue;
            }

            // Неизвестное (не определённое в enum) значение — показываем его как есть, не роняя UI.
            return value.ToString();
        }

        public object? ConvertBack(object? value, Type? targetType, object parameter, CultureInfo culture)
        {
            if (value is null)
            {
                return null;
            }

            if (targetType is null)
            {
                return DependencyProperty.UnsetValue;
            }

            if (targetType.IsGenericType)
            {
                targetType = Nullable.GetUnderlyingType(targetType);
            }

            if (targetType is null || targetType.IsEnum == false)
            {
                return DependencyProperty.UnsetValue;
            }

            Dictionaries dictionaries = LocalDictionaries.GetOrAdd(targetType, CreateDictionaries);

            string valueAsString = value as string ?? value.ToString() ?? string.Empty;

            return dictionaries.IntValues.TryGetValue(valueAsString, out object? enumValue)
                ? enumValue
                : DependencyProperty.UnsetValue;
        }

        private static object? GetValue(object value, object? parameter)
        {
            if (parameter is null)
            {
                return value;
            }

            try
            {
                string format = parameter.ToString() ?? string.Empty;

                return string.Format(CultureInfo.InvariantCulture, format, value);
            }
            catch (FormatException)
            {
                return DependencyProperty.UnsetValue;
            }
        }

        private static Dictionaries CreateDictionaries(Type enumType)
        {
            Dictionaries dictionaries = new();

            foreach (object value in Enum.GetValues(enumType))
            {
                string valueAsString = value.ToString() ?? "<?>";
                FieldInfo? fieldInfo = enumType.GetField(valueAsString);

                string description = fieldInfo?.GetCustomAttribute<DescriptionAttribute>()?.Description ?? valueAsString;

                dictionaries.Descriptions[value] = description;

                // Одинаковые описания у разных значений не должны приводить к исключению.
                dictionaries.IntValues.TryAdd(description, value);
            }

            dictionaries.ItemsSource = dictionaries.Descriptions.Values;

            return dictionaries;
        }

        public override object ProvideValue(IServiceProvider serviceProvider)
        {
            return this;
        }
    }
}

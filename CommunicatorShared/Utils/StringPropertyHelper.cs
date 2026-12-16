namespace TMP.Work.CommunicatorPSDTU.Common.Utils;

using System;
using System.ComponentModel.DataAnnotations;
using System.Reflection;
using System.Text;
using Microsoft.Extensions.Logging;

internal static class StringPropertyHelper
{
    /// <summary>
    /// Преобразовывает массив байт в строку.
    /// У свойства объекта должен быть аттрибут <see cref="MaxLengthAttribute"/>.
    /// </summary>
    /// <param name="bytes">Массив байт, первый байт - длина значения.</param>
    /// <param name="type">Тип объекта, содержащий данное свойство.</param>
    /// <param name="propertyName">Имя свойства объекта.</param>
    /// <param name="logger">Ссылка на журнал.</param>
    /// <param name="modifyFunction">Функция для модификации байтов значения.</param>
    /// <returns>Значение свойства или <see cref="string.Empty"/>, если данные некорректны.</returns>
    public static string GetValueFromBytes(ReadOnlySpan<byte> bytes, Type type, string propertyName, ILogger logger, Func<byte, byte>? modifyFunction = null)
    {
        logger.LogTrace("* parse {Property}", propertyName);

        PropertyInfo property = type.GetProperty(propertyName)
            ?? throw new ArgumentException($"Property '{propertyName}' was not found on type '{type}'.", nameof(propertyName));

        int maxLength = property.GetCustomAttribute<MaxLengthAttribute>()?.Length ?? -1;

        if (maxLength < 0)
        {
            logger.LogError("Attribute 'MaxLengthAttribute' not found for property '{PropertyName}' of type '{Type}'.", propertyName, type);

            return string.Empty;
        }

        if (bytes.IsEmpty)
        {
            logger.LogError("Empty byte array for property '{PropertyName}'.", propertyName);

            return string.Empty;
        }

        int valueLength = bytes[0];

        if (valueLength > maxLength)
        {
            logger.LogError(
                "Length {Length} of field '{PropertyName}' is more than {MaxLength} chars!",
                valueLength,
                propertyName,
                maxLength);

            return string.Empty;
        }

        // Первый байт — длина, поэтому после него должно остаться не меньше valueLength байт.
        if (valueLength > bytes.Length - 1)
        {
            logger.LogError(
                "The read length ({Length}) of field '{PropertyName}' is greater than the number of remaining bytes ({Remaining}).",
                valueLength,
                propertyName,
                bytes.Length - 1);

            return string.Empty;
        }

        ReadOnlySpan<byte> valueBytes = bytes.Slice(1, valueLength);

        logger.LogTrace(":: byte array: [{Bytes}]", Convert.ToHexString(valueBytes));

        if (modifyFunction is null)
        {
            return Encoding.ASCII.GetString(valueBytes);
        }

        logger.LogTrace("Modification of data.");

        byte[] modifiedBytes = valueBytes.ToArray();

        for (int i = 0; i < modifiedBytes.Length; i++)
        {
            modifiedBytes[i] = modifyFunction(modifiedBytes[i]);
        }

        logger.LogTrace(":: new byte array: [{Bytes}]", Convert.ToHexString(modifiedBytes));

        return Encoding.ASCII.GetString(modifiedBytes);
    }
}

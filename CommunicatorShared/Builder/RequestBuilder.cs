namespace TMP.Work.CommunicatorPSDTU.Common.Builder;

using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.Globalization;
using System.Text;
using Microsoft.Extensions.Logging;

/// <summary>
/// Формирование запросов к устройству.
/// </summary>
public static class RequestBuilder
{
    /// <summary>
    /// Размер заголовка: адрес, функция, адрес записи (2 байта), количество регистров (2 байта)
    /// и байт количества следующих байт.
    /// </summary>
    private const int HeaderLength = 7;

    private const int BufferSize = 128;

    private const string NonAsciiErrorFormat = "Non-ASCII characters found in the string being written. String '{0}'.";

    private const string NonAsciiErrorLog = "Non-ASCII characters found in the string being written. String '{Str}'.";

    /// <summary>
    /// Формирует запрос на запись конфигурации устройства.
    /// </summary>
    /// <exception cref="ArgumentException">Параметры не прошли валидацию модели.</exception>
    /// <exception cref="InvalidOperationException">Пакет не помещается в буфер.</exception>
    public static ArraySegment<byte> WriteDeviceConfigRequest(Model.Config deviceConfig, Model.SerialConfig serialConfig, ILogger logger)
    {
        ArgumentNullException.ThrowIfNull(deviceConfig);
        ArgumentNullException.ThrowIfNull(serialConfig);
        ArgumentNullException.ThrowIfNull(logger);

        logger.LogTrace("Start preparing a packet of bytes to write a new configuration.");

        ValidateConfig(deviceConfig, logger);

        if (Utils.StringValidator.HasNonASCII(deviceConfig.Apn))
        {
            throw CreateNonAsciiException(deviceConfig.Apn, nameof(deviceConfig.Apn), logger);
        }

        if (Utils.StringValidator.HasNonASCII(deviceConfig.Login))
        {
            throw CreateNonAsciiException(deviceConfig.Login, nameof(deviceConfig.Login), logger);
        }

        if (Utils.StringValidator.HasNonASCII(deviceConfig.Password))
        {
            throw CreateNonAsciiException(deviceConfig.Password, nameof(deviceConfig.Password), logger);
        }

        int currentPosition = 0;
        byte[] buffer = new byte[BufferSize];

        void ensureCapacity(int bytesToWrite)
        {
            if (currentPosition + bytesToWrite > buffer.Length)
            {
                throw new InvalidOperationException(
                    $"The request does not fit into the {buffer.Length}-byte buffer (needed {currentPosition + bytesToWrite} bytes).");
            }
        }

        void writeString(string data)
        {
            ensureCapacity(data.Length);

            int writtenBytesCount = Encoding.ASCII.GetBytes(data, buffer.AsSpan(currentPosition, data.Length));

            currentPosition += writtenBytesCount;
        }

        void writeByte(byte value)
        {
            ensureCapacity(1);

            buffer[currentPosition++] = value;
        }

        void writeInt(int value)
        {
            if (value is < 0 or > byte.MaxValue)
            {
                throw new ArgumentOutOfRangeException(nameof(value), value, "Field length must fit into one byte.");
            }

            writeByte((byte)value);
        }

        writeByte(0x01); // адрес
        writeByte(0x10); // функция записи
        writeByte(0xFC); // адрес записи Hi
        writeByte(0x00); // адрес записи Lo
        writeByte(0x00); // количество регистров Hi
        writeByte(0x0E); // количество регистров Lo
        writeByte(0x00); // количество байт далее — заполняется после формирования тела

        writeInt(deviceConfig.Apn.Length);
        writeString(deviceConfig.Apn);

        writeInt(deviceConfig.Login.Length);
        writeString(deviceConfig.Login);

        writeInt(deviceConfig.Password.Length);
        writeString(deviceConfig.Password);

        // Пароль передаётся с маской XOR 0x55.
        Span<byte> passwordBytes = buffer.AsSpan(currentPosition - deviceConfig.Password.Length, deviceConfig.Password.Length);

        for (int i = 0; i < passwordBytes.Length; i++)
        {
            passwordBytes[i] = (byte)(passwordBytes[i] ^ 0x55);
        }

        string port = deviceConfig.Port.ToString(CultureInfo.InvariantCulture);
        writeInt(port.Length);
        writeString(port);

        string watchdog = deviceConfig.WatchdogTimer.ToString(CultureInfo.InvariantCulture);
        writeInt(watchdog.Length);
        writeString(watchdog);

        writeByte((byte)serialConfig.Baudrate);
        writeByte((byte)serialConfig.BitsCount);
        writeByte((byte)serialConfig.Parity);
        writeByte((byte)serialConfig.StopBitsCount);

        // Внутренняя CRC считается по телу пакета, начиная с байта после счётчика длины.
        int payloadLength = currentPosition - HeaderLength;

        ushort innerCrc = Utils.CRC.ModbusCrc16(buffer.AsSpan(HeaderLength, payloadLength));

        ensureCapacity(2);

        // В линии CRC передаётся младшим байтом вперёд (стандартный порядок Modbus).
        buffer[currentPosition++] = (byte)innerCrc;
        buffer[currentPosition++] = (byte)(innerCrc >> 8);

        // Байт количества: всё, что идёт после него, включая внутреннюю CRC.
        int bytesAfterCountByte = currentPosition - HeaderLength;

        if (bytesAfterCountByte > byte.MaxValue)
        {
            throw new InvalidOperationException("The request body is too long to be encoded in one byte.");
        }

        buffer[6] = (byte)bytesAfterCountByte;

        ushort outerCrc = Utils.CRC.ModbusCrc16(buffer.AsSpan(0, currentPosition));

        ensureCapacity(2);

        buffer[currentPosition++] = (byte)outerCrc;
        buffer[currentPosition++] = (byte)(outerCrc >> 8);

        return new ArraySegment<byte>(buffer, 0, currentPosition);
    }

    private static void ValidateConfig(Model.Config deviceConfig, ILogger logger)
    {
        List<ValidationResult> validationResults = [];
        ValidationContext validationContext = new(deviceConfig);

        if (Validator.TryValidateObject(deviceConfig, validationContext, validationResults, validateAllProperties: true))
        {
            return;
        }

        foreach (ValidationResult validationResult in validationResults)
        {
            logger.LogError("Configuration validation failed: {ErrorMessage}", validationResult.ErrorMessage);
        }

        string message = string.Join(", ", validationResults.ConvertAll(r => r.ErrorMessage));

        throw new ArgumentException($"Configuration is invalid: {message}", nameof(deviceConfig));
    }

    private static ArgumentException CreateNonAsciiException(string value, string parameterName, ILogger logger)
    {
        logger.LogError(NonAsciiErrorLog, value);

        // Для сохранения обратной совместимости сообщение содержит имя параметра,
        // а форматированная строка — значение, как и раньше.
        return new ArgumentException(string.Format(CultureInfo.InvariantCulture, NonAsciiErrorFormat, value), parameterName);
    }
}

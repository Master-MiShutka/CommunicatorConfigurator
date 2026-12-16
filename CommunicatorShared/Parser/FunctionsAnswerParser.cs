namespace TMP.Work.CommunicatorPSDTU.Common.Parser;

using System;
using System.Globalization;
using System.Text;
using Microsoft.Extensions.Logging;
using TMP.Work.CommunicatorPSDTU.Common.Model;
using TMP.Work.CommunicatorPSDTU.Common.Utils;

/// <summary>
/// Разбор ответов устройства.
/// </summary>
/// <remarks>
/// Все методы устойчивы к коротким и повреждённым кадрам: при ошибке пишут в журнал и
/// оставляют переданный объект без изменений (или частично заполненным), но не бросают
/// исключений из-за выхода за границы массива.
/// </remarks>
public sealed class FunctionsAnswerParser
{
    private const byte MaxSignalLevel = 31;
    private const string FirmwareMarker = "FirmWare";

    private readonly ILogger logger;

    public FunctionsAnswerParser(ILogger logger)
    {
        this.logger = logger ?? throw new ArgumentNullException(nameof(logger));

        this.logger.LogTrace("FunctionsAnswerParser ctor");
    }

    /// <summary>
    /// Разбирает строку вида <c>Communicator GPRS-3G-LTE FirmWare:07.130523</c>.
    /// </summary>
    public void ParseInfo(ReadOnlySpan<byte> bytes, ref Model.Info result)
    {
        ModbusRtuPacket packet = new(bytes);

        if (packet.IsValid == false && packet.Status != ModbusRtuPacketStatus.WrongCrc)
        {
            this.logger.LogWarning("ParseInfo: invalid packet - {Status}: {ErrorMessage}", packet.Status, packet.ErrorMessage);

            return;
        }

        if (packet.Crc16 != packet.CalculatedCrc16)
        {
            this.logger.LogWarning(
                "ParseInfo: the checksum of the data packet does not match! In the packet {CrcPacket:X4}, calculated {CrcCalculated:X4}. Parsing body anyway.",
                packet.Crc16,
                packet.CalculatedCrc16);
        }

        string data = Encoding.ASCII.GetString(packet.Body).Trim();

        int pos = data.IndexOf(FirmwareMarker, StringComparison.OrdinalIgnoreCase);

        if (pos < 0)
        {
            result.Name = data;

            this.logger.LogWarning("Could not find substring 'FirmWare'.");

            return;
        }

        // Всё, что стоит до "FirmWare" — название устройства. Ведущий '+' в ответе
        // устройства является служебным символом и в название не входит.
        result.Name = data[..pos].Trim().TrimStart('+').Trim();

        string rest = data[(pos + FirmwareMarker.Length)..].TrimStart(':', ' ');

        int dotPos = rest.IndexOf('.');

        if (dotPos < 0)
        {
            result.FirmwareVersion = rest;

            this.logger.LogWarning("Failed to find substring '.'");

            return;
        }

        result.FirmwareVersion = rest[..dotPos].Trim();

        string datePart = rest[(dotPos + 1)..].Trim();

        if (datePart.Length < 6)
        {
            result.FirmwareDate = datePart;

            this.logger.LogWarning("The line is too short to parse the firmware date.");
        }
        else
        {
            result.FirmwareDate = datePart[..6];
        }
    }

    /// <summary>
    /// Разбирает конфигурацию сети.
    /// </summary>
    public void ParseNetworkConfig(ReadOnlySpan<byte> bytes, ref Model.NetworkConfig networkConfig)
    {
        // 01 03 04 | 00 0C 1A 00 | 31 50 - HEX
        // 01 03 04 | 00 12 26 00 | 49 80 - DEC
        ModbusRtuPacketStatus status = PacketOfBytes.CheckModbusFunctionAndCrc(bytes, 0x03, this.logger);

        if (status is not (ModbusRtuPacketStatus.Success or ModbusRtuPacketStatus.WrongCrc))
        {
            return;
        }

        // Тело ответа: тип сети, приоритет, маска частот. Нужно минимум 3 байта тела.
        int bodyLength = bytes[2];

        if (bodyLength < 3 || bytes.Length < 3 + bodyLength + 2)
        {
            this.logger.LogWarning("ParseNetworkConfig: response body is too short ({Length} bytes).", bodyLength);

            return;
        }

        networkConfig.NetworkFrequency = string.Empty;

        byte networkType = bytes[3];

        networkConfig.NetworkType = networkType switch
        {
            0 => "Auto",
            1 => "2G (GSM)",
            2 => "3G",
            3 => "4G (LTE)",
            _ => Resources.Strings.UnknownData,
        };

        this.logger.LogTrace(":: networkType={NetworkType} [{NetworkTypeStr}]", networkType, networkConfig.NetworkType);

        byte networkPriority = bytes[4];

        networkConfig.NetworkPriority = networkPriority switch
        {
            0 => "Auto",
            1 => "2G only",
            2 => "3G only",
            3 => "4G only",
            4 => "2G/3G/4G",
            5 => "3G/2G/4G",
            6 => "4G/3G",
            7 => "4G/2G",
            8 => "3G/4G",
            9 => "3G/2G",
            10 => "2G/4G",
            11 => "2G/3G",
            12 => "4G/3G/2G",
            _ => Resources.Strings.UnknownData,
        };

        this.logger.LogTrace(":: networkPriority={NetworkPriority} [{NetworkPriorityStr}]", networkPriority, networkConfig.NetworkPriority);

        byte networkFrequency = bytes[5];

        if ((networkFrequency & 0x20) != 0)
        {
            networkConfig.NetworkFrequency += "2600 MHz, 4G; ";
        }
        if ((networkFrequency & 0x10) != 0)
        {
            networkConfig.NetworkFrequency += "1800 MHz, 4G; ";
        }
        if ((networkFrequency & 0x08) != 0)
        {
            networkConfig.NetworkFrequency += "2100 MHz, 3G; ";
        }
        if ((networkFrequency & 0x04) != 0)
        {
            networkConfig.NetworkFrequency += "900 MHz, 3G; ";
        }
        if ((networkFrequency & 0x02) != 0)
        {
            networkConfig.NetworkFrequency += "1800 MHz, 2G; ";
        }
        if ((networkFrequency & 0x01) != 0)
        {
            networkConfig.NetworkFrequency += "900 MHz, 2G; ";
        }

        networkConfig.NetworkFrequency = networkConfig.NetworkFrequency.TrimEnd(';', ' ');

        this.logger.LogTrace(":: networkFrequency={NetworkFrequency} [{NetworkFrequencyStr}]", networkFrequency, networkConfig.NetworkFrequency);
    }

    /// <summary>
    /// Разбирает режим сети и уровень сигнала.
    /// </summary>
    public void ParseNetworkModeAndLevel(ReadOnlySpan<byte> bytes, ref (string NetMode, byte NetLevel) result)
    {
        // 01 03 02 80 0F 99 80
        // 01 03 02 08 10 BE 48
        ModbusRtuPacketStatus status = PacketOfBytes.CheckModbusFunctionAndCrc(bytes, 0x03, this.logger);

        if (status is not (ModbusRtuPacketStatus.Success or ModbusRtuPacketStatus.WrongCrc))
        {
            return;
        }

        int bodyLength = bytes[2];

        if (bodyLength < 2 || bytes.Length < 3 + bodyLength + 2)
        {
            this.logger.LogWarning("ParseNetworkModeAndLevel: response body is too short ({Length} bytes).", bodyLength);

            return;
        }

        byte frequencyType = bytes[3];

        result.NetMode = frequencyType switch
        {
            1 or 2 => "2G",
            16 or 128 => "3G",
            4 or 8 => "4G",
            _ => Resources.Strings.UnknownData,
        };

        this.logger.LogTrace(":: frequencyType={FrequencyType} [{FrequencyTypeStr}]", frequencyType, result.NetMode);

        byte networkLevel = bytes[4];

        this.logger.LogTrace(":: networkLevel={NetworkLevel}", networkLevel);

        if (networkLevel is >= 100 and <= 131)
        {
            networkLevel -= 100;
        }
        else if (networkLevel is >= 150 and <= 181)
        {
            networkLevel -= 150;
        }
        else if (networkLevel is >= 200 and <= 231)
        {
            networkLevel -= 200;
        }

        // Уровень сигнала не может быть больше MaxSignalLevel (31), иначе индикатор
        // и потребители получают некорректное значение.
        if (networkLevel > MaxSignalLevel)
        {
            this.logger.LogWarning("Network level {NetworkLevel} is out of range, clamped to {MaxSignalLevel}.", networkLevel, MaxSignalLevel);

            networkLevel = MaxSignalLevel;
        }

        result.NetLevel = networkLevel;
    }

    /// <summary>
    /// Разбирает конфигурацию устройства и настроек RS485.
    /// </summary>
    public void ParseConfig(ReadOnlySpan<byte> bytes, ref (Model.Config DeviceConfig, Model.SerialConfig SerialConfig) result)
    {
        // 0103260B76706E322E6D74732E62790376706E0A3226316C3127303E3F60043430303101360300000026B1 - 43 bytes
        // 01 03 26 | 0B 76706E322E6D74732E6279 | 03 76706E | 0A 3226316C3127303E3F60 | 04 34303031 | 01 36 | 0300000026B1
        ModbusRtuPacketStatus status = PacketOfBytes.CheckModbusFunctionAndCrc(bytes, 0x03, this.logger);

        if (status is not (ModbusRtuPacketStatus.Success or ModbusRtuPacketStatus.WrongCrc))
        {
            return;
        }

        int currentPos = 3;

        if (this.TryReadConfigField(bytes, ref currentPos, nameof(Model.Config.Apn), null, out string apn) == false)
        {
            return;
        }

        if (this.TryReadConfigField(bytes, ref currentPos, nameof(Model.Config.Login), null, out string login) == false)
        {
            return;
        }

        if (this.TryReadConfigField(bytes, ref currentPos, nameof(Model.Config.Password), b => (byte)(b ^ 0x55), out string password) == false)
        {
            return;
        }

        result.DeviceConfig.Apn = apn;
        result.DeviceConfig.Login = login;
        result.DeviceConfig.Password = password;

        #region Port

        this.logger.LogTrace("* parse port");

        if (currentPos >= bytes.Length)
        {
            this.logger.LogError("ParseConfig: unexpected end of data before the 'Port' field.");

            return;
        }

        int portStrLength = bytes[currentPos];

        if (portStrLength > 5 || portStrLength > bytes.Length - currentPos - 1)
        {
            this.logger.LogError("Length {Length} of the port field is invalid!", portStrLength);

            return;
        }

        ReadOnlySpan<byte> portBytes = bytes.Slice(currentPos + 1, portStrLength);

        if (ushort.TryParse(Encoding.ASCII.GetString(portBytes), NumberStyles.None, CultureInfo.InvariantCulture, out ushort portNumber))
        {
            result.DeviceConfig.Port = portNumber;
        }
        else
        {
            this.logger.LogWarning("Can't convert port bytes to ushort.");

            return;
        }

        currentPos += portStrLength + 1;

        #endregion

        #region Watchdog

        this.logger.LogTrace("* parse watchdog");

        if (currentPos >= bytes.Length)
        {
            this.logger.LogError("ParseConfig: unexpected end of data before the 'WatchdogTimer' field.");

            return;
        }

        int timeoutStrLength = bytes[currentPos];

        if (timeoutStrLength > bytes.Length - currentPos - 1)
        {
            this.logger.LogError("Length {Length} of the watchdog field is invalid!", timeoutStrLength);

            return;
        }

        ReadOnlySpan<byte> timeoutBytes = bytes.Slice(currentPos + 1, timeoutStrLength);

        if (byte.TryParse(Encoding.ASCII.GetString(timeoutBytes), NumberStyles.None, CultureInfo.InvariantCulture, out byte watchdogTimer) && watchdogTimer != 0)
        {
            result.DeviceConfig.WatchdogTimer = watchdogTimer;
        }
        else
        {
            this.logger.LogWarning("Can't convert watchdog bytes to byte, using 10.");

            result.DeviceConfig.WatchdogTimer = 10;
        }

        currentPos += timeoutStrLength + 1;

        #endregion

        #region Serial settings

        this.logger.LogTrace("* parse serial settings");

        if (currentPos + 4 > bytes.Length)
        {
            this.logger.LogError("ParseConfig: unexpected end of data before the RS485 settings.");

            return;
        }

        ReadOnlySpan<byte> serialInterfaceBytes = bytes.Slice(currentPos, 4);

        this.logger.LogTrace(":: serialInterfaceBytes [{Bytes}]", Convert.ToHexString(serialInterfaceBytes));

        RS485Baudrate baudrate = (RS485Baudrate)serialInterfaceBytes[0];
        RS485Bits bitsCount = (RS485Bits)serialInterfaceBytes[1];
        RS485Parity parity = (RS485Parity)serialInterfaceBytes[2];
        RS485StopBits stopBits = (RS485StopBits)serialInterfaceBytes[3];

        if (Enum.IsDefined(baudrate))
        {
            result.SerialConfig.Baudrate = baudrate;
        }
        else
        {
            this.logger.LogWarning("Unknown baudrate value {Value}.", serialInterfaceBytes[0]);
        }

        if (Enum.IsDefined(bitsCount))
        {
            result.SerialConfig.BitsCount = bitsCount;
        }
        else
        {
            this.logger.LogWarning("Unknown bits count value {Value}.", serialInterfaceBytes[1]);
        }

        if (Enum.IsDefined(parity))
        {
            result.SerialConfig.Parity = parity;
        }
        else
        {
            this.logger.LogWarning("Unknown parity value {Value}.", serialInterfaceBytes[2]);
        }

        if (Enum.IsDefined(stopBits))
        {
            result.SerialConfig.StopBitsCount = stopBits;
        }
        else
        {
            this.logger.LogWarning("Unknown stop bits value {Value}.", serialInterfaceBytes[3]);
        }

        #endregion
    }

    /// <summary>
    /// Читает поле «длина + значение» из тела ответа.
    /// </summary>
    private bool TryReadConfigField(ReadOnlySpan<byte> bytes, ref int currentPos, string propertyName, Func<byte, byte>? modifyFunction, out string value)
    {
        value = string.Empty;

        if (currentPos >= bytes.Length)
        {
            this.logger.LogError("ParseConfig: unexpected end of data before the '{PropertyName}' field.", propertyName);

            return false;
        }

        int valueLength = bytes[currentPos];

        if (valueLength > bytes.Length - currentPos - 1)
        {
            this.logger.LogError(
                "ParseConfig: the declared length ({Length}) of the '{PropertyName}' field exceeds the remaining data ({Remaining}).",
                valueLength,
                propertyName,
                bytes.Length - currentPos - 1);

            return false;
        }

        ReadOnlySpan<byte> fieldData = bytes.Slice(currentPos, valueLength + 1);

        value = StringPropertyHelper.GetValueFromBytes(fieldData, typeof(Model.Config), propertyName, this.logger, modifyFunction);

        currentPos += valueLength + 1;

        return true;
    }
}

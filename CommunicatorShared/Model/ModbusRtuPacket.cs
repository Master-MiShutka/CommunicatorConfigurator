namespace TMP.Work.CommunicatorPSDTU.Common.Model;

using System;

/// <summary>
/// Разобранный кадр Modbus RTU.
/// </summary>
/// <remarks>
/// Формат тела зависит от функции:
/// <list type="bullet">
/// <item><description>0x03, 0x11 — тело начинается с байта длины (<c>data[2]</c>);</description></item>
/// <item><description>0x10 — в ответе нет байта длины, тело идёт сразу после функции;</description></item>
/// <item><description>функции с установленным старшим битом (0x83 и т.п.) — ответ-исключение из одного байта кода ошибки.</description></item>
/// </list>
/// </remarks>
internal readonly ref struct ModbusRtuPacket
{
    public ModbusRtuPacket(ReadOnlySpan<byte> data)
    {
        this.IsValid = false;

        if (data.Length == 0)
        {
            this.ErrorMessage = "Array of bytes is empty!";
            this.Status = ModbusRtuPacketStatus.NoData;
            return;
        }

        this.Address = data[0];

        if (this.Address != 0x01)
        {
            this.ErrorMessage = $"Address is not equal to 1 - address received '{this.Address}'!";
            this.Status = ModbusRtuPacketStatus.InvalidAddress;
            return;
        }

        // Минимальный кадр: адрес + функция + тело + 2 байта CRC.
        if (data.Length < 5)
        {
            this.ErrorMessage = "Array of bytes is too short!";
            this.Status = ModbusRtuPacketStatus.NoData;
            return;
        }

        this.Function = data[1];

        this.Crc16 = (ushort)(data[^2] | (data[^1] << 8));
        this.CalculatedCrc16 = Utils.CRC.ModbusCrc16(data[..^2]);

        bool isExceptionResponse = (this.Function & 0x80) != 0;

        if (isExceptionResponse)
        {
            // Ответ-исключение: адрес, функция|0x80, код ошибки, CRC.
            this.Body = data[2..^2];
        }
        else if (this.Function == 0x10)
        {
            // Ответ на запись: адрес, функция, начальный адрес (2 байта), количество (2 байта), CRC.
            // Байт data[2] здесь — часть адреса, а не длина тела.
            this.Body = data[2..^2];
        }
        else
        {
            int valueLength = data[2];
            int requiredLength = 3 + valueLength + 2;

            if (data.Length < requiredLength)
            {
                this.ErrorMessage = $"Packet length {data.Length} is less than declared body length {valueLength} + CRC (expected {requiredLength} bytes).";
                this.Status = ModbusRtuPacketStatus.InvalidLength;
                return;
            }

            this.Body = data.Slice(3, valueLength);
        }

        // Старые прошивки могут отдавать полезный кадр с неверным CRC.
        // Body уже разобран, поэтому парсеры чтения могут использовать данные,
        // записав предупреждение. Для записи CRC по-прежнему проверяется строго.
        if (this.Crc16 != this.CalculatedCrc16)
        {
            this.ErrorMessage = $"CRC mismatch: packet 0x{this.Crc16:X4}, calculated 0x{this.CalculatedCrc16:X4}.";
            this.Status = ModbusRtuPacketStatus.WrongCrc;
            return;
        }

        this.IsValid = true;
        this.Status = ModbusRtuPacketStatus.Success;
    }

    public bool IsValid { get; }

    public string? ErrorMessage { get; }

    public ModbusRtuPacketStatus Status { get; }

    public byte Function { get; }

    public byte Address { get; }

    public ReadOnlySpan<byte> Body { get; }

    public ushort Crc16 { get; }

    public ushort CalculatedCrc16 { get; }

    public override string ToString()
        => this.IsValid
            ? $"Modbus RTU packet: address=0x{this.Address:X2}, function=0x{this.Function:X2}, body={this.Body.Length} bytes, CRC=0x{this.Crc16:X4}"
            : $"Invalid Modbus RTU packet: {this.Status} - {this.ErrorMessage}";
}

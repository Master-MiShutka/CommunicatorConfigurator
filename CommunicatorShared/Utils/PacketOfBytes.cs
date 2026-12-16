namespace TMP.Work.CommunicatorPSDTU.Common.Utils;

using System;
using Microsoft.Extensions.Logging;
using TMP.Work.CommunicatorPSDTU.Common.Model;

internal static class PacketOfBytes
{
    /// <summary>
    /// Проверяет, что кадр является корректным ответом Modbus RTU на ожидаемую функцию.
    /// </summary>
    public static ModbusRtuPacketStatus CheckModbusFunctionAndCrc(ReadOnlySpan<byte> bytes, byte expectedFunctionNumber, ILogger logger)
    {
        ModbusRtuPacket packet = new(bytes);

        if (packet.IsValid == false)
        {
            logger.LogWarning("Invalid Modbus RTU packet: {Status} - {ErrorMessage}", packet.Status, packet.ErrorMessage);

            return packet.Status;
        }

        // Ответ-исключение: старший бит функции установлен, тело — код ошибки.
        if ((packet.Function & 0x80) != 0)
        {
            logger.LogError(
                "Device returned an exception response: function {Function}, error code {ErrorCode}.",
                packet.Function,
                packet.Body.Length > 0 ? packet.Body[0] : (byte)0);

            return ModbusRtuPacketStatus.ExceptionResponse;
        }

        if (packet.Function != expectedFunctionNumber)
        {
            logger.LogError(
                "Unknown function - expected number {ExpectedFunctionNumber}, number received {ReceivedFunctionNumber}!",
                expectedFunctionNumber,
                packet.Function);

            return ModbusRtuPacketStatus.UnknownFunction;
        }

        if (packet.Crc16 != packet.CalculatedCrc16)
        {
            logger.LogError(
                "The checksum of the data packet does not match! In the packet {CrcPacket:X4}, and the calculated one {CrcCalculated:X4}.",
                packet.Crc16,
                packet.CalculatedCrc16);

            return ModbusRtuPacketStatus.WrongCrc;
        }

        return ModbusRtuPacketStatus.Success;
    }
}

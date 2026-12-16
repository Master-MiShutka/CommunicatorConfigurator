namespace TMP.Work.CommunicatorPSDTU.Common.Utils;

using System;

public static class CRC
{
    /// <summary>
    /// Расчёт CRC16 по алгоритму Modbus RTU.
    /// </summary>
    /// <param name="bytes">массив байт</param>
    /// <returns>CRC16 в стандартном представлении (младший байт — младший значащий).</returns>
    /// <remarks>
    /// В кадр CRC записывается младшим байтом вперёд: <c>(byte)crc</c>, затем
    /// <c>(byte)(crc &gt;&gt; 8)</c>.
    /// </remarks>
    public static ushort ModbusCrc16(ReadOnlySpan<byte> bytes)
    {
        ushort crc = 0xFFFF;
        int len = bytes.Length;

        for (int pos = 0; pos < len; pos++)
        {
            crc ^= bytes[pos];

            for (int i = 8; i != 0; i--)
            {
                if ((crc & 0x0001) != 0)
                {
                    crc >>= 1;
                    crc ^= 0xA001;
                }
                else
                {
                    crc >>= 1;
                }
            }
        }

        return crc;
    }
}

namespace TestProject
{
    using Microsoft.Extensions.Logging.Abstractions;
    using TMP.Work.CommunicatorPSDTU.Common.Model;
    using TMP.Work.CommunicatorPSDTU.Common.Utils;

    public class PacketTests
    {
        private static readonly Microsoft.Extensions.Logging.ILogger Logger = NullLogger.Instance;

        [Fact]
        public void ValidReadFrame_IsValid()
        {
            byte[] frame = TestFrames.WithCrc(0x01, 0x03, 0x04, 0x00, 0x0C, 0x1A, 0x00);

            ModbusRtuPacket packet = new(frame);

            Assert.True(packet.IsValid);
            Assert.Equal(ModbusRtuPacketStatus.Success, packet.Status);
            Assert.Equal(0x01, packet.Address);
            Assert.Equal(0x03, packet.Function);
            Assert.Equal(4, packet.Body.Length);
            Assert.Equal(packet.Crc16, packet.CalculatedCrc16);
        }

        [Fact]
        public void CheckModbusFunctionAndCrc_ValidFrame_ReturnsSuccess()
        {
            byte[] frame = TestFrames.WithCrc(0x01, 0x03, 0x04, 0x00, 0x0C, 0x1A, 0x00);

            Assert.Equal(ModbusRtuPacketStatus.Success, PacketOfBytes.CheckModbusFunctionAndCrc(frame, 0x03, Logger));
        }

        [Fact]
        public void CheckModbusFunctionAndCrc_WrongCrc_ReturnsWrongCrc()
        {
            byte[] frame = TestFrames.WithCrc(0x01, 0x03, 0x04, 0x00, 0x0C, 0x1A, 0x00);
            frame[^1] ^= 0xFF;

            Assert.Equal(ModbusRtuPacketStatus.WrongCrc, PacketOfBytes.CheckModbusFunctionAndCrc(frame, 0x03, Logger));
        }

        [Fact]
        public void CheckModbusFunctionAndCrc_WrongFunction_ReturnsUnknownFunction()
        {
            byte[] frame = TestFrames.WithCrc(0x01, 0x03, 0x04, 0x00, 0x0C, 0x1A, 0x00);

            Assert.Equal(ModbusRtuPacketStatus.UnknownFunction, PacketOfBytes.CheckModbusFunctionAndCrc(frame, 0x04, Logger));
        }

        [Fact]
        public void CheckModbusFunctionAndCrc_RealWriteResponse_ReturnsSuccess()
        {
            // Реальный ответ устройства на идемпотентную запись 15.11.2025.
            byte[] frame = Convert.FromHexString("0110FC00000E719D");

            Assert.Equal(8, frame.Length);
            Assert.Equal(ModbusRtuPacketStatus.Success, PacketOfBytes.CheckModbusFunctionAndCrc(frame, 0x10, Logger));
        }

        [Fact]
        public void CheckModbusFunctionAndCrc_WriteResponse_IsParsedAsWriteResponse()
        {
            // 01 10 FC 00 00 29 31 87: байт data[2] — часть адреса, а не длина тела.
            byte[] frame = TestFrames.WithCrc(0x01, 0x10, 0xFC, 0x00, 0x00, 0x29);

            ModbusRtuPacket packet = new(frame);

            Assert.True(packet.IsValid);
            Assert.Equal(4, packet.Body.Length);
            Assert.Equal(ModbusRtuPacketStatus.Success, PacketOfBytes.CheckModbusFunctionAndCrc(frame, 0x10, Logger));
        }

        [Fact]
        public void CheckModbusFunctionAndCrc_ExceptionResponse_ReturnsExceptionStatus()
        {
            byte[] frame = TestFrames.WithCrc(0x01, 0x83, 0x01);

            Assert.Equal(ModbusRtuPacketStatus.ExceptionResponse, PacketOfBytes.CheckModbusFunctionAndCrc(frame, 0x03, Logger));
        }

        [Fact]
        public void CheckModbusFunctionAndCrc_EmptyData_ReturnsNoData()
        {
            Assert.Equal(ModbusRtuPacketStatus.NoData, PacketOfBytes.CheckModbusFunctionAndCrc([], 0x03, Logger));
        }

        [Fact]
        public void CheckModbusFunctionAndCrc_InvalidDeclaredLength_ReturnsInvalidLength()
        {
            byte[] frame = TestFrames.WithCrc(0x01, 0x03, 0x26, 0x00, 0x00);

            Assert.Equal(ModbusRtuPacketStatus.InvalidLength, PacketOfBytes.CheckModbusFunctionAndCrc(frame, 0x03, Logger));
        }

        [Fact]
        public void Packet_InvalidAddress_ReturnsInvalidAddress()
        {
            byte[] frame = TestFrames.WithCrc(0x02, 0x03, 0x04, 0x00, 0x0C, 0x1A, 0x00);

            Assert.Equal(ModbusRtuPacketStatus.InvalidAddress, PacketOfBytes.CheckModbusFunctionAndCrc(frame, 0x03, Logger));
        }
    }
}

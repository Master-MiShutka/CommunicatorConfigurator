namespace TestProject
{
    using Microsoft.Extensions.Logging.Abstractions;
    using TMP.Work.CommunicatorPSDTU.Common.Model;
    using TMP.Work.CommunicatorPSDTU.Common.Parser;

    public class ParserTests
    {
        private static readonly FunctionsAnswerParser Parser = new(NullLogger.Instance);

        [Fact]
        public void ParseNetworkConfig_RealDeviceFrame_FillsAllFields()
        {
            // Реальный ответ устройства 15.11.2025.
            byte[] frame = Convert.FromHexString("010304000C190031A0");

            NetworkConfig config = new();

            Parser.ParseNetworkConfig(frame, ref config);

            Assert.Equal("Auto", config.NetworkType);
            Assert.Equal("4G/3G/2G", config.NetworkPriority);
            Assert.Equal("1800 MHz, 4G; 2100 MHz, 3G; 900 MHz, 2G", config.NetworkFrequency);
        }

        [Fact]
        public void ParseNetworkModeAndLevel_RealDeviceFrame_ReturnsModeAndLevel()
        {
            // Реальный ответ устройства 15.11.2025: 0x10 -> 3G, 0x0D -> 13.
            byte[] frame = Convert.FromHexString("010302100D7441");

            (string NetMode, byte NetLevel) result = (string.Empty, 0);

            Parser.ParseNetworkModeAndLevel(frame, ref result);

            Assert.Equal("3G", result.NetMode);
            Assert.Equal((byte)13, result.NetLevel);
        }

        [Fact]
        public void ParseNetworkConfig_ValidFrame_FillsAllFields()
        {
            byte[] frame = TestFrames.WithCrc(0x01, 0x03, 0x04, 0x00, 0x0C, 0x1A, 0x00);

            NetworkConfig config = new();

            Parser.ParseNetworkConfig(frame, ref config);

            Assert.Equal("Auto", config.NetworkType);
            Assert.Equal("4G/3G/2G", config.NetworkPriority);
            Assert.Equal("1800 MHz, 4G; 2100 MHz, 3G; 1800 MHz, 2G", config.NetworkFrequency);
        }

        [Fact]
        public void ParseNetworkConfig_InvalidCrc_ParsesLegacyFrame()
        {
            byte[] frame = TestFrames.WithCrc(0x01, 0x03, 0x04, 0x00, 0x0C, 0x1A, 0x00);
            frame[^1] ^= 0xFF;

            NetworkConfig config = new();

            Parser.ParseNetworkConfig(frame, ref config);

            Assert.Equal("Auto", config.NetworkType);
            Assert.Equal("4G/3G/2G", config.NetworkPriority);
            Assert.Equal("1800 MHz, 4G; 2100 MHz, 3G; 1800 MHz, 2G", config.NetworkFrequency);
        }

        [Fact]
        public void ParseNetworkConfig_ShortFrame_DoesNotThrow()
        {
            NetworkConfig config = new();

            Parser.ParseNetworkConfig([0x01, 0x03], ref config);

            Assert.Equal(string.Empty, config.NetworkType);
        }

        [Fact]
        public void ParseNetworkModeAndLevel_ValidFrame_ReturnsModeAndLevel()
        {
            byte[] frame = TestFrames.WithCrc(0x01, 0x03, 0x02, 0x04, 0x0A);

            (string NetMode, byte NetLevel) result = (string.Empty, 0);

            Parser.ParseNetworkModeAndLevel(frame, ref result);

            Assert.Equal("4G", result.NetMode);
            Assert.Equal((byte)10, result.NetLevel);
        }

        [Fact]
        public void ParseNetworkModeAndLevel_LevelOutOfRange_IsClamped()
        {
            // 0xF0 = 240: после вычитания 200 получается 40, что больше 31.
            byte[] frame = TestFrames.WithCrc(0x01, 0x03, 0x02, 0x04, 0xF0);

            (string NetMode, byte NetLevel) result = (string.Empty, 0);

            Parser.ParseNetworkModeAndLevel(frame, ref result);

            Assert.Equal((byte)31, result.NetLevel);
        }

        [Fact]
        public void ParseInfo_ValidFrame_ParsesNameVersionAndDate()
        {
            byte[] frame = BuildInfoFrame("Communicator GPRS-3G-LTE FirmWare:07.130523");

            Info info = new();

            Parser.ParseInfo(frame, ref info);

            Assert.Equal("Communicator GPRS-3G-LTE", info.Name);
            Assert.Equal("07", info.FirmwareVersion);
            Assert.Equal("130523", info.FirmwareDate);
        }

        [Fact]
        public void ParseInfo_NameStartsWithFirmwareMarker_DoesNotThrow()
        {
            byte[] frame = BuildInfoFrame("FirmWare07.130523");

            Info info = new();

            Parser.ParseInfo(frame, ref info);

            Assert.Equal(string.Empty, info.Name);
            Assert.Equal("07", info.FirmwareVersion);
            Assert.Equal("130523", info.FirmwareDate);
        }

        [Fact]
        public void ParseInfo_InvalidCrc_ParsesLegacyFrame()
        {
            byte[] frame = BuildInfoFrame("Communicator GPRS-3G-LTE FirmWare:07.130523");
            frame[^1] ^= 0xFF;

            Info info = new();

            Parser.ParseInfo(frame, ref info);

            Assert.Equal("Communicator GPRS-3G-LTE", info.Name);
            Assert.Equal("07", info.FirmwareVersion);
            Assert.Equal("130523", info.FirmwareDate);
        }

        private static byte[] BuildInfoFrame(string text)
        {
            byte[] body = System.Text.Encoding.ASCII.GetBytes(text);
            byte[] payload = new byte[3 + body.Length];

            payload[0] = 0x01;
            payload[1] = 0x11;
            payload[2] = (byte)body.Length;
            body.CopyTo(payload, 3);

            return TestFrames.WithCrc(payload);
        }

        [Fact]
        public void ParseConfig_RealDeviceFrame_WithEmptyLogin_ParsesAllFields()
        {
            // Реальный ответ устройства 15.11.2025:
            // APN "vmi.velcom.by", пустые Login/Password, Port 5002, Watchdog 60,
            // RS485 9600/8/None/1. CRC читается младшим байтом: 77 AC = 0xAC77.
            const string frameHex = "01031C0D766D692E76656C636F6D2E6279000004353030320236300300000077AC";

            byte[] frame = Convert.FromHexString(frameHex);

            Assert.Equal(33, frame.Length);

            ModbusRtuPacket packet = new(frame);

            Assert.True(packet.IsValid);
            Assert.Equal((ushort)0xAC77, packet.Crc16);
            Assert.Equal(packet.Crc16, packet.CalculatedCrc16);

            // Сравниваем всё тело целиком, включая пустые поля Login и Password:
            // 0D "vmi.velcom.by" 00 00 04 "5002" 02 "60" 03 00 00 00
            Assert.Equal(
                "0D766D692E76656C636F6D2E62790000043530303202363003000000",
                Convert.ToHexString(packet.Body));

            (Config DeviceConfig, SerialConfig RS485Config) config = new(new(), new());

            Parser.ParseConfig(frame, ref config);

            Assert.Equal("vmi.velcom.by", config.DeviceConfig.Apn);
            Assert.Equal(string.Empty, config.DeviceConfig.Login);
            Assert.Equal(string.Empty, config.DeviceConfig.Password);
            Assert.Equal((ushort)5002, config.DeviceConfig.Port);
            Assert.Equal((byte)60, config.DeviceConfig.WatchdogTimer);
            Assert.Equal(RS485Baudrate.Rate9600, config.RS485Config.Baudrate);
            Assert.Equal(RS485Bits.Eight, config.RS485Config.BitsCount);
            Assert.Equal(RS485Parity.None, config.RS485Config.Parity);
            Assert.Equal(RS485StopBits.One, config.RS485Config.StopBitsCount);
        }

        [Fact]
        public void ParseConfig_FrameWithLowByteFirstCrc_Ea29_ParsesAllBytes()
        {
            // Вариант кадра с CRC 0xEA29 (на линии 29 EA) и пустым Login.
            const string frameHex = "01031C0D766D692E76656C636F6D2E6279000004353030320236306008000129EA";

            byte[] frame = Convert.FromHexString(frameHex);

            Assert.Equal(33, frame.Length);

            ModbusRtuPacket packet = new(frame);

            Assert.True(packet.IsValid);
            Assert.Equal((ushort)0xEA29, packet.Crc16);
            Assert.Equal(packet.Crc16, packet.CalculatedCrc16);
            Assert.Equal(
                "0D766D692E76656C636F6D2E62790000043530303202363060080001",
                Convert.ToHexString(packet.Body));

            (Config DeviceConfig, SerialConfig RS485Config) config = new(new(), new());

            Parser.ParseConfig(frame, ref config);

            Assert.Equal("vmi.velcom.by", config.DeviceConfig.Apn);
            Assert.Equal(string.Empty, config.DeviceConfig.Login);
            Assert.Equal(string.Empty, config.DeviceConfig.Password);
            Assert.Equal((ushort)5002, config.DeviceConfig.Port);
            Assert.Equal((byte)60, config.DeviceConfig.WatchdogTimer);
        }

        [Fact]
        public void ParseConfig_TruncatedFrame_DoesNotThrow()
        {
            // Объявлена длина тела 4, фактически передано 2 байта данных.
            byte[] frame = TestFrames.WithCrc(0x01, 0x03, 0x04, 0x05, 0x41);

            (Config DeviceConfig, SerialConfig RS485Config) config = new(new(), new());

            Parser.ParseConfig(frame, ref config);

            Assert.Equal(string.Empty, config.DeviceConfig.Apn);
        }

        [Fact]
        public void ParseConfig_FieldLengthExceedsPayload_DoesNotThrow()
        {
            // APN: длина 5, а после неё только 3 байта.
            byte[] frame = TestFrames.WithCrc(0x01, 0x03, 0x04, 0x05, 0x41, 0x42, 0x43);

            (Config DeviceConfig, SerialConfig RS485Config) config = new(new(), new());

            Parser.ParseConfig(frame, ref config);

            Assert.Equal(string.Empty, config.DeviceConfig.Apn);
        }
    }

    internal static class TestFrames
    {
        /// <summary>
        /// Дописывает к кадру CRC16 в том же порядке, в котором его ожидает <see cref="ModbusRtuPacket"/>.
        /// </summary>
        public static byte[] WithCrc(params byte[] payload)
        {
            ushort crc = TMP.Work.CommunicatorPSDTU.Common.Utils.CRC.ModbusCrc16(payload);

            byte[] frame = new byte[payload.Length + 2];

            payload.CopyTo(frame, 0);

            frame[^2] = (byte)crc;
            frame[^1] = (byte)(crc >> 8);

            return frame;
        }
    }
}

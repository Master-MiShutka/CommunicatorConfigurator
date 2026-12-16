namespace TestProject
{
    using Microsoft.Extensions.Logging;
    using Microsoft.Extensions.Logging.Abstractions;
    using TMP.Work.CommunicatorPSDTU.Common.Builder;
    using TMP.Work.CommunicatorPSDTU.Common.Model;
    using TMP.Work.CommunicatorPSDTU.Common.Parser;

    public class RequestBuilderTests
    {
        private readonly FunctionsAnswerParser functionsAnswerParser;
        private readonly ILogger logger;

        public RequestBuilderTests()
        {
            var loggerFactory = LoggerFactory.Create(builder => builder.AddDebug());

            this.logger = loggerFactory.CreateLogger("Main");

            this.functionsAnswerParser = new FunctionsAnswerParser(this.logger);
        }

        [Fact]
        public void TestWriteDeviceConfigRequest1()
        {
            (Config DeviceConfig, SerialConfig RS485Config) config = new(new(), new());
            config.DeviceConfig.Apn = "apn.operator.cpm";
            config.DeviceConfig.Login = "vpn";
            config.DeviceConfig.Password = "admin12345";
            config.DeviceConfig.Port = 4001;
            config.DeviceConfig.WatchdogTimer = 10;
            config.RS485Config.Baudrate = RS485Baudrate.Rate9600;
            config.RS485Config.BitsCount = RS485Bits.Eight;
            config.RS485Config.Parity = RS485Parity.Odd;
            config.RS485Config.StopBitsCount = RS485StopBits.One;

            ArraySegment<byte> resultBytes = RequestBuilder.WriteDeviceConfigRequest(config.DeviceConfig, config.RS485Config, this.logger);

            string resultBytesAsHex = Convert.ToHexString(resultBytes);

            Assert.Equal("0110FC00000E2E1061706E2E6F70657261746F722E63706D0376706E0A3431383C3B646766616004343030310231300300020006EB5654", resultBytesAsHex);
        }

        [Fact]
        public void WriteDeviceConfigRequest_RealDeviceConfig_IsValidModbusFrame()
        {
            // Конфигурация, реально прочитанная с устройства 15.11.2025.
            (Config DeviceConfig, SerialConfig RS485Config) config = new(new(), new());
            config.DeviceConfig.Apn = "vmi.velcom.by";
            config.DeviceConfig.Login = string.Empty;
            config.DeviceConfig.Password = string.Empty;
            config.DeviceConfig.Port = 5002;
            config.DeviceConfig.WatchdogTimer = 60;
            config.RS485Config.Baudrate = RS485Baudrate.Rate9600;
            config.RS485Config.BitsCount = RS485Bits.Eight;
            config.RS485Config.Parity = RS485Parity.None;
            config.RS485Config.StopBitsCount = RS485StopBits.One;

            ArraySegment<byte> packet = RequestBuilder.WriteDeviceConfigRequest(config.DeviceConfig, config.RS485Config, this.logger);

            Assert.Equal(
                ModbusRtuPacketStatus.Success,
                TMP.Work.CommunicatorPSDTU.Common.Utils.PacketOfBytes.CheckModbusFunctionAndCrc(packet.AsSpan(), 0x10, this.logger));
        }

        [Fact]
        public void WriteDeviceConfigRequest_HasValidModbusCrcAndFunction()
        {
            (Config DeviceConfig, SerialConfig RS485Config) config = new(new(), new());
            config.DeviceConfig.Apn = "apn.operator.cpm";
            config.DeviceConfig.Login = "vpn";
            config.DeviceConfig.Password = "admin12345";
            config.DeviceConfig.Port = 4001;
            config.DeviceConfig.WatchdogTimer = 10;
            config.RS485Config.Baudrate = RS485Baudrate.Rate9600;
            config.RS485Config.BitsCount = RS485Bits.Eight;
            config.RS485Config.Parity = RS485Parity.Odd;
            config.RS485Config.StopBitsCount = RS485StopBits.One;

            ArraySegment<byte> packet = RequestBuilder.WriteDeviceConfigRequest(config.DeviceConfig, config.RS485Config, this.logger);

            Assert.Equal(
                ModbusRtuPacketStatus.Success,
                TMP.Work.CommunicatorPSDTU.Common.Utils.PacketOfBytes.CheckModbusFunctionAndCrc(packet.AsSpan(), 0x10, this.logger));
        }

        [Fact]
        public void TestWriteDeviceConfigRequestWithUnicodeData()
        {
            (Config DeviceConfig, SerialConfig RS485Config) config = new(new(), new());
            config.DeviceConfig.Apn = "apn.operator.cpm";
            config.DeviceConfig.Login = "vpn😒";
            config.DeviceConfig.Password = "admin12345";
            config.DeviceConfig.Port = 4001;
            config.DeviceConfig.WatchdogTimer = 10;
            config.RS485Config.Baudrate = RS485Baudrate.Rate9600;
            config.RS485Config.BitsCount = RS485Bits.Eight;
            config.RS485Config.Parity = RS485Parity.Odd;
            config.RS485Config.StopBitsCount = RS485StopBits.One;

            Assert.Throws<ArgumentException>(() => RequestBuilder.WriteDeviceConfigRequest(config.DeviceConfig, config.RS485Config, this.logger));
        }

        [Fact]
        public void TestWriteDeviceConfigRequestWithTooLongTextFields()
        {
            (Config DeviceConfig, SerialConfig RS485Config) config = new(new(), new());
            config.DeviceConfig.Apn = new string('a', 33);
            config.DeviceConfig.Login = new string('b', 17);
            config.DeviceConfig.Password = new string('c', 19);
            config.DeviceConfig.Port = 4001;
            config.DeviceConfig.WatchdogTimer = 10;
            config.RS485Config.Baudrate = RS485Baudrate.Rate9600;
            config.RS485Config.BitsCount = RS485Bits.Eight;
            config.RS485Config.Parity = RS485Parity.Odd;
            config.RS485Config.StopBitsCount = RS485StopBits.One;

            // Длины проверяются по атрибутам модели до формирования пакета.
            Assert.Throws<ArgumentException>(() => RequestBuilder.WriteDeviceConfigRequest(config.DeviceConfig, config.RS485Config, this.logger));
        }

        [Fact]
        public void TestWriteDeviceConfigRequestWithWrongWatchdog()
        {
            (Config DeviceConfig, SerialConfig RS485Config) config = new(new(), new());
            config.DeviceConfig.Apn = "apn";
            config.DeviceConfig.Login = "login";
            config.DeviceConfig.Password = "password";
            config.DeviceConfig.Port = 4001;
            config.DeviceConfig.WatchdogTimer = 200;
            config.RS485Config.Baudrate = RS485Baudrate.Rate9600;
            config.RS485Config.BitsCount = RS485Bits.Eight;
            config.RS485Config.Parity = RS485Parity.Odd;
            config.RS485Config.StopBitsCount = RS485StopBits.One;

            Assert.Throws<ArgumentException>(() => RequestBuilder.WriteDeviceConfigRequest(config.DeviceConfig, config.RS485Config, this.logger));
        }

        [Fact]
        public void TestWriteDeviceConfigRequestWithWrongTextField()
        {
            (Config DeviceConfig, SerialConfig RS485Config) config = new(new(), new());
            config.DeviceConfig.Apn = "";
            config.DeviceConfig.Login = "";
            config.DeviceConfig.Password = "";
            config.DeviceConfig.Port = 4001;
            config.DeviceConfig.WatchdogTimer = 10;
            config.RS485Config.Baudrate = RS485Baudrate.Rate9600;
            config.RS485Config.BitsCount = RS485Bits.Eight;
            config.RS485Config.Parity = RS485Parity.Odd;
            config.RS485Config.StopBitsCount = RS485StopBits.One;

            ArraySegment<byte> resultBytes = RequestBuilder.WriteDeviceConfigRequest(config.DeviceConfig, config.RS485Config, this.logger);

            string resultBytesAsHex = Convert.ToHexString(resultBytes);

            Assert.Equal("0110FC00000E11000000043430303102313003000200ABA796D0", resultBytesAsHex);
        }

        [Theory]
        [InlineData("0103260B76706E322E6D74732E62790376706E0A3226316C3127303E3F60043430303101360300000026B1")]
        public void TestWriteDeviceConfigRequest2(string bytesAsHexString)
        {
            byte[] configAsBytes = Convert.FromHexString(bytesAsHexString);

            (Config DeviceConfig, SerialConfig RS485Config) config = new(new(), new());

            this.functionsAnswerParser.ParseConfig(configAsBytes, ref config);

            ArraySegment<byte> resultBytes = RequestBuilder.WriteDeviceConfigRequest(config.DeviceConfig, config.RS485Config, this.logger);

            string resultBytesAsHex = Convert.ToHexString(resultBytes);

            Assert.Equal("0110FC00000E280B76706E322E6D74732E62790376706E0A3226316C3127303E3F600434303031013603000000E6ED5E14", resultBytesAsHex);
        }
    }
}

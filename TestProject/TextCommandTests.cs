namespace TestProject
{
    using TMP.Work.CommunicatorPSDTU.Common;
    using TMP.Work.CommunicatorPSDTU.Common.Model;
    using TMP.Work.CommunicatorPSDTU.Common.ViewModels;

    public class TextCommandResultTests
    {
        [Fact]
        public void Parse_Ok_ReturnsPayload()
        {
            TextCommandResult result = TextCommandResult.Parse("STATUS", "OK up=10s fw=2.0 rat=3G\r\n");

            Assert.True(result.IsSuccess);
            Assert.Equal("up=10s fw=2.0 rat=3G", result.Payload);
            Assert.Null(result.Error);
        }

        [Fact]
        public void Parse_Error_ReturnsReason()
        {
            TextCommandResult result = TextCommandResult.Parse("SET", "ERR bad_port\r\n");

            Assert.False(result.IsSuccess);
            Assert.Equal("bad_port", result.Error);
        }

        [Fact]
        public void Parse_Empty_ReturnsFailure()
        {
            TextCommandResult result = TextCommandResult.Parse("PING", "\r\n");

            Assert.False(result.IsSuccess);
            Assert.False(string.IsNullOrWhiteSpace(result.Error));
        }

        [Fact]
        public void Parse_MultilineLog_KeepsPayload()
        {
            TextCommandResult result = TextCommandResult.Parse("LOG 4", "OK\n[1] INF one\n[2] INF two\r\n");

            Assert.True(result.IsSuccess);
            Assert.Contains("[1] INF one", result.Payload);
            Assert.Contains("[2] INF two", result.Payload);
        }

        [Fact]
        public void Parse_RawResponse_IsSuccess()
        {
            TextCommandResult result = TextCommandResult.Parse("URCS", "+CPIN:,+CREG:\r\n");

            Assert.True(result.IsSuccess);
            Assert.Equal("+CPIN:,+CREG:", result.Payload);
        }
    }

    public class TextCommandFirmwareTests
    {
        [Fact]
        public void OldFirmware_IsNotTextCommandDevice()
        {
            Info info = new() { Name = "TMP DevLabs GPRS/LTE modem", FirmwareVersion = "01" };

            Assert.False(MainViewModel.IsTextCommandFirmware(info));
        }

        [Fact]
        public void NewFirmware_IsTextCommandDevice()
        {
            Info info = new() { Name = "TMP DevLabs GPRS/LTE modem", FirmwareVersion = "02" };

            Assert.True(MainViewModel.IsTextCommandFirmware(info));
        }

        [Fact]
        public void BareName_IsTextCommandDevice()
        {
            Info info = new() { Name = "TMP DevLabs modem", FirmwareVersion = string.Empty };

            Assert.True(MainViewModel.IsTextCommandFirmware(info));
        }

        [Fact]
        public void OtherDevice_IsNotTextCommandDevice()
        {
            Info info = new() { Name = "Some other modem", FirmwareVersion = "02" };

            Assert.False(MainViewModel.IsTextCommandFirmware(info));
        }
    }
}

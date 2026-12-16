namespace TestProject
{
    using TMP.Work.CommunicatorPSDTU.Common.Model;
    using TMP.Work.CommunicatorPSDTU.Common.Utils;

    public class IPAddressValidatorTests
    {
        [Theory]
        [InlineData("192.168.1.10", true)]
        [InlineData("0.0.0.0", true)]
        [InlineData("255.255.255.255", true)]
        [InlineData("192.168.1.256", false)]
        [InlineData("192.168.1.10:5000", false)]
        [InlineData(" 192.168.1.10", false)]
        [InlineData("192.168.1.10 ", false)]
        [InlineData("192.168.1", false)]
        [InlineData("1.2.3.4.5", false)]
        [InlineData("", false)]
        [InlineData("abc", false)]
        public void Validate_ReturnsExpectedResult(string input, bool expected)
        {
            (bool isValid, _) = IPAddressValidator.Validate(input);

            Assert.Equal(expected, isValid);
        }

        [Fact]
        public void Validate_EmptyValue_ReturnsErrorMessage()
        {
            (bool isValid, string error) = IPAddressValidator.Validate("");

            Assert.False(isValid);
            Assert.False(string.IsNullOrWhiteSpace(error));
        }
    }

    public class ModelEqualityTests
    {
        [Fact]
        public void Config_NullEqualsNull()
        {
            Config? left = null;
            Config? right = null;

            Assert.True(left == right);
            Assert.False(left != right);
        }

        [Fact]
        public void Config_EqualsByValues()
        {
            Config left = new() { Apn = "apn", Login = "login", Password = "password", Port = 4001, WatchdogTimer = 10 };
            Config right = new() { Apn = "apn", Login = "login", Password = "password", Port = 4001, WatchdogTimer = 10 };
            Config different = new() { Apn = "other", Login = "login", Password = "password", Port = 4001, WatchdogTimer = 10 };

            Assert.True(left == right);
            Assert.True(left.Equals(right));
            Assert.False(left == different);
        }

        [Fact]
        public void SerialConfig_EqualsByValues()
        {
            SerialConfig left = new() { Baudrate = RS485Baudrate.Rate9600, BitsCount = RS485Bits.Eight, Parity = RS485Parity.Odd, StopBitsCount = RS485StopBits.One };
            SerialConfig right = new() { Baudrate = RS485Baudrate.Rate9600, BitsCount = RS485Bits.Eight, Parity = RS485Parity.Odd, StopBitsCount = RS485StopBits.One };
            SerialConfig different = new() { Baudrate = RS485Baudrate.Rate115200, BitsCount = RS485Bits.Eight, Parity = RS485Parity.Odd, StopBitsCount = RS485StopBits.One };

            Assert.True(left == right);
            Assert.False(left == different);
        }
    }
}

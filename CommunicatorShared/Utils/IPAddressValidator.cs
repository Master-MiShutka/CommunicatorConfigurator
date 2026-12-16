namespace TMP.Work.CommunicatorPSDTU.Common.Utils
{
    using System.Globalization;

    public static class IPAddressValidator
    {
        /// <summary>
        /// Проверяет, что строка является корректным IPv4-адресом без порта и пробелов.
        /// </summary>
        /// <remarks>
        /// Порт в настройках не поддерживается: устройство всегда использует фиксированный порт
        /// <see cref="CommunicatorTcpClient.SETUP_PORT"/>, а <see cref="System.Net.Sockets.TcpClient"/>
        /// не принимает строку вида "192.168.1.10:5000" в качестве имени хоста.
        /// </remarks>
        public static (bool, string) Validate(string ipString)
        {
            if (string.IsNullOrWhiteSpace(ipString))
            {
                return new(false, Resources.ValidatingErrors.ValueCanNotBeEmpty);
            }

            (bool IsOk, string Error) invalid = new(false, Resources.ValidatingErrors.YouMustEnter4NumbersDividedByPeriod);

            // Пробелы по краям и внутри делают адрес неоднозначным (byte.TryParse их допускает).
            if (ipString != ipString.Trim())
            {
                return invalid;
            }

            string[] splitValues = ipString.Split('.');

            if (splitValues.Length != 4)
            {
                return invalid;
            }

            foreach (string part in splitValues)
            {
                if (part.Length is 0 or > 3)
                {
                    return invalid;
                }

                if (byte.TryParse(part, NumberStyles.None, CultureInfo.InvariantCulture, out _) == false)
                {
                    return invalid;
                }
            }

            return new(true, string.Empty);
        }
    }
}

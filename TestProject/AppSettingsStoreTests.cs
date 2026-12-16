namespace TestProject;

using Microsoft.Extensions.Logging.Abstractions;
using TMP.Work.CommunicatorPSDTU.Common;

public sealed class AppSettingsStoreTests
{
    [Fact]
    public void SaveAndLoadPreservesSettings()
    {
        string directory = Path.Combine(Path.GetTempPath(), nameof(AppSettingsStoreTests), Guid.NewGuid().ToString("N"));
        string filePath = Path.Combine(directory, "settings.json");

        try
        {
            AppSettings settings = new()
            {
                IpAddress = "192.168.1.100",
                NetStrengthCheckInterval = 250,
                RetryCount = 5,
                SendOrReceiveTimeout = 12,
            };

            AppSettingsStore.Save(settings, filePath);
            AppSettings loaded = AppSettingsStore.Load(NullLogger.Instance, filePath);

            Assert.Equal(settings.IpAddress, loaded.IpAddress);
            Assert.Equal(settings.NetStrengthCheckInterval, loaded.NetStrengthCheckInterval);
            Assert.Equal(settings.RetryCount, loaded.RetryCount);
            Assert.Equal(settings.SendOrReceiveTimeout, loaded.SendOrReceiveTimeout);
        }
        finally
        {
            if (Directory.Exists(directory))
            {
                Directory.Delete(directory, recursive: true);
            }
        }
    }
}

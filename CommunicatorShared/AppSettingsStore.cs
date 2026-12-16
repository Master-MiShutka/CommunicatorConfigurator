namespace TMP.Work.CommunicatorPSDTU.Common;

using Microsoft.Extensions.Logging;
using System.IO;
using System.Text;
using System.Text.Json;

public static class AppSettingsStore
{
    private static readonly JsonSerializerOptions SerializerOptions = new()
    {
        WriteIndented = true,
        DefaultIgnoreCondition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault,
    };

    public static string FilePath { get; } = GetFilePath();

    public static AppSettings Load(ILogger logger)
    {
        ArgumentNullException.ThrowIfNull(logger);

        if (File.Exists(FilePath))
        {
            try
            {
                string json = File.ReadAllText(FilePath, Encoding.UTF8);
                return JsonSerializer.Deserialize<AppSettings>(json, SerializerOptions) ?? new();
            }
            catch (Exception exception)
            {
                logger.LogError(exception, "Failed to read program settings from {FilePath}.", FilePath);
            }

            return new();
        }

        if (File.Exists(AppSettings.FileName))
        {
            try
            {
                string json = File.ReadAllText(AppSettings.FileName, Encoding.UTF8);
                AppSettings settings = JsonSerializer.Deserialize<AppSettings>(json, SerializerOptions) ?? new();

                Save(settings);

                return settings;
            }
            catch (Exception exception)
            {
                logger.LogError(exception, "Failed to migrate program settings from {LegacyFilePath}.", AppSettings.FileName);
            }
        }

        return new();
    }

    public static AppSettings Load(ILogger logger, string filePath)
    {
        ArgumentNullException.ThrowIfNull(logger);
        ArgumentException.ThrowIfNullOrWhiteSpace(filePath);

        if (File.Exists(filePath) == false)
        {
            return new();
        }

        try
        {
            string json = File.ReadAllText(filePath, Encoding.UTF8);
            return JsonSerializer.Deserialize<AppSettings>(json, SerializerOptions) ?? new();
        }
        catch (Exception exception)
        {
            logger.LogError(exception, "Failed to read program settings from {FilePath}.", filePath);
            return new();
        }
    }

    public static void Save(AppSettings settings)
    {
        ArgumentNullException.ThrowIfNull(settings);
        Save(settings, FilePath);
    }

    public static void Save(AppSettings settings, string filePath)
    {
        ArgumentNullException.ThrowIfNull(settings);
        ArgumentException.ThrowIfNullOrWhiteSpace(filePath);

        string directory = Path.GetDirectoryName(filePath)!;
        Directory.CreateDirectory(directory);

        string json = JsonSerializer.Serialize(settings, SerializerOptions);
        string temporaryPath = filePath + ".tmp";

        File.WriteAllText(temporaryPath, json, Encoding.UTF8);
        File.Move(temporaryPath, filePath, overwrite: true);
    }

    private static string GetFilePath()
    {
        string appData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);

        if (string.IsNullOrWhiteSpace(appData))
        {
            appData = AppContext.BaseDirectory;
        }

        return Path.Combine(appData, "TMP Devlabs", "CommunicatorConfigurator", AppSettings.FileName);
    }
}

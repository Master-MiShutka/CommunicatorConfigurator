namespace TMP.Work.CommunicatorPSDTU.Common;

using System.ComponentModel;
using System.Globalization;
using PropertyChanged.SourceGenerator;
using TMP.Work.CommunicatorPSDTU.Common.Utils;

public partial class AppSettings : CommunityToolkit.Mvvm.ComponentModel.ObservableObject, IDataErrorInfo
{
    public const string FileName = "CommunicatorPSDTUAppSettings.json";

    private const string Falback_language = "en";

    [System.Text.Json.Serialization.JsonIgnore]
    [PropertyChanged.SourceGenerator.PropertyAttribute("System.Text.Json.Serialization.JsonIgnore")]
    [Notify] private bool hasError;

    [Notify] private bool appUseFluentTheme;
    [Notify] private string? appLanguage;

    [System.Text.Json.Serialization.JsonIgnore]
    [PropertyChanged.SourceGenerator.PropertyAttribute("System.Text.Json.Serialization.JsonIgnore")]
    [Notify] private CultureInfo? selectedCultureInfo;

    /// <summary>
    /// Ip адрес для подключения
    /// </summary>
    [Notify] private string ipAddress = string.Empty;

    /// <summary>
    /// Интервал проверки уровня сигнала, мс
    /// </summary>
    [Notify] private ushort netStrengthCheckInterval = 1_000;

    /// <summary>
    /// Пауза между попытками, мс
    /// </summary>
    [Notify] private ushort delayBetweenRetries = 1_000;

    /// <summary>
    /// Количество попыток
    /// </summary>
    [Notify] private ushort retryCount = 3;

    /// <summary>
    /// Таймаут ожидания ответа, секунд
    /// </summary>
    [Notify] private ushort sendOrReceiveTimeout = 30;

    /// <summary>
    /// Таймаут ожидания соединения, секунд
    /// </summary>
    [Notify] private ushort connectionWaitTimeout = 30;

    private void OnAppUseFluentThemeChanged()
    {
        if (System.Windows.Application.Current is null)
        {
            return;
        }

#pragma warning disable WPF0001 // Type is for evaluation purposes only and is subject to change or removal in future updates. Suppress this diagnostic to proceed.
        System.Windows.Application.Current.ThemeMode = this.AppUseFluentTheme ? System.Windows.ThemeMode.System : System.Windows.ThemeMode.None;
#pragma warning restore WPF0001 // Type is for evaluation purposes only and is subject to change or removal in future updates. Suppress this diagnostic to proceed.
    }

    private void OnSelectedCultureInfoChanged()
    {
        this.AppLanguage = this.SelectedCultureInfo?.Name ?? Falback_language;
    }

    private void OnAppLanguageChanged()
    {
        string language = string.IsNullOrWhiteSpace(this.AppLanguage) ? Falback_language : this.AppLanguage;

        if (string.Equals(this.AppLanguage, language, StringComparison.Ordinal) == false)
        {
            // Приведение значения запускает этот же обработчик повторно.
            this.AppLanguage = language;

            return;
        }

        CultureInfo cultureInfo;

        try
        {
            cultureInfo = CultureInfo.GetCultureInfo(language);
        }
        catch (CultureNotFoundException)
        {
            this.AppLanguage = Falback_language;

            return;
        }

        if (Resources.CultureResources.SupportedCultures.Contains(cultureInfo) == false)
        {
            if (string.Equals(language, Falback_language, StringComparison.OrdinalIgnoreCase))
            {
                // Даже язык по умолчанию недоступен — не зацикливаемся, оставляем текущую культуру.
                return;
            }

            this.AppLanguage = Falback_language;

            return;
        }

        try
        {
            Resources.CultureResources.ChangeCulture(cultureInfo);

            CultureInfo.DefaultThreadCurrentCulture = cultureInfo;
            CultureInfo.DefaultThreadCurrentUICulture = cultureInfo;

            Thread.CurrentThread.CurrentUICulture = cultureInfo;
            Thread.CurrentThread.CurrentCulture = cultureInfo;

            this.SelectedCultureInfo = cultureInfo;

            this.OnPropertyChanged(nameof(this.IpAddressValidationError));
        }
        catch (Exception e)
        {
            // Смена языка не должна ронять приложение; ошибка видна только в отладчике.
            System.Diagnostics.Debug.WriteLine($"Failed to change culture to '{language}': {e}");
        }
    }

    [System.Text.Json.Serialization.JsonIgnore]
    public string Error { get; } = string.Empty;

    [System.Text.Json.Serialization.JsonIgnore]
    public string IpAddressValidationError => this[nameof(this.IpAddress)];

    public string this[string columnName] => this.GetValidationError(columnName);

    private string GetValidationError(string columnName)
    {
        string error = string.Empty;

        switch (columnName)
        {
            case nameof(this.IpAddress):
                (bool isOk, string ipError) = IPAddressValidator.Validate(this.IpAddress);

                if (isOk == false)
                {
                    error = ipError;
                }

                break;

            default:
                // Обработка ошибок для свойства
                break;
        }

        return error;
    }

    private void OnIpAddressChanged()
    {
        this.HasError = string.IsNullOrEmpty(this.GetValidationError(nameof(this.IpAddress))) == false;

        this.OnPropertyChanged(nameof(this.IpAddressValidationError));
    }
}

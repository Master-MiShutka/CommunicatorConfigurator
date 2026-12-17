namespace TMP.Work.CommunicatorPSDTU.Common.ViewModels
{
    using System;
    using System.Collections.Generic;
    using System.Collections.ObjectModel;
    using System.ComponentModel;
    using System.ComponentModel.DataAnnotations;
    using System.Globalization;
    using System.IO;
    using System.Text;
    using System.Text.Encodings.Web;
    using System.Text.Json;
    using System.Threading;
    using System.Threading.Tasks;
    using System.Windows.Threading;
    using Microsoft.Extensions.Logging;
    using PropertyChanged.SourceGenerator;
    using TMP.Work.CommunicatorPSDTU.Common;
    using TMP.Work.CommunicatorPSDTU.Common.Model;

    public sealed partial class MainViewModel : CommunityToolkit.Mvvm.ComponentModel.ObservableObject, IDisposable
    {
        private enum MainViewModelState
        {
            Ready,
            Connecting,
            Connected,
            Cancelling,
            CheckingDevice,
            CheckingDevices
        }

        private static readonly JsonSerializerOptions JsonOptions = new()
        {
            WriteIndented = true,
            Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
        };

        private readonly ILogger logger;

        [Notify(get: Getter.Private, set: Setter.Private)] private MainViewModelState state;

        /// <summary>
        /// Флаг, указывающий на выполнение операции
        /// </summary>
        [Notify(set: Setter.Private)] private bool isBusy;

        /// <summary>
        /// Флаг показа полосы прогресса фонового чтения данных.
        /// </summary>
        [Notify(set: Setter.Private)] private bool isBackgroundReadActive;

        /// <summary>
        /// Прогресс фонового чтения данных в процентах.
        /// </summary>
        [Notify(set: Setter.Private)] private double backgroundReadProgress;

        private int backgroundReadOperation;

        /// <summary>
        /// Флаг, указывающий на состояние подключения
        /// </summary>
        [Notify(set: Setter.Private)] private bool isConnected;

        [Notify(set: Setter.Private)] private Model.Info? deviceInfo;
        [Notify(set: Setter.Private)] private Model.NetworkConfig? deviceNetworkConfig;
        [Notify(set: Setter.Private)] private byte deviceNetLevel;
        [Notify(set: Setter.Private)] private string deviceNetMode = string.Empty;
        [Notify(set: Setter.Private)] private Model.Config? deviceConfig;
        [Notify(set: Setter.Private)] private Model.SerialConfig? deviceRs485Config;

        [Notify(set: Setter.Private)] private Model.Config? newDeviceConfig;
        [Notify(set: Setter.Private)] private Model.SerialConfig? newRs485Config;


        [Notify(set: Setter.Private)] private INotifyPropertyChanged? dialog;

        [Notify(set: Setter.Private)] private string? checkingDevicesState;

        /// <summary>
        /// Список устройств для проверки
        /// </summary>
        [Notify(set: Setter.Private)]
        private ObservableCollection<Model.Device> devices = [];

        private System.Threading.Timer? netLevelCheckTimer;

        private CancellationTokenSource? cancellationTokenSource;

        private ConnectingViewModel? connectingViewModel;

        private CommunicatorTcpClient? communicatorTcpClient;

        [Notify(set: Setter.Private)] private bool isDevicesChecking, isDevicesChecked;

        private readonly Dispatcher uiDispatcher;

        private int isCheckNetworkModeAndLevel;

        /// <summary>
        /// Устройство поддерживает текстовые команды служебного канала.
        /// </summary>
        [Notify(set: Setter.Private)] private bool isTextCommandDevice;

        [Notify(set: Setter.Private)] private string textStatus = string.Empty;
        [Notify(set: Setter.Private)] private string textDiag = string.Empty;
        [Notify(set: Setter.Private)] private string textCounters = string.Empty;
        [Notify(set: Setter.Private)] private string textConfig = string.Empty;
        [Notify(set: Setter.Private)] private string textServer = string.Empty;
        [Notify(set: Setter.Private)] private string textBbox = string.Empty;
        [Notify(set: Setter.Private)] private string textStack = string.Empty;
        [Notify(set: Setter.Private)] private string textUart = string.Empty;
        [Notify(set: Setter.Private)] private string textCell = string.Empty;
        [Notify(set: Setter.Private)] private string textPins = string.Empty;
        [Notify(set: Setter.Private)] private string textLog = string.Empty;
        [Notify(set: Setter.Private)] private string textUrcLog = string.Empty;
        [Notify(set: Setter.Private)] private string textUrcs = string.Empty;
        [Notify(set: Setter.Private)] private string textConnectionStatus = string.Empty;

        [Notify(set: Setter.Private)]
        private Model.DiagnosticValueStatus textConnectionStatusKind = Model.DiagnosticValueStatus.Normal;

        public ObservableCollection<Model.DiagnosticSection> DiagnosticLeftSections { get; } = [];

        public ObservableCollection<Model.DiagnosticSection> DiagnosticCenterSections { get; } = [];

        public ObservableCollection<Model.DiagnosticSection> DiagnosticRightSections { get; } = [];

        [Notify] private string commandInput = string.Empty;
        [Notify(set: Setter.Private)] private string commandOutput = string.Empty;

        private System.Threading.Timer? textCommandTimer;

        private int isTextCommandPollRunning;

        private int textCommandPollCounter;

        private int textPollingGeneration;

        private const int TextCommandPollIntervalMs = 2_000;

        private static readonly string[] TextDiagnosticsCommands =
        [
            "STATUS",
            "DIAG",
            "COUNTERS",
            "CONFIG",
            "SERVER",
            "CELL",
            "BBOX",
            "STACK",
            "UART",
            "PINS",
            "LOG 4",
            "URCLOG",
            "URCS",
        ];

        public MainViewModel(ILogger logger)
        {
            this.logger = logger ?? throw new ArgumentNullException(nameof(logger));
            this.logger.LogTrace("MainViewModel ctor");

            this.uiDispatcher = System.Windows.Application.Current?.Dispatcher ?? Dispatcher.CurrentDispatcher;

            this.Settings = AppSettingsStore.Load(this.logger);

            this.Settings.PropertyChanged += this.Settings_PropertyChanged;

            CultureInfo cultureInfo = CultureInfo.CurrentUICulture;

            if (string.IsNullOrEmpty(this.Settings.AppLanguage) == false)
            {
                try
                {
                    cultureInfo = new(this.Settings.AppLanguage);
                }
                catch (CultureNotFoundException)
                {
                    cultureInfo = CultureInfo.CurrentUICulture;
                }
            }

            if (Common.Resources.CultureResources.SupportedCultures.Contains(cultureInfo))
            {
                this.Settings.AppLanguage = cultureInfo.Name;
            }

            this.State = MainViewModelState.Ready;
        }

        #region Private methods

        private void InvokeOnUiThread(Action action)
        {
            if (this.uiDispatcher.CheckAccess())
            {
                action();
            }
            else
            {
                this.uiDispatcher.Invoke(action);
            }
        }

        private int StartBackgroundRead()
        {
            int operation = Interlocked.Increment(ref this.backgroundReadOperation);

            this.InvokeOnUiThread(() =>
            {
                if (operation == Volatile.Read(ref this.backgroundReadOperation))
                {
                    this.IsBackgroundReadActive = true;
                    this.BackgroundReadProgress = 0;
                }
            });

            return operation;
        }

        private void ReportBackgroundRead(int operation, double progress)
        {
            this.InvokeOnUiThread(() =>
            {
                if (operation == Volatile.Read(ref this.backgroundReadOperation))
                {
                    this.BackgroundReadProgress = Math.Clamp(progress, 0d, 100d);
                }
            });
        }

        private void FinishBackgroundRead(int operation)
        {
            this.InvokeOnUiThread(() =>
            {
                if (operation == Volatile.Read(ref this.backgroundReadOperation))
                {
                    this.IsBackgroundReadActive = false;
                    this.BackgroundReadProgress = 0;
                }
            });
        }

        private void CancelBackgroundRead()
        {
            Interlocked.Increment(ref this.backgroundReadOperation);

            this.InvokeOnUiThread(() =>
            {
                this.IsBackgroundReadActive = false;
                this.BackgroundReadProgress = 0;
            });
        }

        private void Settings_PropertyChanged(object? sender, PropertyChangedEventArgs e)
        {
            if (e.PropertyName == nameof(AppSettings.AppLanguage))
            {
                this.OnPropertyChanged(nameof(this.Message));
                this.OnPropertyChanged(nameof(this.ConnectCommandHeader));
                this.OnPropertyChanged(nameof(this.DeviceInfoHeader));
                this.OnPropertyChanged(nameof(this.BackgroundReadHeader));
                this.OnPropertyChanged(nameof(this.SaveDiagnosticsHeader));
                this.OnPropertyChanged(nameof(this.SaveDiagnosticsTooltip));

                if (this.DiagnosticLeftSections.Count > 0
                    || this.DiagnosticCenterSections.Count > 0
                    || this.DiagnosticRightSections.Count > 0)
                {
                    this.RebuildDiagnosticsTables();
                }
            }

            if (e.PropertyName == nameof(AppSettings.NetStrengthCheckInterval) && this.netLevelCheckTimer is not null)
            {
                this.netLevelCheckTimer.Change(
                    dueTime: TimeSpan.Zero,
                    period: TimeSpan.FromMilliseconds(Math.Max(1, (int)this.Settings.NetStrengthCheckInterval)));
            }

            if (e.PropertyName == nameof(AppSettings.IpAddress))
            {
                this.ConnectCommand.NotifyCanExecuteChanged();
            }
        }

        private void OnStateChanged()
        {
            switch (this.state)
            {
                case MainViewModelState.Ready:
                    this.IsConnected = false;

                    this.CancelBackgroundRead();
                    this.DisposeNetLevelCheckTimer();
                    this.StopTextCommandPolling();
                    this.CloseAndDisposeClient();
                    this.DisposeConnectingViewModel();

                    this.IsTextCommandDevice = false;
                    this.TextConnectionStatus = string.Empty;
                    this.textConnectionStatusKind = Model.DiagnosticValueStatus.Normal;
                    this.DiagnosticLeftSections.Clear();
                    this.DiagnosticCenterSections.Clear();
                    this.DiagnosticRightSections.Clear();
                    this.CheckingDevicesState = null;

                    this.NotifyListCommandsCanExecuteChanged();

                    break;

                case MainViewModelState.Connecting:

                    this.IsBusy = true;
                    this.OnPropertyChanged(nameof(this.IsReady));

                    this.IsConnected = false;
                    this.IsTextCommandDevice = false;
                    this.StopTextCommandPolling();

                    this.DeviceConfig = null;
                    this.DeviceRs485Config = null;
                    this.NewDeviceConfig = null;
                    this.NewRs485Config = null;
                    this.DeviceInfo = null;
                    this.DeviceNetLevel = 0;
                    this.DeviceNetMode = string.Empty;
                    this.DeviceNetworkConfig = null;

                    break;

                case MainViewModelState.Connected:
                    this.IsConnected = true;

                    // Диалог подключения больше не нужен: его таймер должен быть остановлен.
                    this.DisposeConnectingViewModel();

                    break;

                case MainViewModelState.Cancelling:
                    break;

                case MainViewModelState.CheckingDevice:
                    break;

                case MainViewModelState.CheckingDevices:

                    this.IsDevicesChecking = true;

                    this.NotifyListCommandsCanExecuteChanged();

                    this.IsConnected = false;

                    this.DisposeNetLevelCheckTimer();
                    this.StopTextCommandPolling();
                    this.CloseAndDisposeClient();
                    this.IsTextCommandDevice = false;

                    break;

                default:
                    break;
            }

            this.OnPropertyChanged(nameof(this.ConnectCommandHeader));
            this.OnPropertyChanged(nameof(this.Message));

            this.InvokeOnUiThread(this.ConnectCommand.NotifyCanExecuteChanged);
            this.InvokeOnUiThread(this.SaveDeviceConfigCommand.NotifyCanExecuteChanged);
            this.NotifyTextCommandsCanExecuteChanged();
            this.InvokeOnUiThread(this.SaveDiagnosticsCommand.NotifyCanExecuteChanged);
        }

        private void NotifyTextCommandsCanExecuteChanged()
        {
            this.InvokeOnUiThread(() =>
            {
                this.RunTextCommandCommand.NotifyCanExecuteChanged();
                this.RefreshTextCommandsCommand.NotifyCanExecuteChanged();
                this.RestartModemCommand.NotifyCanExecuteChanged();
            });
        }

        private void DisposeNetLevelCheckTimer()
        {
            this.netLevelCheckTimer?.Dispose();
            this.netLevelCheckTimer = null;
        }

        internal static bool IsTextCommandFirmware(Model.Info? info)
        {
            if (info is null || string.IsNullOrWhiteSpace(info.Name))
            {
                return false;
            }

            if (info.Name.Contains("TMP DevLabs", StringComparison.OrdinalIgnoreCase) == false
                || info.Name.Contains("modem", StringComparison.OrdinalIgnoreCase) == false)
            {
                return false;
            }

            // Текстовый канал появился в прошивке 2.0. Если версия не указана,
            // ориентируемся на строку идентификации устройства.
            if (string.IsNullOrWhiteSpace(info.FirmwareVersion))
            {
                return true;
            }

            if (int.TryParse(info.FirmwareVersion, NumberStyles.Integer, CultureInfo.InvariantCulture, out int version) == false)
            {
                return true;
            }

            return version >= 2;
        }

        private async Task<bool> TryEnableTextCommandsAsync(CommunicatorTcpClient client)
        {
            TextCommandResult ping = await client.ExecuteTextCommandAsync("PING");

            bool isAvailable = ping.IsSuccess
                && ping.Payload.Contains("pong", StringComparison.OrdinalIgnoreCase);

            if (isAvailable == false)
            {
                this.logger.LogWarning(
                    "Text command channel is not available: {Error}",
                    ping.Error ?? ping.Response);
            }

            return isAvailable;
        }

        private void StartTextCommandPolling()
        {
            this.StopTextCommandPolling();

            if (this.IsTextCommandDevice == false)
            {
                return;
            }

            // Проверка текстового канала не должна задерживать подключение:
            // PING выполняется в фоне уже после перехода в Connected.
            int generation = Interlocked.Increment(ref this.textPollingGeneration);

            _ = Task.Run(() => this.ProbeTextChannelAndStartPollingAsync(generation));
        }

        private void SetTextConnectionStatus(
            string value,
            Model.DiagnosticValueStatus status = Model.DiagnosticValueStatus.Normal)
        {
            this.InvokeOnUiThread(() =>
            {
                this.TextConnectionStatus = value;
                this.textConnectionStatusKind = status;
                this.RebuildDiagnosticsTables();
            });
        }

        private bool IsCurrentTextSession(CommunicatorTcpClient client, int generation)
        {
            return generation == Volatile.Read(ref this.textPollingGeneration)
                && ReferenceEquals(this.communicatorTcpClient, client)
                && this.State == MainViewModelState.Connected
                && this.IsTextCommandDevice;
        }

        private async Task ProbeTextChannelAndStartPollingAsync(int generation)
        {
            CommunicatorTcpClient? client = this.communicatorTcpClient;

            if (client is null || this.IsCurrentTextSession(client, generation) == false)
            {
                return;
            }

            this.SetTextConnectionStatus(Resources.UI_strings.Diagnostics_connection_checking, Model.DiagnosticValueStatus.Warning);

            try
            {
                if (await client.EnsureTextSessionAsync().ConfigureAwait(false) == false)
                {
                    if (this.IsCurrentTextSession(client, generation))
                    {
                        this.SetTextConnectionStatus(Resources.UI_strings.Diagnostics_connection_lost, Model.DiagnosticValueStatus.Error);
                    }

                    return;
                }

                if (this.IsCurrentTextSession(client, generation) == false)
                {
                    return;
                }

                bool isAvailable = await this.TryEnableTextCommandsAsync(client).ConfigureAwait(false);

                if (this.IsCurrentTextSession(client, generation) == false)
                {
                    return;
                }

                if (isAvailable == false)
                {
                    // Не запускаем циклический reconnect, если канал команд
                    // действительно недоступен: это мешает бинарным операциям.
                    this.SetTextConnectionStatus(Resources.UI_strings.Diagnostics_connection_lost, Model.DiagnosticValueStatus.Error);
                    return;
                }

                this.SetTextConnectionStatus(Resources.UI_strings.Diagnostics_connection_ok, Model.DiagnosticValueStatus.Good);

                this.textCommandTimer = new System.Threading.Timer(
                    callback: this.TextCommandPollTimerCallback,
                    state: generation,
                    dueTime: TimeSpan.FromMilliseconds(TextCommandPollIntervalMs),
                    period: TimeSpan.FromMilliseconds(TextCommandPollIntervalMs));
            }
            catch (OperationCanceledException)
            {
                this.logger.LogTrace("Text command channel probe cancelled.");
            }
            catch (Exception e)
            {
                this.logger.LogError(e, "Text command channel probe failed.");

                if (this.IsCurrentTextSession(client, generation))
                {
                    this.SetTextConnectionStatus(Resources.UI_strings.Diagnostics_connection_lost, Model.DiagnosticValueStatus.Error);
                }
            }
        }

        private void StopTextCommandPolling()
        {
            Interlocked.Increment(ref this.textPollingGeneration);
            this.textCommandTimer?.Dispose();
            this.textCommandTimer = null;

            Volatile.Write(ref this.isTextCommandPollRunning, 0);
        }

        private void TextCommandPollTimerCallback(object? state)
        {
            int generation = state is int value ? value : 0;

            if (generation != Volatile.Read(ref this.textPollingGeneration))
            {
                return;
            }

            if (Interlocked.Exchange(ref this.isTextCommandPollRunning, 1) == 1)
            {
                return;
            }

            _ = Task.Run(async () =>
            {
                CommunicatorTcpClient? client = null;

                try
                {
                    client = this.communicatorTcpClient;

                    if (client is null
                        || client.Connected == false
                        || this.IsCurrentTextSession(client, generation) == false)
                    {
                        return;
                    }

                    this.SetTextConnectionStatus("PING...", Model.DiagnosticValueStatus.Warning);

                    if (await client.EnsureTextSessionAsync().ConfigureAwait(false) == false)
                    {
                        if (this.IsCurrentTextSession(client, generation))
                        {
                            this.SetTextConnectionStatus(Resources.UI_strings.Diagnostics_connection_lost, Model.DiagnosticValueStatus.Error);
                        }

                        return;
                    }

                    if (this.IsCurrentTextSession(client, generation) == false)
                    {
                        return;
                    }

                    TextCommandResult ping = await client.ExecuteTextCommandAsync("PING").ConfigureAwait(false);

                    if (this.IsCurrentTextSession(client, generation) == false)
                    {
                        return;
                    }

                    if (ping.IsSuccess == false
                        || ping.Payload.Contains("pong", StringComparison.OrdinalIgnoreCase) == false)
                    {
                        this.SetTextConnectionStatus(Resources.UI_strings.Diagnostics_connection_lost, Model.DiagnosticValueStatus.Error);

                        this.logger.LogWarning("Diagnostics PING failed: {Error}", ping.Error ?? ping.Response);

                        // Следующая попытка начнёт новую текстовую сессию.
                        client.InvalidateTextSession();

                        return;
                    }

                    this.SetTextConnectionStatus(Resources.UI_strings.Diagnostics_connection_ok, Model.DiagnosticValueStatus.Good);

                    int counter = Interlocked.Increment(ref this.textCommandPollCounter);

                    string[] pollCommands =
                    [
                        "STATUS",
                        "DIAG",
                        "COUNTERS",
                        "SERVER",
                        "BBOX",
                        "STACK",
                        "UART",
                    ];

                    string command = pollCommands[(counter - 1) % pollCommands.Length];

                    this.SetTextConnectionStatus($"{command}...", Model.DiagnosticValueStatus.Warning);

                    TextCommandResult result = await client.ExecuteTextCommandAsync(command).ConfigureAwait(false);

                    if (this.IsCurrentTextSession(client, generation) == false)
                    {
                        return;
                    }

                    this.ApplyTextCommandResult(command, result);
                    this.ApplyDiagnosticsSignalFields(command, result);

                    if (result.IsSuccess == false)
                    {
                        if (string.IsNullOrEmpty(result.Response))
                        {
                            // Транспортный сбой: ответа нет, сессию нужно пересоздать.
                            this.SetTextConnectionStatus(Resources.UI_strings.Diagnostics_connection_lost, Model.DiagnosticValueStatus.Error);
                            client.InvalidateTextSession();
                        }
                        else
                        {
                            // ERR ... — это ответ устройства, связь при этом жива.
                            this.SetTextConnectionStatus(Resources.UI_strings.Diagnostics_connection_ok, Model.DiagnosticValueStatus.Good);
                        }

                        this.logger.LogWarning("Diagnostics command {Command} returned error: {Error}", command, result.Error);
                    }
                    else
                    {
                        this.SetTextConnectionStatus(Resources.UI_strings.Diagnostics_connection_ok, Model.DiagnosticValueStatus.Good);
                    }
                }
                catch (Exception e)
                {
                    if (client is not null && this.IsCurrentTextSession(client, generation))
                    {
                        this.SetTextConnectionStatus(Resources.UI_strings.Diagnostics_connection_lost, Model.DiagnosticValueStatus.Error);
                    }

                    this.logger.LogError(e, "Text command polling failed.");
                }
                finally
                {
                    if (generation == Volatile.Read(ref this.textPollingGeneration))
                    {
                        Volatile.Write(ref this.isTextCommandPollRunning, 0);
                    }
                }
            });
        }

        private async Task RefreshTextDiagnosticsCoreAsync(CommunicatorTcpClient client)
        {
            foreach (string command in TextDiagnosticsCommands)
            {
                TextCommandResult result = await client.ExecuteTextCommandAsync(command).ConfigureAwait(false);

                this.ApplyTextCommandResult(command, result);

                if (result.IsSuccess == false)
                {
                    this.AppendCommandOutput($"{command}: {result.Error}");
                }
            }
        }

        private void ApplyDiagnosticsSignalFields(string command, TextCommandResult result)
        {
            if (result.IsSuccess == false)
            {
                return;
            }

            int space = command.IndexOf(' ');
            string keyword = (space < 0 ? command : command[..space]).ToUpperInvariant();

            if (keyword is not ("STATUS" or "DIAG"))
            {
                return;
            }

            string? mode = null;
            byte? level = null;

            foreach (string token in result.Payload.Split(' ', StringSplitOptions.RemoveEmptyEntries))
            {
                if (token.StartsWith("rat=", StringComparison.OrdinalIgnoreCase))
                {
                    mode = token[4..].ToUpperInvariant() switch
                    {
                        "LTE" => "4G",
                        "3G" => "3G",
                        "2G" => "2G",
                        _ => token[4..],
                    };
                }
                else if (token.StartsWith("sql=", StringComparison.OrdinalIgnoreCase)
                         && byte.TryParse(token[4..], NumberStyles.Integer, CultureInfo.InvariantCulture, out byte parsedLevel)
                         && parsedLevel <= 31)
                {
                    level = parsedLevel;
                }
            }

            if (mode is null && level is null)
            {
                return;
            }

            this.InvokeOnUiThread(() =>
            {
                if (mode is not null)
                {
                    this.DeviceNetMode = mode;
                }

                if (level is not null)
                {
                    this.DeviceNetLevel = level.Value;
                }
            });

            this.RebuildDiagnosticsTables();
        }

        private void ApplyTextCommandResult(string command, TextCommandResult result)
        {
            string value = result.IsSuccess ? result.Payload : $"ERR: {result.Error}";

            int space = command.IndexOf(' ');
            string keyword = (space < 0 ? command : command[..space]).ToUpperInvariant();

            switch (keyword)
            {
                case "STATUS":
                    this.TextStatus = value;
                    break;
                case "DIAG":
                    this.TextDiag = value;
                    break;
                case "COUNTERS":
                    this.TextCounters = value;
                    break;
                case "CONFIG":
                    this.TextConfig = value;
                    break;
                case "SERVER":
                    this.TextServer = value;
                    break;
                case "BBOX":
                    this.TextBbox = value;
                    break;
                case "STACK":
                    this.TextStack = value;
                    break;
                case "UART":
                    this.TextUart = value;
                    break;
                case "CELL":
                    this.TextCell = value;
                    break;
                case "PINS":
                    this.TextPins = value;
                    break;
                case "LOG":
                    this.TextLog = value;
                    break;
                case "URCLOG":
                    this.TextUrcLog = value;
                    break;
                case "URCS":
                    this.TextUrcs = value;
                    break;
                default:
                    break;
            }

            this.RebuildDiagnosticsTables();
        }

        private void RebuildDiagnosticsTables()
        {
            List<KeyValuePair<string, string>> status = ParseTokens(this.TextStatus);
            List<KeyValuePair<string, string>> diag = ParseTokens(
                (this.TextDiag ?? string.Empty)
                    .Replace("/mp=", " mp=", StringComparison.OrdinalIgnoreCase)
                    .Replace("/pb=", " pb=", StringComparison.OrdinalIgnoreCase));
            List<KeyValuePair<string, string>> counters = ParseTokens(this.TextCounters);
            List<KeyValuePair<string, string>> server = ParseTokens(this.TextServer);
            List<KeyValuePair<string, string>> bbox = ParseTokens(this.TextBbox);
            List<KeyValuePair<string, string>> stack = ParseTokens(this.TextStack);
            (List<KeyValuePair<string, string>> uartRs485, List<KeyValuePair<string, string>> uartModem) = SplitUart(this.TextUart);

            string connectionText = string.IsNullOrWhiteSpace(this.TextConnectionStatus)
                ? DiagnosticText.Translate("нет данных")
                : this.TextConnectionStatus;

            Model.DiagnosticValueStatus connectionStatus = string.IsNullOrWhiteSpace(this.TextConnectionStatus)
                ? Model.DiagnosticValueStatus.Warning
                : this.textConnectionStatusKind;

            string mode = !string.IsNullOrWhiteSpace(this.DeviceNetMode)
                ? this.DeviceNetMode
                : NormalizeMode(GetToken(status, "rat")) ?? "—";

            string level = this.DeviceNetLevel > 0
                ? $"{this.DeviceNetLevel} / 31"
                : GetToken(diag, "sql") is { } sql
                    ? $"{sql} / 31"
                    : "—";

            string rssi = GetToken(status, "rssi") ?? GetToken(diag, "rssi") ?? "—";
            if (rssi != "—" && rssi.EndsWith("dBm", StringComparison.OrdinalIgnoreCase) == false)
            {
                rssi += " dBm";
            }

            string diagText = string.IsNullOrWhiteSpace(this.TextDiag)
                ? DiagnosticText.Translate("нет данных")
                : this.TextDiag.StartsWith("ERR", StringComparison.OrdinalIgnoreCase)
                    ? DiagnosticText.Translate("нет ответа")
                    : "OK";

            Model.DiagnosticValueStatus diagStatus = diagText == "OK"
                ? Model.DiagnosticValueStatus.Good
                : Model.DiagnosticValueStatus.Warning;

            List<Model.DiagnosticSection> left =
            [
                Section(
                    "СОСТОЯНИЕ",
                    Item("Связь / PING", connectionText, connectionStatus),
                    Item("Режим сети", mode),
                    Item("Уровень сигнала", level),
                    Item("RSSI", rssi),
                    Item("IP-адрес", GetToken(status, "ip") ?? GetToken(diag, "ip") ?? "—"),
                    Item("Время работы", FormatUptime(GetToken(status, "up"))),
                    Item("Клиент", GetToken(status, "client") ?? "—"),
                    Item("DIAG", diagText, diagStatus)),
                Section(
                    "УСТРОЙСТВО",
                    Item("Модель", this.DeviceInfo?.Name ?? "—"),
                    Item("Прошивка", this.FormatFirmware()),
                    Item("Последний сброс", GetToken(counters, "last") ?? "—")),
                Section(
                    "ДИАГНОСТИКА",
                    Item("Состояние модема", GetToken(diag, "modem") ?? "—"),
                    Item("Регистрация", FormatOnOff(GetToken(diag, "reg", 0))),
                    Item("Качество сигнала (CSQ)", GetToken(diag, "sql") ?? "—"),
                    Item("Загрузок модема", GetToken(diag, "boot") ?? "—"),
                    Item("Активаций PDP", GetToken(diag, "dial") ?? "—"),
                    Item("Потерь PDP", GetToken(diag, "pdp") ?? "—"),
                    Item("Потерь регистрации", GetToken(diag, "reg", 1) ?? "—"),
                    Item("Сокетов открыто / закрыто", GetToken(diag, "sock") ?? "—"),
                    Item("AT: таймауты / ошибки (накоплено с загрузки)", GetToken(diag, "at") ?? "—"),
                    Item("Уведомлений recv", GetToken(diag, "rcv") ?? "—"),
                    Item("Чтений с данными", GetToken(diag, "mp") ?? "—"),
                    Item("Байт от модуля", GetToken(diag, "pb") ?? "—"),
                    Item("PING: успешно / отказ", GetToken(diag, "ping") ?? "—"),
                    Item("NAT: успешно / отказ", GetToken(diag, "nat") ?? "—"),
                    Item("Слушатели подтверждены", FormatOnOff(GetToken(diag, "lst")))),
            ];

            (string rs485Rx, string rs485Tx) = SplitPair(GetToken(counters, "rs485"));
            (string tcpUp, string tcpClosed) = SplitPair(GetToken(counters, "tcp"));

            List<Model.DiagnosticSection> center =
            [
                Section(
                    "RS485",
                    Item("Принято кадров", rs485Rx),
                    Item("Передано кадров", rs485Tx),
                    Item("Вызовов отправки", GetToken(counters, "tx") ?? "—"),
                    Item("Переполнений UART", GetToken(counters, "ovr") ?? "—"),
                    Item("Отброшено кадров", GetToken(counters, "drop", 0) ?? "—")),
                Section(
                    "TCP",
                    Item("Установлено соединений", tcpUp),
                    Item("Закрыто соединений", tcpClosed),
                    Item("Отброшено данных RX / TX", GetToken(counters, "drop", 1) ?? "—"),
                    Item("Отказов отправки", GetToken(counters, "sendfail") ?? "—"),
                    Item("Закрытий: простой / клиент ушёл / завис", GetToken(counters, "closed") ?? "—"),
                    Item("Байт принято / передано", $"{GetToken(counters, "brx") ?? "—"} / {GetToken(counters, "btx") ?? "—"}"),
                    Item("Активных клиентов", GetToken(counters, "act") ?? "—"),
                    Item("Байт в очереди", GetToken(counters, "pend") ?? "—")),
                Section(
                    "WATCHDOG",
                    Item("Таймаут", FormatMilliseconds(GetToken(counters, "wdt"))),
                    Item("Загрузок", GetToken(counters, "boot") ?? "—"),
                    Item("Сбросов подряд", GetToken(counters, "streak") ?? "—"),
                    Item("Безопасный режим", FormatOnOff(GetToken(counters, "safe")))),
                Section(
                    "ИНТЕНСИВНОСТЬ",
                    Item("Опросов / отправок / приёмов, в секунду", GetToken(counters, "rate") ?? "—")),
                Section(
                    "UART",
                    Item("RS485: принято / передано", $"{GetToken(uartRs485, "rx") ?? "—"} / {GetToken(uartRs485, "tx") ?? "—"}"),
                    Item("RS485: ошибки кадра / переполнения", $"{GetToken(uartRs485, "fe") ?? "—"} / {GetToken(uartRs485, "ovr") ?? "—"}"),
                    Item("Модем: принято / передано", $"{GetToken(uartModem, "rx") ?? "—"} / {GetToken(uartModem, "tx") ?? "—"}"),
                    Item("Модем: ошибки кадра / переполнения", $"{GetToken(uartModem, "fe") ?? "—"} / {GetToken(uartModem, "ovr") ?? "—"}")),
            ];

            List<Model.DiagnosticSection> right =
            [
                Section(
                    "СОЕДИНЕНИЯ",
                    Item("Режим сервера", GetToken(server, "mode") ?? "—"),
                    Item("Порт моста", GetToken(server, "bridge") ?? "—"),
                    Item("Порт настройки", GetToken(server, "setup") ?? "—"),
                    Item("Мост открыт", FormatOnOff(GetToken(server, "bridge_open"))),
                    Item("Setup открыт", FormatOnOff(GetToken(server, "setup_open"))),
                    Item("Прослушивание", FormatOnOff(GetToken(server, "listening"))),
                    Item("Сокеты моста (bcli)", GetToken(server, "bcli") ?? "—"),
                    Item("Сокет настройки (scli)", GetToken(server, "scli") ?? "—"),
                    Item("Занятые сокеты (busy)", GetToken(server, "busy") ?? "—"),
                    Item("rp / rs / rb / ro / re", $"{GetToken(server, "rp") ?? "—"} / {GetToken(server, "rs") ?? "—"} / {GetToken(server, "rb") ?? "—"} / {GetToken(server, "ro") ?? "—"} / {GetToken(server, "re") ?? "—"}")),
                Section(
                    "ГЛАВНЫЙ ЦИКЛ",
                    Item("Стадия", GetToken(bbox, "stage") ?? "—"),
                    Item("Шагов цикла", GetToken(bbox, "seq") ?? "—"),
                    Item("Возраст метки", FormatMilliseconds(GetToken(bbox, "age"))),
                    Item("Застревание", GetToken(bbox, "stuck") ?? "—"),
                    Item("Источник сброса", FormatResetSource(GetToken(bbox, "reset"))),
                    Item("Чтений setup", GetToken(bbox, "sred") ?? "—"),
                    Item("Доставлено в setup", GetToken(bbox, "srx") ?? "—"),
                    Item("Без привязки", GetToken(bbox, "unb") ?? "—"),
                    Item("Пустых чтений", GetToken(bbox, "emp") ?? "—"),
                    Item("Таймаутов чтения", GetToken(bbox, "rto") ?? "—")),
                Section(
                    "СТЕК",
                    Item("Сейчас", FormatBytes(GetToken(stack, "now"))),
                    Item("Пик", FormatBytes(GetToken(stack, "max"))),
                    Item("Всего", FormatBytes(GetToken(stack, "total")))),
            ];

            this.InvokeOnUiThread(() =>
            {
                this.DiagnosticLeftSections.Clear();
                foreach (Model.DiagnosticSection section in left)
                {
                    this.DiagnosticLeftSections.Add(section);
                }

                this.DiagnosticCenterSections.Clear();
                foreach (Model.DiagnosticSection section in center)
                {
                    this.DiagnosticCenterSections.Add(section);
                }

                this.DiagnosticRightSections.Clear();
                foreach (Model.DiagnosticSection section in right)
                {
                    this.DiagnosticRightSections.Add(section);
                }

                this.SaveDiagnosticsCommand.NotifyCanExecuteChanged();
            });
        }

        private static Model.DiagnosticSection Section(string title, params Model.DiagnosticParameter[] items)
        {
            Model.DiagnosticSection section = new(DiagnosticText.Translate(title));

            foreach (Model.DiagnosticParameter item in items)
            {
                section.Items.Add(item);
            }

            return section;
        }

        private static Model.DiagnosticParameter Item(
            string name,
            string value,
            Model.DiagnosticValueStatus status = Model.DiagnosticValueStatus.Normal)
        {
            return new Model.DiagnosticParameter(
                DiagnosticText.Translate(name),
                value,
                status,
                DiagnosticHints.Get(name));
        }

        private static List<KeyValuePair<string, string>> ParseTokens(string? text)
        {
            List<KeyValuePair<string, string>> result = [];

            if (string.IsNullOrWhiteSpace(text))
            {
                return result;
            }

            foreach (string token in text.Split(' ', StringSplitOptions.RemoveEmptyEntries))
            {
                int separator = token.IndexOf('=');

                if (separator > 0)
                {
                    result.Add(new KeyValuePair<string, string>(
                        token[..separator].ToLowerInvariant(),
                        token[(separator + 1)..]));
                }
            }

            return result;
        }

        private static string? GetToken(IReadOnlyList<KeyValuePair<string, string>> tokens, string key, int occurrence = 0)
        {
            int seen = 0;

            foreach (KeyValuePair<string, string> token in tokens)
            {
                if (token.Key.Equals(key, StringComparison.OrdinalIgnoreCase) == false)
                {
                    continue;
                }

                if (seen == occurrence)
                {
                    return token.Value;
                }

                seen++;
            }

            return null;
        }

        private static (string Rx, string Tx) SplitPair(string? value)
        {
            if (string.IsNullOrWhiteSpace(value))
            {
                return ("—", "—");
            }

            string[] parts = value.Split('/', 2);

            return parts.Length == 2 ? (parts[0], parts[1]) : (value, "—");
        }

        private static (List<KeyValuePair<string, string>> Rs485, List<KeyValuePair<string, string>> Modem) SplitUart(string? value)
        {
            if (string.IsNullOrWhiteSpace(value))
            {
                return ([], []);
            }

            string[] parts = value.Split('|', 2);

            return (ParseTokens(parts[0]), parts.Length > 1 ? ParseTokens(parts[1]) : []);
        }

        private static string? NormalizeMode(string? mode)
        {
            return mode?.ToUpperInvariant() switch
            {
                "LTE" => "4G",
                "4G" => "4G",
                "3G" => "3G",
                "2G" => "2G",
                _ => mode,
            };
        }

        private static string FormatUptime(string? secondsText)
        {
            string? normalized = secondsText?.Trim().TrimEnd('s', 'S', 'с', 'С');

            if (long.TryParse(normalized, NumberStyles.Integer, CultureInfo.InvariantCulture, out long seconds) == false
                || seconds < 0)
            {
                return secondsText ?? "—";
            }

            TimeSpan time = TimeSpan.FromSeconds(seconds);
            string hoursUnit = DiagnosticText.Translate("ч");
            string minutesUnit = DiagnosticText.Translate("мин");
            string secondsUnit = DiagnosticText.Translate("с");
            string text = time.TotalHours >= 1
                ? $"{(int)time.TotalHours} {hoursUnit} {time.Minutes:00} {minutesUnit} {time.Seconds:00} {secondsUnit}"
                : $"{time.Minutes} {minutesUnit} {time.Seconds:00} {secondsUnit}";

            return $"{text} ({seconds} {secondsUnit})";
        }

        private string FormatFirmware()
        {
            string? version = this.DeviceInfo?.FirmwareVersion;

            if (string.IsNullOrWhiteSpace(version))
            {
                version = GetToken(ParseTokens(this.TextStatus), "fw");
            }

            if (string.IsNullOrWhiteSpace(version))
            {
                return "—";
            }

            string? date = this.DeviceInfo?.FirmwareDate;

            return string.IsNullOrWhiteSpace(date) ? version : $"{version}.{date}";
        }

        private static string FormatMilliseconds(string? value)
        {
            return long.TryParse(value, out long milliseconds)
                ? $"{milliseconds:N0} {DiagnosticText.Translate("мс")}"
                : value ?? "—";
        }

        private static string FormatBytes(string? value)
        {
            return long.TryParse(value, out long bytes)
                ? $"{bytes:N0} {DiagnosticText.Translate("Б")}"
                : value ?? "—";
        }

        private static string FormatResetSource(string? value)
        {
            string text = value switch
            {
                "1" => "команда",
                "2" => "кнопка",
                "0" => "нет",
                null or "" => "—",
                _ => value,
            };

            return DiagnosticText.Translate(text);
        }

        private static string FormatOnOff(string? value)
        {
            string text = value switch
            {
                "1" => "да",
                "0" => "нет",
                null or "" => "—",
                _ => value,
            };

            return DiagnosticText.Translate(text);
        }

        private void AppendCommandOutput(string message)
        {
            if (string.IsNullOrWhiteSpace(message))
            {
                return;
            }

            string line = $"[{DateTime.Now.ToString("HH:mm:ss", CultureInfo.InvariantCulture)}] {message}";

            this.InvokeOnUiThread(() =>
            {
                string output = this.CommandOutput;

                if (string.IsNullOrEmpty(output) == false)
                {
                    output += Environment.NewLine;
                }

                output += line;

                if (output.Length > 20000)
                {
                    output = output[^20000..];
                }

                this.CommandOutput = output;
            });
        }

        private bool CanRunTextCommand(string? command)
        {
            string text = string.IsNullOrWhiteSpace(command) ? this.CommandInput : command;

            return this.IsConnected
                && this.IsTextCommandDevice
                && this.communicatorTcpClient is not null
                && string.IsNullOrWhiteSpace(text) == false;
        }

        [RelayCommand(CanExecute = nameof(CanRunTextCommand))]
        private async Task RunTextCommandAsync(string? command)
        {
            CommunicatorTcpClient? client = this.communicatorTcpClient;

            string text = (string.IsNullOrWhiteSpace(command) ? this.CommandInput : command).Trim();

            if (client is null || string.IsNullOrWhiteSpace(text))
            {
                return;
            }

            this.AppendCommandOutput($"> {text}");

            try
            {
                TextCommandResult result = await client.ExecuteTextCommandAsync(text);

                this.ApplyTextCommandResult(text, result);

                this.AppendCommandOutput(result.IsSuccess
                    ? $"{text}: {result.Response}"
                    : $"{text}: {result.Error}");
            }
            catch (Exception e)
            {
                this.logger.LogError(e, "Text command '{Command}' failed.", text);

                this.AppendCommandOutput($"{text}: {e.Message}");
            }
            finally
            {
                if (command is null)
                {
                    this.CommandInput = string.Empty;
                }
            }
        }

        private bool CanRefreshTextCommands()
        {
            return this.IsConnected
                && this.IsTextCommandDevice
                && this.communicatorTcpClient is not null;
        }

        [RelayCommand(CanExecute = nameof(CanRefreshTextCommands))]
        private async Task RefreshTextCommandsAsync()
        {
            CommunicatorTcpClient? client = this.communicatorTcpClient;

            if (client is null)
            {
                return;
            }

            this.AppendCommandOutput("refresh all");

            await this.RefreshTextDiagnosticsCoreAsync(client);
        }

        private bool CanRestartModem()
        {
            return this.IsConnected
                && this.IsTextCommandDevice
                && this.communicatorTcpClient is not null;
        }

        [RelayCommand(CanExecute = nameof(CanRestartModem))]
        private async Task RestartModemAsync()
        {
            CommunicatorTcpClient? client = this.communicatorTcpClient;

            if (client is null)
            {
                return;
            }

            this.SetTextConnectionStatus(Resources.UI_strings.Diagnostics_restarting, Model.DiagnosticValueStatus.Warning);

            TextCommandResult result = await client.ExecuteTextCommandAsync("MODEMRESTART");

            if (result.IsSuccess == false)
            {
                this.SetTextConnectionStatus(Resources.UI_strings.Diagnostics_connection_lost, Model.DiagnosticValueStatus.Error);

                this.logger.LogWarning("MODEMRESTART failed: {Error}", result.Error ?? result.Response);
            }
        }

        private void OnCommandInputChanged()
        {
            this.RunTextCommandCommand.NotifyCanExecuteChanged();
        }

        private void CloseAndDisposeClient()
        {
            // Сначала отменяем операции: иначе уже запущенный reconnect/чтение
            // продолжит работать с освобождённым CTS и сокетом.
            try
            {
                this.cancellationTokenSource?.Cancel();
            }
            catch (ObjectDisposedException)
            {
                // CTS уже освобождён — отменять нечего.
            }

            this.communicatorTcpClient?.Close();
            this.communicatorTcpClient?.Dispose();
            this.communicatorTcpClient = null;

            this.cancellationTokenSource?.Dispose();
            this.cancellationTokenSource = null;
        }

        private void DisposeConnectingViewModel()
        {
            this.connectingViewModel?.Dispose();
            this.connectingViewModel = null;
        }

        private void NotifyListCommandsCanExecuteChanged()
        {
            this.InvokeOnUiThread(this.ClearListCommand.NotifyCanExecuteChanged);
            this.InvokeOnUiThread(this.StartCheckDevicesCommand.NotifyCanExecuteChanged);
            this.InvokeOnUiThread(this.PasteListFromClipboardCommand.NotifyCanExecuteChanged);
            this.InvokeOnUiThread(this.CopyResultToClipboardCommand.NotifyCanExecuteChanged);
            this.InvokeOnUiThread(this.PasteListFromFileCommand.NotifyCanExecuteChanged);
            this.InvokeOnUiThread(this.WriteResultToFileCommand.NotifyCanExecuteChanged);
        }


        private void OnDialogChanged()
        {
            if (this.dialog == null)
            {
                this.IsBusy = false;
                this.OnPropertyChanged(nameof(this.IsReady));
            }
            else
            {
                this.IsBusy = true;
                this.OnPropertyChanged(nameof(this.IsReady));
            }
        }

        private void OnNewDeviceConfigChanged(Model.Config? oldValue, Model.Config? newValue)
        {
            oldValue?.PropertyChanged -= this.NewDeviceConfig_PropertyChanged;

            newValue?.PropertyChanged += this.NewDeviceConfig_PropertyChanged;
        }

        private void OnNewRs485ConfigChanged(Model.SerialConfig? oldValue, Model.SerialConfig? newValue)
        {
            oldValue?.PropertyChanged -= this.NewRs485Config_PropertyChanged;

            newValue?.PropertyChanged += this.NewRs485Config_PropertyChanged;
        }

        private void NewDeviceConfig_PropertyChanged(object? sender, PropertyChangedEventArgs e)
        {
            this.SaveDeviceConfigCommand.NotifyCanExecuteChanged();
        }

        private void NewRs485Config_PropertyChanged(object? sender, PropertyChangedEventArgs e)
        {
            this.SaveDeviceConfigCommand.NotifyCanExecuteChanged();
        }

        private void ShowDialog(INotifyPropertyChanged model)
        {
            this.Dialog = model;
        }

        private void ShowDialogMessage(string message, string? detailedMessage = null, Action? onClose = null)
        {
            this.Dialog = new MessageViewModel(message, detailedMessage, onClose: () =>
            {
                this.Dialog = null;
                onClose?.Invoke();
            });
        }

        private void NetLevelCheckTimerCallback(object? state)
        {
            // Interlocked не даёт запустить второй опрос, пока предыдущий не завершился.
            if (Interlocked.Exchange(ref this.isCheckNetworkModeAndLevel, 1) == 1)
            {
                return;
            }

            CommunicatorTcpClient? client = this.communicatorTcpClient;

            if (client is null || client.Connected == false)
            {
                Volatile.Write(ref this.isCheckNetworkModeAndLevel, 0);

                this.InvokeOnUiThread(() =>
                {
                    if (ReferenceEquals(this.communicatorTcpClient, client))
                    {
                        this.IsConnected = false;

                        if (this.State == MainViewModelState.Connected)
                        {
                            this.State = MainViewModelState.Ready;
                        }
                    }

                    this.DisposeNetLevelCheckTimer();
                });

                return;
            }

            this.InvokeOnUiThread(() =>
            {
                if (ReferenceEquals(this.communicatorTcpClient, client) == false
                    || this.State != MainViewModelState.Connected)
                {
                    Volatile.Write(ref this.isCheckNetworkModeAndLevel, 0);
                    return;
                }

                this.State = MainViewModelState.CheckingDevice;

                _ = Task.Run(async () =>
                {
                    bool readOk = false;

                    try
                    {
                        readOk = await this.CheckNetworkModeAndLevelAsync(client).ConfigureAwait(false);
                    }
                    catch (Exception e)
                    {
                        this.logger.LogError(e, "Net level check failed.");
                    }
                    finally
                    {
                        this.InvokeOnUiThread(() =>
                        {
                            if (ReferenceEquals(this.communicatorTcpClient, client)
                                && this.State == MainViewModelState.CheckingDevice)
                            {
                                this.State = readOk ? MainViewModelState.Connected : MainViewModelState.Ready;
                            }

                            Volatile.Write(ref this.isCheckNetworkModeAndLevel, 0);
                        });
                    }
                });
            });
        }

        private async Task<bool> CheckNetworkModeAndLevelAsync(CommunicatorTcpClient client)
        {
            // Проверка уровня сигнала и типа связи.
            var (networkMode, networkLevel) = await client.ReadNetworkModeAndLevelAsync().ConfigureAwait(false);

            if (client.LastRequestSucceeded == false
                || ReferenceEquals(this.communicatorTcpClient, client) == false)
            {
                return false;
            }

            // Уровень 0 допустим по протоколу, поэтому обновляем и его.
            this.InvokeOnUiThread(() =>
            {
                if (ReferenceEquals(this.communicatorTcpClient, client) == false
                    || this.State is not (MainViewModelState.Connected or MainViewModelState.CheckingDevice))
                {
                    return;
                }

                this.DeviceNetLevel = networkLevel;
                this.DeviceNetMode = networkMode;
            });

            return true;
        }

        private async Task<bool> ReadDeviceConfigAsync(CommunicatorTcpClient client)
        {
            var config = await client.ReadConfig();

            if (client.LastRequestSucceeded == false
                || ReferenceEquals(this.communicatorTcpClient, client) == false)
            {
                // Не заменяем текущую конфигурацию значениями по умолчанию:
                // иначе пользователь может сохранить пустые APN/логин/пароль.
                this.logger.LogWarning("ReadDeviceConfig: no response from the device.");

                return false;
            }

            this.InvokeOnUiThread(() =>
            {
                if (ReferenceEquals(this.communicatorTcpClient, client) == false
                    || this.State != MainViewModelState.Connected)
                {
                    return;
                }

                this.DeviceConfig = config.DeviceConfig;
                this.DeviceRs485Config = config.SerialConfig;

                this.NewDeviceConfig = this.DeviceConfig.CloneConfig();
                this.NewRs485Config = this.DeviceRs485Config.CloneConfig();

                this.SaveDeviceConfigCommand.NotifyCanExecuteChanged();
            });

            return true;
        }

        private async Task ReadInitialDeviceDataAsync(CommunicatorTcpClient client)
        {
            int operation = this.StartBackgroundRead();
            Exception? error = null;
            bool deviceInfoLoaded = false;

            try
            {
                // Соединение уже установлено; дальнейшее чтение идёт в фоне,
                // чтобы кнопка состояния сразу показывала «Отключиться».
                Model.Info info = await client.ReadInfoAsync();

                if (ReferenceEquals(this.communicatorTcpClient, client) == false
                    || client.LastRequestSucceeded == false
                    || string.IsNullOrEmpty(info.Name))
                {
                    throw new IOException(Resources.Strings.InvalidAnswerUnknownDevice);
                }

                this.DeviceInfo = info;
                this.OnPropertyChanged(nameof(this.DeviceInfoHeader));

                deviceInfoLoaded = true;
                this.IsTextCommandDevice = IsTextCommandFirmware(info);
                this.NotifyTextCommandsCanExecuteChanged();

                if (this.IsTextCommandDevice)
                {
                    this.TextConnectionStatus = Resources.UI_strings.Diagnostics_connection_checking;
                }

                this.ReportBackgroundRead(operation, 25d);

                // чтение конфигурации сети
                Model.NetworkConfig networkConfig = await client.ReadNetworkConfigAsync();

                if (ReferenceEquals(this.communicatorTcpClient, client) == false
                    || client.LastRequestSucceeded == false)
                {
                    throw new IOException("ReadNetworkConfig: no response from the device.");
                }

                this.DeviceNetworkConfig = networkConfig;
                this.ReportBackgroundRead(operation, 50d);

                bool levelRead = await this.CheckNetworkModeAndLevelAsync(client);

                if (ReferenceEquals(this.communicatorTcpClient, client) == false || levelRead == false)
                {
                    throw new IOException("ReadNetworkModeAndLevel: no response from the device.");
                }

                this.ReportBackgroundRead(operation, 75d);

                // чтение конфигурации устройства
                if (await this.ReadDeviceConfigAsync(client) == false)
                {
                    throw new IOException("ReadConfig: no response from the device.");
                }

                if (ReferenceEquals(this.communicatorTcpClient, client) == false)
                {
                    return;
                }

                this.ReportBackgroundRead(operation, 100d);
                this.StartConnectedPolling();

                this.logger.LogTrace("All device info readed.");
            }
            catch (Exception e)
            {
                this.logger.LogError(e, Resources.Strings.ERROR_DATA_READING);
                this.logger.LogError("{Details}", TMP.Shared.Common.Utils.GetExceptionDetails(e));

                if (this.State == MainViewModelState.Connected
                    && ReferenceEquals(this.communicatorTcpClient, client))
                {
                    if (client.Connected)
                    {
                        // Соединение живо, но чтение не удалось. Не разрываем его
                        // и не меняем состояние кнопки: пользователь сам решит,
                        // отключаться ли. Если информация об устройстве уже
                        // получена, включаем фоновый опрос, чтобы диагностика
                        // могла восстановиться.
                        if (deviceInfoLoaded)
                        {
                            this.StartConnectedPolling();
                        }

                        error = e;
                    }
                    else
                    {
                        this.State = MainViewModelState.Ready;
                        error = e;
                    }
                }
            }
            finally
            {
                this.FinishBackgroundRead(operation);
            }

            if (error is not null)
            {
                this.ShowDialogMessage(Resources.Strings.ERROR_DATA_READING, error.Message);
            }
        }

        private void StartConnectedPolling()
        {
            if (this.State != MainViewModelState.Connected)
            {
                return;
            }

            if (this.IsTextCommandDevice)
            {
                this.StartTextCommandPolling();
            }
            else
            {
                this.netLevelCheckTimer ??= new System.Threading.Timer(
                    callback: this.NetLevelCheckTimerCallback,
                    state: null,
                    dueTime: TimeSpan.Zero,
                    period: TimeSpan.FromMilliseconds(Math.Max(1, (int)this.Settings.NetStrengthCheckInterval)));
            }
        }

        private void OnCancelConnecting()
        {
            this.DisposeConnectingViewModel();

            this.State = MainViewModelState.Cancelling;

            this.ShowDialogMessage(Resources.Strings.FAILED_TO_ESTABLISH_CONNECTION_CANCELLED, onClose: () =>
            {
                this.Dialog = null;
                this.State = MainViewModelState.Ready;
            });
        }

        private void HandleClientCancel(CommunicatorTcpClient client)
        {
            this.InvokeOnUiThread(() =>
            {
                if (ReferenceEquals(this.communicatorTcpClient, client) == false)
                {
                    return;
                }

                if (this.State == MainViewModelState.Connecting)
                {
                    this.OnCancelConnecting();
                }
                else
                {
                    this.logger.LogTrace("Transport cancel ignored: the client is no longer connecting.");
                }
            });
        }

        private void HandleClientError(CommunicatorTcpClient client, Exception exception)
        {
            this.InvokeOnUiThread(() =>
            {
                if (ReferenceEquals(this.communicatorTcpClient, client) == false)
                {
                    return;
                }

                if (this.State == MainViewModelState.Connecting)
                {
                    this.OnErrorWhileConnectingOrGetData(exception);
                }
                else
                {
                    // Ошибка фонового reconnect уже не должна показывать диалог
                    // подключения и менять состояние текущей сессии.
                    this.logger.LogWarning(exception, "Transport error after connection.");
                }
            });
        }

        private void OnErrorWhileConnectingOrGetData(Exception exception)
        {
            this.logger.LogTrace("connectingViewModel onError");

            this.logger.LogError(exception, Resources.Strings.ERROR_DATA_READING);

            this.DisposeConnectingViewModel();

            this.Dialog = null;

            if (exception is System.TimeoutException)
            {
                this.ShowDialogMessage($"{Resources.Strings.FAILED_TO_ESTABLISH_CONNECTION_TIMEOUT}");
            }
            else
            {
                string message = Resources.Strings.FAILED_TO_ESTABLISH_CONNECTION;
                string detailedMessage = string.Empty;

                if (exception is System.Net.Sockets.SocketException se)
                {
                    switch (se.ErrorCode)
                    {
                        case 10050:
                            detailedMessage = Common.Resources.NetErrors.WSAENETDOWN;
                            break;

                        case 10053:
                            detailedMessage = Common.Resources.NetErrors.WSAECONNABORTED;
                            break;

                        case 10060:
                            detailedMessage = Common.Resources.NetErrors.WSAETIMEDOUT;
                            break;

                        case 10061:
                            detailedMessage = Common.Resources.NetErrors.WSAECONNREFUSED;
                            break;
                        default:
                            break;
                    }
                }
                else
                {
                    detailedMessage = $"{Resources.Strings.ERROR_OCCURED}:\n{exception.Message}";
                }

                this.ShowDialogMessage(message, detailedMessage);
            }

            this.State = MainViewModelState.Ready;
        }

        private async Task<bool> GetDeviceInfoAsync(Device device, CancellationToken cancellationToken)
        {
            device.NumberOfConnectionAttemps++;

            string[] dots = ["ꞏ", "꞉", "⁞", "꞉"];
            int dotIndex = 0;
            object statusLock = new();
            bool finished = false;

            void updateStatusTimerCallback(object? state)
            {
                lock (statusLock)
                {
                    if (finished)
                    {
                        return;
                    }

                    device.Status = dots[dotIndex];
                    dotIndex = (dotIndex + 1) % dots.Length;
                }
            }

            using System.Threading.Timer timer = new(updateStatusTimerCallback, null, 0, 200);

            async Task onConnectToDevice(CommunicatorTcpClient client)
            {
                string message = string.Format(
                    System.Globalization.CultureInfo.CurrentCulture,
                    Resources.Strings.SUCCESSFULLY_CONNECTED_TO,
                    device.IpAddress,
                    CommunicatorTcpClient.SETUP_PORT);

                this.logger.LogDebug(message);

                // чтение информации об устройстве
                Model.Info deviceInfo = await client.ReadInfoAsync();

                if (client.LastRequestSucceeded == false || string.IsNullOrWhiteSpace(deviceInfo.Name))
                {
                    throw new IOException("Device did not return a valid identification frame.");
                }

                device.DeviceName = deviceInfo.Name;
                device.DeviceFirmwareVersion = deviceInfo.FirmwareVersion;
                device.DeviceFirmwareDate = deviceInfo.FirmwareDate;

                // Проверка уровня сигнала и типа связи
                (string networkMode, byte signalStrength) = await client.ReadNetworkModeAndLevelAsync();

                if (client.LastRequestSucceeded == false)
                {
                    throw new IOException("Device did not return a valid network mode response.");
                }

                device.NetMode = networkMode;
                device.NetLevel = signalStrength;

                lock (statusLock)
                {
                    finished = true;
                    timer.Dispose();
                    device.Status = "✔️";
                }
            }

            void onErrorGetData(Exception e)
            {
                this.logger.LogError(e, "Get info for {IpAddress} failed.", device.IpAddress);

                lock (statusLock)
                {
                    finished = true;
                    timer.Dispose();
                    device.Status = "❌";
                }
            }

            CommunicatorTcpClient tcpClient = new(this.logger, this.Settings, cancellationToken)
            {
                OnConnect = onConnectToDevice,
                OnError = onErrorGetData,
            };

            try
            {
                // пытаемся подключиться
                return await tcpClient.ConnectAsync(device.IpAddress);
            }
            finally
            {
                tcpClient.Close();
                tcpClient.Dispose();
            }
        }

        #region Commands

        private bool CanConnect()
        {
            if (this.State is MainViewModelState.Connecting or MainViewModelState.CheckingDevices)
            {
                return false;
            }

            (bool ipAddressIsValid, _) = Common.Utils.IPAddressValidator.Validate(this.Settings.IpAddress);

            bool result = string.IsNullOrWhiteSpace(this.Settings.IpAddress) == false && ipAddressIsValid;

            this.logger.LogTrace("CanConnect: {Result}", result);

            return result;
        }

        [RelayCommand(CanExecute = nameof(CanConnect))]
        private async Task Connect()
        {
            if (this.isConnected)
            {
                this.logger.LogTrace("Disconnect");

                this.IsConnected = false;

                this.State = MainViewModelState.Ready;

                return;
            }

            this.logger.LogTrace("ConnectAsync");

            // Всегда создаём новый источник отмены: старый мог быть уже отменён или освобождён.
            this.cancellationTokenSource?.Dispose();
            this.cancellationTokenSource = new CancellationTokenSource();

            this.State = MainViewModelState.Connecting;

            this.connectingViewModel = new ConnectingViewModel(this.logger, this.cancellationTokenSource, this.Settings.ConnectionWaitTimeout);

            this.connectingViewModel.StartTimers();

            CommunicatorTcpClient client = new(this.logger, this.Settings, this.cancellationTokenSource.Token, this.connectingViewModel);

            client.OnCancel = () => this.HandleClientCancel(client);
            client.OnError = exception => this.HandleClientError(client, exception);

            this.communicatorTcpClient = client;

            this.ShowDialog(this.connectingViewModel);

            bool connected = await client.ConnectAsync();

            if (connected)
            {
                this.InvokeOnUiThread(() =>
                {
                    if (ReferenceEquals(this.communicatorTcpClient, client)
                        && this.State == MainViewModelState.Connecting)
                    {
                        this.Dialog = null;
                        this.State = MainViewModelState.Connected;

                        // Первичное чтение данных идёт в фоне: состояние соединения
                        // уже установлено, кнопка показывает «Отключиться», а в
                        // статусной строке виден прогресс чтения.
                        _ = this.ReadInitialDeviceDataAsync(client);
                    }
                });
            }
            else
            {
                this.InvokeOnUiThread(() =>
                {
                    if (ReferenceEquals(this.Dialog, this.connectingViewModel))
                    {
                        this.Dialog = null;
                    }

                    if (this.State == MainViewModelState.Connecting)
                    {
                        this.State = MainViewModelState.Ready;
                    }
                });
            }
        }

        private bool CanSaveDeviceConfig()
        {
            if (this.isConnected == false || this.communicatorTcpClient is null)
            {
                return false;
            }

            return Equals(this.deviceConfig, this.newDeviceConfig) == false
                || Equals(this.deviceRs485Config, this.newRs485Config) == false;
        }

        [RelayCommand(CanExecute = nameof(CanSaveDeviceConfig))]
        private async Task SaveDeviceConfigAsync()
        {
            CommunicatorTcpClient? client = this.communicatorTcpClient;

            if (client is null)
            {
                return;
            }

            if (this.newDeviceConfig is null || this.newRs485Config is null)
            {
                this.logger.LogWarning(Resources.Strings.NEW_DEVICE_SETTINGS_IS_NOT_DEFINED);
                this.ShowDialogMessage(Resources.Strings.NEW_DEVICE_SETTINGS_IS_NOT_DEFINED);

                return;
            }

            List<ValidationResult> validationResults = [];
            ValidationContext validationContext = new(this.newDeviceConfig);

            if (Validator.TryValidateObject(this.newDeviceConfig, validationContext, validationResults, validateAllProperties: true) == false)
            {
                string errors = string.Join(Environment.NewLine, validationResults.ConvertAll(r => r.ErrorMessage));

                this.logger.LogWarning("New device configuration is invalid: {Errors}", errors);
                this.ShowDialogMessage(Resources.Strings.ERROR_OCCURED_NEW_DEVICE_SETTINGS_NOT_SAVED, errors);

                return;
            }

            this.ShowDialogMessage(Resources.Strings.NEW_DEVICE_SETTINGS_IS_SAVING);

            bool result = false;
            bool rereadFailed = false;

            // Останавливаем текстовый опрос на время бинарной записи: иначе его
            // фоновый PING/EnsureTextSession успеет переключить сессию обратно
            // и заблокировать запись на 16 секунд.
            this.StopTextCommandPolling();

            try
            {
                result = await client.WriteDeviceConfig(this.newDeviceConfig, this.newRs485Config);

                if (result)
                {
                    // чтение конфигурации устройства, чтобы показать фактически сохранённые значения
                    rereadFailed = await this.ReadDeviceConfigAsync(client) == false;
                }
            }
            catch (Exception e)
            {
                this.logger.LogError(e, "Failed to write device configuration.");
            }
            finally
            {
                this.Dialog = null;

                if (ReferenceEquals(this.communicatorTcpClient, client)
                    && this.State == MainViewModelState.Connected
                    && this.IsTextCommandDevice)
                {
                    this.StartTextCommandPolling();
                }
            }

            if (result)
            {
                this.logger.LogTrace(Resources.Strings.NEW_DEVICE_SETTINGS_SAVED);
                this.ShowDialogMessage(
                    Resources.Strings.NEW_DEVICE_SETTINGS_SAVED,
                    rereadFailed ? Resources.Strings.ERROR_DATA_READING : null);
            }
            else
            {
                this.logger.LogTrace(Resources.Strings.ERROR_OCCURED_NEW_DEVICE_SETTINGS_NOT_SAVED);
                this.ShowDialogMessage(Resources.Strings.ERROR_OCCURED_NEW_DEVICE_SETTINGS_NOT_SAVED);
            }

            this.SaveDeviceConfigCommand.NotifyCanExecuteChanged();
        }

        private bool CanSaveDiagnostics()
        {
            return this.IsConnected
                && (this.DiagnosticLeftSections.Count > 0
                    || this.DiagnosticCenterSections.Count > 0
                    || this.DiagnosticRightSections.Count > 0);
        }

        [RelayCommand(CanExecute = nameof(CanSaveDiagnostics))]
        private void SaveDiagnostics()
        {
            try
            {
                Microsoft.Win32.SaveFileDialog dialog = new()
                {
                    Title = DiagnosticText.Translate("Сохранение состояния диагностики"),
                    Filter = DiagnosticText.Translate("JSON-файлы (*.json)|*.json|Все файлы (*.*)|*.*"),
                    DefaultExt = "json",
                    AddExtension = true,
                    OverwritePrompt = true,
                    FileName = $"diagnostics_{DateTime.Now:yyyyMMdd_HHmmss}.json",
                };

                if (dialog.ShowDialog() != true)
                {
                    return;
                }

                var sections = this.DiagnosticLeftSections
                    .Concat(this.DiagnosticCenterSections)
                    .Concat(this.DiagnosticRightSections)
                    .Select(section => new
                    {
                        section.Title,
                        Items = section.Items.Select(item => new
                        {
                            item.Name,
                            item.Value,
                            Status = item.Status.ToString(),
                            item.Hint,
                        }).ToList(),
                    })
                    .ToList();

                var snapshot = new
                {
                    SavedAt = DateTimeOffset.Now,
                    Device = new
                    {
                        this.DeviceInfo?.Name,
                        this.DeviceInfo?.FirmwareVersion,
                        FirmwareDate = DiagnosticText.FormatFirmwareDate(this.DeviceInfo?.FirmwareDate),
                        this.Settings.IpAddress,
                    },
                    Sections = sections,
                };

                string json = JsonSerializer.Serialize(snapshot, JsonOptions);
                File.WriteAllText(dialog.FileName, json, new UTF8Encoding(false));
            }
            catch (Exception e)
            {
                this.logger.LogError(e, "Failed to save diagnostics state.");
                this.ShowDialogMessage(Resources.Strings.ERROR_OCCURED, e.Message);
            }
        }

        private bool CanStartCheckDevices()
        {
            return this.State == MainViewModelState.Ready
                && this.IsDevicesChecking == false
                && this.Devices.Count > 0;
        }

        [RelayCommand(CanExecute = nameof(CanStartCheckDevices), IncludeCancelCommand = true)]
        private async Task StartCheckDevicesAsync(CancellationToken token)
        {
            this.IsDevicesChecked = false;
            int operation = 0;
            bool allCompleted = false;

            try
            {
                this.logger.LogTrace(Resources.Strings.START_DEVICES_CHECK);

                this.State = MainViewModelState.CheckingDevices;

                foreach (var device in this.Devices)
                {
                    device.Status = string.Empty;
                }

                operation = this.StartBackgroundRead();

                System.Collections.Concurrent.ConcurrentQueue<Device> queue = new(this.Devices);
                int total = this.Devices.Count;
                int completed = 0;

                while (queue.IsEmpty == false)
                {
                    if (token.IsCancellationRequested)
                    {
                        break;
                    }

                    if (queue.TryDequeue(out Device? device) == false || device is null)
                    {
                        continue;
                    }

                    completed++;

                    this.CheckingDevicesState = string.Format(
                        this.Settings.SelectedCultureInfo,
                        Common.Resources.UI_strings.Checking_devices_progress,
                        completed,
                        total,
                        100.0d * completed / total);

                    this.CheckingDevicesState += Environment.NewLine;

                    this.CheckingDevicesState += string.Format(
                        this.Settings.SelectedCultureInfo,
                        Common.Resources.UI_strings.Checking_devices_state,
                        device.Name,
                        device.NumberOfConnectionAttemps + 1);

                    bool isOk = await this.GetDeviceInfoAsync(device, token);

                    if (isOk == false)
                    {
                        // RetryCount — общее число попыток, а не число повторов после первой.
                        if (token.IsCancellationRequested == false && device.NumberOfConnectionAttemps < this.Settings.RetryCount)
                        {
                            completed--;

                            queue.Enqueue(device);
                        }
                    }

                    this.ReportBackgroundRead(operation, 100d * completed / total);
                }

                allCompleted = token.IsCancellationRequested == false && queue.IsEmpty;
                this.IsDevicesChecked = allCompleted;
            }
            catch (Exception e)
            {
                this.IsDevicesChecked = false;

                this.logger.LogError(e, Resources.Strings.ERROR_OCCURED);
            }
            finally
            {
                this.FinishBackgroundRead(operation);
                this.IsDevicesChecking = false;

                if (this.State == MainViewModelState.CheckingDevices)
                {
                    this.State = MainViewModelState.Ready;
                }

                this.NotifyListCommandsCanExecuteChanged();

                this.logger.LogTrace("MainViewModel: end devices checking");
            }
        }

        private bool CanPasteListFromClipboard()
        {
            return this.Devices.Count == 0 && this.IsDevicesChecking == false;
        }

        [RelayCommand(CanExecute = nameof(CanPasteListFromClipboard))]
        private void PasteListFromClipboard()
        {
            try
            {
                if (System.Windows.Clipboard.ContainsText() == false)
                {
                    this.logger.LogWarning("PasteListFromClipboard: the clipboard does not contain text.");

                    return;
                }

                string text = System.Windows.Clipboard.GetText(System.Windows.TextDataFormat.UnicodeText);

                this.LoadDevicesFromText(text);
            }
            catch (Exception e)
            {
                this.logger.LogError(e, "Clipboard error");
            }
            finally
            {
                this.NotifyListCommandsCanExecuteChanged();
            }
        }

        /// <summary>
        /// Загружает список устройств из текста (CSV/TSV).
        /// </summary>
        private void LoadDevicesFromText(string text)
        {
            if (string.IsNullOrWhiteSpace(text))
            {
                this.logger.LogWarning("LoadDevices: the text is empty.");

                return;
            }

            char separator = DetectSeparator(text);

            IList<IList<string>>? list;

            try
            {
                list = Utils.TableHelper.ParseTable(text, separator);
            }
            catch (Exception e)
            {
                this.logger.LogError(e, "LoadDevices: failed to parse the table.");

                this.ShowDialogMessage(Resources.Strings.ERROR_OCCURED);

                return;
            }

            if (list is null || list.Count == 0)
            {
                this.logger.LogWarning("LoadDevices: failed to parse the table.");

                this.ShowDialogMessage(Resources.Strings.ERROR_OCCURED);

                return;
            }

            this.Devices.Clear();

            int skipped = 0;

            foreach (IList<string> row in list)
            {
                if (row.Count < 2)
                {
                    skipped++;
                    continue;
                }

                string name = row[0].Trim();
                string ipAddress = row[1].Trim();

                (bool ipAddressIsValid, _) = Common.Utils.IPAddressValidator.Validate(ipAddress);

                if (ipAddressIsValid == false)
                {
                    skipped++;
                    continue;
                }

                this.Devices.Add(new Model.Device
                {
                    Name = string.IsNullOrWhiteSpace(name) ? ipAddress : name,
                    IpAddress = ipAddress,
                });
            }

            string skippedMessage = skipped > 0
                ? string.Format(CultureInfo.CurrentCulture, Resources.Strings.SKIPPED_N_LINES, skipped)
                : ".";

            this.ShowDialogMessage(string.Format(CultureInfo.CurrentCulture, Resources.Strings.LOADED_N_LINES, this.Devices.Count, skippedMessage));
        }

        private static char DetectSeparator(string text)
        {
            if (text.Contains('\t'))
            {
                return '\t';
            }

            if (text.Contains(';'))
            {
                return ';';
            }

            if (text.Contains(','))
            {
                return ',';
            }

            return '\t';
        }

        private bool CanCopyResultToClipboard()
        {
            return this.Devices.Count > 0 && this.isDevicesChecked;
        }

        [RelayCommand(CanExecute = nameof(CanCopyResultToClipboard))]
        private void CopyResultToClipboard()
        {
            try
            {
                this.logger.LogTrace("Try copy result to clipboard");

                List<IList<string>> table = this.BuildTable();

                string csvData = Utils.TableHelper.ToCsvString(table);
                string tabSeparatedData = Utils.TableHelper.ToString(table, Utils.TableHelper.TextColumnSeparator);

                System.Windows.DataObject dataObject = new();
                dataObject.SetData(System.Windows.DataFormats.CommaSeparatedValue, csvData);
                dataObject.SetData(System.Windows.DataFormats.UnicodeText, tabSeparatedData);
                // Копируем данные в буфер обмена сразу, чтобы объект не зависел от времени жизни DataObject.
                System.Windows.Clipboard.SetDataObject(dataObject, copy: true);
            }
            catch (Exception e)
            {
                this.logger.LogError(e, "Clipboard error");
            }
        }

        private string BuildCsv() => Utils.TableHelper.ToCsvString(this.BuildTable());

        private List<IList<string>> BuildTable()
        {
            // 8 columns: Name, IpAddress, DeviceName, NetLevel, NetMode, DeviceFirmwareVersion, DeviceFirmwareDate, NumberOfConnectionAttemps
            List<IList<string>> rows = new(this.Devices.Count);

            foreach (Device device in this.Devices)
            {
                rows.Add(new List<string>(8)
                {
                    device.Name,
                    device.IpAddress,
                    device.DeviceName,
                    device.NetLevel.ToString(CultureInfo.InvariantCulture),
                    device.NetMode,
                    device.DeviceFirmwareVersion,
                    device.DeviceFirmwareDate,
                    device.NumberOfConnectionAttemps.ToString(CultureInfo.InvariantCulture),
                });
            }

            return rows;
        }

        private bool CanPasteListFromFile()
        {
            return this.Devices.Count == 0 && this.IsDevicesChecking == false;
        }

        [RelayCommand(CanExecute = nameof(CanPasteListFromFile))]
        private void PasteListFromFile()
        {
            Microsoft.Win32.OpenFileDialog dialog = new()
            {
                Filter = "CSV/Text (*.csv;*.txt)|*.csv;*.txt|All files (*.*)|*.*",
                CheckFileExists = true,
                Multiselect = false,
            };

            if (dialog.ShowDialog() != true)
            {
                return;
            }

            try
            {
                this.LoadDevicesFromText(File.ReadAllText(dialog.FileName));
            }
            catch (Exception e)
            {
                this.logger.LogError(e, "Failed to read the devices list from file {FileName}.", dialog.FileName);

                this.ShowDialogMessage($"{Resources.Strings.ERROR_OCCURED}: {e.Message}");
            }
            finally
            {
                this.NotifyListCommandsCanExecuteChanged();
            }
        }

        private bool CanWriteResultToFile()
        {
            return this.Devices.Count > 0 && this.isDevicesChecked;
        }

        [RelayCommand(CanExecute = nameof(CanWriteResultToFile))]
        private void WriteResultToFile()
        {
            Microsoft.Win32.SaveFileDialog dialog = new()
            {
                Filter = "CSV (*.csv)|*.csv|All files (*.*)|*.*",
                DefaultExt = "csv",
                FileName = "devices.csv",
                AddExtension = true,
                OverwritePrompt = true,
            };

            if (dialog.ShowDialog() != true)
            {
                return;
            }

            try
            {
                File.WriteAllText(dialog.FileName, this.BuildCsv(), System.Text.Encoding.UTF8);

                this.logger.LogInformation("Check results saved to {FileName}.", dialog.FileName);
            }
            catch (Exception e)
            {
                this.logger.LogError(e, "Failed to save the check results to file {FileName}.", dialog.FileName);

                this.ShowDialogMessage($"{Resources.Strings.ERROR_OCCURED}: {e.Message}");
            }
        }

        private bool CanClearList()
        {
            return this.Devices.Count > 0 && this.isDevicesChecking == false;
        }

        [RelayCommand(CanExecute = nameof(CanClearList))]
        private void ClearList()
        {
            this.Devices.Clear();

            this.NotifyListCommandsCanExecuteChanged();
        }

        #endregion

        #endregion

        #region Public properties

        public AppSettings Settings { get; private set; }

        /// <summary>
        /// Флаг, указывающий на доступность пользовательского интерфейса
        /// </summary>
        public bool IsReady => !this.IsBusy;

        /// <summary>
        /// Заголовок устройства на вкладке диагностики.
        /// </summary>
        public string DeviceInfoHeader => DiagnosticText.FormatDeviceHeader(
            this.DeviceInfo?.Name,
            this.DeviceInfo?.FirmwareVersion,
            this.DeviceInfo?.FirmwareDate);

        /// <summary>
        /// Описание фонового чтения для всплывающей подсказки полосы прогресса.
        /// </summary>
        public string BackgroundReadHeader => DiagnosticText.Translate("Чтение фоновых данных");

        /// <summary>
        /// Заголовок кнопки сохранения состояния.
        /// </summary>
        public string SaveDiagnosticsHeader => DiagnosticText.Translate("Сохранить состояние");

        /// <summary>
        /// Подсказка кнопки сохранения состояния.
        /// </summary>
        public string SaveDiagnosticsTooltip => DiagnosticText.Translate("Сохранить текущие значения метрик в JSON");

        /// <summary>
        /// Заголовок кнопки подключиться/отключиться
        /// </summary>
#pragma warning disable IDE0072 // Add missing cases
        public string ConnectCommandHeader => this.state switch
        {
            MainViewModelState.Ready => Resources.Strings.CONNECT_COMMAND_HEADER,
            MainViewModelState.Connecting or MainViewModelState.Connected or MainViewModelState.CheckingDevice => Resources.Strings.DISCONNECT_COMMAND_HEADER,
            MainViewModelState.Cancelling => Resources.UI_strings.IS_CANCELLING_COMMAND_HEADER,
            _ => Resources.Strings.CONNECT_COMMAND_HEADER,
        };

        /// <summary>
        /// Сообщение для пользователя
        /// </summary>
        public string Message => this.state switch
        {
            MainViewModelState.Ready => Resources.Strings.DEFAULT_READY_MESSAGE,
            MainViewModelState.Connecting => string.Format(System.Globalization.CultureInfo.CurrentCulture, Resources.Strings.TRY_TO_CONNECT_IP_AND_PORT, this.Settings.IpAddress, CommunicatorTcpClient.SETUP_PORT),
            MainViewModelState.Connected => Resources.Strings.CONNECTED_DATA_READED,
            MainViewModelState.CheckingDevice => Resources.Strings.CHECK_NET_LEVEL_MESSAGE,
            MainViewModelState.CheckingDevices => Resources.Strings.DEVICES_CHECKING,
            _ => Resources.Strings.DEFAULT_READY_MESSAGE,
        };
#pragma warning restore IDE0072 // Add missing cases

        #endregion

        #region IDisposable implementation
        public void Dispose()
        {
            this.logger.LogTrace("Dispose");

            this.cancellationTokenSource?.Cancel();

            this.Settings.PropertyChanged -= this.Settings_PropertyChanged;

            // Отписываем обработчики от моделей конфигурации.
            this.NewDeviceConfig = null;
            this.NewRs485Config = null;

            this.DisposeConnectingViewModel();
            this.DisposeNetLevelCheckTimer();
            this.StopTextCommandPolling();
            this.CloseAndDisposeClient();

            GC.SuppressFinalize(this);
        }

        #endregion
    }
}

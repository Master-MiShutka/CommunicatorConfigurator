namespace TMP.Work.CommunicatorPSDTU.Common;

using System;
using System.IO;
using System.Linq;
using System.Net.Sockets;
using System.Text;
using Microsoft.Extensions.Logging;

using Model;
using ViewModels;

public partial class CommunicatorTcpClient : IDisposable
{
#pragma warning disable CA1707 // Identifiers should not contain underscores
    public const int SETUP_PORT = 1001;
#pragma warning restore CA1707 // Identifiers should not contain underscores

    private const int BufferSize = 256;

    /// <summary>
    /// Количество попыток установки TCP-соединения.
    /// </summary>
    private const int ConnectionAttempts = 2;

    private readonly ILogger logger;

    private TcpClient tcpClient;

    private readonly byte[] buffer = new byte[BufferSize];

    private readonly byte[] textBuffer = new byte[1024];

    // Все запросы к устройству используют один сокет и один буфер, поэтому обмен
    // (например, фоновый опрос уровня сигнала и запись конфигурации) должен быть
    // строго последовательным.
    private readonly SemaphoreSlim requestLock = new(initialCount: 1, maxCount: 1);

    private readonly AppSettings appSettings;

    private readonly CancellationToken cancellationToken;

    private readonly Parser.FunctionsAnswerParser answerParser;

    private readonly ConnectingViewModel? connectingViewModel;

    private bool disposed;

    public CommunicatorTcpClient(ILogger logger, AppSettings appSettings, CancellationToken cancellationToken, ConnectingViewModel? connectingViewModel = null)
    {
        this.logger = logger ?? throw new ArgumentNullException(nameof(logger));
        this.appSettings = appSettings ?? throw new ArgumentNullException(nameof(appSettings));
        this.cancellationToken = cancellationToken;
        this.connectingViewModel = connectingViewModel;

        this.logger.LogTrace("CommunicatorTcpClient ctor");

        this.answerParser = new(logger);
        this.tcpClient = new();
    }

    #region Public properties

    public bool Connected => this.tcpClient.Connected;

    /// <summary>
    /// Успешно ли завершился последний запрос на чтение.
    /// </summary>
    public bool LastRequestSucceeded { get; private set; }

    /// <summary>
    /// Текущее TCP-соединение открыто текстовой командой (а не бинарным кадром).
    /// </summary>
    public bool IsTextSession { get; private set; }

    public Func<CommunicatorTcpClient, Task>? OnConnect { get; set; }

    public Action<Exception>? OnError { get; set; }

    public Action? OnCancel { get; set; }

    #endregion

    #region Private methods

    private int RetryCount => Math.Max(1, (int)this.appSettings.RetryCount);

    private TimeSpan SendTimeout => TimeSpan.FromSeconds(Math.Clamp((int)this.appSettings.SendOrReceiveTimeout, 1, ushort.MaxValue));

    private TimeSpan ReceiveTimeout => TimeSpan.FromSeconds(Math.Clamp((int)this.appSettings.SendOrReceiveTimeout, 1, ushort.MaxValue));

    private TimeSpan ConnectionTimeout => TimeSpan.FromSeconds(Math.Clamp((int)this.appSettings.ConnectionWaitTimeout, 1, ushort.MaxValue));

    private async Task<(int SendedBytesCount, Exception? LastException)> TrySendDataAsync(ArraySegment<byte> request, Action<string> uiCallback)
    {
        Exception? lastException = null;

        if (this.tcpClient.Connected == false)
        {
            this.logger.LogError("TrySendData: tcpClient is not connected");

            return (-1, new InvalidOperationException("TCP client is not connected."));
        }

        // Запись 0x10 нельзя повторять: если таймаут сработал после фактической
        // доставки, повтор может применить конфигурацию дважды.
        bool canRetry = request.Count < 2 || request[1] != 0x10;
        int attempts = canRetry ? this.RetryCount : 1;

        for (int currentAttempt = 1; currentAttempt <= attempts; currentAttempt++)
        {
            this.logger.LogTrace("Send: Attempt #{CurrentAttempt}", currentAttempt);

            uiCallback($"{Common.Resources.UI_strings.SendingData} {Common.Resources.UI_strings.Attempt} {currentAttempt}");

            this.connectingViewModel?.ResetTimeout((ushort)(this.appSettings.SendOrReceiveTimeout / 2));

            if (this.cancellationToken.IsCancellationRequested)
            {
                return (-1, new OperationCanceledException(this.cancellationToken));
            }

            using CancellationTokenSource attemptCts = CancellationTokenSource.CreateLinkedTokenSource(this.cancellationToken);
            attemptCts.CancelAfter(this.SendTimeout);

            try
            {
                int sendedBytesCount = 0;

                // SendAsync может записать только часть буфера; остаток отправляем
                // повторно, иначе устройство получит обрезанный кадр.
                while (sendedBytesCount < request.Count)
                {
                    int sent = await this.tcpClient.Client
                        .SendAsync(request.Slice(sendedBytesCount), attemptCts.Token)
                        .ConfigureAwait(false);

                    if (sent <= 0)
                    {
                        throw new IOException("The socket returned 0 bytes while sending.");
                    }

                    sendedBytesCount += sent;
                }

                return (sendedBytesCount, null);
            }
            catch (OperationCanceledException) when (this.cancellationToken.IsCancellationRequested)
            {
                this.logger.LogWarning("TrySendData: the operation was cancelled by the user.");

                return (-1, new OperationCanceledException(this.cancellationToken));
            }
            catch (OperationCanceledException oce)
            {
                this.logger.LogWarning(oce, "TrySendData: Timeout sending data");
                lastException = oce;

                uiCallback($"{Common.Resources.UI_strings.SendingData} {Common.Resources.UI_strings.Pause}");

                if (canRetry == false)
                {
                    return (-1, oce);
                }

                await Task.Delay(this.appSettings.DelayBetweenRetries, this.cancellationToken).ConfigureAwait(false);
            }
            catch (SocketException se)
            {
                this.logger.LogWarning(se, "TrySendData: Network error");
                lastException = se;

                if (canRetry == false)
                {
                    return (-1, se);
                }

                await Task.Delay(this.appSettings.DelayBetweenRetries, this.cancellationToken).ConfigureAwait(false);
            }
            catch (Exception ex)
            {
                this.logger.LogWarning(ex, "TrySendData: Error sending data");

                return (0, ex);
            }
        }

        return (0, lastException);
    }

    private async Task<int> SendRequestAndReceiveDataAsync(string operationDescriptionForLogging, ArraySegment<byte> request)
    {
        try
        {
            await this.requestLock.WaitAsync(this.cancellationToken).ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
            this.logger.LogWarning("SendRequestAndReceiveDataAsync: the operation was cancelled while waiting for the request lock.");

            return -1;
        }
        catch (ObjectDisposedException)
        {
            this.logger.LogWarning("SendRequestAndReceiveDataAsync: the client is already disposed.");

            return -1;
        }

        try
        {
            return await this.SendRequestAndReceiveDataCoreAsync(operationDescriptionForLogging, request).ConfigureAwait(false);
        }
        finally
        {
            if (this.disposed == false)
            {
                this.requestLock.Release();
            }
        }
    }

    private async Task<int> SendRequestAndReceiveDataCoreAsync(string operationDescriptionForLogging, ArraySegment<byte> request)
    {
        this.LastRequestSucceeded = false;

        if (this.tcpClient.Connected == false)
        {
            this.logger.LogError("SendRequestAndReceiveData: tcpClient is not connected");

            return -1;
        }

        void uiCallback(string message) => this.connectingViewModel?.DetailMessage = operationDescriptionForLogging + Environment.NewLine + message;

        try
        {
            await this.DrainAvailableInputAsync().ConfigureAwait(false);

            Array.Clear(this.buffer, 0, this.buffer.Length);

            bool isWriteRequest = request.Count >= 2 && request[1] == 0x10;

            if (isWriteRequest)
            {
                this.logger.LogTrace("ReceiveData: configuration write request ({Count} bytes) is not logged.", request.Count);
            }
            else
            {
                this.logger.LogTrace("ReceiveData: Attempt to send > {Count}", Convert.ToHexString(request));
            }

            (int sendedBytesCount, Exception? lastException) = await this.TrySendDataAsync(request, uiCallback).ConfigureAwait(false);

            if (sendedBytesCount <= 0)
            {
                this.logger.LogCritical(lastException, "SendData: Nothing sent - an error occurred.");

                return -1;
            }

            if (sendedBytesCount != request.Count)
            {
                this.logger.LogWarning("SendData: Sent {SendedBytesCount} bytes, expected to send {Length} bytes.", sendedBytesCount, request.Count);
            }
            else
            {
                this.logger.LogTrace("SendData: Sent {SendedBytesCount} bytes.", sendedBytesCount);
            }

            // Устройство часто игнорирует самый первый запрос после подключения,
            // поэтому для чтения (0x03/0x11) повторяем и отправку. Запись 0x10 не
            // повторяем автоматически, чтобы не выполнить её дважды.
            bool canResend = request.Count >= 2 && request[1] != 0x10;

            // Для чтения не ждём полный 30-секундный таймаут: устройство отвечает
            // за доли секунды, а первый запрос может быть потерян. 5 секунд
            // достаточно, чтобы не заставлять пользователя ждать и успеть
            // переотправить запрос.
            TimeSpan attemptReceiveTimeout = canResend
                ? TimeSpan.FromSeconds(Math.Min(5, this.ReceiveTimeout.TotalSeconds))
                : this.ReceiveTimeout;

            for (int currentAttempt = 1; currentAttempt <= this.RetryCount; currentAttempt++)
            {
                this.logger.LogTrace("ReceiveData: Attempt #{CurrentAttempt}", currentAttempt);

                uiCallback($"{Common.Resources.UI_strings.GettingData} {Common.Resources.UI_strings.Attempt} {currentAttempt}");

                this.connectingViewModel?.ResetTimeout((ushort)Math.Max(1, Math.Ceiling(attemptReceiveTimeout.TotalSeconds)));

                if (this.cancellationToken.IsCancellationRequested)
                {
                    return -1;
                }

                if (currentAttempt > 1 && canResend)
                {
                    this.logger.LogTrace("ReceiveData: resending request before attempt #{CurrentAttempt}", currentAttempt);

                    (int resendBytes, Exception? resendException) = await this.TrySendDataAsync(request, uiCallback).ConfigureAwait(false);

                    if (resendBytes <= 0)
                    {
                        this.logger.LogWarning(resendException, "ReceiveData: resend failed on attempt #{CurrentAttempt}", currentAttempt);

                        return -1;
                    }
                }

                using CancellationTokenSource attemptCts = CancellationTokenSource.CreateLinkedTokenSource(this.cancellationToken);
                attemptCts.CancelAfter(attemptReceiveTimeout);

                int totalReceived = 0;

                try
                {
                    // Ответ может прийти несколькими TCP-сегментами. Для 0x03/0x11
                    // полная длина определяется байтом количества данных, для 0x10
                    // ответ всегда 8 байт, для исключения — 5 байт.
                    while (true)
                    {
                        int received = await this.tcpClient.Client
                            .ReceiveAsync(this.buffer.AsMemory(totalReceived, this.buffer.Length - totalReceived), attemptCts.Token)
                            .ConfigureAwait(false);

                        if (received == 0)
                        {
                            this.logger.LogWarning("ReceiveData: the remote side closed the connection.");

                            return -1;
                        }

                        totalReceived += received;

                        int expectedLength = GetExpectedResponseLength(this.buffer, totalReceived);

                        if (expectedLength < 0)
                        {
                            // Заголовок ещё не получен полностью — продолжаем читать.
                            continue;
                        }

                        if (expectedLength == 0)
                        {
                            // Неизвестная функция: не можем определить длину, считаем
                            // полученный сегмент ответом (поведение для совместимости).
                            break;
                        }

                        if (expectedLength > this.buffer.Length)
                        {
                            this.logger.LogError(
                                "ReceiveData: declared response length {Expected} exceeds buffer {BufferSize}.",
                                expectedLength,
                                this.buffer.Length);

                            return -1;
                        }

                        if (totalReceived < expectedLength)
                        {
                            continue;
                        }

                        if (totalReceived > expectedLength)
                        {
                            this.logger.LogWarning(
                                "ReceiveData: received {Received} bytes, expected {Expected}; extra bytes belong to a later response.",
                                totalReceived,
                                expectedLength);

                            totalReceived = expectedLength;
                        }

                        break;
                    }

                    if (this.tcpClient.Client.Available > 0)
                    {
                        this.logger.LogWarning("Still available {Available} bytes after receive.", this.tcpClient.Client.Available);
                    }

                    this.logger.LogTrace(
                        "Received {Received} bytes : {BytesArrayAsHex}, number of attempts: {Attempts}",
                        totalReceived,
                        Convert.ToHexString(this.buffer, 0, totalReceived),
                        currentAttempt);

                    this.LastRequestSucceeded = totalReceived > 0;

                    return totalReceived;
                }
                catch (OperationCanceledException) when (this.cancellationToken.IsCancellationRequested)
                {
                    this.logger.LogWarning("ReceiveData: the operation was cancelled by the user.");

                    return -1;
                }
                catch (OperationCanceledException oce)
                {
                    this.logger.LogWarning(oce, "ReceiveData: Timeout waiting for data");
                    lastException = oce;

                    uiCallback($"{Common.Resources.UI_strings.GettingData} {Common.Resources.UI_strings.Pause}");

                    if (totalReceived > 0)
                    {
                        // Часть кадра уже прочитана; повторная отправка запроса
                        // могла бы склеить старый и новый ответы.
                        return -1;
                    }

                    await Task.Delay(this.appSettings.DelayBetweenRetries, this.cancellationToken).ConfigureAwait(false);
                }
                catch (SocketException se)
                {
                    this.logger.LogWarning(se, "ReceiveData: Network error");
                    lastException = se;

                    if (totalReceived > 0)
                    {
                        return -1;
                    }

                    await Task.Delay(this.appSettings.DelayBetweenRetries, this.cancellationToken).ConfigureAwait(false);
                }
                catch (Exception ex)
                {
                    this.logger.LogError(ex, "ReceiveData: Error while receiving data");

                    return -1;
                }
            }

            this.logger.LogError(lastException, "ReceiveData: no data received after {Attempts} attempts.", this.RetryCount);

            return -1;
        }
        catch (OperationCanceledException) when (this.cancellationToken.IsCancellationRequested)
        {
            this.logger.LogWarning("SendRequestAndReceiveDataAsync: the operation was cancelled by the user.");

            return -1;
        }
        catch (Exception e)
        {
            this.logger.LogCritical(e, "SendRequestAndReceiveDataAsync: An error occurred.");

            return -1;
        }
    }

    /// <summary>
    /// Возвращает полную длину ответа Modbus RTU по уже прочитанному заголовку.
    /// -1 — заголовок ещё не полон, 0 — функция неизвестна (длина не определяется).
    /// </summary>
    private static int GetExpectedResponseLength(byte[] data, int received)
    {
        if (received < 2)
        {
            return -1;
        }

        byte function = data[1];

        if ((function & 0x80) != 0)
        {
            return 5;
        }

        if (function == 0x10)
        {
            return 8;
        }

        if (function is 0x03 or 0x11)
        {
            if (received < 3)
            {
                return -1;
            }

            return 3 + data[2] + 2;
        }

        return 0;
    }

    private async Task DrainAvailableInputAsync()
    {
        if (this.tcpClient.Connected == false || this.tcpClient.Client.Available == 0)
        {
            return;
        }

        byte[] drain = new byte[Math.Min(this.buffer.Length, Math.Max(1, this.tcpClient.Client.Available))];
        using CancellationTokenSource drainCts = CancellationTokenSource.CreateLinkedTokenSource(this.cancellationToken);
        drainCts.CancelAfter(TimeSpan.FromMilliseconds(100));

        try
        {
            while (this.tcpClient.Client.Available > 0)
            {
                int received = await this.tcpClient.Client
                    .ReceiveAsync(drain.AsMemory(), drainCts.Token)
                    .ConfigureAwait(false);

                if (received <= 0)
                {
                    break;
                }
            }
        }
        catch (OperationCanceledException)
        {
            // Поздний ответ не успел прийти за 100 мс — следующий запрос
            // всё равно начнёт обмен с чистым буфером.
        }
        catch (SocketException)
        {
            // Сокет всё равно будет проверен основным запросом.
        }
    }

    #endregion

    #region Public methods

    public void Close()
    {
        try
        {
            this.tcpClient.Close();
        }
        catch (Exception e)
        {
            this.logger.LogWarning(e, "Close: error while closing the TCP client.");
        }
    }

    /// <summary>
    /// Устанавливает соединение с устройством. Выполняется не более двух попыток.
    /// </summary>
    /// <param name="ipaddress">IPv4-адрес устройства; если не задан — берётся из настроек.</param>
    public Task<bool> ConnectAsync(string? ipaddress = null)
        => this.ConnectAsync(ipaddress, invokeOnConnect: true);

    private async Task<bool> ConnectAsync(string? ipaddress, bool invokeOnConnect)
    {
        this.logger.LogTrace("CommunicatorTcpClient ConnectAsync");

        string host = string.IsNullOrWhiteSpace(ipaddress) ? this.appSettings.IpAddress : ipaddress;

        this.connectingViewModel?.DetailMessage = string.Format(
            System.Globalization.CultureInfo.CurrentCulture,
            Resources.Strings.TRY_TO_CONNECT_IP_AND_PORT,
            host,
            SETUP_PORT);

        if (string.IsNullOrWhiteSpace(host))
        {
            ArgumentException emptyHostException = new("IP address is empty.", nameof(ipaddress));

            this.logger.LogError(emptyHostException, "ConnectAsync: IP address is empty.");

            this.OnError?.Invoke(emptyHostException);

            return false;
        }

        if (this.tcpClient.Connected)
        {
            return true;
        }

        string targetHost = host.Trim();
        Exception? lastException = null;

        for (int attempt = 1; attempt <= ConnectionAttempts; attempt++)
        {
            if (this.disposed || this.cancellationToken.IsCancellationRequested)
            {
                this.OnCancel?.Invoke();

                return false;
            }

            this.logger.LogTrace(
                "ConnectAsync: attempt {Attempt}/{Attempts} to {Host}:{Port}.",
                attempt,
                ConnectionAttempts,
                targetHost,
                SETUP_PORT);

            this.connectingViewModel?.ResetTimeout((ushort)Math.Clamp((int)this.appSettings.ConnectionWaitTimeout, 1, ushort.MaxValue));

            try
            {
                using CancellationTokenSource timeoutCts = CancellationTokenSource.CreateLinkedTokenSource(this.cancellationToken);
                timeoutCts.CancelAfter(this.ConnectionTimeout);

                await this.tcpClient.ConnectAsync(targetHost, SETUP_PORT, timeoutCts.Token);

                lastException = null;

                break;
            }
            catch (OperationCanceledException) when (this.cancellationToken.IsCancellationRequested)
            {
                this.logger.LogWarning(Resources.Strings.OPERATION_CANCELED);

                this.OnCancel?.Invoke();

                return false;
            }
            catch (OperationCanceledException oce)
            {
                lastException = oce;

                this.logger.LogWarning(
                    oce,
                    "ConnectAsync: attempt {Attempt}/{Attempts} timed out.",
                    attempt,
                    ConnectionAttempts);
            }
            catch (SocketException se)
            {
                lastException = se;

                if (se.SocketErrorCode == SocketError.TimedOut)
                {
                    this.logger.LogWarning(
                        se,
                        "ConnectAsync: attempt {Attempt}/{Attempts} timed out.",
                        attempt,
                        ConnectionAttempts);
                }
                else
                {
                    this.logger.LogWarning(
                        se,
                        "ConnectAsync: attempt {Attempt}/{Attempts} failed with {SocketErrorCode}.",
                        attempt,
                        ConnectionAttempts,
                        se.SocketErrorCode);
                }
            }
            catch (Exception e)
            {
                string trace = TMP.Shared.Common.Utils.GetExceptionDetails(e);

                this.logger.LogCritical(Resources.Strings.ERROR_OCCURED + " :: {Msg}\n{Trace}", e.Message, trace);

                this.OnError?.Invoke(e);

                return false;
            }

            if (attempt >= ConnectionAttempts)
            {
                break;
            }

            this.logger.LogWarning(
                "ConnectAsync: attempt {Attempt}/{Attempts} failed, retrying.",
                attempt,
                ConnectionAttempts);

            // После неудачной попытки сокет может быть непригоден — создаём новый.
            this.tcpClient.Dispose();
            this.tcpClient = new TcpClient();

            try
            {
                await Task.Delay(this.appSettings.DelayBetweenRetries, this.cancellationToken);
            }
            catch (OperationCanceledException)
            {
                this.OnCancel?.Invoke();

                return false;
            }
        }

        if (lastException is not null)
        {
            this.logger.LogCritical(
                lastException,
                "ConnectAsync: failed after {Attempts} attempts.",
                ConnectionAttempts);

            this.OnError?.Invoke(lastException);

            return false;
        }

        this.logger.LogTrace("Connected to {Host}:{Port}.", targetHost, SETUP_PORT);

        try
        {
            if (invokeOnConnect && this.OnConnect is not null)
            {
                await this.OnConnect.Invoke(this);
            }

            return true;
        }
        catch (OperationCanceledException) when (this.cancellationToken.IsCancellationRequested)
        {
            this.logger.LogWarning(Resources.Strings.OPERATION_CANCELED);

            this.OnCancel?.Invoke();

            return false;
        }
        catch (Exception e)
        {
            string trace = TMP.Shared.Common.Utils.GetExceptionDetails(e);

            this.logger.LogCritical(Resources.Strings.ERROR_OCCURED + " :: {Msg}\n{Trace}", e.Message, trace);

            this.OnError?.Invoke(e);

            return false;
        }
    }

    /// <summary>
    /// Выполняет текстовую команду служебного канала (см. docs/PROTOCOL.md).
    /// </summary>
    /// <param name="command">Команда без CR/LF, например <c>STATUS</c>.</param>
    /// <param name="cancellationToken">Дополнительный маркер отмены.</param>
    /// <returns>Результат с полным ответом устройства.</returns>
    public async Task<TextCommandResult> ExecuteTextCommandAsync(string command, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(command))
        {
            return TextCommandResult.Fail(command ?? string.Empty, "command is empty");
        }

        string normalized = command.Trim();

        // Устройство обрезает строку до 128 байт вместе с CRLF.
        if (normalized.Length > 126)
        {
            return TextCommandResult.Fail(normalized, "command is too long (max 126 bytes)");
        }

        if (normalized.Any(character => character > 0x7F))
        {
            return TextCommandResult.Fail(normalized, "command must contain ASCII characters only");
        }

        if (normalized.IndexOfAny(['\r', '\n']) >= 0)
        {
            return TextCommandResult.Fail(normalized, "command must contain one line");
        }

        if (this.disposed || this.tcpClient.Connected == false)
        {
            return TextCommandResult.Fail(normalized, "TCP client is not connected");
        }

        using CancellationTokenSource linkedCts = CancellationTokenSource.CreateLinkedTokenSource(
            this.cancellationToken,
            cancellationToken);

        try
        {
            await this.requestLock.WaitAsync(linkedCts.Token).ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
            return TextCommandResult.Fail(normalized, "cancelled");
        }
        catch (ObjectDisposedException)
        {
            return TextCommandResult.Fail(normalized, "client is disposed");
        }

        try
        {
            using CancellationTokenSource timeoutCts = CancellationTokenSource.CreateLinkedTokenSource(linkedCts.Token);
            timeoutCts.CancelAfter(TimeSpan.FromSeconds(Math.Clamp((int)this.appSettings.SendOrReceiveTimeout, 3, 15)));

            this.IsTextSession = true;

            byte[] request = Encoding.ASCII.GetBytes(normalized + "\r\n");

            this.logger.LogTrace("TXT > {Command}", normalized);

            int sent = 0;

            while (sent < request.Length)
            {
                int chunk = await this.tcpClient.Client
                    .SendAsync(new ArraySegment<byte>(request, sent, request.Length - sent), timeoutCts.Token)
                    .ConfigureAwait(false);

                if (chunk <= 0)
                {
                    this.IsTextSession = false;
                    return TextCommandResult.Fail(normalized, "socket closed while sending the command");
                }

                sent += chunk;
            }

            string response = await this.ReadTextResponseAsync(timeoutCts.Token).ConfigureAwait(false);

            this.logger.LogTrace("TXT < {Response}", response.Replace("\r", "\\r").Replace("\n", "\\n"));

            return TextCommandResult.Parse(normalized, response);
        }
        catch (OperationCanceledException) when (this.cancellationToken.IsCancellationRequested || cancellationToken.IsCancellationRequested)
        {
            this.IsTextSession = false;
            return TextCommandResult.Fail(normalized, "cancelled");
        }
        catch (OperationCanceledException)
        {
            this.IsTextSession = false;
            this.logger.LogWarning("TXT: command '{Command}' timed out.", normalized);

            return TextCommandResult.Fail(normalized, "timeout");
        }
        catch (SocketException se)
        {
            this.IsTextSession = false;
            this.logger.LogWarning(se, "TXT: network error while executing '{Command}'.", normalized);

            return TextCommandResult.Fail(normalized, $"{se.SocketErrorCode}: {se.Message}");
        }
        catch (Exception e)
        {
            this.IsTextSession = false;
            this.logger.LogError(e, "TXT: error while executing '{Command}'.", normalized);

            return TextCommandResult.Fail(normalized, e.Message);
        }
        finally
        {
            if (this.disposed == false)
            {
                this.requestLock.Release();
            }
        }
    }

    private async Task<string> ReadTextResponseAsync(CancellationToken cancellationToken)
    {
        StringBuilder response = new();

        while (response.Length < 8192)
        {
            int received = await this.tcpClient.Client.ReceiveAsync(this.textBuffer.AsMemory(), cancellationToken).ConfigureAwait(false);

            if (received <= 0)
            {
                break;
            }

            response.Append(Encoding.ASCII.GetString(this.textBuffer, 0, received));

            if (response.Length >= 2 && response[^2] == '\r' && response[^1] == '\n')
            {
                // ATRAW/LOG/URCLOG могут отдать ответ несколькими пакетами, а первая
                // строка уже заканчиваться CRLF. Ждём короткую паузу в линии и
                // дочитываем продолжение, пока данные действительно приходят.
                do
                {
                    await Task.Delay(100, cancellationToken).ConfigureAwait(false);

                    while (this.tcpClient.Client.Available > 0 && response.Length < 8192)
                    {
                        int extra = await this.tcpClient.Client.ReceiveAsync(this.textBuffer.AsMemory(), cancellationToken).ConfigureAwait(false);

                        if (extra <= 0)
                        {
                            break;
                        }

                        response.Append(Encoding.ASCII.GetString(this.textBuffer, 0, extra));
                    }
                }
                while (this.tcpClient.Client.Available > 0 && response.Length < 8192);

                break;
            }
        }

        return response.ToString();
    }

    /// <summary>
    /// Переоткрывает TCP-сессию без повторного чтения конфигурации.
    /// </summary>
    public async Task<bool> ReconnectAsync(int delayMs = 0)
    {
        try
        {
            await this.requestLock.WaitAsync(this.cancellationToken).ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
            return false;
        }
        catch (ObjectDisposedException)
        {
            return false;
        }

        try
        {
            if (this.disposed)
            {
                return false;
            }

            this.Close();
            this.tcpClient.Dispose();
            this.tcpClient = new TcpClient();
            this.IsTextSession = false;

            // Устройство держит закрытую setup-сессию ещё некоторое время;
            // без паузы новая сессия может быть принята, но не обслужена.
            if (delayMs > 0)
            {
                await Task.Delay(delayMs, this.cancellationToken).ConfigureAwait(false);
            }

            return await this.ConnectAsync(ipaddress: null, invokeOnConnect: false).ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
            return false;
        }
        catch (ObjectDisposedException)
        {
            return false;
        }
        finally
        {
            if (this.disposed == false)
            {
                this.requestLock.Release();
            }
        }
    }

    /// <summary>
    /// Гарантирует соединение, начатое текстовой командой.
    /// </summary>
    public async Task<bool> EnsureTextSessionAsync()
    {
        if (this.IsTextSession && this.Connected)
        {
            return true;
        }

        bool connected = await this.ReconnectAsync(delayMs: 16_000).ConfigureAwait(false);

        if (connected)
        {
            // Соединение свежее; первый байт следующей команды будет текстовым.
            this.IsTextSession = true;
        }

        return connected;
    }

    /// <summary>
    /// Помечает текущую текстовую сессию непригодной для следующего опроса.
    /// </summary>
    public void InvalidateTextSession()
    {
        this.IsTextSession = false;
    }

    /// <summary>
    /// Чтение информации об устройстве.
    /// </summary>
    public async Task<Info> ReadInfoAsync()
    {
        this.logger.LogTrace("ReadInfo: start reading version");

        Model.Info result = new();

        int receivedBytes = await this.SendRequestAndReceiveDataAsync(Resources.UI_strings.ReadingVersion, Requests.ReadVersionRequest).ConfigureAwait(false);

        if (receivedBytes > 0)
        {
            this.answerParser.ParseInfo(this.buffer.AsSpan(0, receivedBytes), ref result);

            this.logger.LogTrace("ReadInfo result: {Result}", result);
        }
        else
        {
            this.logger.LogWarning("ReadInfo: The operation failed.");
        }

        return result;
    }

    /// <summary>
    /// Чтение конфигурации сети.
    /// </summary>
    public async Task<Model.NetworkConfig> ReadNetworkConfigAsync()
    {
        this.logger.LogTrace("ReadNetworkConfig: start reading network configuration");

        Model.NetworkConfig networkConfig = new();

        int receivedBytes = await this.SendRequestAndReceiveDataAsync(Resources.UI_strings.ReadingNetworkConfiguration, Requests.ReadNetworkConfigRequest).ConfigureAwait(false);

        if (receivedBytes > 0)
        {
            this.answerParser.ParseNetworkConfig(this.buffer.AsSpan(0, receivedBytes), ref networkConfig);

            this.logger.LogTrace("ReadNetworkConfig result: {Result}", networkConfig);
        }
        else
        {
            this.logger.LogWarning("ReadNetworkConfig: the operation failed.");
        }

        return networkConfig;
    }

    /// <summary>
    /// Чтение уровня сигнала и режима сети.
    /// </summary>
    public async Task<(string NetMode, byte NetLevel)> ReadNetworkModeAndLevelAsync()
    {
        this.logger.LogTrace("ReadNetworkModeAndLevel: start reading signal strength and network mode");

        (string netMode, byte netLevel) result = (string.Empty, 0);

        int receivedBytes = await this.SendRequestAndReceiveDataAsync(Resources.UI_strings.CheckingSignalLevelAndConnectionType, Requests.ReadNetworkLevelRequest).ConfigureAwait(false);

        if (receivedBytes > 0)
        {
            this.answerParser.ParseNetworkModeAndLevel(this.buffer.AsSpan(0, receivedBytes), ref result);
        }
        else
        {
            this.logger.LogWarning("ReadNetworkModeAndLevel: the operation failed.");
        }

        this.logger.LogTrace("ReadNetworkModeAndLevel result: {NetMode}, signal strength: {NetLevel}.", result.netMode, result.netLevel);

        return result;
    }

    /// <summary>
    /// Чтение конфигурации устройства.
    /// </summary>
    public async Task<(Model.Config DeviceConfig, Model.SerialConfig SerialConfig)> ReadConfig()
    {
        this.logger.LogTrace("ReadConfig: start reading configuration");

        (Model.Config deviceConfig, Model.SerialConfig serialConfig) result = new(new Config(), new SerialConfig());

        int receivedBytes = await this.SendRequestAndReceiveDataAsync(Resources.UI_strings.ReadingDeviceConfiguration, Requests.ReadConfigRequest).ConfigureAwait(false);

        if (receivedBytes > 0)
        {
            this.answerParser.ParseConfig(this.buffer.AsSpan(0, receivedBytes), ref result);

            this.logger.LogTrace("ReadConfig: configuration received ({Length} bytes).", receivedBytes);
        }
        else
        {
            this.logger.LogWarning("ReadConfig: the operation failed.");
        }

        return result;
    }

    /// <summary>
    /// Запись конфигурации устройства.
    /// </summary>
    public async Task<bool> WriteDeviceConfig(Model.Config deviceConfig, Model.SerialConfig serialConfig)
    {
        this.logger.LogTrace("WriteDeviceConfig: start recording new configuration");

        if (this.IsTextSession)
        {
            if (await this.ReconnectAsync(delayMs: 16_000).ConfigureAwait(false) == false)
            {
                this.logger.LogWarning("WriteDeviceConfig: failed to open a binary session.");

                return false;
            }
        }

        ArraySegment<byte> packet = Builder.RequestBuilder.WriteDeviceConfigRequest(deviceConfig, serialConfig, this.logger);

        int receivedBytes = await this.SendRequestAndReceiveDataAsync(Resources.UI_strings.IsWritingNewDeviceConfiguration, packet).ConfigureAwait(false);

        this.logger.LogTrace("WriteDeviceConfig: sent {Sent} bytes, received {Received} bytes.", packet.Count, receivedBytes);

        if (receivedBytes < 5)
        {
            this.logger.LogWarning("WriteDeviceConfig: the operation failed - no response.");

            return false;
        }

        ModbusRtuPacketStatus status = Utils.PacketOfBytes.CheckModbusFunctionAndCrc(this.buffer.AsSpan(0, receivedBytes), 0x10, this.logger);

        if (status == ModbusRtuPacketStatus.ExceptionResponse)
        {
            byte errorCode = receivedBytes > 2 ? this.buffer[2] : (byte)0;

            this.logger.LogError("WriteDeviceConfig: device returned error code 0x{ErrorCode:X2}.", errorCode);

            return false;
        }

        if (status != ModbusRtuPacketStatus.Success)
        {
            this.logger.LogWarning("WriteDeviceConfig: invalid response ({Status}).", status);

            return false;
        }

        // Успешный ответ: 01 10 FC 00 00 0E 71 9D; байт 3 содержит код ошибки (0 — успех).
        byte resultCode = this.buffer[3];

        switch (resultCode)
        {
            case 0x00:
                this.logger.LogInformation("WriteDeviceConfig: there are no errors.");

                return true;

            case 0x02:
                this.logger.LogError("WriteDeviceConfig: invalid write address. Error in Write Address or Number of Write Registers fields.");

                break;

            case 0x03:
                this.logger.LogError("WriteDeviceConfig: error in data fields.");

                break;

            case 0x06:
                this.logger.LogError("WriteDeviceConfig: error in the CRC16 field, the checksum of the parcel is not calculated correctly.");

                break;

            default:
                this.logger.LogError("WriteDeviceConfig: unknown error code 0x{ErrorCode:X2}.", resultCode);

                break;
        }

        return false;
    }

    #endregion

    #region IDisposable implementation

    public void Dispose()
    {
        if (this.disposed)
        {
            return;
        }

        this.disposed = true;

        this.logger.LogTrace("Dispose");

        this.connectingViewModel?.Dispose();

        this.tcpClient.Dispose();
        this.requestLock.Dispose();

        GC.SuppressFinalize(this);
    }

    #endregion
}

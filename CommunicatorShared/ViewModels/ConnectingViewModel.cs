using System.Diagnostics;
using Microsoft.Extensions.Logging;
using PropertyChanged.SourceGenerator;

namespace TMP.Work.CommunicatorPSDTU.Common.ViewModels
{
    public sealed partial class ConnectingViewModel : CommunityToolkit.Mvvm.ComponentModel.ObservableObject, IDisposable
    {
        private readonly ILogger logger;

        /// <summary>
        /// Заголовок кнопки отмена
        /// </summary>
        [Notify(set: Setter.Private)] private string cancelCommandHeader = Resources.Strings.CANCEL_COMMAND_HEADER;

        /// <summary>
        /// Описание текущего действия
        /// </summary>
        [Notify(set: Setter.Internal)] private string? detailMessage;

        /// <summary>
        /// Значение времени с момента старта подключения
        /// </summary>
        [Notify(set: Setter.Private)] private string? elapsedTime;

        /// <summary>
        /// Флаг видимости прогресса
        /// </summary>
        [Notify(set: Setter.Public)] private bool isProgressVisible = true;

        /// <summary>
        /// Флаг наличия подключения
        /// </summary>
        [Notify(set: Setter.Private)] private bool isConnected;

        [AlsoNotify(nameof(Remaining))]
        [Notify(set: Setter.Public)] private ushort timeout;

        private System.Threading.Timer? timer;
        private readonly Stopwatch stopwatch;

        private readonly CancellationTokenSource cancellationTokenSource;

        private bool isCancelled;

        private long stopwatchStartMilliseconds;

        /// <summary>
        /// Создание модели представления для диалога подключения к устройству
        /// </summary>
        /// <param name="logger">Ссылка на журнал</param>
        /// <param name="cancellationTokenSource">Маркер отмены операции</param>
        /// <param name="timeout">Таймаут в секундах</param>
        public ConnectingViewModel(ILogger logger, CancellationTokenSource cancellationTokenSource, ushort timeout)
        {
            this.logger = logger;
            this.logger.LogTrace("ConnectingViewModel ctor");

            this.cancellationTokenSource = cancellationTokenSource;

            this.stopwatch = new Stopwatch();

            this.timeout = timeout;
        }

        #region Public properties

        public double Remaining => Math.Max(0, this.Timeout - ((this.stopwatch.ElapsedMilliseconds - this.stopwatchStartMilliseconds) / 1_000d));

        #endregion

        #region Private methods

        [RelayCommand(CanExecute = nameof(CanCancel))]
        private void Cancel()
        {
            if (this.isCancelled)
            {
                return;
            }

            this.isCancelled = true;

            this.CancelCommandHeader = Resources.UI_strings.IS_CANCELLING_COMMAND_HEADER;

            try
            {
                this.cancellationTokenSource.Cancel();
            }
            catch (ObjectDisposedException e)
            {
                this.logger.LogWarning(e, "Cancel: the cancellation token source is already disposed.");
            }

            this.CancelCommand.NotifyCanExecuteChanged();

            this.DetailMessage += System.Environment.NewLine;

            this.DetailMessage += Resources.Strings.OPERATION_CANCELLING;
        }

        private bool CanCancel() => this.isCancelled == false;

        private void ConnectionTimerCallback(object? state)
        {
            double elapsedSeconds = (this.stopwatch.ElapsedMilliseconds - this.stopwatchStartMilliseconds) / 1_000d;

            this.ElapsedTime = string.Format(
                System.Globalization.CultureInfo.CurrentCulture,
                Resources.Strings.PASSED_N_SECONDS,
                elapsedSeconds);

            this.OnPropertyChanged(nameof(this.Remaining));
        }

        #endregion

        #region Public methods

        /// <summary>
        /// Запуск таймеров.
        /// </summary>
        public void StartTimers()
        {
            this.StopTimers();

            this.stopwatch.Start();
            this.timer = new System.Threading.Timer(callback: this.ConnectionTimerCallback, null, TimeSpan.Zero, TimeSpan.FromSeconds(1));
        }

        /// <summary>
        /// Остановка таймеров.
        /// </summary>
        public void StopTimers()
        {
            this.timer?.Dispose();
            this.timer = null;

            if (this.stopwatch.IsRunning)
            {
                this.stopwatch.Stop();
            }
        }

        /// <summary>
        /// Сброс таймера
        /// </summary>
        /// <param name="timeout">Новое значение в секундах</param>
        public void ResetTimeout(ushort timeout)
        {
            this.timeout = timeout;
            this.stopwatchStartMilliseconds = this.stopwatch.ElapsedMilliseconds;

            this.ElapsedTime = string.Format(
                System.Globalization.CultureInfo.CurrentCulture,
                Resources.Strings.PASSED_N_SECONDS,
                0d);

            this.OnPropertyChanged(nameof(this.Timeout));
            this.OnPropertyChanged(nameof(this.Remaining));
        }

        #endregion

        #region IDisposable implementation
        public void Dispose()
        {
            this.logger.LogTrace("Dispose");

            this.StopTimers();

            GC.SuppressFinalize(this);
        }

        #endregion
    }
}

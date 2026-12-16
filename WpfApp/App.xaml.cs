using System.IO;
using System.Linq;
using System.Windows;
using Microsoft.Extensions.Logging;

namespace TMP.Work.CommunicatorPSDTU.UI.Wpf
{
    using Common.ViewModels;
    using TMP.Work.Common.Logger;
    using TMP.Work.CommunicatorPSDTU.Common;

    /// <summary>
    /// Interaction logic for App.xaml
    /// </summary>
    public partial class App : Application, IDisposable
    {
        const string LOGGER_NAME = "CommunicatorPSDTU";

        private ILoggerFactory? loggerFactory;

        static ILogger? logger;

        private MainViewModel? mainViewModel;

        private static TextFileLoggerProvider? loggerProvider;

        // Debug-логгер создаётся в OnStartup: для /debug нужен отдельный
        // файл, который перезаписывается при каждом запуске.
        static App() =>
            AppDomain.CurrentDomain.UnhandledException += CurrentDomain_UnhandledException;

        public App()
        {
            this.DispatcherUnhandledException += this.App_DispatcherUnhandledException;

            System.Text.Encoding.RegisterProvider(System.Text.CodePagesEncodingProvider.Instance);

#if DEBUG

            System.Diagnostics.PresentationTraceSources.DataBindingSource.Listeners.Add(new System.Diagnostics.DefaultTraceListener());
            System.Diagnostics.PresentationTraceSources.DataBindingSource.Switch.Level = System.Diagnostics.SourceLevels.Warning;

            System.Windows.BaseCompatibilityPreferences.HandleDispatcherRequestProcessingFailure = System.Windows.BaseCompatibilityPreferences.HandleDispatcherRequestProcessingFailureOptions.Throw;

#endif

#pragma warning disable WPF0001 // Type is for evaluation purposes only and is subject to change or removal in future updates. Suppress this diagnostic to proceed.
            // this.ThemeMode = ThemeMode.System;
#pragma warning restore WPF0001 // Type is for evaluation purposes only and is subject to change or removal in future updates. Suppress this diagnostic to proceed.

        }

        private static void CurrentDomain_FirstChanceException(object? sender, System.Runtime.ExceptionServices.FirstChanceExceptionEventArgs e)
        {
            var trace = TMP.Shared.Common.Utils.GetExceptionDetails(e.Exception);

            string message = $"App_FirstChanceException :: {e.Exception.Message}\n" + trace;

            logger?.LogError(e.Exception, message);
        }

        private static void CurrentDomain_UnhandledException(object sender, UnhandledExceptionEventArgs e)
        {
            string errorMsg = (e.ExceptionObject as Exception)?.Message ?? Common.Resources.Strings.ERROR_OCCURED;

            var trace = TMP.Shared.Common.Utils.GetExceptionDetails(e.ExceptionObject as Exception);

            string message = $"CurrentDomain_UnhandledException :: {errorMsg}\n" + trace;

            logger?.LogError(e.ExceptionObject as Exception, message);
        }

        private void App_DispatcherUnhandledException(object sender, System.Windows.Threading.DispatcherUnhandledExceptionEventArgs e)
        {
            var trace = TMP.Shared.Common.Utils.GetExceptionDetails(e.Exception);

            string message = $"App_DispatcherUnhandledException :: {e.Exception.Message}\n" + trace;

            logger?.LogError(e.Exception, message);

            // Не оставляем пользователя один на один с «молчащим» приложением: показываем
            // сообщение, но не даём необработанному исключению завершить процесс.
            try
            {
                System.Windows.MessageBox.Show(
                    $"{Common.Resources.Strings.ERROR_OCCURED}{Environment.NewLine}{Environment.NewLine}{e.Exception.Message}",
                    "Communicator",
                    System.Windows.MessageBoxButton.OK,
                    System.Windows.MessageBoxImage.Error);
            }
            catch
            {
                // Если показать сообщение не удалось, хотя бы запись в журнале уже сделана.
            }

            e.Handled = true;
        }

        protected override void OnStartup(StartupEventArgs e)
        {
            bool isSlashDebug = e.Args.Any(i => i.Equals("/debug", StringComparison.OrdinalIgnoreCase));
            bool isDebug = isSlashDebug || e.Args.Any(i => i.Contains("--debug", StringComparison.OrdinalIgnoreCase));
            bool isTrace = e.Args.Any(i => i.Contains("--trace", StringComparison.OrdinalIgnoreCase));

            LogLevel logLevel = isSlashDebug || isTrace
                ? LogLevel.Trace
                : isDebug
                    ? LogLevel.Debug
                    : LogLevel.Warning;

            string logFileName;

            PrepareLogs(isDebug);

            if (isDebug)
            {
                logFileName = "CommunicatorPSDTU_debug.log";
            }
            else
            {
                logFileName = "CommunicatorPSDTU_journal.log";
            }

            try
            {
                loggerProvider = new TextFileLoggerProvider(logFileName) { MinLevel = logLevel };

                this.loggerFactory = LoggerFactory.Create(builder =>
                {
                    builder.SetMinimumLevel(LogLevel.Trace);
                    builder.AddProvider(loggerProvider);
                });

                logger = this.loggerFactory.CreateLogger(LOGGER_NAME);
            }
            catch (Exception ex)
            {
                // Ошибка открытия файла журнала (занятый файл, нет прав) не должна
                // мешать запуску приложения.
                logger = Microsoft.Extensions.Logging.Abstractions.NullLogger.Instance;
                logger.LogError(ex, "Failed to initialize file logger.");
                this.loggerFactory?.Dispose();
                this.loggerFactory = null;
                loggerProvider?.Dispose();
                loggerProvider = null;
            }

            logger.LogTrace("App OnStartup");
            logger.LogTrace("Log level: {Level}", logLevel);

            if (isDebug)
            {
                logger.LogInformation("Detailed debug logging enabled. File: {File}", logFileName);
            }

            base.OnStartup(e);

            this.mainViewModel = new(logger);

            var mainWindow = new MainWindow()
            {
                DataContext = this.mainViewModel,
            };

            mainWindow.Show();
        }

        private static void PrepareLogs(bool isDebug)
        {
            try
            {
                string directory = System.IO.Directory.GetCurrentDirectory();

                if (isDebug)
                {
                    foreach (string file in System.IO.Directory.GetFiles(directory, "CommunicatorPSDTU_debug*.log"))
                    {
                        System.IO.File.Delete(file);
                    }
                }

                // Новый файл создаст логгер, поэтому оставляем два старых:
                // всего после запуска будет не больше трёх журналов.
                CleanupOldLogs(directory, keep: 2);
            }
            catch
            {
                // Не мешаем запуску, если старый файл занят или удалить его нельзя.
            }
        }

        private static void CleanupOldLogs(string directory, int keep)
        {
            try
            {
                FileInfo[] logs =
                [
                    .. System.IO.Directory
                        .GetFiles(directory, "CommunicatorPSDTU_*.log")
                        .Select(path => new FileInfo(path))
                        .OrderByDescending(file => file.LastWriteTimeUtc),
                ];

                foreach (FileInfo file in logs.Skip(keep))
                {
                    file.Delete();
                }
            }
            catch
            {
                // Очистка логов не должна препятствовать работе приложения.
            }
        }

        protected override void OnExit(ExitEventArgs e)
        {
            logger?.LogTrace("App OnExit");

            if (this.mainViewModel != null)
            {
                try
                {
                    AppSettingsStore.Save(this.mainViewModel.Settings);
                }
                catch (Exception ex)
                {
                    logger?.LogError(ex, "Не удалось сохранить настройки программы.");
                }
            }

            this.Dispose();

            base.OnExit(e);
        }

        public void Dispose()
        {
            this.mainViewModel?.Dispose();
            this.mainViewModel = null;

            this.loggerFactory?.Dispose();
            this.loggerFactory = null;
            loggerProvider = null;

            CleanupOldLogs(System.IO.Directory.GetCurrentDirectory(), keep: 3);

            GC.SuppressFinalize(this);
        }
    }
}

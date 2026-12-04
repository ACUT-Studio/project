using System;
using System.IO;
using System.Threading.Tasks;
using System.Windows;
using acut.Services;
using Microsoft.Extensions.Logging;
using Serilog;
using Serilog.Events;

namespace acut.Logging;

public static class AppLogging
{
    public static string LogDirectory { get; } = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "AcutStudio",
        "logs");

    public static ILoggerFactory CreateLoggerFactory()
    {
        var fileLoggingAvailable = true;
        try { Directory.CreateDirectory(LogDirectory); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            fileLoggingAvailable = false;
            System.Diagnostics.Debug.WriteLine(ex);
        }

        var minLevel =
#if DEBUG
            LogEventLevel.Debug;
#else
            LogEventLevel.Information;
#endif

        var configuration = new LoggerConfiguration()
            .MinimumLevel.Is(minLevel)
            .Enrich.FromLogContext()
            .WriteTo.Debug(
                outputTemplate: "[{Timestamp:HH:mm:ss} {Level:u3}] {SourceContext}: {Message:lj}{NewLine}{Exception}");
        if (fileLoggingAvailable)
            configuration.WriteTo.File(
                path: Path.Combine(LogDirectory, "acut-.log"),
                rollingInterval: RollingInterval.Day,
                retainedFileCountLimit: 14,
                fileSizeLimitBytes: 10 * 1024 * 1024,
                rollOnFileSizeLimit: true,
                outputTemplate: "{Timestamp:yyyy-MM-dd HH:mm:ss.fff} [{Level:u3}] [{SourceContext}] {Message:lj}{NewLine}{Exception}");
        Log.Logger = configuration.CreateLogger();

        return LoggerFactory.Create(builder =>
        {
            builder.ClearProviders();
            builder.AddSerilog(Log.Logger, dispose: false);
        });
    }

    public static void RegisterGlobalExceptionHandlers(Application app)
    {
        app.DispatcherUnhandledException += (_, args) =>
        {
            Log.Fatal(args.Exception, "Unhandled UI dispatcher exception");
            MessageBox.Show(ErrorMessages.Describe(args.Exception), "AcutStudio", MessageBoxButton.OK, MessageBoxImage.Error);
            args.Handled = true;
            // Невідомий збій міг залишити частково змінений стан; не продовжуємо симуляцію.
            if (!ErrorMessages.IsRecoverable(args.Exception)) app.Shutdown(-1);
        };

        AppDomain.CurrentDomain.UnhandledException += (_, args) =>
        {
            if (args.ExceptionObject is Exception ex)
            {
                Log.Fatal(
                    ex,
                    "Unhandled AppDomain exception (IsTerminating: {IsTerminating})",
                    args.IsTerminating);
            }

            Log.CloseAndFlush();
            MessageBox.Show("Критична помилка. Гру буде закрито. Подробиці записано в журнал.",
                "AcutStudio", MessageBoxButton.OK, MessageBoxImage.Error);
        };

        TaskScheduler.UnobservedTaskException += (_, args) =>
        {
            Log.Error(args.Exception, "Unobserved task exception");
            args.SetObserved();
            if (!app.Dispatcher.HasShutdownStarted)
                app.Dispatcher.BeginInvoke(new Action(() => MessageBox.Show(
                    "Не вдалося завершити фонову операцію. Спробуйте ще раз. Подробиці записано в журнал.",
                    "AcutStudio", MessageBoxButton.OK, MessageBoxImage.Warning)));
        };
    }

    public static void Shutdown(ILoggerFactory? loggerFactory, int exitCode)
    {
        Log.Information("AcutStudio exiting with code {ExitCode}", exitCode);
        loggerFactory?.Dispose();
        Log.CloseAndFlush();
    }
}

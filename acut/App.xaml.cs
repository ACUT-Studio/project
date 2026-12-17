using System.Windows;
using Acut.Core.Abstractions;
using Acut.Core.Services;
using Acut.Data;
using Acut.Data.Sqlite;
using acut.Logging;
using acut.Services;
using acut.ViewModels;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace acut;

/// <summary>Composition root: тут збираються репозиторії, сервіси та ViewModel.</summary>
public partial class App : Application
{
    private ServiceProvider? _services;
    private ILoggerFactory? _loggerFactory;

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        ILogger<App>? logger = null;
        try
        {
            _loggerFactory = AppLogging.CreateLoggerFactory();
            AppLogging.RegisterGlobalExceptionHandlers(this);
            logger = _loggerFactory.CreateLogger<App>();

            logger.LogInformation(
                "Starting AcutStudio (DatabasePath: {DatabasePath}, LogDirectory: {LogDirectory})",
                SqliteConnectionFactory.DefaultDatabasePath,
                AppLogging.LogDirectory);

            var collection = new ServiceCollection();
            ConfigureServices(collection, _loggerFactory);
            _services = collection.BuildServiceProvider();

            _services.GetRequiredService<DatabaseInitializer>().Initialize();

            _services.GetRequiredService<MainWindow>().Show();
            _services.GetRequiredService<AudioService>();
            _services.GetRequiredService<NavigationService>().NavigateTo<MainMenuViewModel>();

            logger.LogInformation("AcutStudio startup completed");
        }
        catch (Exception ex)
        {
            logger?.LogCritical(ex, "Failed to start AcutStudio");
            MessageBox.Show($"Не вдалося запустити гру.\n{ErrorMessages.Describe(ex)}", "AcutStudio",
                MessageBoxButton.OK, MessageBoxImage.Error);
            Shutdown(-1);
        }
    }

    protected override void OnExit(ExitEventArgs e)
    {
        _services?.Dispose();
        AppLogging.Shutdown(_loggerFactory, e.ApplicationExitCode);
        base.OnExit(e);
    }

    private static void ConfigureServices(IServiceCollection services, ILoggerFactory loggerFactory)
    {
        // Logging
        services.AddSingleton(loggerFactory);
        services.AddSingleton(typeof(ILogger<>), typeof(Logger<>));

        // Data
        services.AddSingleton(new SqliteConnectionFactory(SqliteConnectionFactory.DefaultDatabasePath));
        services.AddSingleton<DatabaseInitializer>();
        services.AddSingleton<ICatalogRepository, SqliteCatalogRepository>();
        services.AddSingleton<ISaveRepository, SqliteSaveRepository>();

        // Core
        services.AddSingleton<SaveManager>();

        // UI-сервіси
        services.AddSingleton<SettingsService>(sp =>
            new SettingsService(logger: sp.GetRequiredService<ILogger<SettingsService>>()));
        services.AddSingleton<NavigationService>();
        services.AddSingleton<AudioService>();
        services.AddSingleton<DialogService>();
        services.AddSingleton<AutoSaveService>();

        // ViewModel: transient, щоб кожен перехід створював свіжий екран
        services.AddSingleton<MainViewModel>();
        services.AddTransient<MainMenuViewModel>();
        services.AddTransient<CharacterCreationViewModel>();
        services.AddTransient<CityViewModel>();
        services.AddTransient<LoadingViewModel>();
        services.AddTransient<InventoryViewModel>();
        services.AddTransient<CraftingViewModel>();
        services.AddTransient<BattleViewModel>();
        services.AddTransient<VictoryViewModel>();
        services.AddTransient<SettingsViewModel>();

        services.AddSingleton<MainWindow>();
    }
}

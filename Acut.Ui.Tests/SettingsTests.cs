using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using acut;
using acut.Services;
using acut.ViewModels;
using acut.Views;
using Acut.Ui.Tests.TestHelpers;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace Acut.Ui.Tests;

public sealed class SettingsTests
{
    [Fact]
    public void SettingsService_SavesLoadsAndResetsToDefaults()
    {
        var tempDir = Path.Combine(Path.GetTempPath(), $"acut-settings-{Guid.NewGuid():N}");
        var path = Path.Combine(tempDir, "settings.json");
        try
        {
            var service = new SettingsService(path);
            Assert.Equal(GameSettings.Default, service.Current);

            var custom = new GameSettings(
                DisplayMode: DisplayMode.Fullscreen,
                WindowWidth: 1600,
                WindowHeight: 900,
                EnableBattleAnimations: false,
                IsMuted: true,
                MasterVolume: 42,
                MusicVolume: 20,
                EffectsVolume: 90,
                PauseKey: "P",
                AutoSaveIntervalMinutes: 5);

            GameSettings? notified = null;
            service.SettingsChanged += s => notified = s;
            service.Save(custom);

            Assert.Equal(custom, service.Current);
            Assert.Equal(custom, notified);
            Assert.True(File.Exists(path));

            var reloaded = new SettingsService(path);
            Assert.Equal(custom, reloaded.Current);

            reloaded.ResetToDefaults();
            Assert.Equal(GameSettings.Default, reloaded.Current);
        }
        finally
        {
            if (Directory.Exists(tempDir))
                Directory.Delete(tempDir, recursive: true);
        }
    }

    [Fact]
    public void SettingsService_CorruptFileAndOutOfRangeValues_FallBackSafely()
    {
        var tempDir = Path.Combine(Path.GetTempPath(), $"acut-settings-{Guid.NewGuid():N}");
        var path = Path.Combine(tempDir, "settings.json");
        try
        {
            Directory.CreateDirectory(tempDir);
            File.WriteAllText(path, "{ broken json");

            var recovered = new SettingsService(path);
            Assert.Equal(GameSettings.Default, recovered.Current);

            var sanitized = new GameSettings(
                DisplayMode: (DisplayMode)999,
                WindowWidth: 100,
                WindowHeight: 99999,
                MasterVolume: 250,
                MusicVolume: -15,
                EffectsVolume: 101,
                PauseKey: "InvalidKey",
                AutoSaveIntervalMinutes: 99).Sanitize();

            Assert.Equal(DisplayMode.Windowed, sanitized.DisplayMode);
            Assert.Equal(GameSettings.Default.WindowWidth, sanitized.WindowWidth);
            Assert.Equal(GameSettings.Default.WindowHeight, sanitized.WindowHeight);
            Assert.Equal(100, sanitized.MasterVolume);
            Assert.Equal(0, sanitized.MusicVolume);
            Assert.Equal(100, sanitized.EffectsVolume);
            Assert.Equal("Escape", sanitized.PauseKey);
            Assert.Equal(1, sanitized.AutoSaveIntervalMinutes);
        }
        finally
        {
            if (Directory.Exists(tempDir))
                Directory.Delete(tempDir, recursive: true);
        }
    }

    [Fact]
    public void SettingsViewModel_SwitchesSectionsAppliesAndResets() => StaTestRunner.Run(() =>
    {
        using var ctx = new UiTestContext();
        var settingsService = ctx.Services.GetRequiredService<SettingsService>();
        ctx.Navigation.NavigateTo<MainMenuViewModel>();
        ctx.Navigation.NavigateTo<SettingsViewModel>();

        var vm = Assert.IsType<SettingsViewModel>(ctx.Navigation.CurrentViewModel);
        Assert.True(vm.IsGraphicsSelected);
        Assert.False(vm.IsAudioSelected);
        Assert.False(vm.IsControlsSelected);
        Assert.False(vm.HasUnsavedChanges);
        Assert.False(vm.ApplyCommand.CanExecute(null));
        Assert.Equal("Назад до меню", vm.BackButtonText);

        vm.SelectSectionCommand.Execute("Audio");
        Assert.True(vm.IsAudioSelected);
        vm.IsMuted = true;
        vm.MasterVolume = 35;
        Assert.False(vm.IsAudioEnabled);
        Assert.True(vm.HasUnsavedChanges);
        Assert.True(vm.ApplyCommand.CanExecute(null));

        vm.SelectSectionCommand.Execute("Controls");
        Assert.True(vm.IsControlsSelected);
        vm.PauseKey = "P";
        vm.AutoSaveIntervalMinutes = 5;

        vm.SelectSectionCommand.Execute("Graphics");
        Assert.True(vm.IsGraphicsSelected);
        vm.DisplayMode = DisplayMode.Fullscreen;
        Assert.False(vm.IsResolutionEnabled);
        vm.EnableBattleAnimations = false;

        vm.ApplyCommand.Execute(null);
        Assert.False(vm.HasUnsavedChanges);
        Assert.Equal("Налаштування збережено.", vm.StatusMessage);
        Assert.Equal(DisplayMode.Fullscreen, settingsService.Current.DisplayMode);
        Assert.False(settingsService.Current.EnableBattleAnimations);
        Assert.True(settingsService.Current.IsMuted);
        Assert.Equal(35, settingsService.Current.MasterVolume);
        Assert.Equal("P", settingsService.Current.PauseKey);
        Assert.Equal(5, settingsService.Current.AutoSaveIntervalMinutes);

        vm.ResetDefaultsCommand.Execute(null);
        Assert.Equal(GameSettings.Default, settingsService.Current);
        Assert.Equal("Скинуто до стандартних налаштувань.", vm.StatusMessage);
        Assert.True(vm.IsResolutionEnabled);
        Assert.True(vm.IsAudioEnabled);

        vm.BackCommand.Execute(null);
        Assert.IsType<MainMenuViewModel>(ctx.Navigation.CurrentViewModel);
    });

    [Fact]
    public void Settings_OpenedFromPausedCity_ReturnsToCityAndUpdatesAutoSave() => StaTestRunner.Run(() =>
    {
        using var ctx = new UiTestContext();
        ctx.StartAndRegisterSession();
        var autoSave = ctx.Services.GetRequiredService<AutoSaveService>();

        Assert.True(autoSave.IsEnabled);
        Assert.Equal(TimeSpan.FromMinutes(1), autoSave.Interval);

        ctx.Navigation.NavigateTo<CityViewModel>();
        var city = Assert.IsType<CityViewModel>(ctx.Navigation.CurrentViewModel);
        Assert.False(city.OpenSettingsCommand.CanExecute(null));

        city.TogglePauseCommand.Execute(null);
        Assert.True(city.OpenSettingsCommand.CanExecute(null));
        city.OpenSettingsCommand.Execute(null);

        var settingsVm = Assert.IsType<SettingsViewModel>(ctx.Navigation.CurrentViewModel);
        Assert.Equal("Назад до міста", settingsVm.BackButtonText);

        settingsVm.PauseKey = "F10";
        settingsVm.AutoSaveIntervalMinutes = 0;
        settingsVm.ApplyCommand.Execute(null);
        Assert.False(autoSave.IsEnabled);

        settingsVm.AutoSaveIntervalMinutes = 2;
        settingsVm.ApplyCommand.Execute(null);
        Assert.True(autoSave.IsEnabled);
        Assert.Equal(TimeSpan.FromMinutes(2), autoSave.Interval);

        settingsVm.BackCommand.Execute(null);
        var returnedCity = Assert.IsType<CityViewModel>(ctx.Navigation.CurrentViewModel);
        Assert.True(returnedCity.IsPaused);
    });

    internal static void VerifyViews()
    {
        using var ctx = new UiTestContext();
        var settingsService = ctx.Services.GetRequiredService<SettingsService>();
        var mainWindow = new MainWindow(ctx.Services.GetRequiredService<MainViewModel>(), settingsService);

        ctx.Navigation.NavigateTo<MainMenuViewModel>();
        ctx.Navigation.NavigateTo<SettingsViewModel>();
        var vm = Assert.IsType<SettingsViewModel>(ctx.Navigation.CurrentViewModel);

        var view = new SettingsView { DataContext = vm };
        view.Measure(new Size(1180, 720));
        view.Arrange(new Rect(0, 0, 1180, 720));
        view.UpdateLayout();

        var graphics = Assert.IsType<StackPanel>(view.FindName("GraphicsPanel"));
        var audio = Assert.IsType<StackPanel>(view.FindName("AudioPanel"));
        var controls = Assert.IsType<StackPanel>(view.FindName("ControlsPanel"));

        Assert.Equal(Visibility.Visible, graphics.Visibility);
        Assert.Equal(Visibility.Collapsed, audio.Visibility);
        Assert.Equal(Visibility.Collapsed, controls.Visibility);

        var graphicsBtn = Assert.IsType<Button>(view.FindName("GraphicsTabButton"));
        var graphicsFrame = Assert.IsType<Border>(graphicsBtn.Template.FindName("Frame", graphicsBtn));
        Assert.Equal("#FFE5A93C", graphicsFrame.Background.ToString());

        vm.SelectSectionCommand.Execute("Audio");
        view.UpdateLayout();
        Assert.Equal(Visibility.Collapsed, graphics.Visibility);
        Assert.Equal(Visibility.Visible, audio.Visibility);

        vm.SelectSectionCommand.Execute("Controls");
        view.UpdateLayout();
        Assert.Equal(Visibility.Visible, controls.Visibility);

        vm.DisplayMode = DisplayMode.Fullscreen;
        vm.PauseKey = "F10";
        vm.ApplyCommand.Execute(null);
        Assert.Equal(WindowStyle.None, mainWindow.WindowStyle);
        Assert.Equal(WindowState.Maximized, mainWindow.WindowState);
        Assert.Equal(Key.F10, ((KeyBinding)mainWindow.InputBindings[0]).Key);

        vm.DisplayMode = DisplayMode.Windowed;
        vm.ApplyCommand.Execute(null);
        Assert.Equal(WindowStyle.SingleBorderWindow, mainWindow.WindowStyle);
        Assert.Equal(WindowState.Normal, mainWindow.WindowState);

        view.Measure(new Size(900, 600));
        view.Arrange(new Rect(0, 0, 900, 600));
        view.UpdateLayout();

        var applyBtn = Assert.IsType<Button>(view.FindName("ApplyButton"));
        var applyBounds = applyBtn.TransformToAncestor(view).TransformBounds(new Rect(applyBtn.RenderSize));
        Assert.True(applyBounds.Width > 0 && applyBounds.Height > 0);
        Assert.True(applyBounds.Right <= 900 && applyBounds.Bottom <= 600);
    }

    [Fact]
    public void AudioService_SwitchesBetweenLobbyAndBattleTracksAndAppliesVolumeSettings() => StaTestRunner.Run(() =>
    {
        using var ctx = new UiTestContext();
        var session = ctx.StartAndRegisterSession();
        var settings = ctx.Services.GetRequiredService<SettingsService>();
        var player = new FakeMusicPlayer();
        using var audio = new AudioService(ctx.Navigation, settings, player: player);

        // Перевіряємо, що обидва MP3-файли скопійовані у вихідну папку збірки
        var audioDir = Path.Combine(AppContext.BaseDirectory, "Assets", "Audio");
        Assert.True(File.Exists(Path.Combine(audioDir, "lobby-theme.mp3")));
        Assert.True(File.Exists(Path.Combine(audioDir, "battle-theme.mp3")));

        // Навігація в головне меню і місто тримає тему лоббі без перезапуску
        ctx.Navigation.NavigateTo<MainMenuViewModel>();
        Assert.Equal(MusicTrack.Lobby, audio.CurrentTrack);
        Assert.Single(player.PlayedFiles);
        Assert.EndsWith("lobby-theme.mp3", player.PlayedFiles[0], StringComparison.OrdinalIgnoreCase);

        ctx.Navigation.NavigateTo<CityViewModel>();
        Assert.Equal(MusicTrack.Lobby, audio.CurrentTrack);
        Assert.Single(player.PlayedFiles);

        // У бою вмикається бойова тема
        var battle = session.StartBattle(ctx.Catalog.GetEnemies()[0].CreateEnemy(currentHealth: 1));
        ctx.Navigation.NavigateTo<BattleViewModel>();
        Assert.Equal(MusicTrack.Battle, audio.CurrentTrack);
        Assert.Equal(2, player.PlayedFiles.Count);
        Assert.EndsWith("battle-theme.mp3", player.PlayedFiles[1], StringComparison.OrdinalIgnoreCase);

        // Завершення бою та повернення до екрана перемоги / міста повертає тему лоббі
        battle.ExecutePlayerAction(Acut.Core.Domain.Combat.BattleAction.Attack);
        session.FinishBattle();
        ctx.Navigation.NavigateTo<VictoryViewModel>();
        Assert.Equal(MusicTrack.Lobby, audio.CurrentTrack);
        Assert.Equal(3, player.PlayedFiles.Count);
        session.ChangeState(Acut.Core.Services.GameState.City);
        ctx.Navigation.NavigateTo<CityViewModel>();
        Assert.Equal(MusicTrack.Lobby, audio.CurrentTrack);
        Assert.Equal(3, player.PlayedFiles.Count);

        // Живий прев'ю гучності та відкат у налаштуваннях
        var vm = new SettingsViewModel(ctx.Navigation, settings, audio: audio);
        var initialVol = player.Volume;
        vm.MasterVolume = 50;
        vm.MusicVolume = 40;
        Assert.Equal(0.20, player.Volume, precision: 3);
        Assert.False(player.IsMuted);

        vm.IsMuted = true;
        Assert.True(player.IsMuted);
        Assert.Equal(0.0, player.Volume, precision: 3);

        // Назад без "Застосувати" відновлює збережену гучність
        vm.BackCommand.Execute(null);
        Assert.Equal(initialVol, player.Volume, precision: 3);
        Assert.False(player.IsMuted);

        // Застосування нових налаштувань зберігає нову гучність
        settings.Save(GameSettings.Default with { MasterVolume = 100, MusicVolume = 50, IsMuted = false });
        Assert.Equal(0.50, player.Volume, precision: 3);
    });

    [Fact]
    public void SettingsAndAudioServices_LogExpectedLevelsOnSaveCorruptMissingAndIntervalChanges() => StaTestRunner.Run(() =>
    {
        var tempDir = Path.Combine(Path.GetTempPath(), $"acut-log-settings-{Guid.NewGuid():N}");
        Directory.CreateDirectory(tempDir);
        try
        {
            var corruptPath = Path.Combine(tempDir, "settings.json");
            File.WriteAllText(corruptPath, "{ invalid json");

            var settingsLogger = new TestLogger<SettingsService>();
            var settingsService = new SettingsService(corruptPath, settingsLogger);
            Assert.Contains(settingsLogger.Entries, e => e.Level == Microsoft.Extensions.Logging.LogLevel.Warning);

            settingsService.Save(GameSettings.Default with { MasterVolume = 70 });
            Assert.Contains(settingsLogger.Entries, e =>
                e.Level == Microsoft.Extensions.Logging.LogLevel.Information && e.Message.Contains("Saved game settings"));

            // Помилка запису (шлях вказує на існуючу папку) -> Error у журналі та прокидання винятку
            var brokenService = new SettingsService(tempDir, settingsLogger);
            Assert.ThrowsAny<Exception>(() => brokenService.Save(GameSettings.Default));
            Assert.Contains(settingsLogger.Entries, e =>
                e.Level == Microsoft.Extensions.Logging.LogLevel.Error && e.Message.Contains("Failed to save game settings"));

            // AudioService логує Warning при відсутньому файлі та Debug при застосуванні налаштувань
            using var ctx = new UiTestContext();
            var audioLogger = new TestLogger<AudioService>();
            var fakePlayer = new FakeMusicPlayer();
            using var audio = new AudioService(ctx.Navigation, settingsService, audioLogger, fakePlayer, audioDirectory: tempDir);
            audio.PlayTrack(MusicTrack.Lobby);
            Assert.Contains(audioLogger.Entries, e =>
                e.Level == Microsoft.Extensions.Logging.LogLevel.Warning && e.Message.Contains("not found"));
            Assert.Contains(audioLogger.Entries, e =>
                e.Level == Microsoft.Extensions.Logging.LogLevel.Debug && e.Message.Contains("Applied audio settings"));

            // AutoSaveService логує Information при зміні інтервалу
            var autoSaveLogger = new TestLogger<AutoSaveService>();
            using var autoSave = new AutoSaveService(ctx.Saves, settingsService, autoSaveLogger);
            settingsService.Save(GameSettings.Default with { AutoSaveIntervalMinutes = 0 });
            Assert.Contains(autoSaveLogger.Entries, e =>
                e.Level == Microsoft.Extensions.Logging.LogLevel.Information && e.Message.Contains("disabled"));
        }
        finally
        {
            try { Directory.Delete(tempDir, recursive: true); } catch { /* ignore cleanup */ }
        }
    });

    private sealed class TestLogger<T> : Microsoft.Extensions.Logging.ILogger<T>
    {
        public List<(Microsoft.Extensions.Logging.LogLevel Level, string Message, Exception? Exception)> Entries { get; } = new();
        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;
        public bool IsEnabled(Microsoft.Extensions.Logging.LogLevel logLevel) => true;
        public void Log<TState>(
            Microsoft.Extensions.Logging.LogLevel logLevel,
            Microsoft.Extensions.Logging.EventId eventId,
            TState state,
            Exception? exception,
            Func<TState, Exception?, string> formatter) =>
            Entries.Add((logLevel, formatter(state, exception), exception));
    }

    private sealed class FakeMusicPlayer : IMusicPlayer
    {
        public double Volume { get; set; }
        public bool IsMuted { get; set; }
        public List<string> PlayedFiles { get; } = new();
        public void PlayLoop(string filePath) => PlayedFiles.Add(filePath);
        public void Stop() { }
        public void Dispose() { }
    }
}

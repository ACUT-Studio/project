using System.Windows.Threading;
using Acut.Core.Services;
using acut.ViewModels;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace acut.Services;

/// <summary>Періодичне збереження запускається UI; Core не містить таймерів.</summary>
public sealed class AutoSaveService : ViewModelBase, IDisposable
{
    private readonly SaveManager _saves;
    private readonly SettingsService? _settings;
    private readonly ILogger<AutoSaveService> _logger;
    private readonly DispatcherTimer _timer;
    private string _statusMessage = string.Empty;

    public AutoSaveService(
        SaveManager saves,
        SettingsService? settings = null,
        ILogger<AutoSaveService>? logger = null)
    {
        _saves = saves;
        _settings = settings;
        _logger = logger ?? NullLogger<AutoSaveService>.Instance;
        _timer = new DispatcherTimer { Interval = TimeSpan.FromMinutes(1) };
        _timer.Tick += OnTick;
        if (_settings is not null)
        {
            _settings.SettingsChanged += ApplySettings;
            ApplySettings(_settings.Current);
        }
        else
        {
            _timer.Start();
        }
    }

    public bool IsEnabled => _timer.IsEnabled;
    public TimeSpan Interval => _timer.Interval;
    public string StatusMessage { get => _statusMessage; private set => SetProperty(ref _statusMessage, value); }

    private void ApplySettings(GameSettings settings)
    {
        if (settings.AutoSaveIntervalMinutes <= 0)
        {
            _timer.Stop();
            _logger.LogInformation("Periodic autosave disabled by settings");
            return;
        }

        _timer.Interval = TimeSpan.FromMinutes(settings.AutoSaveIntervalMinutes);
        if (!_timer.IsEnabled)
            _timer.Start();
        _logger.LogInformation("Periodic autosave interval set to {IntervalMinutes} min", settings.AutoSaveIntervalMinutes);
    }

    private void OnTick(object? sender, EventArgs e) => SaveIfPlaying();

    public void SaveIfPlaying()
    {
        if (_saves.Current?.CurrentState is not (GameState.City or GameState.Battle)) return;
        try
        {
            _saves.AutoSave();
            StatusMessage = string.Empty;
            _logger.LogDebug("Periodic autosave completed for session {SessionId}", _saves.Current.SessionId);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Periodic autosave failed for session {SessionId}", _saves.Current?.SessionId);
            StatusMessage = $"Помилка автозбереження: {ErrorMessages.Describe(ex)}";
        }
    }

    public void Dispose()
    {
        if (_settings is not null)
            _settings.SettingsChanged -= ApplySettings;
        _timer.Stop();
        _timer.Tick -= OnTick;
    }
}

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
    private readonly ILogger<AutoSaveService> _logger;
    private readonly DispatcherTimer _timer;
    private string _statusMessage = string.Empty;

    public AutoSaveService(SaveManager saves, ILogger<AutoSaveService>? logger = null)
    {
        _saves = saves;
        _logger = logger ?? NullLogger<AutoSaveService>.Instance;
        _timer = new DispatcherTimer { Interval = TimeSpan.FromMinutes(1) };
        _timer.Tick += OnTick;
        _timer.Start();
    }

    public string StatusMessage { get => _statusMessage; private set => SetProperty(ref _statusMessage, value); }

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
        _timer.Stop();
        _timer.Tick -= OnTick;
    }
}

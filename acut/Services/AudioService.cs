using System.ComponentModel;
using System.IO;
using System.Windows;
using System.Windows.Media;
using acut.ViewModels;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace acut.Services;

/// <summary>Доступні музичні теми гри.</summary>
public enum MusicTrack
{
    None,
    Lobby,
    Battle
}

/// <summary>Тонка обгортка над аудіоплеєром (дозволяє тестувати AudioService без аудіопристрою).</summary>
public interface IMusicPlayer : IDisposable
{
    double Volume { get; set; }
    bool IsMuted { get; set; }
    void PlayLoop(string filePath);
    void Stop();
}

/// <summary>Реалізація музичного плеєра на базі WPF MediaPlayer із безперервним зацикленням.</summary>
public sealed class WpfMusicPlayer : IMusicPlayer
{
    private readonly ILogger _logger;
    private MediaPlayer? _player;
    private double _volume = 0.5;
    private bool _isMuted;
    private bool _disposed;

    public WpfMusicPlayer(ILogger? logger = null)
    {
        _logger = logger ?? NullLogger.Instance;
    }

    public double Volume
    {
        get => _volume;
        set
        {
            _volume = Math.Clamp(value, 0.0, 1.0);
            RunOnUiThread(() =>
            {
                if (_player is not null)
                    _player.Volume = _volume;
            });
        }
    }

    public bool IsMuted
    {
        get => _isMuted;
        set
        {
            _isMuted = value;
            RunOnUiThread(() =>
            {
                if (_player is not null)
                    _player.IsMuted = _isMuted;
            });
        }
    }

    public void PlayLoop(string filePath)
    {
        if (_disposed || string.IsNullOrWhiteSpace(filePath) || !File.Exists(filePath))
            return;

        RunOnUiThread(() =>
        {
            if (_disposed) return;
            try
            {
                if (_player is null)
                {
                    _player = new MediaPlayer();
                    _player.MediaEnded += OnMediaEnded;
                    _player.MediaFailed += OnMediaFailed;
                }

                _player.Stop();
                _player.Open(new Uri(filePath, UriKind.Absolute));
                _player.Volume = _volume;
                _player.IsMuted = _isMuted;
                _player.Play();
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Failed to play music file {AudioFile}", filePath);
            }
        });
    }

    public void Stop()
    {
        RunOnUiThread(() =>
        {
            try { _player?.Stop(); }
            catch (Exception ex) { _logger.LogDebug(ex, "Failed to stop music player"); }
        });
    }

    private void OnMediaEnded(object? sender, EventArgs e)
    {
        if (_disposed || _player is null) return;
        try
        {
            _player.Position = TimeSpan.Zero;
            _player.Play();
        }
        catch (Exception ex)
        {
            _logger.LogDebug(ex, "Failed to loop music track");
        }
    }

    private void OnMediaFailed(object? sender, ExceptionEventArgs e) =>
        _logger.LogWarning(e.ErrorException, "WPF MediaPlayer reported playback failure");

    private static void RunOnUiThread(Action action)
    {
        var dispatcher = Application.Current?.Dispatcher;
        if (dispatcher is null || dispatcher.CheckAccess())
            action();
        else
            dispatcher.BeginInvoke(action);
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        RunOnUiThread(() =>
        {
            if (_player is null) return;
            _player.MediaEnded -= OnMediaEnded;
            _player.MediaFailed -= OnMediaFailed;
            try
            {
                _player.Stop();
                _player.Close();
            }
            catch { /* ігноруємо помилки закриття при виході */ }
            _player = null;
        });
    }
}

/// <summary>
/// Керує фоновою музикою лоббі/міста та бою залежно від активного екрана і налаштувань звуку.
/// </summary>
public sealed class AudioService : IDisposable
{
    private readonly NavigationService _navigation;
    private readonly SettingsService _settings;
    private readonly IMusicPlayer _player;
    private readonly string _audioDirectory;
    private readonly ILogger<AudioService> _logger;
    private bool _disposed;

    public AudioService(
        NavigationService navigation,
        SettingsService settings,
        ILogger<AudioService>? logger = null,
        IMusicPlayer? player = null,
        string? audioDirectory = null)
    {
        _navigation = navigation ?? throw new ArgumentNullException(nameof(navigation));
        _settings = settings ?? throw new ArgumentNullException(nameof(settings));
        _logger = logger ?? NullLogger<AudioService>.Instance;
        _player = player ?? new WpfMusicPlayer(_logger);
        _audioDirectory = audioDirectory ?? Path.Combine(AppContext.BaseDirectory, "Assets", "Audio");

        ApplySettings(_settings.Current);
        _settings.SettingsChanged += ApplySettings;
        _navigation.PropertyChanged += OnNavigationPropertyChanged;

        SyncTrackWithCurrentView();
    }

    public MusicTrack CurrentTrack { get; private set; } = MusicTrack.None;

    public double EffectiveMusicVolume { get; private set; }

    public double EffectiveEffectsVolume { get; private set; }

    public static double CalculateVolume(bool isMuted, int masterPercent, int channelPercent)
    {
        if (isMuted) return 0.0;
        var master = Math.Clamp(masterPercent, 0, 100) / 100.0;
        var channel = Math.Clamp(channelPercent, 0, 100) / 100.0;
        return Math.Clamp(master * channel, 0.0, 1.0);
    }

    public void ApplySettings(GameSettings settings)
    {
        ArgumentNullException.ThrowIfNull(settings);
        PreviewVolume(settings.IsMuted, settings.MasterVolume, settings.MusicVolume, settings.EffectsVolume);
        _logger.LogDebug(
            "Applied audio settings (Muted: {IsMuted}, MasterVolume: {MasterVolume}, MusicVolume: {MusicVolume}, EffectsVolume: {EffectsVolume})",
            settings.IsMuted, settings.MasterVolume, settings.MusicVolume, settings.EffectsVolume);
    }

    /// <summary>Миттєво застосовує гучність для попереднього прослуховування в налаштуваннях.</summary>
    public void PreviewVolume(bool isMuted, int masterVolume, int musicVolume, int effectsVolume)
    {
        if (_disposed) return;
        EffectiveMusicVolume = CalculateVolume(isMuted, masterVolume, musicVolume);
        EffectiveEffectsVolume = CalculateVolume(isMuted, masterVolume, effectsVolume);
        _player.IsMuted = isMuted || EffectiveMusicVolume <= 0.0001;
        _player.Volume = EffectiveMusicVolume;
    }

    public void PlayTrack(MusicTrack track)
    {
        if (_disposed || track == CurrentTrack) return;

        if (track == MusicTrack.None)
        {
            _player.Stop();
            CurrentTrack = MusicTrack.None;
            return;
        }

        var fileName = track switch
        {
            MusicTrack.Lobby => "lobby-theme.mp3",
            MusicTrack.Battle => "battle-theme.mp3",
            _ => null
        };
        if (fileName is null) return;

        var fullPath = Path.Combine(_audioDirectory, fileName);
        if (!File.Exists(fullPath))
        {
            _logger.LogWarning("Audio track file not found at {AudioPath}", fullPath);
            CurrentTrack = track;
            return;
        }

        _logger.LogDebug("Switching music track to {Track} ({FilePath})", track, fullPath);
        _player.PlayLoop(fullPath);
        CurrentTrack = track;
    }

    private void OnNavigationPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(NavigationService.CurrentViewModel))
            SyncTrackWithCurrentView();
    }

    private void SyncTrackWithCurrentView()
    {
        if (_disposed) return;
        var target = _navigation.CurrentViewModel switch
        {
            BattleViewModel => MusicTrack.Battle,
            SettingsViewModel => CurrentTrack == MusicTrack.None ? MusicTrack.Lobby : CurrentTrack,
            null => CurrentTrack,
            _ => MusicTrack.Lobby
        };
        if (target != MusicTrack.None)
            PlayTrack(target);
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        _settings.SettingsChanged -= ApplySettings;
        _navigation.PropertyChanged -= OnNavigationPropertyChanged;
        _player.Dispose();
    }
}

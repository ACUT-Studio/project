using System.Windows;
using System.Windows.Input;
using acut.Services;
using acut.ViewModels;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace acut;

public partial class MainWindow : Window
{
    private readonly SettingsService? _settings;
    private readonly ILogger<MainWindow> _logger;

    public MainWindow(MainViewModel viewModel, SettingsService? settings = null, ILogger<MainWindow>? logger = null)
    {
        InitializeComponent();
        DataContext = viewModel;
        _settings = settings;
        _logger = logger ?? NullLogger<MainWindow>.Instance;

        if (_settings is not null)
        {
            ApplySettings(_settings.Current);
            _settings.SettingsChanged += OnSettingsChanged;
            Closed += (_, _) => _settings.SettingsChanged -= OnSettingsChanged;
        }
    }

    private void OnSettingsChanged(GameSettings settings)
    {
        if (Dispatcher.CheckAccess())
            ApplySettings(settings);
        else
            Dispatcher.Invoke(() => ApplySettings(settings));
    }

    internal void ApplySettings(GameSettings settings)
    {
        PauseKeyBinding.Key = Enum.TryParse<Key>(settings.PauseKey, ignoreCase: true, out var key) && key != Key.None
            ? key
            : Key.Escape;

        if (settings.DisplayMode == DisplayMode.Fullscreen)
        {
            WindowStyle = WindowStyle.None;
            ResizeMode = ResizeMode.NoResize;
            WindowState = WindowState.Maximized;
            _logger.LogDebug("Applied window settings (DisplayMode: Fullscreen, PauseKey: {PauseKey})", PauseKeyBinding.Key);
            return;
        }

        WindowStyle = WindowStyle.SingleBorderWindow;
        ResizeMode = ResizeMode.CanResize;
        WindowState = WindowState.Normal;

        var workArea = SystemParameters.WorkArea;
        var maxWidth = workArea.Width > 0 ? workArea.Width : settings.WindowWidth;
        var maxHeight = workArea.Height > 0 ? workArea.Height : settings.WindowHeight;
        Width = Math.Clamp(settings.WindowWidth, MinWidth, Math.Max(MinWidth, maxWidth));
        Height = Math.Clamp(settings.WindowHeight, MinHeight, Math.Max(MinHeight, maxHeight));
        _logger.LogDebug(
            "Applied window settings (DisplayMode: Windowed, Size: {Width}x{Height}, PauseKey: {PauseKey})",
            Width, Height, PauseKeyBinding.Key);
    }
}

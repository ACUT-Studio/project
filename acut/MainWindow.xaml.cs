using System.Windows;
using System.Windows.Input;
using acut.Services;
using acut.ViewModels;

namespace acut;

public partial class MainWindow : Window
{
    private readonly SettingsService? _settings;

    public MainWindow(MainViewModel viewModel, SettingsService? settings = null)
    {
        InitializeComponent();
        DataContext = viewModel;
        _settings = settings;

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
    }
}

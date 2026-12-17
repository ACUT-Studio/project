using System.Windows.Input;
using acut.Services;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace acut.ViewModels;

public enum SettingsSection
{
    Graphics,
    Audio,
    Controls
}

public sealed record DisplayModeOption(DisplayMode Value, string Label);
public sealed record ResolutionOption(int Width, int Height, string Label);
public sealed record KeyBindingOption(string Key, string Label);
public sealed record AutoSaveIntervalOption(int Minutes, string Label);

public sealed class SettingsViewModel : ViewModelBase
{
    private readonly NavigationService _navigation;
    private readonly SettingsService _settings;
    private readonly AudioService? _audio;
    private readonly ILogger<SettingsViewModel> _logger;
    private readonly bool _returnToCity;

    private SettingsSection _selectedSection = SettingsSection.Graphics;
    private DisplayMode _displayMode;
    private ResolutionOption _selectedResolution = null!;
    private bool _enableBattleAnimations;
    private bool _isMuted;
    private int _masterVolume;
    private int _musicVolume;
    private int _effectsVolume;
    private string _pauseKey = "Escape";
    private int _autoSaveIntervalMinutes;
    private string _statusMessage = string.Empty;

    public SettingsViewModel(
        NavigationService navigation,
        SettingsService? settings = null,
        ILogger<SettingsViewModel>? logger = null,
        AudioService? audio = null)
    {
        _navigation = navigation;
        _settings = settings ?? SettingsService.CreateInMemory();
        _audio = audio;
        _logger = logger ?? NullLogger<SettingsViewModel>.Instance;
        _returnToCity = navigation.PreviousViewModelType == typeof(CityViewModel);

        DisplayModes =
        [
            new DisplayModeOption(DisplayMode.Windowed, "Віконний"),
            new DisplayModeOption(DisplayMode.Fullscreen, "На весь екран")
        ];
        Resolutions = GameSettings.SupportedResolutions
            .Select(r => new ResolutionOption(r.Width, r.Height, r.Label))
            .ToArray();
        PauseKeys = GameSettings.SupportedPauseKeys
            .Select(k => new KeyBindingOption(k.Key, k.Label))
            .ToArray();
        AutoSaveIntervals = GameSettings.SupportedAutoSaveIntervals
            .Select(i => new AutoSaveIntervalOption(i.Minutes, i.Label))
            .ToArray();

        SelectSectionCommand = new RelayCommand(SelectSection);
        ApplyCommand = new RelayCommand(Apply, () => HasUnsavedChanges);
        ResetDefaultsCommand = new RelayCommand(ResetDefaults);
        BackCommand = new RelayCommand(GoBack);

        LoadDraft(_settings.Current);
    }

    public string Title => "Налаштування";
    public string BackButtonText => _returnToCity ? "Назад до міста" : "Назад до меню";

    public IReadOnlyList<DisplayModeOption> DisplayModes { get; }
    public IReadOnlyList<ResolutionOption> Resolutions { get; }
    public IReadOnlyList<KeyBindingOption> PauseKeys { get; }
    public IReadOnlyList<AutoSaveIntervalOption> AutoSaveIntervals { get; }

    public SettingsSection SelectedSection
    {
        get => _selectedSection;
        set
        {
            if (!SetProperty(ref _selectedSection, value)) return;
            OnPropertyChanged(nameof(IsGraphicsSelected));
            OnPropertyChanged(nameof(IsAudioSelected));
            OnPropertyChanged(nameof(IsControlsSelected));
        }
    }

    public bool IsGraphicsSelected => SelectedSection == SettingsSection.Graphics;
    public bool IsAudioSelected => SelectedSection == SettingsSection.Audio;
    public bool IsControlsSelected => SelectedSection == SettingsSection.Controls;

    public DisplayMode DisplayMode
    {
        get => _displayMode;
        set
        {
            if (!SetProperty(ref _displayMode, value)) return;
            OnPropertyChanged(nameof(IsResolutionEnabled));
            OnDraftChanged();
        }
    }

    public bool IsResolutionEnabled => DisplayMode == DisplayMode.Windowed;

    public ResolutionOption SelectedResolution
    {
        get => _selectedResolution;
        set
        {
            if (value is null || !SetProperty(ref _selectedResolution, value)) return;
            OnDraftChanged();
        }
    }

    public bool EnableBattleAnimations
    {
        get => _enableBattleAnimations;
        set
        {
            if (!SetProperty(ref _enableBattleAnimations, value)) return;
            OnDraftChanged();
        }
    }

    public bool IsMuted
    {
        get => _isMuted;
        set
        {
            if (!SetProperty(ref _isMuted, value)) return;
            OnPropertyChanged(nameof(IsAudioEnabled));
            PreviewAudio();
            OnDraftChanged();
        }
    }

    public bool IsAudioEnabled => !IsMuted;

    public int MasterVolume
    {
        get => _masterVolume;
        set
        {
            var clamped = Math.Clamp(value, 0, 100);
            if (!SetProperty(ref _masterVolume, clamped)) return;
            PreviewAudio();
            OnDraftChanged();
        }
    }

    public int MusicVolume
    {
        get => _musicVolume;
        set
        {
            var clamped = Math.Clamp(value, 0, 100);
            if (!SetProperty(ref _musicVolume, clamped)) return;
            PreviewAudio();
            OnDraftChanged();
        }
    }

    public int EffectsVolume
    {
        get => _effectsVolume;
        set
        {
            var clamped = Math.Clamp(value, 0, 100);
            if (!SetProperty(ref _effectsVolume, clamped)) return;
            PreviewAudio();
            OnDraftChanged();
        }
    }

    public string PauseKey
    {
        get => _pauseKey;
        set
        {
            if (string.IsNullOrWhiteSpace(value) || !SetProperty(ref _pauseKey, value)) return;
            OnPropertyChanged(nameof(PauseKeyLabel));
            OnDraftChanged();
        }
    }

    public string PauseKeyLabel =>
        PauseKeys.FirstOrDefault(k => string.Equals(k.Key, PauseKey, StringComparison.OrdinalIgnoreCase))?.Label ?? PauseKey;

    public int AutoSaveIntervalMinutes
    {
        get => _autoSaveIntervalMinutes;
        set
        {
            if (!SetProperty(ref _autoSaveIntervalMinutes, value)) return;
            OnDraftChanged();
        }
    }

    public bool HasUnsavedChanges => BuildSettings() != _settings.Current;

    public string StatusMessage
    {
        get => _statusMessage;
        private set => SetProperty(ref _statusMessage, value);
    }

    public RelayCommand SelectSectionCommand { get; }
    public RelayCommand ApplyCommand { get; }
    public RelayCommand ResetDefaultsCommand { get; }
    public RelayCommand BackCommand { get; }

    private void SelectSection(object? parameter)
    {
        if (parameter is SettingsSection section)
        {
            SelectedSection = section;
            return;
        }
        if (parameter is string text && Enum.TryParse<SettingsSection>(text, ignoreCase: true, out var parsed))
            SelectedSection = parsed;
    }

    private GameSettings BuildSettings() => new GameSettings(
        DisplayMode: DisplayMode,
        WindowWidth: SelectedResolution.Width,
        WindowHeight: SelectedResolution.Height,
        EnableBattleAnimations: EnableBattleAnimations,
        IsMuted: IsMuted,
        MasterVolume: MasterVolume,
        MusicVolume: MusicVolume,
        EffectsVolume: EffectsVolume,
        PauseKey: PauseKey,
        AutoSaveIntervalMinutes: AutoSaveIntervalMinutes).Sanitize();

    private void LoadDraft(GameSettings source)
    {
        _displayMode = source.DisplayMode;
        _selectedResolution = Resolutions.FirstOrDefault(r => r.Width == source.WindowWidth && r.Height == source.WindowHeight)
            ?? Resolutions[0];
        _enableBattleAnimations = source.EnableBattleAnimations;
        _isMuted = source.IsMuted;
        _masterVolume = source.MasterVolume;
        _musicVolume = source.MusicVolume;
        _effectsVolume = source.EffectsVolume;
        _pauseKey = source.PauseKey;
        _autoSaveIntervalMinutes = source.AutoSaveIntervalMinutes;

        OnPropertyChanged(nameof(DisplayMode));
        OnPropertyChanged(nameof(IsResolutionEnabled));
        OnPropertyChanged(nameof(SelectedResolution));
        OnPropertyChanged(nameof(EnableBattleAnimations));
        OnPropertyChanged(nameof(IsMuted));
        OnPropertyChanged(nameof(IsAudioEnabled));
        OnPropertyChanged(nameof(MasterVolume));
        OnPropertyChanged(nameof(MusicVolume));
        OnPropertyChanged(nameof(EffectsVolume));
        OnPropertyChanged(nameof(PauseKey));
        OnPropertyChanged(nameof(PauseKeyLabel));
        OnPropertyChanged(nameof(AutoSaveIntervalMinutes));
        OnPropertyChanged(nameof(HasUnsavedChanges));
        CommandManager.InvalidateRequerySuggested();
    }

    private void OnDraftChanged()
    {
        StatusMessage = string.Empty;
        OnPropertyChanged(nameof(HasUnsavedChanges));
        CommandManager.InvalidateRequerySuggested();
    }

    private void Apply()
    {
        try
        {
            var next = BuildSettings();
            _settings.Save(next);
            LoadDraft(_settings.Current);
            StatusMessage = "Налаштування збережено.";
        }
        catch (Exception ex) when (ErrorMessages.IsRecoverable(ex))
        {
            _logger.LogError(ex, "Failed to save game settings");
            StatusMessage = ErrorMessages.Describe(ex);
        }
    }

    private void ResetDefaults()
    {
        try
        {
            _settings.ResetToDefaults();
            LoadDraft(_settings.Current);
            StatusMessage = "Скинуто до стандартних налаштувань.";
        }
        catch (Exception ex) when (ErrorMessages.IsRecoverable(ex))
        {
            _logger.LogError(ex, "Failed to reset game settings");
            StatusMessage = ErrorMessages.Describe(ex);
        }
    }

    private void PreviewAudio() =>
        _audio?.PreviewVolume(IsMuted, MasterVolume, MusicVolume, EffectsVolume);

    private void GoBack()
    {
        _audio?.ApplySettings(_settings.Current);
        if (_returnToCity)
            _navigation.NavigateTo<CityViewModel>();
        else
            _navigation.NavigateTo<MainMenuViewModel>();
    }
}

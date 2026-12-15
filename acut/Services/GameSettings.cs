namespace acut.Services;

/// <summary>Режим відображення вікна гри.</summary>
public enum DisplayMode
{
    Windowed,
    Fullscreen
}

/// <summary>Налаштування гри, які зберігаються локально на пристрої користувача.</summary>
public sealed record GameSettings(
    DisplayMode DisplayMode = DisplayMode.Windowed,
    int WindowWidth = 1180,
    int WindowHeight = 720,
    bool EnableBattleAnimations = true,
    bool IsMuted = false,
    int MasterVolume = 80,
    int MusicVolume = 65,
    int EffectsVolume = 85,
    string PauseKey = "Escape",
    int AutoSaveIntervalMinutes = 1)
{
    public const int MinWindowWidth = 900;
    public const int MaxWindowWidth = 3840;
    public const int MinWindowHeight = 600;
    public const int MaxWindowHeight = 2160;

    public static readonly IReadOnlyList<(int Width, int Height, string Label)> SupportedResolutions =
    [
        (1180, 720, "1180 × 720 (Стандартна)"),
        (1280, 720, "1280 × 720 (HD)"),
        (1366, 768, "1366 × 768"),
        (1600, 900, "1600 × 900 (HD+)"),
        (1920, 1080, "1920 × 1080 (Full HD)")
    ];

    public static readonly IReadOnlyList<(string Key, string Label)> SupportedPauseKeys =
    [
        ("Escape", "Esc"),
        ("P", "P"),
        ("Pause", "Pause"),
        ("F10", "F10")
    ];

    public static readonly IReadOnlyList<(int Minutes, string Label)> SupportedAutoSaveIntervals =
    [
        (0, "Вимкнено"),
        (1, "Щохвилини"),
        (2, "Кожні 2 хв"),
        (5, "Кожні 5 хв"),
        (10, "Кожні 10 хв")
    ];

    public static GameSettings Default => new();

    /// <summary>Повертає копію з усіма значеннями у допустимих межах.</summary>
    public GameSettings Sanitize()
    {
        var mode = Enum.IsDefined(DisplayMode) ? DisplayMode : DisplayMode.Windowed;
        var width = WindowWidth is >= MinWindowWidth and <= MaxWindowWidth ? WindowWidth : Default.WindowWidth;
        var height = WindowHeight is >= MinWindowHeight and <= MaxWindowHeight ? WindowHeight : Default.WindowHeight;
        var pauseKey = SupportedPauseKeys.Any(k => string.Equals(k.Key, PauseKey, StringComparison.OrdinalIgnoreCase))
            ? SupportedPauseKeys.First(k => string.Equals(k.Key, PauseKey, StringComparison.OrdinalIgnoreCase)).Key
            : Default.PauseKey;
        var autoSave = SupportedAutoSaveIntervals.Any(i => i.Minutes == AutoSaveIntervalMinutes)
            ? AutoSaveIntervalMinutes
            : Default.AutoSaveIntervalMinutes;

        return new GameSettings(
            DisplayMode: mode,
            WindowWidth: width,
            WindowHeight: height,
            EnableBattleAnimations: EnableBattleAnimations,
            IsMuted: IsMuted,
            MasterVolume: Math.Clamp(MasterVolume, 0, 100),
            MusicVolume: Math.Clamp(MusicVolume, 0, 100),
            EffectsVolume: Math.Clamp(EffectsVolume, 0, 100),
            PauseKey: pauseKey,
            AutoSaveIntervalMinutes: autoSave);
    }
}

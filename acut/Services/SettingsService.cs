using System.IO;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace acut.Services;

/// <summary>Зберігає та завантажує локальні налаштування гри у JSON-файл.</summary>
public sealed class SettingsService
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        Converters = { new JsonStringEnumConverter() }
    };

    private readonly string? _filePath;
    private readonly ILogger<SettingsService> _logger;

    public SettingsService(string? filePath = null, ILogger<SettingsService>? logger = null)
    {
        _filePath = filePath is null ? DefaultFilePath : (string.IsNullOrWhiteSpace(filePath) ? null : filePath);
        _logger = logger ?? NullLogger<SettingsService>.Instance;
        Current = LoadInitial();
    }

    public static string DefaultFilePath => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "AcutStudio",
        "settings.json");

    /// <summary>Створює сервіс у пам'яті без доступу до диска (для тестів).</summary>
    public static SettingsService CreateInMemory(GameSettings? initial = null, ILogger<SettingsService>? logger = null)
    {
        var service = new SettingsService(string.Empty, logger);
        if (initial is not null)
            service.Current = initial.Sanitize();
        return service;
    }

    public GameSettings Current { get; private set; }

    public event Action<GameSettings>? SettingsChanged;

    public void Save(GameSettings settings)
    {
        ArgumentNullException.ThrowIfNull(settings);
        var sanitized = settings.Sanitize();

        if (_filePath is not null)
        {
            var directory = Path.GetDirectoryName(_filePath);
            if (!string.IsNullOrEmpty(directory))
                Directory.CreateDirectory(directory);

            var tempPath = $"{_filePath}.{Guid.NewGuid():N}.tmp";
            var json = JsonSerializer.Serialize(sanitized, JsonOptions);
            try
            {
                File.WriteAllText(tempPath, json);
                File.Move(tempPath, _filePath, overwrite: true);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Failed to save game settings to {SettingsPath}", _filePath);
                try { if (File.Exists(tempPath)) File.Delete(tempPath); } catch { /* ignore cleanup error */ }
                throw;
            }
        }

        Current = sanitized;
        _logger.LogInformation(
            "Saved game settings (DisplayMode: {DisplayMode}, Resolution: {Width}x{Height}, Muted: {IsMuted}, MasterVolume: {MasterVolume}, PauseKey: {PauseKey}, AutoSaveMinutes: {AutoSaveMinutes})",
            sanitized.DisplayMode, sanitized.WindowWidth, sanitized.WindowHeight,
            sanitized.IsMuted, sanitized.MasterVolume, sanitized.PauseKey, sanitized.AutoSaveIntervalMinutes);
        SettingsChanged?.Invoke(sanitized);
    }

    public void ResetToDefaults() => Save(GameSettings.Default);

    private GameSettings LoadInitial()
    {
        if (_filePath is null || !File.Exists(_filePath))
            return GameSettings.Default;

        try
        {
            var json = File.ReadAllText(_filePath);
            var loaded = JsonSerializer.Deserialize<GameSettings>(json, JsonOptions);
            var sanitized = (loaded ?? GameSettings.Default).Sanitize();
            _logger.LogDebug("Loaded game settings from {SettingsPath}", _filePath);
            return sanitized;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException or NotSupportedException)
        {
            _logger.LogWarning(ex, "Failed to load settings from {SettingsPath}; using defaults", _filePath);
            return GameSettings.Default;
        }
    }
}

using Acut.Core.Abstractions;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace Acut.Core.Services;

/// <summary>Збереження й завантаження сесії через ISaveRepository, автозбереження.</summary>
public sealed class SaveManager
{
    private readonly ISaveRepository _repository;
    private readonly ILogger<SaveManager> _logger;

    public SaveManager(ISaveRepository repository, ILogger<SaveManager>? logger = null)
    {
        _repository = repository ?? throw new ArgumentNullException(nameof(repository));
        _logger = logger ?? NullLogger<SaveManager>.Instance;
    }

    /// <summary>Поточна активна сесія (її зберігає AutoSave).</summary>
    public GameSession? Current { get; private set; }

    public void Register(GameSession session)
    {
        ArgumentNullException.ThrowIfNull(session);
        Current = session;
        session.AttachSaveManager(this);
        _logger.LogDebug(
            "Registered active session {SessionId} for player {PlayerName} (State: {State})",
            session.SessionId, session.Player.Name, session.CurrentState);
    }

    public void SaveGame(GameSession session)
    {
        ArgumentNullException.ThrowIfNull(session);
        SaveInternal(session, isAutoSave: false);
    }

    /// <summary>Завантажує збереження й робить його поточною сесією. Null, якщо збереження не знайдено.</summary>
    public GameSession? LoadGame(Guid saveId)
    {
        try
        {
            var session = _repository.Load(saveId);
            if (session is null)
            {
                _logger.LogWarning("Save {SaveId} could not be loaded because it was not found", saveId);
                return null;
            }

            Register(session);
            _logger.LogInformation(
                "Loaded game session {SessionId} for player {PlayerName} (State: {State}, Level: {Level})",
                session.SessionId, session.Player.Name, session.CurrentState, session.Player.Level);
            return session;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to load game session {SaveId}", saveId);
            throw;
        }
    }

    /// <summary>Зберігає поточну сесію, якщо гра вже розпочата (не меню й не створення персонажа).</summary>
    public bool AutoSave()
    {
        if (Current is null || Current.CurrentState is GameState.MainMenu or GameState.CharacterCreation)
        {
            _logger.LogDebug(
                "Skipped autosave (SessionId: {SessionId}, State: {State})",
                Current?.SessionId, Current?.CurrentState);
            return false;
        }

        SaveInternal(Current, isAutoSave: true);
        return true;
    }

    /// <summary>Збереження від найновішого до найстарішого.</summary>
    public IReadOnlyList<SaveSlotInfo> ListSaves() => _repository.ListSaves();

    public void DeleteSave(Guid saveId)
    {
        try
        {
            _repository.Delete(saveId);
            if (Current?.SessionId == saveId) Current = null;
            _logger.LogInformation("Deleted save {SaveId}", saveId);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to delete save {SaveId}", saveId);
            throw;
        }
    }

    private void SaveInternal(GameSession session, bool isAutoSave)
    {
        try
        {
            _repository.Save(session);
            if (isAutoSave)
            {
                _logger.LogDebug(
                    "Auto-saved game session {SessionId} for player {PlayerName} (State: {State}, Level: {Level})",
                    session.SessionId, session.Player.Name, session.CurrentState, session.Player.Level);
            }
            else
            {
                _logger.LogInformation(
                    "Saved game session {SessionId} for player {PlayerName} (State: {State}, Level: {Level})",
                    session.SessionId, session.Player.Name, session.CurrentState, session.Player.Level);
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(
                ex,
                "Failed to {SaveType} game session {SessionId} for player {PlayerName}",
                isAutoSave ? "auto-save" : "save", session.SessionId, session.Player.Name);
            throw;
        }
    }
}

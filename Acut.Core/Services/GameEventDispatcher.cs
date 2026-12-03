using Acut.Core.Domain.Characters;
using Acut.Core.Domain.Progress;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace Acut.Core.Services;

/// <summary>Єдине джерело тригерів: розсилає GameEvent завданням, досягненням і статистиці.</summary>
public sealed class GameEventDispatcher
{
    private readonly List<Action<GameEvent>> _subscribers = new();
    private readonly ILogger<GameEventDispatcher> _logger;

    public GameEventDispatcher(ILogger<GameEventDispatcher>? logger = null)
    {
        _logger = logger ?? NullLogger<GameEventDispatcher>.Instance;
    }

    public void Subscribe(Action<GameEvent> handler)
    {
        ArgumentNullException.ThrowIfNull(handler);
        if (!_subscribers.Contains(handler))
            _subscribers.Add(handler);
    }

    public void Publish(GameEvent e)
    {
        ArgumentNullException.ThrowIfNull(e);

        // GoldEarned виникає на кожному тіку міста, тому не засмічуємо журнал на рівні Debug і вище.
        if (e.Type != GameEventType.GoldEarned)
        {
            _logger.LogDebug(
                "Publishing game event {EventType} (Value: {EventValue}) to {SubscriberCount} subscribers",
                e.Type, e.Value, _subscribers.Count);
        }

        foreach (var handler in _subscribers.ToArray())
        {
            try
            {
                handler(e);
            }
            catch (Exception ex)
            {
                _logger.LogError(
                    ex,
                    "Game event subscriber failed while handling {EventType} (Value: {EventValue})",
                    e.Type, e.Value);
                throw;
            }
        }
    }

    /// <summary>
    /// Підписує прогрес гравця. Порядок важливий: спершу статистика,
    /// бо досягнення перевіряються за накопиченими лічильниками.
    /// Повторний виклик для того самого гравця є безпечним (ідемпотентним).
    /// </summary>
    public void Attach(Player player)
    {
        ArgumentNullException.ThrowIfNull(player);
        player.SkillTree.Dispatcher = this;
        player.QuestLog.Player = player;
        Subscribe(player.Statistics.Record);
        Subscribe(player.QuestLog.UpdateProgress);
        Subscribe(player.Achievements.CheckTriggers);
    }
}
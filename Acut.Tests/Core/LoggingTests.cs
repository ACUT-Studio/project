using Acut.Core.Abstractions;
using Acut.Core.Domain;
using Acut.Core.Domain.Characters;
using Acut.Core.Domain.Combat;
using Acut.Core.Domain.Progress;
using Acut.Core.Services;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Testing;
using Xunit;

namespace Acut.Tests.Core;

public sealed class LoggingTests
{
    [Fact]
    public void SaveManager_SaveAutoSaveLoadAndDelete_LogsExpectedLevels()
    {
        var repo = new InMemorySaveRepository();
        var logger = new FakeLogger<SaveManager>();
        var manager = new SaveManager(repo, logger);
        var session = GameSession.StartNewGame("Марко", null, new FakeCatalog());

        manager.Register(session);
        manager.SaveGame(session);
        manager.AutoSave();
        var loaded = manager.LoadGame(session.SessionId);
        var missing = manager.LoadGame(Guid.NewGuid());
        manager.DeleteSave(session.SessionId);

        Assert.NotNull(loaded);
        Assert.Null(missing);

        var records = logger.Collector.GetSnapshot();
        Assert.Contains(records, r => r.Level == LogLevel.Information && r.Message.Contains("Saved game session"));
        Assert.Contains(records, r => r.Level == LogLevel.Debug && r.Message.Contains("Auto-saved game session"));
        Assert.Contains(records, r => r.Level == LogLevel.Information && r.Message.Contains("Loaded game session"));
        Assert.Contains(records, r => r.Level == LogLevel.Warning && r.Message.Contains("not found"));
        Assert.Contains(records, r => r.Level == LogLevel.Information && r.Message.Contains("Deleted save"));
    }

    [Fact]
    public void SaveManager_RepositoryFailure_LogsErrorAndRethrows()
    {
        var repo = new InMemorySaveRepository { ThrowOnSave = true };
        var logger = new FakeLogger<SaveManager>();
        var manager = new SaveManager(repo, logger);
        var session = GameSession.StartNewGame("Марко", null, new FakeCatalog());

        Assert.Throws<IOException>(() => manager.SaveGame(session));

        var error = Assert.Single(logger.Collector.GetSnapshot(), r => r.Level == LogLevel.Error);
        Assert.IsType<IOException>(error.Exception);
    }

    [Fact]
    public void GameSession_InvalidNameAndInvalidTransition_LogsWarnings()
    {
        var logger = new FakeLogger<GameSession>();

        Assert.Throws<GameRuleException>(() =>
            GameSession.StartNewGame("   ", null, new FakeCatalog(), logger: logger));

        var session = GameSession.StartNewGame("Марко", null, new FakeCatalog(), logger: logger);
        Assert.Throws<InvalidOperationException>(() => session.ChangeState(GameState.Victory));

        var records = logger.Collector.GetSnapshot();
        Assert.Contains(records, r => r.Level == LogLevel.Warning && r.Message.Contains("invalid player name"));
        Assert.Contains(records, r => r.Level == LogLevel.Warning && r.Message.Contains("invalid state transition"));
        Assert.Contains(records, r => r.Level == LogLevel.Information && r.Message.Contains("Started new game session"));
    }

    [Fact]
    public void GameSession_BattleVictory_LogsStartAndOutcome()
    {
        var logger = new FakeLogger<GameSession>();
        var catalog = new FakeCatalog();
        var session = GameSession.StartNewGame("Марко", null, catalog, logger: logger);
        var enemy = new EnemyDefinition(1, EnemyType.Goblin, "Слабкий гоблін", 1, 1, 0, 50, 20, StrategyType.Aggressive)
            .CreateEnemy();

        var battle = session.StartBattle(enemy);
        battle.ExecutePlayerAction(BattleAction.Attack);
        session.FinishBattle();

        var records = logger.Collector.GetSnapshot();
        Assert.Contains(records, r => r.Level == LogLevel.Information && r.Message.Contains("Battle started"));
        Assert.Contains(records, r => r.Level == LogLevel.Information && r.Message.Contains("Battle victory"));
    }

    [Fact]
    public void GameSession_Tick_DoesNotSpamSessionOrDispatcherLogs()
    {
        var sessionLogger = new FakeLogger<GameSession>();
        var dispatcherLogger = new FakeLogger<GameEventDispatcher>();
        var dispatcher = new GameEventDispatcher(dispatcherLogger);
        var session = GameSession.StartNewGame("Марко", null, new FakeCatalog(), dispatcher, sessionLogger);
        session.City.BuildBuilding(FakeCatalog.Hut);

        sessionLogger.Collector.Clear();
        dispatcherLogger.Collector.Clear();

        for (var i = 0; i < 10; i++)
            session.Tick(TimeSpan.FromSeconds(1));

        Assert.Empty(sessionLogger.Collector.GetSnapshot());
        Assert.Empty(dispatcherLogger.Collector.GetSnapshot());
    }

    [Fact]
    public void GameEventDispatcher_LogsNonTickEventsAndSubscriberFailures()
    {
        var logger = new FakeLogger<GameEventDispatcher>();
        var dispatcher = new GameEventDispatcher(logger);

        dispatcher.Publish(new GameEvent(GameEventType.GoldEarned, 10));
        Assert.Empty(logger.Collector.GetSnapshot());

        dispatcher.Publish(new GameEvent(GameEventType.BuildingBuilt, 1));
        Assert.Single(logger.Collector.GetSnapshot(), r =>
            r.Level == LogLevel.Debug && r.Message.Contains(nameof(GameEventType.BuildingBuilt)));

        dispatcher.Subscribe(_ => throw new InvalidOperationException("Boom"));
        Assert.Throws<InvalidOperationException>(() =>
            dispatcher.Publish(new GameEvent(GameEventType.SkillUnlocked, 1)));

        var error = Assert.Single(logger.Collector.GetSnapshot(), r => r.Level == LogLevel.Error);
        Assert.IsType<InvalidOperationException>(error.Exception);
    }

    private sealed class InMemorySaveRepository : ISaveRepository
    {
        private readonly Dictionary<Guid, GameSession> _saves = new();

        public bool ThrowOnSave { get; set; }

        public void Save(GameSession session)
        {
            if (ThrowOnSave) throw new IOException("Disk full");
            _saves[session.SessionId] = session;
        }

        public GameSession? Load(Guid saveId) => _saves.GetValueOrDefault(saveId);
        public IReadOnlyList<SaveSlotInfo> ListSaves() =>
            _saves.Values.Select(s => new SaveSlotInfo(s.SessionId, s.Player.Name, DateTime.UtcNow)).ToList();
        public void Delete(Guid saveId) => _saves.Remove(saveId);
    }
}


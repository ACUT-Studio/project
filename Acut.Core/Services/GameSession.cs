using Acut.Core.Abstractions;
using Acut.Core.Domain;
using Acut.Core.Domain.Characters;
using Acut.Core.Domain.Combat;
using Acut.Core.Domain.Economy;
using Acut.Core.Domain.Progress;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace Acut.Core.Services;

/// <summary>Точка входу в логіку гри: стан, гравець, місто, активний бій.</summary>
public sealed class GameSession
{
    private static readonly Dictionary<GameState, GameState[]> AllowedTransitions = new()
    {
        [GameState.MainMenu] = [GameState.CharacterCreation, GameState.City],
        [GameState.CharacterCreation] = [GameState.City, GameState.MainMenu],
        [GameState.City] = [GameState.Battle, GameState.Paused],
        [GameState.Paused] = [GameState.City, GameState.MainMenu],
        [GameState.Battle] = [GameState.Victory, GameState.Defeat],
        [GameState.Victory] = [GameState.City],
        [GameState.Defeat] = [GameState.City, GameState.MainMenu],
    };

    private readonly ILogger<GameSession> _logger;
    private SaveManager? _saveManager;

    /// <summary>Повний конструктор: використовується фабрикою нової гри та репозиторієм при завантаженні.</summary>
    public GameSession(
        Guid sessionId, DateTime startedAt, GameState state,
        Player player, City city, GameEventDispatcher dispatcher,
        ILogger<GameSession>? logger = null)
    {
        SessionId = sessionId;
        if (sessionId == Guid.Empty) throw new ArgumentException("Ідентифікатор сесії порожній.", nameof(sessionId));
        if (!Enum.IsDefined(state)) throw new ArgumentOutOfRangeException(nameof(state));
        StartedAt = startedAt;
        CurrentState = state;
        Player = player ?? throw new ArgumentNullException(nameof(player));
        City = city ?? throw new ArgumentNullException(nameof(city));
        Dispatcher = dispatcher ?? throw new ArgumentNullException(nameof(dispatcher));
        _logger = logger ?? NullLogger<GameSession>.Instance;
        Dispatcher.Attach(player);
    }

    public Guid SessionId { get; }
    public GameState CurrentState { get; private set; }
    public DateTime StartedAt { get; }
    public Player Player { get; }
    public City City { get; }
    public GameEventDispatcher Dispatcher { get; }
    public Battle? ActiveBattle { get; private set; }
    public int? LastDefeatPenalty { get; private set; }
    public IReadOnlyList<LootReward> LastBattleLoot { get; private set; } = [];

    /// <summary>Створює нову гру: гравець, каталог навичок/завдань/досягнень, місто, біржа. Завершується у стані City.</summary>
    /// <exception cref="GameRuleException">Некоректне ім'я персонажа.</exception>
    public static GameSession StartNewGame(
        string playerName, AppearanceSettings? appearance, ICatalogRepository catalog,
        GameEventDispatcher? dispatcher = null, ILogger<GameSession>? logger = null)
    {
        ArgumentNullException.ThrowIfNull(catalog);
        var sessionLogger = logger ?? NullLogger<GameSession>.Instance;

        var error = GetPlayerNameError(playerName) ?? appearance?.GetValidationError();
        if (error is not null)
        {
            sessionLogger.LogWarning("Rejected new game creation due to invalid player name: {Reason}", error);
            throw new GameRuleException(error);
        }

        var name = playerName.Trim();

        dispatcher ??= new GameEventDispatcher();

        var economy = catalog.GetNewGameEconomy();
        var player = new Player(name, appearance ?? AppearanceSettings.Default, gold: economy.Resources.Gold,
            wood: economy.Resources.Wood, stone: economy.Resources.Stone);
        player.SkillTree.Initialize(catalog.GetSkills());
        player.SkillTree.SkillPoints = GameConfig.StartingSkillPoints;
        player.Achievements.Initialize(catalog.GetAchievements());
        foreach (var quest in catalog.GetQuests())
            player.QuestLog.AddQuest(quest);

        var city = new City($"Місто {name}", player, dispatcher, market: new StockMarket(catalog.GetStocks()), shop: new Shop(catalog, dispatcher));
        if (economy.StartingBuildingTypeId is int startingTypeId)
        {
            var type = catalog.GetBuildingTypes().Single(t => t.Id == startingTypeId);
            var building = BuildingFactory.Create(type);
            building.Build(isFree: true);
            city.RestoreBuilding(building);
        }
        var session = new GameSession(Guid.NewGuid(), DateTime.UtcNow, GameState.CharacterCreation, player, city, dispatcher, sessionLogger);
        session.ChangeState(GameState.City);
        sessionLogger.LogInformation(
            "Started new game session {SessionId} for player {PlayerName} (Gold: {Gold}, Wood: {Wood}, Stone: {Stone})",
            session.SessionId, player.Name, player.Gold, player.Wood, player.Stone);
        return session;
    }

    /// <summary>Спільна перевірка імені для створення гри та інтерфейсу.</summary>
    public static string? GetPlayerNameError(string? playerName)
    {
        if (playerName?.Any(char.IsControl) == true) return "Ім'я не може містити керівні символи.";
        var name = playerName?.Trim() ?? string.Empty;
        if (name.Length == 0) return "Введіть ім'я персонажа.";
        if (name.Length > GameConfig.MaxPlayerNameLength)
            return $"Ім'я не може бути довшим за {GameConfig.MaxPlayerNameLength} символів.";
        return null;
    }

    public void AttachSaveManager(SaveManager saveManager) =>
        _saveManager = saveManager ?? throw new ArgumentNullException(nameof(saveManager));

    public void ChangeState(GameState newState)
    {
        if (!AllowedTransitions.TryGetValue(CurrentState, out var allowed) || !allowed.Contains(newState))
        {
            _logger.LogWarning(
                "Rejected invalid state transition {FromState} -> {ToState} in session {SessionId}",
                CurrentState, newState, SessionId);
            throw new InvalidOperationException($"Перехід {CurrentState} → {newState} неможливий.");
        }

        var previousState = CurrentState;
        CurrentState = newState;
        if (newState == GameState.City)
            ActiveBattle = null;

        _logger.LogInformation(
            "Session {SessionId} state changed from {FromState} to {ToState}",
            SessionId, previousState, newState);
    }

    /// <summary>Починає бій з ворогом: City → Battle.</summary>
    public Battle StartBattle(Enemy enemy)
    {
        ArgumentNullException.ThrowIfNull(enemy);
        if (!Player.IsAlive || !enemy.IsAlive)
        {
            _logger.LogWarning(
                "Cannot start battle in session {SessionId}: PlayerAlive={PlayerAlive}, EnemyAlive={EnemyAlive}",
                SessionId, Player.IsAlive, enemy.IsAlive);
            throw new GameRuleException("Не можна почати бій із загиблим учасником.");
        }

        ChangeState(GameState.Battle);
        LastDefeatPenalty = null;
        LastBattleLoot = [];
        ActiveBattle = new Battle(Player, enemy, Dispatcher);
        ActiveBattle.Start();
        _logger.LogInformation(
            "Battle started in session {SessionId}: {PlayerName} (HP {PlayerHealth}/{PlayerMaxHealth}, Lv {PlayerLevel}) vs {EnemyName} (HP {EnemyHealth})",
            SessionId, Player.Name, Player.Health, Player.MaxHealth, Player.Level, enemy.Name, enemy.Health);
        return ActiveBattle;
    }

    /// <summary>Нараховує результат рівно один раз. Повторний виклик лише повторює спробу збереження.</summary>
    public void FinishBattle() => FinishBattle(Random.Shared);

    public void FinishBattle(Random random)
    {
        ArgumentNullException.ThrowIfNull(random);
        if (CurrentState is GameState.Victory or GameState.Defeat)
        {
            _logger.LogDebug(
                "Retrying autosave after finished battle in session {SessionId} (State: {State})",
                SessionId, CurrentState);
            _saveManager?.AutoSave();
            return;
        }
        if (CurrentState != GameState.Battle || ActiveBattle is null || ActiveBattle.CheckOutcome() == BattleResult.InProgress)
        {
            _logger.LogWarning(
                "Attempted to finish battle before completion in session {SessionId} (State: {State})",
                SessionId, CurrentState);
            throw new GameRuleException("Бій ще не завершено.");
        }

        if (ActiveBattle.CheckOutcome() == BattleResult.Victory)
        {
            var levelBefore = Player.Level;
            Player.AddGold(ActiveBattle.Enemy.RewardGold);
            Player.GainExperience(ActiveBattle.Enemy.RewardExperience);
            var loot = new List<LootReward>();
            foreach (var drop in ActiveBattle.Enemy.LootTable)
            {
                var qty = drop.RollQuantity(random);
                if (qty > 0 && Player.Inventory.AddItem(drop.Item.Clone(), qty))
                    loot.Add(new LootReward(drop.Item.Clone(), qty));
            }
            LastBattleLoot = loot;
            ChangeState(GameState.Victory);
            Dispatcher.Publish(new GameEvent(GameEventType.BattleWon, 1));
            _logger.LogInformation(
                "Battle victory in session {SessionId} against {EnemyName}: +{RewardGold} gold, +{RewardExperience} XP, {LootCount} loot stacks (Player level: {PlayerLevel})",
                SessionId, ActiveBattle.Enemy.Name, ActiveBattle.Enemy.RewardGold, ActiveBattle.Enemy.RewardExperience, loot.Count, Player.Level);
            if (Player.Level > levelBefore)
            {
                _logger.LogInformation(
                    "Player {PlayerName} leveled up from {OldLevel} to {NewLevel} in session {SessionId}",
                    Player.Name, levelBefore, Player.Level, SessionId);
            }
        }
        else
        {
            LastDefeatPenalty = Player.Gold / 10;
            LastBattleLoot = [];
            Player.SpendGold(LastDefeatPenalty.Value);
            Player.Heal(Player.MaxHealth);
            ChangeState(GameState.Defeat);
            Dispatcher.Publish(new GameEvent(GameEventType.BattleLost, 1));
            _logger.LogInformation(
                "Battle defeat in session {SessionId} against {EnemyName}: penalty {PenaltyGold} gold, health restored to {MaxHealth}",
                SessionId, ActiveBattle.Enemy.Name, LastDefeatPenalty, Player.MaxHealth);
        }
        _saveManager?.AutoSave();
    }

    /// <summary>Призначає бій, що тривав на момент збереження (завантаження).</summary>
    public void RestoreBattle(Battle battle) => ActiveBattle = battle ?? throw new ArgumentNullException(nameof(battle));

    /// <summary>Тік симуляції. Працює лише в місті; у стані «Пауза» таймер не діє.</summary>
    public void Tick(TimeSpan elapsed)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(elapsed, TimeSpan.Zero);
        if (CurrentState != GameState.City) return;
        City.Tick();
        Player.Statistics.AddPlayTime(elapsed);
    }

    public void Save()
    {
        if (_saveManager is null)
        {
            _logger.LogWarning("Attempted to save unregistered session {SessionId}", SessionId);
            throw new InvalidOperationException("Сесію не зареєстровано в SaveManager.");
        }

        _saveManager.SaveGame(this);
    }
}

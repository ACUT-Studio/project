using System.Diagnostics;
using Acut.Core.Abstractions;
using Acut.Core.Domain.Characters;
using Acut.Core.Domain.Combat;
using Acut.Core.Domain.Economy;
using Acut.Core.Domain.Items;
using Acut.Core.Domain.Progress;
using Acut.Core.Services;
using Acut.Data.Mapping;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace Acut.Data.Sqlite;

/// <summary>
/// Запис і читання стану гри. Запис виконується однією транзакцією: або зберігається все, або нічого
/// (незавершена транзакція відкочується при Dispose, попереднє збереження лишається цілим).
/// </summary>
public sealed class SqliteSaveRepository : ISaveRepository
{
    private readonly SqliteConnectionFactory _factory;
    private readonly ICatalogRepository _catalog;
    private readonly ILogger<SqliteSaveRepository> _logger;
    private readonly ILoggerFactory? _loggerFactory;

    public SqliteSaveRepository(
        SqliteConnectionFactory factory,
        ICatalogRepository catalog,
        ILogger<SqliteSaveRepository>? logger = null,
        ILoggerFactory? loggerFactory = null)
    {
        _factory = factory ?? throw new ArgumentNullException(nameof(factory));
        _catalog = catalog ?? throw new ArgumentNullException(nameof(catalog));
        _logger = logger ?? NullLogger<SqliteSaveRepository>.Instance;
        _loggerFactory = loggerFactory;
    }

    // ------------------------------------------------------------------ Save

    public void Save(GameSession session)
    {
        ArgumentNullException.ThrowIfNull(session);

        var stopwatch = Stopwatch.StartNew();
        using var connection = _factory.CreateConnection();
        using var tx = connection.BeginTransaction();

        try
        {
            var saveId = session.SessionId.ToString();
            var player = session.Player;

            UpsertGameSave(connection, tx, session, saveId);
            var playerId = UpsertPlayer(connection, tx, player, saveId);
            var cityId = UpsertCity(connection, tx, session.City, saveId);

            ReplaceBuildings(connection, tx, session.City, cityId);
            ReplaceInventory(connection, tx, player, playerId);
            SaveSkills(connection, tx, player, playerId);
            ReplaceQuests(connection, tx, player, playerId);
            SaveAchievements(connection, tx, player, playerId);
            UpsertStatistics(connection, tx, player, playerId);
            ReplaceBattle(connection, tx, session, saveId);
            ReplaceStocks(connection, tx, session, player, saveId, playerId);

            tx.Commit();
            stopwatch.Stop();

            _logger.LogDebug(
                "Persisted save {SaveId} for player {PlayerName} (State: {State}, Buildings: {BuildingCount}, Items: {ItemCount}, ActiveBattle: {HasActiveBattle}) in {ElapsedMs} ms",
                session.SessionId, player.Name, session.CurrentState, session.City.GetBuildings().Count,
                player.Inventory.GetItems().Count, session.ActiveBattle is not null, stopwatch.ElapsedMilliseconds);
        }
        catch (Exception ex)
        {
            _logger.LogError(
                ex,
                "Failed to persist save {SaveId} for player {PlayerName}; transaction rolled back",
                session.SessionId, session.Player.Name);
            throw;
        }
    }

    private static void UpsertGameSave(SqliteConnection c, SqliteTransaction tx, GameSession session, string saveId) =>
        SqlHelper.Execute(c, tx, """
            INSERT INTO GameSave (SaveId, Name, CreatedAt, UpdatedAt, CurrentState)
            VALUES ($id, $name, $created, $updated, $state)
            ON CONFLICT(SaveId) DO UPDATE SET
                Name = excluded.Name,
                UpdatedAt = excluded.UpdatedAt,
                CurrentState = excluded.CurrentState
            """,
            ("$id", saveId),
            ("$name", $"{session.Player.Name} (рівень {session.Player.Level})"),
            ("$created", SaveMapper.FormatDate(session.StartedAt)),
            ("$updated", SaveMapper.FormatDate(DateTime.UtcNow)),
            ("$state", session.CurrentState.ToString()));

    private static long UpsertPlayer(SqliteConnection c, SqliteTransaction tx, Player p, string saveId)
    {
        SqlHelper.Execute(c, tx, """
            INSERT INTO Player (SaveId, Name, Level, Experience, Gold, Health, MaxHealth, AttackPower,
                                Defense, SkillPoints, StatPoints, HairStyle, SkinColor, Outfit, Wood, Stone)
            VALUES ($save, $name, $level, $exp, $gold, $health, $maxHealth, $attack,
                    $defense, $points, $statPoints, $hair, $skin, $outfit, $wood, $stone)
            ON CONFLICT(SaveId) DO UPDATE SET
                Name = excluded.Name, Level = excluded.Level, Experience = excluded.Experience,
                Gold = excluded.Gold, Health = excluded.Health, MaxHealth = excluded.MaxHealth,
                AttackPower = excluded.AttackPower, Defense = excluded.Defense,
                SkillPoints = excluded.SkillPoints, StatPoints = excluded.StatPoints,
                HairStyle = excluded.HairStyle, SkinColor = excluded.SkinColor, Outfit = excluded.Outfit,
                Wood = excluded.Wood, Stone = excluded.Stone
            """,
            ("$save", saveId), ("$name", p.Name), ("$level", p.Level), ("$exp", p.Experience),
            ("$gold", p.Gold), ("$health", p.Health), ("$maxHealth", p.MaxHealth),
            ("$attack", p.AttackPower), ("$defense", p.Defense), ("$points", p.SkillPoints),
            ("$statPoints", p.StatPoints),
            ("$hair", p.Appearance.HairStyle), ("$skin", p.Appearance.SkinColor), ("$outfit", p.Appearance.Outfit), ("$wood", p.Wood), ("$stone", p.Stone));

        return Convert.ToInt64(SqlHelper.Scalar(c, tx, "SELECT PlayerId FROM Player WHERE SaveId = $save", ("$save", saveId)));
    }

    private static long UpsertCity(SqliteConnection c, SqliteTransaction tx, City city, string saveId)
    {
        SqlHelper.Execute(c, tx, """
            INSERT INTO City (SaveId, Name, CityLevel, Population)
            VALUES ($save, $name, $level, $population)
            ON CONFLICT(SaveId) DO UPDATE SET
                Name = excluded.Name, CityLevel = excluded.CityLevel, Population = excluded.Population
            """,
            ("$save", saveId), ("$name", city.Name), ("$level", city.CityLevel), ("$population", city.Population));

        return Convert.ToInt64(SqlHelper.Scalar(c, tx, "SELECT CityId FROM City WHERE SaveId = $save", ("$save", saveId)));
    }

    private static void ReplaceBuildings(SqliteConnection c, SqliteTransaction tx, City city, long cityId)
    {
        SqlHelper.Execute(c, tx, "DELETE FROM CityBuilding WHERE CityId = $city", ("$city", cityId));
        foreach (var b in city.GetBuildings())
        {
            SqlHelper.Execute(c, tx, """
                INSERT INTO CityBuilding (BuildingId, CityId, BuildingTypeId, Level, Status, SpentGold, SpentWood, SpentStone)
                VALUES ($id, $city, $type, $level, $status, $spentGold, $spentWood, $spentStone)
                """,
                ("$id", b.Id.ToString()), ("$city", cityId), ("$type", b.TypeId),
                ("$level", b.Level), ("$status", b.Status.ToString()),
                ("$spentGold", b.InvestedResources.Gold), ("$spentWood", b.InvestedResources.Wood), ("$spentStone", b.InvestedResources.Stone));
        }
    }

    private static void ReplaceInventory(SqliteConnection c, SqliteTransaction tx, Player player, long playerId)
    {
        SqlHelper.Execute(c, tx, "DELETE FROM InventoryItem WHERE PlayerId = $p", ("$p", playerId));
        foreach (var stack in player.Inventory.GetItems())
        {
            SqlHelper.Execute(c, tx, """
                INSERT INTO InventoryItem (PlayerId, ItemId, Quantity, ItemLevel, EquipmentSlot)
                VALUES ($p, $item, $qty, $level, $slot)
                """,
                ("$p", playerId), ("$item", stack.Item.Id), ("$qty", stack.Quantity), ("$level", stack.Item.Level),
                ("$slot", player.EquippedWeapon?.Id == stack.Item.Id ? "Weapon"
                    : player.EquippedArmor?.Id == stack.Item.Id ? "Armor" : null));
        }
    }

    /// <summary>Навички не «забуваються», тому лише додаємо нові (час вивчення зберігається з першого запису).</summary>
    private static void SaveSkills(SqliteConnection c, SqliteTransaction tx, Player player, long playerId)
    {
        var now = SaveMapper.FormatDate(DateTime.UtcNow);
        foreach (var skill in player.SkillTree.Skills.Where(s => s.IsUnlocked))
        {
            SqlHelper.Execute(c, tx,
                "INSERT OR IGNORE INTO PlayerSkill (PlayerId, SkillId, UnlockedAt) VALUES ($p, $skill, $at)",
                ("$p", playerId), ("$skill", skill.Id), ("$at", now));
        }
    }

    private static void ReplaceQuests(SqliteConnection c, SqliteTransaction tx, Player player, long playerId)
    {
        SqlHelper.Execute(c, tx, "DELETE FROM PlayerQuest WHERE PlayerId = $p", ("$p", playerId));
        foreach (var q in player.QuestLog.AllQuests)
        {
            SqlHelper.Execute(c, tx, """
                INSERT INTO PlayerQuest (PlayerId, QuestId, Status, Progress)
                VALUES ($p, $quest, $status, $progress)
                """,
                ("$p", playerId), ("$quest", q.Id), ("$status", q.Status.ToString()), ("$progress", q.Progress));
        }
    }

    private static void SaveAchievements(SqliteConnection c, SqliteTransaction tx, Player player, long playerId)
    {
        foreach (var a in player.Achievements.Achievements.Where(a => a.IsUnlocked))
        {
            SqlHelper.Execute(c, tx, """
                INSERT OR IGNORE INTO PlayerAchievement (PlayerId, AchievementId, UnlockedAt)
                VALUES ($p, $a, $at)
                """,
                ("$p", playerId), ("$a", a.Id), ("$at", SaveMapper.FormatDate(a.UnlockedAt ?? DateTime.UtcNow)));
        }
    }

    private static void UpsertStatistics(SqliteConnection c, SqliteTransaction tx, Player player, long playerId)
    {
        var s = player.Statistics;
        SqlHelper.Execute(c, tx, """
            INSERT INTO PlayerStatistics (PlayerId, BattlesWon, BattlesLost, BuildingsBuilt,
                                          TotalGoldEarned, PotionsCrafted, PlayTimeSeconds)
            VALUES ($p, $won, $lost, $built, $gold, $potions, $seconds)
            ON CONFLICT(PlayerId) DO UPDATE SET
                BattlesWon = excluded.BattlesWon, BattlesLost = excluded.BattlesLost,
                BuildingsBuilt = excluded.BuildingsBuilt, TotalGoldEarned = excluded.TotalGoldEarned,
                PotionsCrafted = excluded.PotionsCrafted, PlayTimeSeconds = excluded.PlayTimeSeconds
            """,
            ("$p", playerId), ("$won", s.BattlesWon), ("$lost", s.BattlesLost), ("$built", s.BuildingsBuilt),
            ("$gold", s.TotalGoldEarned), ("$potions", s.PotionsCrafted), ("$seconds", (long)s.PlayTime.TotalSeconds));
    }

    private static void ReplaceBattle(SqliteConnection c, SqliteTransaction tx, GameSession session, string saveId)
    {
        SqlHelper.Execute(c, tx, "DELETE FROM ActiveBattle WHERE SaveId = $save", ("$save", saveId));
        var battle = session.ActiveBattle;
        if (battle is null) return;

        SqlHelper.Execute(c, tx, """
            INSERT INTO ActiveBattle (SaveId, EnemyId, EnemyHealth, TurnNumber, IsPlayerTurn, PlayerDefending, EnemyDefending, PlayerAttackBonus, PlayerDefenseBonus)
            VALUES ($save, $enemy, $health, $turn, $isPlayerTurn, $playerDefending, $enemyDefending, $attackBonus, $defenseBonus)
            """,
            ("$save", saveId), ("$enemy", battle.Enemy.DefinitionId), ("$health", battle.Enemy.Health),
            ("$turn", battle.TurnNumber), ("$isPlayerTurn", battle.IsPlayerTurn ? 1 : 0),
            ("$playerDefending", battle.PlayerDefending ? 1 : 0), ("$enemyDefending", battle.EnemyDefending ? 1 : 0),
            ("$attackBonus", battle.PlayerAttackBonus), ("$defenseBonus", battle.PlayerDefenseBonus));
    }

    private static void ReplaceStocks(
        SqliteConnection c, SqliteTransaction tx, GameSession session, Player player, string saveId, long playerId)
    {
        SqlHelper.Execute(c, tx, "DELETE FROM SaveStock WHERE SaveId = $save", ("$save", saveId));
        foreach (var stock in session.City.Market.Stocks)
        {
            SqlHelper.Execute(c, tx,
                "INSERT INTO SaveStock (SaveId, StockId, CurrentPrice) VALUES ($save, $stock, $price)",
                ("$save", saveId), ("$stock", stock.Id), ("$price", SaveMapper.ToCents(stock.Price)));
        }

        SqlHelper.Execute(c, tx, "DELETE FROM PlayerStock WHERE PlayerId = $p", ("$p", playerId));
        foreach (var (stockId, quantity) in player.StockHoldings.Where(h => h.Value > 0))
        {
            SqlHelper.Execute(c, tx,
                "INSERT INTO PlayerStock (PlayerId, StockId, Quantity) VALUES ($p, $stock, $qty)",
                ("$p", playerId), ("$stock", stockId), ("$qty", quantity));
        }
    }

    // ------------------------------------------------------------------ Load

    public GameSession? Load(Guid saveId)
    {
        var stopwatch = Stopwatch.StartNew();
        try
        {
            using var connection = _factory.CreateConnection();
            var id = saveId.ToString();

            string? createdAt = null;
            string? savedStateStr = null;

            SqlHelper.Read(connection, "SELECT CreatedAt, CurrentState FROM GameSave WHERE SaveId = $id", r =>
            {
                createdAt = r.GetStr("CreatedAt");
                savedStateStr = r.GetStr("CurrentState");
            }, ("$id", id));

            if (createdAt is null)
            {
                _logger.LogWarning("Save {SaveId} not found in database", saveId);
                return null;
            }

            // Довідкові дані. Кожен виклик повертає нові об'єкти, які нижче отримують стан збереження.
            var items = _catalog.GetItems().ToDictionary(i => i.Id);
            var skills = _catalog.GetSkills();
            var quests = _catalog.GetQuests().ToDictionary(q => q.Id);
            var buildingTypes = _catalog.GetBuildingTypes().ToDictionary(t => t.Id);
            var enemies = _catalog.GetEnemies().ToDictionary(e => e.Id);
            var stocks = _catalog.GetStocks();

            Player? player = null;
            long playerId = 0;
            var skillPoints = 0;
            SqlHelper.Read(connection, "SELECT * FROM Player WHERE SaveId = $id", r =>
            {
                playerId = r.GetLong("PlayerId");
                skillPoints = r.GetInt("SkillPoints");
                player = SaveMapper.ReadPlayer(r);
            }, ("$id", id));
            if (player is null)
            {
                _logger.LogError("Save {SaveId} is corrupted: missing Player record", saveId);
                throw new InvalidDataException("Збереження пошкоджене: відсутній запис гравця.");
            }

            LoadPlayerProgress(connection, saveId, player, playerId, skills, skillPoints, items, quests);
            var market = LoadMarket(connection, saveId, id, stocks);

            var dispatcher = new GameEventDispatcher(_loggerFactory?.CreateLogger<GameEventDispatcher>());
            var city = LoadCity(connection, saveId, player, dispatcher, market, id, buildingTypes);
            var battle = LoadBattle(connection, saveId, player, dispatcher, id, enemies);

            if (!Enum.TryParse<GameState>(savedStateStr, out var state) || !Enum.IsDefined(state) ||
                state is GameState.MainMenu or GameState.CharacterCreation)
                throw new InvalidDataException("Збереження пошкоджене: невідомий стан гри.");
            var needsBattle = state is GameState.Battle or GameState.Victory or GameState.Defeat;
            if (needsBattle != (battle is not null))
                throw new InvalidDataException("Збереження пошкоджене: стан гри не відповідає активному бою.");
            if (state == GameState.Victory && (battle!.Enemy.IsAlive || !player.IsAlive) ||
                state == GameState.Defeat && (!battle!.Enemy.IsAlive || !player.IsAlive))
                throw new InvalidDataException("Збереження пошкоджене: некоректний результат бою.");

            var session = new GameSession(
                saveId, SaveMapper.ParseDate(createdAt), state, player, city, dispatcher,
                _loggerFactory?.CreateLogger<GameSession>());
            if (battle is not null)
            {
                battle.Restore(battle.TurnNumber, battle.IsPlayerTurn, battle.PlayerDefending, battle.EnemyDefending,
                    state is GameState.Victory or GameState.Defeat,
                    battle.PlayerAttackBonus, battle.PlayerDefenseBonus);
                session.RestoreBattle(battle);
            }

            stopwatch.Stop();
            _logger.LogDebug(
                "Loaded save {SaveId} for player {PlayerName} (State: {State}, Level: {Level}, Buildings: {BuildingCount}, ActiveBattle: {HasActiveBattle}) in {ElapsedMs} ms",
                saveId, player.Name, state, player.Level, city.GetBuildings().Count, battle is not null, stopwatch.ElapsedMilliseconds);
            return session;
        }
        catch (InvalidDataException ex)
        {
            _logger.LogError(ex, "Пошкоджене збереження {SaveId}", saveId);
            throw;
        }
        catch (Exception ex) when (ex is FormatException or ArgumentException or OverflowException or InvalidCastException)
        {
            _logger.LogError(ex, "Некоректні дані збереження {SaveId}", saveId);
            throw new InvalidDataException("Збереження містить некоректні дані.", ex);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to load save {SaveId}", saveId);
            throw;
        }
    }

    private void LoadPlayerProgress(
        SqliteConnection connection, Guid saveId, Player player, long playerId, IReadOnlyList<Skill> skills, int skillPoints,
        Dictionary<int, Item> items, Dictionary<int, Quest> quests)
    {
        var p = ("$p", (object?)playerId);

        player.SkillTree.Initialize(skills);
        player.SkillTree.SkillPoints = skillPoints;
        player.SkillTree.RestoreUnlocked(
            SqlHelper.Query(connection, "SELECT SkillId FROM PlayerSkill WHERE PlayerId = $p", r => r.GetInt("SkillId"), p));

        SqlHelper.Read(connection, "SELECT ItemId, Quantity, ItemLevel, EquipmentSlot FROM InventoryItem WHERE PlayerId = $p", r =>
        {
            var itemId = r.GetInt("ItemId");
            if (!items.TryGetValue(itemId, out var item))
            {
                _logger.LogWarning("Skipped unknown catalog item {ItemId} while loading save {SaveId}", itemId, saveId);
                return; // предмет прибрано з каталогу
            }

            item.RestoreLevel(r.GetInt("ItemLevel"));
            player.Inventory.AddItem(item, r.GetInt("Quantity"));
            if (!r.IsDBNull(r.GetOrdinal("EquipmentSlot")))
            {
                var slot = r.GetStr("EquipmentSlot");
                if ((slot == "Weapon" && item is Weapon) || (slot == "Armor" && item is Armor))
                    player.EquipItem(item);
                else
                {
                    _logger.LogError(
                        "Save {SaveId} is corrupted: item {ItemId} ({ItemType}) does not match equipment slot {EquipmentSlot}",
                        saveId, itemId, item.GetType().Name, slot);
                    throw new InvalidDataException("Збереження пошкоджене: тип спорядження не відповідає слоту.");
                }
            }
        }, p);

        var restoredQuests = new List<Quest>();
        SqlHelper.Read(connection, "SELECT QuestId, Status, Progress FROM PlayerQuest WHERE PlayerId = $p", r =>
        {
            var questId = r.GetInt("QuestId");
            if (!quests.TryGetValue(questId, out var quest))
            {
                _logger.LogWarning("Skipped unknown catalog quest {QuestId} while loading save {SaveId}", questId, saveId);
                return;
            }

            quest.Restore(r.GetEnum<QuestStatus>("Status"), r.GetInt("Progress"));
            restoredQuests.Add(quest);
        }, p);
        player.QuestLog.Restore(restoredQuests);

        var achievements = _catalog.GetAchievements().ToDictionary(a => a.Id);
        SqlHelper.Read(connection, "SELECT AchievementId, UnlockedAt FROM PlayerAchievement WHERE PlayerId = $p", r =>
        {
            var achievementId = r.GetInt("AchievementId");
            if (achievements.TryGetValue(achievementId, out var a))
                a.Restore(SaveMapper.ParseDate(r.GetStr("UnlockedAt")));
            else
                _logger.LogWarning("Skipped unknown catalog achievement {AchievementId} while loading save {SaveId}", achievementId, saveId);
        }, p);
        player.Achievements.Initialize(achievements.Values);

        SqlHelper.Read(connection, "SELECT * FROM PlayerStatistics WHERE PlayerId = $p", r =>
            player.Statistics.Restore(
                r.GetInt("BattlesWon"), r.GetInt("BattlesLost"), r.GetInt("BuildingsBuilt"),
                r.GetInt("TotalGoldEarned"), r.GetInt("PotionsCrafted"),
                TimeSpan.FromSeconds(r.GetLong("PlayTimeSeconds"))), p);

        SqlHelper.Read(connection, "SELECT StockId, Quantity FROM PlayerStock WHERE PlayerId = $p", r =>
            player.StockHoldings[r.GetInt("StockId")] = r.GetInt("Quantity"), p);
    }

    private StockMarket LoadMarket(SqliteConnection connection, Guid saveId, string id, IReadOnlyList<Stock> stocks)
    {
        var byId = stocks.ToDictionary(s => s.Id);
        SqlHelper.Read(connection, "SELECT StockId, CurrentPrice FROM SaveStock WHERE SaveId = $save", r =>
        {
            var stockId = r.GetInt("StockId");
            if (byId.TryGetValue(stockId, out var stock))
                stock.RestorePrice(SaveMapper.FromCents(r.GetLong("CurrentPrice")));
            else
                _logger.LogWarning("Skipped unknown catalog stock {StockId} while loading save {SaveId}", stockId, saveId);
        }, ("$save", id));
        return new StockMarket(stocks);
    }

    private City LoadCity(
        SqliteConnection connection, Guid saveId, Player player, GameEventDispatcher dispatcher, StockMarket market,
        string id, Dictionary<int, BuildingType> buildingTypes)
    {
        City? city = null;
        long cityId = 0;
        SqlHelper.Read(connection, "SELECT CityId, Name, CityLevel FROM City WHERE SaveId = $save", r =>
        {
            cityId = r.GetLong("CityId");
            city = new City(r.GetStr("Name"), player, dispatcher, r.GetInt("CityLevel"), market, new Shop(_catalog, dispatcher));
        }, ("$save", id));
        if (city is null)
        {
            _logger.LogError("Save {SaveId} is corrupted: missing City record", saveId);
            throw new InvalidDataException("Збереження пошкоджене: відсутній запис міста.");
        }

        var loadedCity = city;
        SqlHelper.Read(connection,
            "SELECT BuildingId, BuildingTypeId, Level, Status, SpentGold, SpentWood, SpentStone FROM CityBuilding WHERE CityId = $city ORDER BY rowid", r =>
            {
                var buildingTypeId = r.GetInt("BuildingTypeId");
                if (!buildingTypes.TryGetValue(buildingTypeId, out var type))
                {
                    _logger.LogWarning("Skipped unknown building type {BuildingTypeId} while loading save {SaveId}", buildingTypeId, saveId);
                    return;
                }

                var building = BuildingFactory.Create(type);
                building.Restore(Guid.Parse(r.GetStr("BuildingId")), r.GetInt("Level"), r.GetEnum<BuildingStatus>("Status"),
                    new ResourceAmounts(r.GetInt("SpentGold"), r.GetInt("SpentWood"), r.GetInt("SpentStone")));
                loadedCity.RestoreBuilding(building);
            }, ("$city", cityId));

        return loadedCity;
    }

    private Battle? LoadBattle(
        SqliteConnection connection, Guid saveId, Player player, GameEventDispatcher dispatcher, string id,
        Dictionary<int, EnemyDefinition> enemies)
    {
        Battle? battle = null;
        SqlHelper.Read(connection,
            "SELECT EnemyId, EnemyHealth, TurnNumber, IsPlayerTurn, PlayerDefending, EnemyDefending, PlayerAttackBonus, PlayerDefenseBonus FROM ActiveBattle WHERE SaveId = $save", r =>
            {
                var enemyId = r.GetInt("EnemyId");
                if (!enemies.TryGetValue(enemyId, out var definition))
                {
                    _logger.LogWarning("Skipped unknown enemy definition {EnemyId} in active battle while loading save {SaveId}", enemyId, saveId);
                    return;
                }

                battle = new Battle(player, definition.CreateEnemy(r.GetInt("EnemyHealth")), dispatcher);
                battle.Restore(r.GetInt("TurnNumber"), r.GetInt("IsPlayerTurn") == 1,
                    r.GetInt("PlayerDefending") == 1, r.GetInt("EnemyDefending") == 1,
                    playerAttackBonus: r.GetInt("PlayerAttackBonus"),
                    playerDefenseBonus: r.GetInt("PlayerDefenseBonus"));
            }, ("$save", id));
        return battle;
    }

    // ------------------------------------------------------------------ Інше

    public IReadOnlyList<SaveSlotInfo> ListSaves()
    {
        using var connection = _factory.CreateConnection();
        var saves = SqlHelper.Query(connection,
            "SELECT SaveId, Name, UpdatedAt FROM GameSave ORDER BY UpdatedAt DESC",
            r => new SaveSlotInfo(Guid.Parse(r.GetStr("SaveId")), r.GetStr("Name"), SaveMapper.ParseDate(r.GetStr("UpdatedAt"))));
        _logger.LogDebug("Listed {SaveCount} save slots from database", saves.Count);
        return saves;
    }

    /// <summary>Видалення каскадне: разом зі збереженням зникає весь його стан.</summary>
    public void Delete(Guid saveId)
    {
        try
        {
            using var connection = _factory.CreateConnection();
            var deleted = SqlHelper.Execute(connection, null, "DELETE FROM GameSave WHERE SaveId = $id", ("$id", saveId.ToString()));
            if (deleted == 0)
                _logger.LogWarning("Attempted to delete save {SaveId}, but no matching record existed", saveId);
            else
                _logger.LogDebug("Deleted save {SaveId} from database", saveId);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to delete save {SaveId} from database", saveId);
            throw;
        }
    }
}

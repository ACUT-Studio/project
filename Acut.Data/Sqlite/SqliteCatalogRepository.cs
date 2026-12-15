using Acut.Core.Abstractions;
using Acut.Core.Domain.Combat;
using Acut.Core.Domain.Economy;
using Acut.Core.Domain.Items;
using Acut.Core.Domain.Progress;
using Acut.Data.Mapping;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace Acut.Data.Sqlite;

/// <summary>Читання довідкових даних каталогу. Щоразу повертає нові екземпляри.</summary>
public sealed class SqliteCatalogRepository : ICatalogRepository
{
    private readonly SqliteConnectionFactory _factory;
    private readonly ILogger<SqliteCatalogRepository> _logger;

    public SqliteCatalogRepository(SqliteConnectionFactory factory, ILogger<SqliteCatalogRepository>? logger = null)
    {
        _factory = factory ?? throw new ArgumentNullException(nameof(factory));
        _logger = logger ?? NullLogger<SqliteCatalogRepository>.Instance;
    }

    public NewGameEconomy GetNewGameEconomy()
    {
        using var connection = _factory.CreateConnection();
        return SqlHelper.Query(connection, "SELECT * FROM EconomySettings WHERE Id = 1", r =>
            new NewGameEconomy(new ResourceAmounts(r.GetInt("StartingGold"), r.GetInt("StartingWood"), r.GetInt("StartingStone")),
                r.GetNullableInt("StartingBuildingTypeId"))).Single();
    }

    public IReadOnlyList<BuildingType> GetBuildingTypes()
    {
        using var connection = _factory.CreateConnection();
        return SqlHelper.Query(connection, "SELECT * FROM BuildingType ORDER BY BuildingTypeId", CatalogMapper.ReadBuildingType);
    }

    public IReadOnlyList<Item> GetItems()
    {
        using var connection = _factory.CreateConnection();
        return SqlHelper.Query(connection, "SELECT * FROM ItemDefinition ORDER BY ItemId", CatalogMapper.ReadItem);
    }

    public IReadOnlyList<Recipe> GetRecipes()
    {
        var items = GetItems().ToDictionary(i => i.Id);
        using var connection = _factory.CreateConnection();

        var ingredients = new Dictionary<int, Dictionary<Item, int>>();
        SqlHelper.Read(connection, "SELECT RecipeId, ItemId, Quantity FROM RecipeIngredient", r =>
        {
            var recipeId = r.GetInt("RecipeId");
            if (!ingredients.TryGetValue(recipeId, out var map))
                ingredients[recipeId] = map = new Dictionary<Item, int>();
            map[items[r.GetInt("ItemId")]] = r.GetInt("Quantity");
        });

        return SqlHelper.Query(connection, "SELECT RecipeId, Name, ResultItemId FROM Recipe ORDER BY RecipeId", r =>
        {
            var id = r.GetInt("RecipeId");
            var resultItemId = r.GetInt("ResultItemId");
            if (items[resultItemId] is not Potion result)
            {
                _logger.LogError(
                    "Invalid catalog recipe {RecipeId}: result item {ResultItemId} is not a Potion",
                    id, resultItemId);
                throw new InvalidDataException($"Результат рецепта {id} має бути зіллям.");
            }

            return new Recipe(id, r.GetStr("Name"), result,
                ingredients.TryGetValue(id, out var map) ? map : new Dictionary<Item, int>());
        });
    }

    public IReadOnlyList<Skill> GetSkills()
    {
        var buildingTypes = GetBuildingTypes();
        using var connection = _factory.CreateConnection();

        var skills = SqlHelper.Query(connection, "SELECT * FROM Skill ORDER BY SkillId", CatalogMapper.ReadSkill);
        var byId = skills.ToDictionary(s => s.Id);

        SqlHelper.Read(connection, "SELECT SkillId, RequiredSkillId FROM SkillPrerequisite", r =>
            byId[r.GetInt("SkillId")].Prerequisites.Add(byId[r.GetInt("RequiredSkillId")]));

        foreach (var skill in skills)
            skill.UnlocksBuildings = buildingTypes.Where(b => b.RequiredSkillId == skill.Id).ToList();

        return skills;
    }

    public IReadOnlyList<Quest> GetQuests()
    {
        using var connection = _factory.CreateConnection();
        return SqlHelper.Query(connection, "SELECT * FROM QuestDefinition ORDER BY QuestId", CatalogMapper.ReadQuest);
    }

    public IReadOnlyList<Achievement> GetAchievements()
    {
        using var connection = _factory.CreateConnection();
        return SqlHelper.Query(connection, "SELECT * FROM AchievementDefinition ORDER BY AchievementId", CatalogMapper.ReadAchievement);
    }

    public IReadOnlyList<EnemyDefinition> GetEnemies()
    {
        var items = GetItems().ToDictionary(i => i.Id);
        using var connection = _factory.CreateConnection();

        var lootByEnemy = new Dictionary<int, List<LootDrop>>();
        SqlHelper.Read(connection,
            "SELECT EnemyId, ItemId, MinQuantity, MaxQuantity, DropChance FROM EnemyLoot ORDER BY EnemyId, DropChance DESC, ItemId",
            r =>
            {
                var enemyId = r.GetInt("EnemyId");
                var itemId = r.GetInt("ItemId");
                if (!items.TryGetValue(itemId, out var item)) return;
                if (!lootByEnemy.TryGetValue(enemyId, out var list))
                    lootByEnemy[enemyId] = list = new List<LootDrop>();
                list.Add(new LootDrop(item.Clone(), r.GetInt("MinQuantity"), r.GetInt("MaxQuantity"), r.GetInt("DropChance")));
            });

        return SqlHelper.Query(connection, "SELECT * FROM EnemyDefinition ORDER BY Level, EnemyId", r =>
        {
            var enemy = CatalogMapper.ReadEnemy(r);
            return lootByEnemy.TryGetValue(enemy.Id, out var drops)
                ? enemy with { LootTable = drops }
                : enemy;
        });
    }

    public IReadOnlyList<Stock> GetStocks()
    {
        using var connection = _factory.CreateConnection();
        return SqlHelper.Query(connection, "SELECT * FROM Stock ORDER BY StockId", CatalogMapper.ReadStock);
    }
}

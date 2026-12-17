using Acut.Core.Domain.Characters;
using Acut.Core.Domain.Combat;
using Acut.Core.Domain.Items;
using Acut.Core.Services;
using Acut.Tests.Data;
using Xunit;

namespace Acut.Tests.Core;

public sealed class AlchemyAndLootTests
{
    [Fact]
    public void Shop_SellsOnlySmallHealPotionAndEquipment()
    {
        using var db = new TestDatabase();
        var shop = new Shop(db.Catalog);

        var potions = shop.Assortment.OfType<Potion>().ToList();
        var onlyPotion = Assert.Single(potions);
        Assert.Equal("Мале зілля лікування", onlyPotion.Name);
        Assert.Equal(50, onlyPotion.Price);
        Assert.DoesNotContain(shop.Assortment, i => i is Material);

        var session = GameSession.StartNewGame("Алхімік", null, db.Catalog);
        session.Player.AddGold(1000);
        var fury = db.Catalog.GetItems().Single(i => i.Id == 8);
        Assert.False(shop.BuyItem(fury, session.Player));
        Assert.Equal(0, session.Player.Inventory.GetQuantity(fury));
    }

    [Fact]
    public void BuffPotions_WorkAtFullHealthBoostCombatAndPersistInActiveBattle()
    {
        using var db = new TestDatabase();
        var saves = new SaveManager(db.Saves);
        var session = GameSession.StartNewGame("Воїн", null, db.Catalog);
        saves.Register(session);

        var items = db.Catalog.GetItems().ToDictionary(i => i.Id);
        var fury = (Potion)items[8];
        var stoneSkin = (Potion)items[9];
        session.Player.Inventory.AddItem(fury.Clone(), 2);
        session.Player.Inventory.AddItem(stoneSkin.Clone(), 1);

        var boss = db.Catalog.GetEnemies().Single(e => e.Id == 4).CreateEnemy();
        var battle = session.StartBattle(boss);

        // Можна випити баф на повному здоров'ї
        Assert.Equal(session.Player.MaxHealth, session.Player.Health);
        Assert.True(battle.CanExecutePlayerAction(BattleAction.UseItem, fury));

        battle.ExecutePlayerAction(BattleAction.UseItem, fury);
        Assert.Equal(6, battle.PlayerAttackBonus);
        Assert.Equal(1, session.Player.Inventory.GetQuantity(fury));

        // Ворог б'є у відповідь
        battle.ExecuteEnemyAction();

        // Повторний баф атаки в тому ж бою заблокований, але баф захисту доступний
        Assert.False(battle.CanExecutePlayerAction(BattleAction.UseItem, fury));
        Assert.True(battle.CanExecutePlayerAction(BattleAction.UseItem, stoneSkin));

        battle.ExecutePlayerAction(BattleAction.UseItem, stoneSkin);
        Assert.Equal(4, battle.PlayerDefenseBonus);
        battle.ExecuteEnemyAction();

        // Перевіряємо збереження та відновлення активних бафів у БД
        session.Save();
        var loaded = saves.LoadGame(session.SessionId)!;
        Assert.NotNull(loaded.ActiveBattle);
        Assert.Equal(6, loaded.ActiveBattle!.PlayerAttackBonus);
        Assert.Equal(4, loaded.ActiveBattle.PlayerDefenseBonus);

        // Атака враховує бонус +6 (базова 10 + 6 - захист боса 8 = 8 шкоди)
        var bossHpBefore = loaded.ActiveBattle.Enemy.Health;
        var attackResult = loaded.ActiveBattle.ExecutePlayerAction(BattleAction.Attack);
        Assert.Equal(8, attackResult.Damage);
        Assert.Equal(bossHpBefore - 8, loaded.ActiveBattle.Enemy.Health);
    }

    [Fact]
    public void Victory_RollsEnemyLootAndEnablesCraftingAllFiveRecipes()
    {
        using var db = new TestDatabase();
        var session = GameSession.StartNewGame("Мисливець", null, db.Catalog);
        session.Player.AddResources(new(2000, 2000, 2000));
        session.Player.SkillTree.SkillPoints = 5;
        foreach (var skill in session.Player.SkillTree.Skills)
            session.Player.SkillTree.Unlock(skill);
        session.City.BuildBuilding(db.Catalog.GetBuildingTypes().Single(b => b.Id == 5));

        // Перемагаємо Ватажка розбійників (гарантований дроп Вогняного кореня та Лікувальної трави)
        var bossDef = db.Catalog.GetEnemies().Single(e => e.Id == 4);
        var weakBoss = bossDef.CreateEnemy(currentHealth: 1);
        var battle = session.StartBattle(weakBoss);
        battle.ExecutePlayerAction(BattleAction.Attack);
        session.FinishBattle(new Random(42));

        Assert.NotEmpty(session.LastBattleLoot);
        var items = db.Catalog.GetItems().ToDictionary(i => i.Id);
        Assert.True(session.Player.Inventory.GetQuantity(items[14]) >= 2);
        Assert.True(session.Player.Inventory.GetQuantity(items[10]) >= 2);

        // Повертаємося до міста і перевіряємо, що всі 5 рецептів крафтяться з матеріалів
        session.ChangeState(GameState.City);
        session.Player.Inventory.AddItem(items[10].Clone(), 10);
        session.Player.Inventory.AddItem(items[11].Clone(), 10);
        session.Player.Inventory.AddItem(items[12].Clone(), 10);
        session.Player.Inventory.AddItem(items[13].Clone(), 10);
        session.Player.Inventory.AddItem(items[14].Clone(), 10);

        foreach (var recipe in db.Catalog.GetRecipes())
        {
            var crafted = session.City.Craft(recipe);
            Assert.NotNull(crafted);
            Assert.Equal(recipe.Result.Id, crafted!.Id);
        }

        Assert.Equal(5, session.Player.Statistics.PotionsCrafted);
    }

    [Fact]
    public void HighTierEnemiesAndGear_HaveLevelsLootAndStrongerEquipmentInShop()
    {
        using var db = new TestDatabase();
        var enemies = db.Catalog.GetEnemies();
        Assert.Equal(10, enemies.Count);

        var ashLord = enemies.Single(e => e.Name == "Володар попелу");
        Assert.Equal(10, ashLord.Level);
        Assert.Equal(10, ashLord.CreateEnemy().Level);
        Assert.True(ashLord.MaxHealth > enemies.Single(e => e.Id == 4).MaxHealth);
        Assert.All(enemies.Where(e => e.Level >= 6), e => Assert.NotEmpty(e.Drops));

        var shop = new Shop(db.Catalog);
        var weapons = shop.Assortment.OfType<Weapon>().OrderBy(w => w.BonusAttack).ToList();
        var armors = shop.Assortment.OfType<Armor>().OrderBy(a => a.BonusDefense).ToList();
        Assert.Equal(4, weapons.Count);
        Assert.Equal(4, armors.Count);
        Assert.Equal("Міфриловий меч", weapons[2].Name);
        Assert.Equal("Обсидіановий клинок", weapons[3].Name);
        Assert.Equal("Лицарські лати", armors[2].Name);
        Assert.Equal("Обсидіанова броня", armors[3].Name);

        var session = GameSession.StartNewGame("Лицар", null, db.Catalog);
        session.Player.AddGold(10000);
        Assert.True(shop.BuyItem(weapons[3], session.Player));
        Assert.True(shop.BuyItem(armors[3], session.Player));
        Assert.True(session.Player.EquipItem(weapons[3]));
        Assert.True(session.Player.EquipItem(armors[3]));
        Assert.Equal(session.Player.AttackPower + 36, session.Player.TotalAttackPower);
        Assert.Equal(session.Player.Defense + 24, session.Player.TotalDefense);

        // Перевіряємо збереження та відновлення StatPoints і прокачаних статів у БД
        var saves = new SaveManager(db.Saves);
        saves.Register(session);
        session.Player.LevelUp();
        session.Player.LevelUp();
        Assert.True(session.Player.UpgradeAttack());
        session.Save();

        var loaded = saves.LoadGame(session.SessionId)!;
        Assert.Equal(1, loaded.Player.StatPoints);
        Assert.Equal(session.Player.AttackPower, loaded.Player.AttackPower);
        Assert.True(loaded.Player.UpgradeDefense());
        Assert.Equal(0, loaded.Player.StatPoints);
    }

    [Fact]
    public void LootDropAndLootReward_InvalidArguments_ThrowExpectedExceptions()
    {
        var herb = new Material(10, "Трава", "Опис");

        Assert.Throws<ArgumentNullException>(() => new LootDrop(null!, 1, 1, 50));
        Assert.Throws<ArgumentOutOfRangeException>(() => new LootDrop(herb, 0, 2, 50));
        Assert.Throws<ArgumentOutOfRangeException>(() => new LootDrop(herb, 3, 2, 50));
        Assert.Throws<ArgumentOutOfRangeException>(() => new LootDrop(herb, 1, 2, 0));
        Assert.Throws<ArgumentOutOfRangeException>(() => new LootDrop(herb, 1, 2, 101));

        Assert.Throws<ArgumentNullException>(() => new LootReward(null!, 1));
        Assert.Throws<ArgumentOutOfRangeException>(() => new LootReward(herb, 0));
    }
}

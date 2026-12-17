using Acut.Core.Domain.Combat;

namespace Acut.Core.Domain.Characters;

public sealed class Enemy : Character
{
    public Enemy(
        string name, EnemyType type, int maxHealth, int attackPower, int defense,
        int rewardGold, int rewardExperience, IEnemyStrategy strategy, int? health = null, int definitionId = 0,
        IReadOnlyList<LootDrop>? lootTable = null, int level = 1)
        : base(name, maxHealth, health ?? maxHealth, attackPower, defense)
    {
        ArgumentNullException.ThrowIfNull(strategy);
        ArgumentOutOfRangeException.ThrowIfLessThan(level, 1);
        DefinitionId = definitionId;
        Type = type;
        RewardGold = rewardGold;
        RewardExperience = rewardExperience;
        Strategy = strategy;
        LootTable = lootTable ?? [];
        Level = level;
    }

    /// <summary>EnemyId у каталозі EnemyDefinition (потрібен для збереження активного бою).</summary>
    public int DefinitionId { get; }
    public EnemyType Type { get; }
    public int RewardGold { get; }
    public int RewardExperience { get; }
    public IEnemyStrategy Strategy { get; }
    public IReadOnlyList<LootDrop> LootTable { get; }
    public int Level { get; }

    public BattleAction ChooseAction(Battle battle)
    {
        ArgumentNullException.ThrowIfNull(battle);
        return Strategy.ChooseAction(this, battle.Player);
    }
}

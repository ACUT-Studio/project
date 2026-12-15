using Acut.Core.Domain.Items;

namespace Acut.Core.Domain.Combat;

/// <summary>Запис таблиці здобичі ворога з каталогу EnemyLoot.</summary>
public sealed record LootDrop(Item Item, int MinQuantity, int MaxQuantity, int DropChancePercent)
{
    public int RollQuantity(Random random)
    {
        ArgumentNullException.ThrowIfNull(random);
        if (DropChancePercent <= 0 || MaxQuantity <= 0) return 0;
        if (DropChancePercent < 100 && random.Next(100) >= DropChancePercent) return 0;
        var min = Math.Clamp(MinQuantity, 1, MaxQuantity);
        return min == MaxQuantity ? min : random.Next(min, MaxQuantity + 1);
    }
}

/// <summary>Фактично отриманий предмет після перемоги в бою.</summary>
public sealed record LootReward(Item Item, int Quantity);

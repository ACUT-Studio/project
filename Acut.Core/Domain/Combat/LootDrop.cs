using Acut.Core.Domain.Items;

namespace Acut.Core.Domain.Combat;

/// <summary>Запис таблиці здобичі ворога з каталогу EnemyLoot.</summary>
public sealed record LootDrop
{
    public LootDrop(Item item, int minQuantity, int maxQuantity, int dropChancePercent)
    {
        ArgumentNullException.ThrowIfNull(item);
        ArgumentOutOfRangeException.ThrowIfLessThan(minQuantity, 1);
        ArgumentOutOfRangeException.ThrowIfLessThan(maxQuantity, minQuantity);
        if (dropChancePercent is < 1 or > 100)
            throw new ArgumentOutOfRangeException(nameof(dropChancePercent), "Шанс випадіння має бути в межах 1..100.");

        Item = item;
        MinQuantity = minQuantity;
        MaxQuantity = maxQuantity;
        DropChancePercent = dropChancePercent;
    }

    public Item Item { get; }
    public int MinQuantity { get; }
    public int MaxQuantity { get; }
    public int DropChancePercent { get; }

    public int RollQuantity(Random random)
    {
        ArgumentNullException.ThrowIfNull(random);
        if (DropChancePercent < 100 && random.Next(100) >= DropChancePercent) return 0;
        return MinQuantity == MaxQuantity ? MinQuantity : random.Next(MinQuantity, MaxQuantity + 1);
    }
}

/// <summary>Фактично отриманий предмет після перемоги в бою.</summary>
public sealed record LootReward
{
    public LootReward(Item item, int quantity)
    {
        ArgumentNullException.ThrowIfNull(item);
        ArgumentOutOfRangeException.ThrowIfLessThan(quantity, 1);
        Item = item;
        Quantity = quantity;
    }

    public Item Item { get; }
    public int Quantity { get; }
}

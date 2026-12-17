namespace Acut.Core.Domain.Items;

/// <summary>Алхімічний інгредієнт або матеріал для крафту, що випадає з ворогів.</summary>
public sealed class Material : Item
{
    public Material(int id, string name, string description, int price = 0, int level = 1, bool soldInShop = false)
        : base(id, name, description, price, level, soldInShop)
    {
    }

    public override Item Clone() => new Material(Id, Name, Description, Price, Level, SoldInShop);
}

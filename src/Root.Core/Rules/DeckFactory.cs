using Root.Core.Enums;
using Root.Core.Models;

namespace Root.Core.Rules;

/// <summary>Bộ bài rút gọn (50 lá): 12 lá mỗi chất Fox/Rabbit/Mouse + 14 lá Bird, kèm thông tin Craft trang bị.</summary>
public static class DeckFactory
{
    private sealed record CardTemplate(
        string Name,
        ItemType? CraftItem = null,
        int CraftCostCount = 0,
        int CraftPoints = 0);

    private static readonly Dictionary<Suit, CardTemplate[]> Templates = new()
    {
        [Suit.Fox] = new CardTemplate[]
        {
            new("Foxfolk Steel", ItemType.Sword, 2, 2),
            new("Anvil", ItemType.Hammer, 1, 2),
            new("Gently Used Knapsack", ItemType.Bag, 1, 1),
            new("Root Tea", ItemType.Tea, 1, 2),
            new("Protection Racket", ItemType.Coin, 2, 3),
            new("Fox Partisans")
        },
        [Suit.Rabbit] = new CardTemplate[]
        {
            new("Smuggler's Trail", ItemType.Bag, 1, 1),
            new("Root Tea", ItemType.Tea, 1, 2),
            new("A Visit to Friends", ItemType.Boot, 1, 1),
            new("Bake Sale", ItemType.Coin, 2, 3),
            new("Command Warren"),
            new("Rabbit Partisans")
        },
        [Suit.Mouse] = new CardTemplate[]
        {
            new("Mouse-in-a-Sack", ItemType.Bag, 1, 1),
            new("Travel Gear", ItemType.Boot, 1, 1),
            new("Investments", ItemType.Coin, 2, 3),
            new("Sword", ItemType.Sword, 2, 2),
            new("Crossbow", ItemType.Crossbow, 1, 1),
            new("Mouse Partisans")
        },
        [Suit.Bird] = new CardTemplate[]
        {
            new("Birdy Bindle", ItemType.Bag, 1, 1),
            new("Woodland Runners", ItemType.Boot, 1, 1),
            new("Arms Trader", ItemType.Sword, 2, 2),
            new("Crossbow", ItemType.Crossbow, 1, 1),
            new("Armorers"),
            new("Brutal Tactics"),
            new("Royal Claim")
        },
    };

    public static List<Card> CreateStandardDeck()
    {
        var deck = new List<Card>();
        int id = 1;
        foreach (var (suit, count) in new[] { (Suit.Fox, 12), (Suit.Rabbit, 12), (Suit.Mouse, 12), (Suit.Bird, 14) })
        {
            var list = Templates[suit];
            for (int i = 0; i < count; i++)
            {
                var t = list[i % list.Length];
                deck.Add(new Card(
                    id++,
                    suit,
                    t.Name,
                    t.CraftItem,
                    t.CraftItem.HasValue ? suit : null,
                    t.CraftCostCount,
                    t.CraftPoints));
            }
        }
        return deck;
    }

    public static void Shuffle(List<Card> cards, Random rng)
    {
        for (int i = cards.Count - 1; i > 0; i--)
        {
            int j = rng.Next(i + 1);
            (cards[i], cards[j]) = (cards[j], cards[i]);
        }
    }
}

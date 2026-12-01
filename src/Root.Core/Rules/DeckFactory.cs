using Root.Core.Enums;
using Root.Core.Models;

namespace Root.Core.Rules;

/// <summary>Bộ bài rút gọn (50 lá): 12 lá mỗi chất Fox/Rabbit/Mouse + 14 lá Bird.</summary>
public static class DeckFactory
{
    private static readonly Dictionary<Suit, string[]> Names = new()
    {
        [Suit.Fox] = new[] { "Foxfolk Steel", "Anvil", "Protection Racket", "Stand and Deliver!", "Tax Collector", "Fox Partisans" },
        [Suit.Rabbit] = new[] { "Smuggler's Trail", "Root Tea", "Better Burrow Bank", "Cobbler", "Command Warren", "Rabbit Partisans" },
        [Suit.Mouse] = new[] { "Mouse-in-a-Sack", "Sappers", "Investments", "Travel Gear", "Scouting Party", "Mouse Partisans" },
        [Suit.Bird] = new[] { "Armorers", "Woodland Runners", "Arms Trader", "Crossbow", "Brutal Tactics", "Royal Claim", "Sappers" },
    };

    public static List<Card> CreateStandardDeck()
    {
        var deck = new List<Card>();
        int id = 1;
        foreach (var (suit, count) in new[] { (Suit.Fox, 12), (Suit.Rabbit, 12), (Suit.Mouse, 12), (Suit.Bird, 14) })
            for (int i = 0; i < count; i++)
                deck.Add(new Card(id++, suit, Names[suit][i % Names[suit].Length]));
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

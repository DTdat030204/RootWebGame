using Root.Core.Enums;
using Root.Core.Models;

namespace Root.Core.Rules;

/// <summary>
/// Bộ bài chuẩn 50 lá (Base Deck 1..50, khớp 1-1 với tài nguyên <c>ui/cards/1.png</c> .. <c>ui/cards/50.png</c>
/// và <c>Base Cards-1.pdf</c> .. <c>Base Cards-50.pdf</c>):
/// - Lá 1..13: Chất Bird (13 lá)
/// - Lá 14..26: Chất Fox (13 lá)
/// - Lá 27..38: Chất Rabbit (12 lá)
/// - Lá 39..50: Chất Mouse (12 lá)
/// </summary>
public static class DeckFactory
{
    public const int StandardDeckSize = 50;

    private static Card ItemCard(
        int id,
        Suit cardSuit,
        string name,
        ItemType item,
        Suit costSuit,
        int costCount,
        int vp) =>
        new(
            Id: id,
            Suit: cardSuit,
            Name: name,
            CraftItem: item,
            CraftCostSuit: costSuit,
            CraftCostCount: costCount,
            CraftPoints: vp,
            Effect: CardEffectType.None,
            CraftCostSuits: Enumerable.Repeat(costSuit, costCount).ToArray(),
            Description: $"Craft {item} (+{vp} VP), then discard.");

    private static Card AmbushCard(int id, Suit cardSuit) =>
        new(
            Id: id,
            Suit: cardSuit,
            Name: "Ambush!",
            Effect: CardEffectType.Ambush,
            Description: cardSuit == Suit.Bird
                ? "At start of battle in any clearing, defender may play to deal 2 immediate hits (attacker may cancel with matching Ambush)."
                : $"At start of battle in a {cardSuit} clearing, defender may play to deal 2 immediate hits (attacker may cancel with matching Ambush).");

    private static Card EffectCard(
        int id,
        Suit cardSuit,
        string name,
        CardEffectType effect,
        Suit[] costSuits,
        string description) =>
        new(
            Id: id,
            Suit: cardSuit,
            Name: name,
            CraftItem: null,
            CraftCostSuit: costSuits.Length > 0 ? costSuits[0] : null,
            CraftCostCount: costSuits.Length,
            CraftPoints: 0,
            Effect: effect,
            CraftCostSuits: costSuits,
            Description: description);

    /// <summary>Khởi tạo đúng 50 lá bài gốc theo thứ tự ID 1..50.</summary>
    public static List<Card> CreateStandardDeck() => new(StandardDeckSize)
    {
        // ==================== 1..13: BIRD (13 lá) ====================
        AmbushCard(1, Suit.Bird),
        AmbushCard(2, Suit.Bird),
        ItemCard(3, Suit.Bird, "Birdy Bindle", ItemType.Bag, Suit.Mouse, 1, 1),
        EffectCard(4, Suit.Bird, "Armorers", CardEffectType.Armorers,
            new[] { Suit.Fox }, "In battle, may discard this to ignore all rolled hits taken."),
        EffectCard(5, Suit.Bird, "Armorers", CardEffectType.Armorers,
            new[] { Suit.Fox }, "In battle, may discard this to ignore all rolled hits taken."),
        ItemCard(6, Suit.Bird, "Woodland Runners", ItemType.Boot, Suit.Rabbit, 1, 1),
        ItemCard(7, Suit.Bird, "Arms Trader", ItemType.Sword, Suit.Fox, 2, 2),
        ItemCard(8, Suit.Bird, "Crossbow", ItemType.Crossbow, Suit.Fox, 1, 1),
        EffectCard(9, Suit.Bird, "Sappers", CardEffectType.Sappers,
            new[] { Suit.Mouse }, "In battle as defender, may discard this to deal an extra hit."),
        EffectCard(10, Suit.Bird, "Sappers", CardEffectType.Sappers,
            new[] { Suit.Mouse }, "In battle as defender, may discard this to deal an extra hit."),
        EffectCard(11, Suit.Bird, "Brutal Tactics", CardEffectType.BrutalTactics,
            new[] { Suit.Fox, Suit.Fox }, "In battle as attacker, may deal an extra hit, but defender scores one point."),
        EffectCard(12, Suit.Bird, "Brutal Tactics", CardEffectType.BrutalTactics,
            new[] { Suit.Fox, Suit.Fox }, "In battle as attacker, may deal an extra hit, but defender scores one point."),
        EffectCard(13, Suit.Bird, "Royal Claim", CardEffectType.RoyalClaim,
            new[] { Suit.Bird, Suit.Bird, Suit.Bird, Suit.Bird }, "In Birdsong, may discard this to score one point per clearing you rule."),

        // ==================== 14..26: FOX (13 lá) ====================
        AmbushCard(14, Suit.Fox),
        ItemCard(15, Suit.Fox, "Gently Used Knapsack", ItemType.Bag, Suit.Mouse, 1, 1),
        ItemCard(16, Suit.Fox, "Root Tea", ItemType.Tea, Suit.Mouse, 1, 2),
        ItemCard(17, Suit.Fox, "Travel Gear", ItemType.Boot, Suit.Rabbit, 1, 1),
        ItemCard(18, Suit.Fox, "Protection Racket", ItemType.Coin, Suit.Rabbit, 2, 3),
        ItemCard(19, Suit.Fox, "Foxfolk Steel", ItemType.Sword, Suit.Fox, 2, 2),
        ItemCard(20, Suit.Fox, "Anvil", ItemType.Hammer, Suit.Fox, 1, 2),
        EffectCard(21, Suit.Fox, "Stand and Deliver!", CardEffectType.StandAndDeliver,
            new[] { Suit.Mouse, Suit.Mouse, Suit.Mouse }, "In Birdsong, may take a random card from another player. That player scores one point."),
        EffectCard(22, Suit.Fox, "Stand and Deliver!", CardEffectType.StandAndDeliver,
            new[] { Suit.Mouse, Suit.Mouse, Suit.Mouse }, "In Birdsong, may take a random card from another player. That player scores one point."),
        EffectCard(23, Suit.Fox, "Tax Collector", CardEffectType.TaxCollector,
            new[] { Suit.Rabbit, Suit.Fox, Suit.Mouse }, "Once in Daylight, may remove one of your warriors to draw a card."),
        EffectCard(24, Suit.Fox, "Tax Collector", CardEffectType.TaxCollector,
            new[] { Suit.Rabbit, Suit.Fox, Suit.Mouse }, "Once in Daylight, may remove one of your warriors to draw a card."),
        EffectCard(25, Suit.Fox, "Tax Collector", CardEffectType.TaxCollector,
            new[] { Suit.Rabbit, Suit.Fox, Suit.Mouse }, "Once in Daylight, may remove one of your warriors to draw a card."),
        EffectCard(26, Suit.Fox, "Favor of the Foxes", CardEffectType.FavorOfTheFoxes,
            new[] { Suit.Fox, Suit.Fox, Suit.Fox }, "Remove all enemy pieces in fox clearings, then discard."),

        // ==================== 27..38: RABBIT (12 lá) ====================
        AmbushCard(27, Suit.Rabbit),
        ItemCard(28, Suit.Rabbit, "Smuggler's Trail", ItemType.Bag, Suit.Mouse, 1, 1),
        ItemCard(29, Suit.Rabbit, "Root Tea", ItemType.Tea, Suit.Mouse, 1, 2),
        ItemCard(30, Suit.Rabbit, "A Visit to Friends", ItemType.Boot, Suit.Rabbit, 1, 1),
        ItemCard(31, Suit.Rabbit, "Bake Sale", ItemType.Coin, Suit.Rabbit, 2, 3),
        EffectCard(32, Suit.Rabbit, "Command Warren", CardEffectType.CommandWarren,
            new[] { Suit.Rabbit, Suit.Rabbit }, "At start of Daylight, may initiate a battle."),
        EffectCard(33, Suit.Rabbit, "Command Warren", CardEffectType.CommandWarren,
            new[] { Suit.Rabbit, Suit.Rabbit }, "At start of Daylight, may initiate a battle."),
        EffectCard(34, Suit.Rabbit, "Better Burrow Bank", CardEffectType.BetterBurrowBank,
            new[] { Suit.Rabbit, Suit.Rabbit }, "At start of Birdsong, you and another player draw a card."),
        EffectCard(35, Suit.Rabbit, "Better Burrow Bank", CardEffectType.BetterBurrowBank,
            new[] { Suit.Rabbit, Suit.Rabbit }, "At start of Birdsong, you and another player draw a card."),
        EffectCard(36, Suit.Rabbit, "Cobbler", CardEffectType.Cobbler,
            new[] { Suit.Rabbit, Suit.Rabbit }, "At start of Evening, may take a move."),
        EffectCard(37, Suit.Rabbit, "Cobbler", CardEffectType.Cobbler,
            new[] { Suit.Rabbit, Suit.Rabbit }, "At start of Evening, may take a move."),
        EffectCard(38, Suit.Rabbit, "Favor of the Rabbits", CardEffectType.FavorOfTheRabbits,
            new[] { Suit.Rabbit, Suit.Rabbit, Suit.Rabbit }, "Remove all enemy pieces in rabbit clearings, then discard."),

        // ==================== 39..50: MOUSE (12 lá) ====================
        AmbushCard(39, Suit.Mouse),
        ItemCard(40, Suit.Mouse, "Mouse-in-a-Sack", ItemType.Bag, Suit.Mouse, 1, 1),
        ItemCard(41, Suit.Mouse, "Root Tea", ItemType.Tea, Suit.Mouse, 1, 2),
        ItemCard(42, Suit.Mouse, "Travel Gear", ItemType.Boot, Suit.Rabbit, 1, 1),
        ItemCard(43, Suit.Mouse, "Investments", ItemType.Coin, Suit.Rabbit, 2, 3),
        ItemCard(44, Suit.Mouse, "Sword", ItemType.Sword, Suit.Fox, 2, 2),
        ItemCard(45, Suit.Mouse, "Crossbow", ItemType.Crossbow, Suit.Fox, 1, 1),
        EffectCard(46, Suit.Mouse, "Scouting Party", CardEffectType.ScoutingParty,
            new[] { Suit.Mouse, Suit.Mouse }, "As attacker in battle, you are not affected by ambush cards."),
        EffectCard(47, Suit.Mouse, "Scouting Party", CardEffectType.ScoutingParty,
            new[] { Suit.Mouse, Suit.Mouse }, "As attacker in battle, you are not affected by ambush cards."),
        EffectCard(48, Suit.Mouse, "Codebreakers", CardEffectType.Codebreakers,
            new[] { Suit.Mouse }, "Once in Daylight, may look at another player's hand."),
        EffectCard(49, Suit.Mouse, "Codebreakers", CardEffectType.Codebreakers,
            new[] { Suit.Mouse }, "Once in Daylight, may look at another player's hand."),
        EffectCard(50, Suit.Mouse, "Favor of the Mice", CardEffectType.FavorOfTheMice,
            new[] { Suit.Mouse, Suit.Mouse, Suit.Mouse }, "Remove all enemy pieces in mouse clearings, then discard.")
    };

    /// <summary>Xáo bài Fisher–Yates tất định theo <paramref name="rng"/> để mọi người chơi trong cùng phòng đồng bộ 100%.</summary>
    public static void Shuffle(List<Card> cards, Random rng)
    {
        for (int i = cards.Count - 1; i > 0; i--)
        {
            int j = rng.Next(i + 1);
            (cards[i], cards[j]) = (cards[j], cards[i]);
        }
    }

    /// <summary>
    /// Chia bài khởi đầu theo vòng tròn (Round-Robin: mỗi vòng phát 1 lá từ đỉnh chồng bài cho từng phe theo thứ tự đi lượt),
    /// đảm bảo không trùng bài giữa các người chơi và chồng bài rút chung còn lại khớp tuyệt đối ở mọi máy.
    /// </summary>
    public static Dictionary<FactionId, List<int>> DealRoundRobin(
        List<Card> deck,
        IReadOnlyList<FactionId> turnOrder,
        IReadOnlyDictionary<FactionId, FactionState> factions,
        int targetHandSize = 3)
    {
        var dealtIds = turnOrder.Distinct().ToDictionary(f => f, _ => new List<int>());
        for (int round = 0; round < targetHandSize; round++)
        {
            foreach (var factionId in turnOrder)
            {
                if (!factions.TryGetValue(factionId, out var fs)) continue;
                if (fs.Hand.Count >= targetHandSize || deck.Count == 0) continue;

                var card = deck[^1];
                deck.RemoveAt(deck.Count - 1);
                fs.Hand.Add(card);
                dealtIds[factionId].Add(card.Id);
            }
        }
        return dealtIds;
    }
}

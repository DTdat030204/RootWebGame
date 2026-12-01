using Root.Core.Enums;
using Root.Core.Map;
using Root.Core.Models;
using Root.Core.Rules;

namespace Root.Core;

/// <summary>Bày bàn chuẩn (rút gọn) cho ván Mèo vs Chim.</summary>
public static class GameSetup
{
    public const int StartingHandSize = 3;

    public static GameEngine CreateStandard(MapDefinition map, int? seed = null, IDiceRoller? dice = null)
    {
        var state = new GameState(MapLoader.CreateClearings(map));
        foreach (var f in GameEngine.DefaultFactions()) state.Factions[f.Id] = f.CreateState();

        SetupMarquise(state, map.CatKeepClearing, map.EyrieStartClearing);
        SetupEyrie(state, map.EyrieStartClearing);

        var rng = seed.HasValue ? new Random(seed.Value) : new Random();
        state.Deck.AddRange(DeckFactory.CreateStandardDeck());
        DeckFactory.Shuffle(state.Deck, rng);
        foreach (var fs in state.Factions.Values)
            for (int i = 0; i < StartingHandSize; i++)
            {
                fs.Hand.Add(state.Deck[^1]);
                state.Deck.RemoveAt(state.Deck.Count - 1);
            }

        return new GameEngine(state, FactionId.MarquiseCat, dice, seed);
    }

    private static void SetupMarquise(GameState state, int keepId, int eyrieCornerId)
    {
        var cat = state.Marquise;
        var keep = state.Clearings[keepId];
        keep.Tokens.Add(new Token(FactionId.MarquiseCat, TokenType.Keep));

        // 1 quân ở mọi bãi trống trừ góc xuất phát của Chim.
        foreach (var c in state.Clearings.Values.Where(c => c.Id != eyrieCornerId))
        {
            c.Warriors[FactionId.MarquiseCat]++;
            cat.WarriorSupply--;
        }

        // Sawmill, Workshop, Recruiter đặt ở Keep hoặc bãi kề Keep.
        var candidates = new[] { keep }
            .Concat(keep.ConnectedClearings.Where(id => id != eyrieCornerId).Select(id => state.Clearings[id]))
            .ToList();
        foreach (var type in new[] { BuildingType.Sawmill, BuildingType.Workshop, BuildingType.Recruiter })
        {
            var spot = candidates.FirstOrDefault(c => c.FreeSlots > 0);
            if (spot is null) break;
            spot.Buildings.Add(new Building(FactionId.MarquiseCat, type));
            cat.BuildingsPlaced[type]++;
        }
    }

    private static void SetupEyrie(GameState state, int cornerId)
    {
        var eyrie = state.Eyrie;
        var corner = state.Clearings[cornerId];
        corner.Buildings.Add(new Building(FactionId.EyrieDynasty, BuildingType.Roost));
        eyrie.RoostsPlaced = 1;
        corner.Warriors[FactionId.EyrieDynasty] += 6;
        eyrie.WarriorSupply -= 6;
    }
}

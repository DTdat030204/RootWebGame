using Root.Core.Enums;
using Root.Core.Map;
using Root.Core.Models;
using Root.Core.Rules;
using Root.Core.Setup;

namespace Root.Core;

/// <summary>
/// Khởi tạo trận đấu:
/// - <see cref="CreateLobby(MapDefinition,int,int,int?,IDiceRoller?)"/>: Tạo ván ở trạng thái chờ chọn phe trước trận (<see cref="MatchPhase.Lobby"/>).
/// - <see cref="CreateStandard"/> &amp; <see cref="CreateFourFaction"/>: Lối tắt bày bàn sẵn để chạy test nhanh.
/// </summary>
public static class GameSetup
{
    public const int StartingHandSize = 3;

    public static readonly FactionId[] FourMilitantFactions =
    {
        FactionId.MarquiseCat,
        FactionId.EyrieDynasty,
        FactionId.UndergroundDuchy,
        FactionId.LordOfTheHundreds
    };

    /// <summary>
    /// Tạo ván mới ở trạng thái <see cref="MatchPhase.Lobby"/> trên bản đồ <paramref name="map"/>,
    /// chưa vào Birdsong cho tới khi người chơi chọn phe và hoàn tất bước bày bàn theo thứ tự luật.
    /// </summary>
    public static GameEngine CreateLobby(
        MapDefinition map,
        int playerCount = 2,
        int factionsPerPlayer = 2,
        int? seed = null,
        IDiceRoller? dice = null,
        bool manualPhaseFlow = false)
    {
        var clearings = MapLoader.CreateClearings(map);
        var corners = new[]
        {
            map.CatKeepClearing,
            map.EyrieStartClearing,
            map.DuchyStartClearing,
            map.HundredsStartClearing
        }.Distinct().ToList();

        return CreateLobby(clearings, playerCount, factionsPerPlayer, corners, seed, dice, manualPhaseFlow);
    }

    public static GameEngine CreateLobby(
        IEnumerable<Clearing> clearings,
        int playerCount = 2,
        int factionsPerPlayer = 1,
        IEnumerable<int>? mapCorners = null,
        int? seed = null,
        IDiceRoller? dice = null,
        bool manualPhaseFlow = false)
    {
        var state = new GameState(clearings)
        {
            MatchPhase = MatchPhase.Lobby,
            RoundNumber = 0,
            ManualPhaseFlow = manualPhaseFlow
        };
        if (mapCorners is not null)
            state.Setup.MapCornerClearings.AddRange(mapCorners);

        FactionSetupRules.ConfigureSlots(state.Setup, playerCount, factionsPerPlayer);
        return new GameEngine(state, FactionId.MarquiseCat, dice, seed);
    }

    /// <summary>Chế độ 2 phe cơ bản vào trận ngay (giữ tương thích ngược cho ván Mèo vs Chim).</summary>
    public static GameEngine CreateStandard(MapDefinition map, int? seed = null, IDiceRoller? dice = null)
    {
        var state = new GameState(MapLoader.CreateClearings(map));
        foreach (var f in GameEngine.DefaultFactions()) state.Factions[f.Id] = f.CreateState();

        state.FactionControllers[FactionId.MarquiseCat] = 1;
        state.FactionControllers[FactionId.EyrieDynasty] = 2;

        SetupMarquise(state, map.CatKeepClearing, new[] { map.EyrieStartClearing });
        SetupEyrie(state, map.EyrieStartClearing);
        SeedRuinItems(state);

        DealStartingDeckAndHands(state, new[] { FactionId.MarquiseCat, FactionId.EyrieDynasty }, seed);
        return new GameEngine(state, FactionId.MarquiseCat, dice, seed,
            activeFactions: new[] { FactionId.MarquiseCat, FactionId.EyrieDynasty });
    }

    /// <summary>
    /// Chế độ 2 người chơi (mỗi người điều khiển 2 phe — tổng 4 phe quân sự trên bản đồ Autumn) vào trận ngay.
    /// </summary>
    public static GameEngine CreateFourFaction(MapDefinition map, int? seed = null, IDiceRoller? dice = null)
    {
        var state = new GameState(MapLoader.CreateClearings(map));
        foreach (var f in GameEngine.AllFactionLogics()) state.Factions[f.Id] = f.CreateState();

        state.FactionControllers[FactionId.MarquiseCat] = 1;
        state.FactionControllers[FactionId.EyrieDynasty] = 2;
        state.FactionControllers[FactionId.UndergroundDuchy] = 1;
        state.FactionControllers[FactionId.LordOfTheHundreds] = 2;

        int duchyCorner = state.Clearings.ContainsKey(map.DuchyStartClearing)
            ? map.DuchyStartClearing
            : state.Clearings.Keys.First(id => id != map.CatKeepClearing && id != map.EyrieStartClearing);

        int hundredsCorner = state.Clearings.ContainsKey(map.HundredsStartClearing)
            ? map.HundredsStartClearing
            : state.Clearings.Keys.Last(id => id != map.CatKeepClearing && id != map.EyrieStartClearing && id != duchyCorner);

        SetupMarquise(state, map.CatKeepClearing, new[] { map.EyrieStartClearing, duchyCorner, hundredsCorner });
        SetupEyrie(state, map.EyrieStartClearing);
        SetupDuchy(state, duchyCorner, new[] { map.CatKeepClearing, map.EyrieStartClearing, hundredsCorner });
        SetupHundreds(state, hundredsCorner);
        SeedRuinItems(state);

        DealStartingDeckAndHands(state, FourMilitantFactions, seed);
        return new GameEngine(state, FactionId.MarquiseCat, dice, seed, activeFactions: FourMilitantFactions);
    }

    private static void DealStartingDeckAndHands(GameState state, IEnumerable<FactionId> activeFactions, int? seed)
    {
        int effectiveSeed = seed ?? Random.Shared.Next(1, int.MaxValue);
        state.DeckSeed = effectiveSeed;
        var rng = new Random(effectiveSeed);
        state.Deck.AddRange(DeckFactory.CreateStandardDeck());
        DeckFactory.Shuffle(state.Deck, rng);

        var order = activeFactions.ToList();
        DeckFactory.DealRoundRobin(state.Deck, order, state.Factions, StartingHandSize);
    }

    private static void SetupMarquise(GameState state, int keepId, IReadOnlyCollection<int> excludedCorners)
    {
        var cat = state.Marquise;
        var keep = state.Clearings[keepId];
        keep.Tokens.Add(new Token(FactionId.MarquiseCat, TokenType.Keep));

        foreach (var c in state.Clearings.Values.Where(c => !excludedCorners.Contains(c.Id)))
        {
            c.Warriors[FactionId.MarquiseCat]++;
            cat.WarriorSupply--;
        }

        var candidates = new[] { keep }
            .Concat(keep.ConnectedClearings.Where(id => !excludedCorners.Contains(id)).Select(id => state.Clearings[id]))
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

    private static void SetupDuchy(GameState state, int cornerId, IReadOnlyCollection<int> otherCorners)
    {
        var duchy = state.Duchy;
        var corner = state.Clearings[cornerId];

        corner.Tokens.Add(new Token(FactionId.UndergroundDuchy, TokenType.Tunnel));
        duchy.TunnelSupply--;

        corner.Warriors[FactionId.UndergroundDuchy] += 2;
        duchy.WarriorSupply -= 2;

        foreach (int adjId in corner.ConnectedClearings.Where(id => !otherCorners.Contains(id)).Take(2))
        {
            state.Clearings[adjId].Warriors[FactionId.UndergroundDuchy] += 2;
            duchy.WarriorSupply -= 2;
        }

        state.Burrow.Warriors[FactionId.UndergroundDuchy] += 2;
        duchy.WarriorSupply -= 2;
    }

    private static void SetupHundreds(GameState state, int cornerId)
    {
        var hundreds = state.Hundreds;
        var corner = state.Clearings[cornerId];

        corner.Buildings.Add(new Building(FactionId.LordOfTheHundreds, BuildingType.Stronghold));
        hundreds.StrongholdsPlaced = 1;

        corner.HasWarlord = true;
        hundreds.WarlordClearingId = cornerId;

        corner.Warriors[FactionId.LordOfTheHundreds] += 4;
        hundreds.WarriorSupply -= 4;
    }

    private static void SeedRuinItems(GameState state)
    {
        var ruinItems = new[] { ItemType.Bag, ItemType.Boot, ItemType.Hammer, ItemType.Sword };
        var ruinTargets = state.Clearings.Values
            .OrderByDescending(c => c.HasRuinSlot)
            .ThenByDescending(c => c.BuildingSlots)
            .ThenBy(c => c.Id)
            .Take(ruinItems.Length)
            .ToList();

        for (int i = 0; i < ruinTargets.Count; i++)
            ruinTargets[i].Items.Add(ruinItems[i]);
    }
}

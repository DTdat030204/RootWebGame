using Root.Core.Enums;
using Root.Core.Map;
using Root.Core.Models;

namespace Root.Core.Tests;

/// <summary>Kiểm tra file bản đồ thật (wwwroot/data/autumn_map.json) và bày bàn chuẩn.</summary>
public class GameSetupTests
{
    private static MapDefinition LoadAutumn() =>
        MapLoader.Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Data", "autumn_map.json")));

    [Fact]
    public void AutumnMap_IsConnected_AndHasFourClearingsPerSuit()
    {
        var map = LoadAutumn();
        var clearings = MapLoader.CreateClearings(map);
        var board = new BoardMap(clearings.ToDictionary(c => c.Id));

        Assert.Equal(12, clearings.Count);
        Assert.All(new[] { Suit.Fox, Suit.Rabbit, Suit.Mouse }, s => Assert.Equal(4, clearings.Count(c => c.Suit == s)));
        Assert.All(clearings, c => Assert.NotNull(board.ShortestPath(map.CatKeepClearing, c.Id)));
    }

    [Fact]
    public void StandardSetup_PlacesStartingPieces_AndCatStartsInDaylight()
    {
        var map = LoadAutumn();
        var engine = GameSetup.CreateStandard(map, seed: 1);
        var s = engine.State;

        Assert.Equal(FactionId.MarquiseCat, engine.CurrentTurn);
        Assert.Equal(TurnPhase.Daylight, engine.CurrentPhase);

        var keep = s.Clearings[map.CatKeepClearing];
        Assert.Contains(keep.Tokens, t => t.Type == TokenType.Keep);
        Assert.Equal(1, keep.CountTokens(FactionId.MarquiseCat, TokenType.Wood)); // Sawmill đã sinh gỗ ở Birdsong đầu

        var corner = s.Clearings[map.EyrieStartClearing];
        Assert.Equal(6, corner.Warriors[FactionId.EyrieDynasty]);
        Assert.Contains(new Building(FactionId.EyrieDynasty, BuildingType.Roost), corner.Buildings);
        Assert.Equal(0, corner.Warriors[FactionId.MarquiseCat]);

        Assert.All(s.Marquise.BuildingsPlaced.Values, v => Assert.Equal(1, v));
        Assert.Equal(25 - 11, s.Marquise.WarriorSupply);
        Assert.Equal(3, s.Marquise.Hand.Count);
        Assert.Equal(3, s.Eyrie.Hand.Count);
    }

    [Fact]
    public void FullRound_CanBePlayed_WithoutErrors()
    {
        var engine = GameSetup.CreateStandard(LoadAutumn(), seed: 7);

        Assert.True(engine.TryApply(new EndPhaseAction(FactionId.MarquiseCat)));
        Assert.Equal(FactionId.EyrieDynasty, engine.CurrentTurn);

        var card = engine.State.Eyrie.Hand[0];
        Assert.True(engine.TryApply(new AddToDecreeAction(FactionId.EyrieDynasty, card.Id, DecreeColumn.Battle)));
        Assert.True(engine.TryApply(new EndPhaseAction(FactionId.EyrieDynasty)));  // → Daylight
        Assert.True(engine.TryApply(new EndPhaseAction(FactionId.EyrieDynasty)));  // Turmoil → Evening → Mèo

        Assert.Equal(FactionId.MarquiseCat, engine.CurrentTurn);
        Assert.Equal(2, engine.State.RoundNumber);
    }
}

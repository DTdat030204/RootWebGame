using Root.Core.Enums;
using Root.Core.Map;
using Root.Core.Models;
using Root.Core.Tests.Fixtures;

namespace Root.Core.Tests.Map;

public class BoardRuleTests
{
    [Fact]
    public void Eyrie_ShouldRuleClearing_WhenTiedWithMarquise()
    {
        var clearing = new Clearing { Id = 1, Suit = Suit.Fox, BuildingSlots = 2 };
        clearing.Warriors[FactionId.MarquiseCat] = 2;
        clearing.Warriors[FactionId.EyrieDynasty] = 2;

        // Chim bằng điểm Mèo -> Chim thắng quyền kiểm soát (Lords of the Forest)
        Assert.Equal(FactionId.EyrieDynasty, clearing.GetRuler());
    }

    [Fact]
    public void EmptyClearing_HasNoRuler()
    {
        Assert.Null(new Clearing { Id = 1 }.GetRuler());
    }

    [Fact]
    public void Buildings_CountTowardRule_ButTokensDoNot()
    {
        var c = new Clearing { Id = 1, BuildingSlots = 2 }
            .With(FactionId.MarquiseCat, 1, BuildingType.Sawmill)   // 2 hiện diện
            .With(FactionId.EyrieDynasty, 1)                         // 1 hiện diện
            .WithWood(5);                                            // token không tính

        Assert.Equal(FactionId.MarquiseCat, c.GetRuler());

        var tokensOnly = new Clearing { Id = 2 }.WithWood(3);
        Assert.Null(tokensOnly.GetRuler());
    }

    [Fact]
    public void Move_ShouldFail_WhenFactionRulesNeitherOriginNorDestination()
    {
        var c1 = new Clearing { Id = 1, Suit = Suit.Fox, ConnectedClearings = new() { 2 } };
        var c2 = new Clearing { Id = 2, Suit = Suit.Rabbit, ConnectedClearings = new() { 1 } };
        c1.Warriors[FactionId.MarquiseCat] = 1;
        c1.Warriors[FactionId.EyrieDynasty] = 3;
        c2.Warriors[FactionId.EyrieDynasty] = 2;

        var engine = new GameEngine(new[] { c1, c2 });

        bool moved = engine.TryMove(FactionId.MarquiseCat, 1, 2, 1);

        Assert.False(moved);
        Assert.Equal(1, c1.Warriors[FactionId.MarquiseCat]);
    }

    [Fact]
    public void Move_ShouldFail_WhenClearingsNotConnected()
    {
        var map = TestMapFactory.Line();
        map.Get(1).With(FactionId.MarquiseCat, 3);
        var engine = TestMapFactory.CatEngine(map);

        var result = engine.TryApply(new MoveAction(FactionId.MarquiseCat, 1, 3, 1));

        Assert.False(result.Success);
        Assert.Contains("nối", result.Error);
    }

    [Fact]
    public void Move_Succeeds_WhenRulingOnlyTheDestination()
    {
        var map = TestMapFactory.Line();
        map.Get(1).With(FactionId.MarquiseCat, 1).With(FactionId.EyrieDynasty, 2); // Chim kiểm soát 1
        map.Get(2).With(FactionId.MarquiseCat, 1);                                  // Mèo kiểm soát 2
        var engine = TestMapFactory.CatEngine(map);

        Assert.True(engine.TryMove(FactionId.MarquiseCat, 1, 2, 1));
        Assert.Equal(2, map.Get(2).Warriors[FactionId.MarquiseCat]);
    }

    [Fact]
    public void ShortestPath_FindsRouteAlongGraph()
    {
        var map = TestMapFactory.Line(5);
        var board = new BoardMap(map.ToDictionary(c => c.Id));

        Assert.Equal(new[] { 1, 2, 3, 4, 5 }, board.ShortestPath(1, 5));
        Assert.Null(board.ShortestPath(1, 99));
    }

    [Fact]
    public void RuledComponent_StopsAtClearingsRuledByOthers()
    {
        var map = TestMapFactory.Line(4);
        map.Get(1).With(FactionId.MarquiseCat, 1);
        map.Get(2).With(FactionId.MarquiseCat, 1);
        map.Get(3).With(FactionId.EyrieDynasty, 1); // chặn đường
        map.Get(4).With(FactionId.MarquiseCat, 1);
        var board = new BoardMap(map.ToDictionary(c => c.Id));

        var ids = board.RuledComponent(FactionId.MarquiseCat, 1).Select(c => c.Id);

        Assert.Equal(new[] { 1, 2 }, ids);
    }

    [Fact]
    public void MapLoader_SymmetrizesConnections()
    {
        const string json = """
        { "name": "t", "catKeepClearing": 1, "eyrieStartClearing": 2,
          "clearings": [
            { "id": 1, "suit": "Fox", "slots": 1, "x": 0, "y": 0, "connections": [2] },
            { "id": 2, "suit": "Mouse", "slots": 2, "x": 1, "y": 1, "connections": [] } ] }
        """;

        var clearings = MapLoader.CreateClearings(MapLoader.Parse(json));

        Assert.Contains(1, clearings.Get(2).ConnectedClearings);
        Assert.Equal(Suit.Mouse, clearings.Get(2).Suit);
    }
}

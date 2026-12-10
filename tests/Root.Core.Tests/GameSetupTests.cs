using Root.Core.Enums;
using Root.Core.Map;
using Root.Core.Models;

namespace Root.Core.Tests;

/// <summary>Kiểm tra file bản đồ thật (wwwroot/data/autumn_map.json) cho cả chế độ 2 phe và 4 phe (2 người chơi).</summary>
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

        // Kiểm tra 4 ô Tàn tích (Ruin) đúng với bản đồ Mùa Thu chuẩn & chừa đúng số ô trống xây dựng
        var ruinIds = clearings.Where(c => c.HasRuinSlot).Select(c => c.Id).OrderBy(x => x).ToArray();
        Assert.Equal(new[] { 6, 9, 11, 12 }, ruinIds);

        var engine = GameSetup.CreateStandard(map, seed: 1);
        Assert.All(ruinIds, id =>
        {
            var c = engine.Map[id];
            int expectedSlots = id == 12 ? 3 : 2;
            Assert.Single(c.Items);
            Assert.Equal(expectedSlots, c.BuildingSlots);
            Assert.Equal(expectedSlots - 1, c.FreeSlots);
        });

        // Kiểm tra lại đồ thị đường nối & số ô trống theo đúng bản đồ mới
        Assert.Equal(new[] { 5, 10, 11 }, engine.Map[1].ConnectedClearings);
        Assert.Equal(new[] { 6, 8, 12 }, engine.Map[2].ConnectedClearings);
        Assert.Equal(new[] { 7, 9, 10 }, engine.Map[3].ConnectedClearings);
        Assert.Equal(new[] { 5, 6, 11 }, engine.Map[4].ConnectedClearings);
        Assert.Equal(new[] { 1, 4 }, engine.Map[5].ConnectedClearings);
        Assert.Equal(new[] { 2, 4, 12 }, engine.Map[6].ConnectedClearings);
        Assert.Equal(new[] { 3, 8 }, engine.Map[7].ConnectedClearings);
        Assert.Equal(new[] { 2, 7, 9 }, engine.Map[8].ConnectedClearings);
        Assert.Equal(new[] { 3, 8, 10, 11, 12 }, engine.Map[9].ConnectedClearings);
        Assert.Equal(new[] { 1, 3, 9 }, engine.Map[10].ConnectedClearings);
        Assert.Equal(new[] { 1, 4, 9 }, engine.Map[11].ConnectedClearings);
        Assert.Equal(new[] { 2, 6, 9 }, engine.Map[12].ConnectedClearings);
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

    [Fact]
    public void FourFactionSetup_AssignsTwoFactionsPerPlayer_AndPlaysFullFourFactionRound()
    {
        var map = LoadAutumn();
        var engine = GameSetup.CreateFourFaction(map, seed: 11);
        var s = engine.State;

        // Phân chia 2 người chơi điều khiển 4 phe quân sự
        Assert.Equal(4, s.TurnOrder.Count);
        Assert.Equal(1, s.GetControllingPlayer(FactionId.MarquiseCat));
        Assert.Equal(1, s.GetControllingPlayer(FactionId.UndergroundDuchy));
        Assert.Equal(2, s.GetControllingPlayer(FactionId.EyrieDynasty));
        Assert.Equal(2, s.GetControllingPlayer(FactionId.LordOfTheHundreds));

        // 4 góc xuất phát đều đã có quân cờ đặc trưng
        Assert.True(s.Clearings[map.CatKeepClearing].HasToken(FactionId.MarquiseCat, TokenType.Keep));
        Assert.True(s.Clearings[map.EyrieStartClearing].HasBuilding(FactionId.EyrieDynasty, BuildingType.Roost));
        Assert.True(s.Clearings[map.DuchyStartClearing].HasToken(FactionId.UndergroundDuchy, TokenType.Tunnel));
        Assert.True(s.Burrow.Warriors[FactionId.UndergroundDuchy] >= 2);
        Assert.True(s.Clearings[map.HundredsStartClearing].HasBuilding(FactionId.LordOfTheHundreds, BuildingType.Stronghold));
        Assert.True(s.Clearings[map.HundredsStartClearing].HasWarlord);

        // Chạy trọn 1 vòng 4 phe: Mèo (P1) → Chim (P2) → Chuột Chũi (P1) → Chuột Lửa (P2) → Vòng 2
        Assert.True(engine.TryApply(new EndPhaseAction(FactionId.MarquiseCat)));

        Assert.Equal(FactionId.EyrieDynasty, engine.CurrentTurn);
        var eyrieCard = s.Eyrie.Hand[0];
        Assert.True(engine.TryApply(new AddToDecreeAction(FactionId.EyrieDynasty, eyrieCard.Id, DecreeColumn.Battle)));
        Assert.True(engine.TryApply(new EndPhaseAction(FactionId.EyrieDynasty)));
        Assert.True(engine.TryApply(new EndPhaseAction(FactionId.EyrieDynasty)));

        Assert.Equal(FactionId.UndergroundDuchy, engine.CurrentTurn);
        Assert.Equal(TurnPhase.Daylight, engine.CurrentPhase); // Gather Forces tự động hoàn tất ở Birdsong
        Assert.True(engine.TryApply(new EndPhaseAction(FactionId.UndergroundDuchy)));

        Assert.Equal(FactionId.LordOfTheHundreds, engine.CurrentTurn);
        Assert.Equal(TurnPhase.Birdsong, engine.CurrentPhase);
        Assert.True(engine.TryApply(new SelectMoodAction(FactionId.LordOfTheHundreds, MoodType.Relentless)));
        Assert.True(engine.TryApply(new EndPhaseAction(FactionId.LordOfTheHundreds))); // → Daylight
        Assert.True(engine.TryApply(new EndPhaseAction(FactionId.LordOfTheHundreds))); // → Evening (Oppress) → Vòng 2

        Assert.Equal(FactionId.MarquiseCat, engine.CurrentTurn);
        Assert.Equal(2, s.RoundNumber);
    }
}

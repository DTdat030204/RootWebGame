using Root.Core.Enums;
using Root.Core.Map;
using Root.Core.Models;

namespace Root.Core.Tests;

public class MatchSetupTests
{
    private static MapDefinition LoadAutumn() =>
        MapLoader.Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Data", "autumn_map.json")));

    [Fact]
    public void Lobby_BlocksGameplayActions_AndSupportsOneOrTwoFactionsPerPlayer()
    {
        var engine = GameSetup.CreateLobby(LoadAutumn(), playerCount: 2, factionsPerPlayer: 1, seed: 5);

        Assert.Equal(MatchPhase.Lobby, engine.MatchPhase);
        Assert.Equal(0, engine.State.RoundNumber);
        Assert.Equal(2, engine.State.Setup.Slots.Count);

        // Không được phép thực hiện hành động trong lượt chơi (Move / EndPhase) khi chưa hoàn tất Setup!
        Assert.False(engine.TryMove(FactionId.MarquiseCat, 1, 5, 1));
        Assert.False(engine.TryApply(new EndPhaseAction(FactionId.MarquiseCat)).Success);

        // Chuyển sang chế độ mỗi người điều khiển 2 phe (2 người × 2 phe = 4 slot xen kẽ P1, P2, P1, P2)
        Assert.True(engine.TryApply(new ConfigureLobbyAction(PlayerCount: 2, FactionsPerPlayer: 2)));
        Assert.Equal(4, engine.State.Setup.Slots.Count);
        Assert.Equal(new[] { 1, 2, 1, 2 }, engine.State.Setup.Slots.Select(s => s.PlayerNumber));

        // Hỗ trợ cả chế độ 1 người tự điều khiển 2 phe
        Assert.True(engine.TryApply(new ConfigureLobbyAction(PlayerCount: 1, FactionsPerPlayer: 2)));
        Assert.Equal(2, engine.State.Setup.Slots.Count);
        Assert.All(engine.State.Setup.Slots, s => Assert.Equal(1, s.PlayerNumber));

        // Chặn cấu hình vượt quá tổng số phe hoặc dưới 2 phe
        Assert.False(engine.TryApply(new ConfigureLobbyAction(PlayerCount: 1, FactionsPerPlayer: 1)).Success);
        Assert.False(engine.TryApply(new ConfigureLobbyAction(PlayerCount: 4, FactionsPerPlayer: 2)).Success);
        Assert.False(engine.TryApply(new ConfigureLobbyAction(PlayerCount: 2, FactionsPerPlayer: 3)).Success);
    }

    [Fact]
    public void BoardSetup_EnforcesOfficialRootSetupOrder_InteractiveCornerChoices_AndBlocksBirdsongUntilDone()
    {
        var engine = GameSetup.CreateLobby(LoadAutumn(), playerCount: 2, factionsPerPlayer: 2, seed: 12);

        // Cố tình xếp slot theo thứ tự ngược để kiểm chứng SetupQueue vẫn phải sắp đúng thứ tự luật Root (A → B → I → J)
        Assert.True(engine.TryApply(new AssignSlotFactionAction(0, FactionId.LordOfTheHundreds))); // P1
        Assert.True(engine.TryApply(new AssignSlotFactionAction(1, FactionId.CorvidConspiracy)));  // P2
        Assert.True(engine.TryApply(new AssignSlotFactionAction(2, FactionId.EyrieDynasty)));      // P1
        Assert.True(engine.TryApply(new AssignSlotFactionAction(3, FactionId.MarquiseCat)));       // P2

        Assert.True(engine.TryApply(new StartMatchSetupAction(AutoPlaceAll: false)));
        Assert.Equal(MatchPhase.BoardSetup, engine.MatchPhase);

        // Thứ tự đặt quân khởi đầu bắt buộc: Mèo (A) → Chim (B) → Quạ (I) → Chuột Lửa (J)
        Assert.Equal(
            new[] { FactionId.MarquiseCat, FactionId.EyrieDynasty, FactionId.CorvidConspiracy, FactionId.LordOfTheHundreds },
            engine.State.Setup.SetupQueue);

        // Vẫn chặn hành động lượt chơi khi đang ở BoardSetup
        Assert.False(engine.TryApply(new EndPhaseAction(FactionId.MarquiseCat)).Success);
        // Chặn phe chưa tới thứ tự đặt quân
        Assert.False(engine.TryApply(new PlaceStartingPiecesAction(FactionId.LordOfTheHundreds, 4)).Success);

        // 1. Mèo chọn đặt Keep ở góc số 3 (thay vì góc 1 mặc định) → góc đối diện chéo trên Autumn là góc số 4!
        Assert.False(engine.TryApply(new PlaceStartingPiecesAction(FactionId.MarquiseCat, 11)).Success); // 11 không phải góc
        Assert.True(engine.TryApply(new PlaceStartingPiecesAction(FactionId.MarquiseCat, 3)));
        Assert.True(engine.Map[3].HasToken(FactionId.MarquiseCat, TokenType.Keep));
        Assert.Equal(0, engine.Map[4].Warriors[FactionId.MarquiseCat]); // Góc đối diện 4 được chừa trống cho Chim

        // 2. Chim bắt buộc phải đặt Roost + 6 quân tại góc đối diện 4
        Assert.Equal(new[] { 4 }, engine.GetValidSetupClearings());
        Assert.False(engine.TryApply(new PlaceStartingPiecesAction(FactionId.EyrieDynasty, 1)).Success);
        Assert.True(engine.TryApply(new PlaceStartingPiecesAction(FactionId.EyrieDynasty, 4)));
        Assert.True(engine.Map[4].HasBuilding(FactionId.EyrieDynasty, BuildingType.Roost));
        Assert.Equal(6, engine.Map[4].Warriors[FactionId.EyrieDynasty]);

        // 3. Quạ đặt 1 quân ở mỗi chất (Fox, Rabbit, Mouse)
        Assert.True(engine.TryApply(new PlaceStartingPiecesAction(FactionId.CorvidConspiracy, 5)));
        Assert.Equal(3, engine.Board.Clearings.Sum(c => c.Warriors[FactionId.CorvidConspiracy]));
        Assert.Equal(MatchPhase.BoardSetup, engine.MatchPhase); // Chưa xong phe cuối nên chưa vào InProgress!

        // 4. Chuột Lửa chọn góc 1 còn trống → hoàn tất Setup, chia bài và chính thức vào lượt đầu tiên (Birdsong của Chuột Lửa)!
        Assert.True(engine.TryApply(new PlaceStartingPiecesAction(FactionId.LordOfTheHundreds, 1)));
        Assert.True(engine.Map[1].HasWarlord);
        Assert.True(engine.Map[1].HasBuilding(FactionId.LordOfTheHundreds, BuildingType.Stronghold));

        Assert.Equal(MatchPhase.InProgress, engine.MatchPhase);
        Assert.Equal(1, engine.State.RoundNumber);
        Assert.Equal(FactionId.LordOfTheHundreds, engine.CurrentTurn); // Đúng slot 0 của TurnOrder
        Assert.Equal(TurnPhase.Birdsong, engine.CurrentPhase);
        Assert.All(engine.State.TurnOrder, f => Assert.Equal(3, engine.State.Factions[f].Hand.Count));
    }

    [Fact]
    public void AutoSetup_WithAllSixFactions_PlacesAllPieces_AndStartsMatchCleanly()
    {
        // 3 người chơi × 2 phe/người = đủ cả 6 phe trên bản đồ Autumn
        var engine = GameSetup.CreateLobby(LoadAutumn(), playerCount: 3, factionsPerPlayer: 2, seed: 99);
        Assert.Equal(6, engine.State.Setup.Slots.Count);

        Assert.True(engine.TryApply(new StartMatchSetupAction(AutoPlaceAll: true)));

        var s = engine.State;
        Assert.Equal(MatchPhase.InProgress, engine.MatchPhase);
        Assert.Equal(1, s.RoundNumber);
        Assert.Equal(6, s.TurnOrder.Count);

        // Kiểm tra quân/công trình/token khởi đầu của cả 6 phe đều đã xuất hiện trên bàn cờ
        Assert.Contains(s.Clearings.Values, c => c.HasToken(FactionId.MarquiseCat, TokenType.Keep));
        Assert.Equal(1, s.Eyrie.RoostsPlaced);
        Assert.Equal(1, s.Lizard.GardensPlaced.Values.Sum());
        Assert.Equal(2, s.Lizard.Acolytes);
        Assert.Equal(1, s.Duchy.TunnelsOnMap);
        Assert.Equal(2, s.Burrow.Warriors[FactionId.UndergroundDuchy]);
        Assert.Equal(3, s.Clearings.Values.Sum(c => c.Warriors[FactionId.CorvidConspiracy]));
        Assert.NotNull(s.Hundreds.WarlordClearingId);
        Assert.Equal(1, s.Hundreds.StrongholdsPlaced);
        Assert.All(s.TurnOrder, f => Assert.Equal(3, s.Factions[f].Hand.Count));
    }
}

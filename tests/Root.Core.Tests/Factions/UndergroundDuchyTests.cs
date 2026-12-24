using Root.Core.Enums;
using Root.Core.Map;
using Root.Core.Models;
using Root.Core.Tests.Fixtures;

namespace Root.Core.Tests.Factions;

public class UndergroundDuchyTests
{
    private const FactionId Duchy = FactionId.UndergroundDuchy;
    private const FactionId Cat = FactionId.MarquiseCat;

    private static readonly Card Fox1 = new(2001, Suit.Fox, "Fox 1");
    private static readonly Card Fox2 = new(2002, Suit.Fox, "Fox 2");
    private static readonly Card Rabbit1 = new(2003, Suit.Rabbit, "Rabbit 1");
    private static readonly Card Mouse1 = new(2004, Suit.Mouse, "Mouse 1");
    private static readonly Card Bird1 = new(2005, Suit.Bird, "Bird 1");
    private static readonly Card CraftTeaFox = new(2006, Suit.Fox, "Root Tea", ItemType.Tea, Suit.Fox, 1, 2);

    [Fact]
    public void Burrow_IsAlwaysRuledByDuchy_AndConnectsTwoWayWithTunnelClearings()
    {
        var map = TestMapFactory.Line(4);
        map.Get(1).WithToken(Duchy, TokenType.Tunnel);
        map.Get(4).WithToken(Duchy, TokenType.Tunnel).With(Cat, 5); // Mèo áp đảo tại bãi 4

        var engine = TestMapFactory.DuchyEngine(map);
        engine.State.Duchy.TunnelSupply = 1;
        engine.Board.Burrow.Warriors[Duchy] = 4;

        Assert.Equal(Duchy, engine.Board.Burrow.GetRuler());
        Assert.True(engine.Board.AreConnected(BoardMap.BurrowId, 1));
        Assert.True(engine.Board.AreConnected(4, BoardMap.BurrowId));
        Assert.False(engine.Board.AreConnected(BoardMap.BurrowId, 2)); // bãi 2 không có Tunnel

        // Trồi từ Burrow lên thẳng bãi 4 dù Mèo đang kiểm soát bãi 4 (vì Chuột Chũi luôn kiểm soát Burrow).
        Assert.True(engine.TryMove(Duchy, BoardMap.BurrowId, 4, 3));
        Assert.Equal(3, map.Get(4).Warriors[Duchy]);

        // Rút ngược từ bãi 4 về Burrow vẫn hợp lệ, và đường đi ngắn nhất 1 → 4 cho Chuột Chũi đi tắt qua Burrow!
        Assert.Equal(new[] { 1, BoardMap.BurrowId, 4 }, engine.Board.ShortestPath(1, 4, Duchy));
        Assert.True(engine.TryMove(Duchy, 4, BoardMap.BurrowId, 2));
        Assert.Equal(3, engine.Board.Burrow.Warriors[Duchy]);
    }

    [Fact]
    public void EnemyFaction_CannotEnterBurrow_EvenThroughTunnel()
    {
        var map = TestMapFactory.Line(2);
        map.Get(1).With(Cat, 3).WithToken(Duchy, TokenType.Tunnel);
        var engine = TestMapFactory.CatEngine(map);

        var res = engine.TryApply(new MoveAction(Cat, 1, BoardMap.BurrowId, 1));

        Assert.False(res.Success);
        Assert.Equal(0, engine.Board.Burrow.Warriors[Cat]);
    }

    [Fact]
    public void Birdsong_GatherForces_RecruitsOnePlusCitadelsIntoBurrow()
    {
        var map = TestMapFactory.Line(3);
        map.Get(1).With(Duchy, 1, BuildingType.Citadel);
        map.Get(2).With(Duchy, 1, BuildingType.Citadel);

        var state = new GameState(map);
        var duchyState = new DuchyState { WarriorSupply = 20 };
        duchyState.BuildingsPlaced[BuildingType.Citadel] = 2;
        state.Factions[Duchy] = duchyState;

        var engine = new GameEngine(state, Duchy, seed: 10, activeFactions: new[] { Duchy, Cat });

        Assert.Equal(TurnPhase.Daylight, engine.CurrentPhase);
        Assert.Equal(3, engine.Board.Burrow.Warriors[Duchy]); // 1 cơ bản + 2 Citadel
        Assert.Equal(17, engine.State.Duchy.WarriorSupply);
    }

    [Fact]
    public void Dig_DiscardsMatchingCard_PlacesTunnel_AndMovesUpToFourWarriorsFromBurrow()
    {
        var map = TestMapFactory.Line(3);
        var engine = TestMapFactory.DuchyEngine(map);
        engine.Board.Burrow.Warriors[Duchy] = 6;
        engine.State.Duchy.WarriorSupply = 14;
        engine.State.Duchy.Hand.Clear();
        engine.State.Duchy.Hand.Add(Rabbit1);

        var res = engine.TryApply(new DigAction(Duchy, ClearingId: 2, CardId: Rabbit1.Id, WarriorsFromBurrow: 4));

        Assert.True(res.Success, res.Error);
        Assert.True(map.Get(2).HasToken(Duchy, TokenType.Tunnel));
        Assert.Equal(2, engine.State.Duchy.TunnelSupply);
        Assert.Equal(4, map.Get(2).Warriors[Duchy]);
        Assert.Equal(2, engine.Board.Burrow.Warriors[Duchy]);
        Assert.Contains(Rabbit1, engine.State.DiscardPile);
        Assert.Contains(engine.LastEvents, e => e is TunnelPlacedEvent { ClearingId: 2, WarriorsMovedFromBurrow: 4 });

        // Không được Dig lần nữa vào bãi đã có Tunnel.
        engine.State.Duchy.Hand.Add(Bird1);
        Assert.False(engine.TryApply(new DigAction(Duchy, 2, Bird1.Id)).Success);
    }

    [Fact]
    public void Build_RevealsCardWithoutDiscarding_AndReturnsAtEvening_WithMarketBonusDraw()
    {
        var map = TestMapFactory.Line(3);
        map.Get(1).With(Duchy, 2); // Bãi 1 (Fox) do Chuột Chũi kiểm soát
        var engine = TestMapFactory.DuchyEngine(map);
        engine.State.Duchy.Hand.Clear();
        engine.State.Duchy.Hand.Add(Fox1);

        Assert.True(engine.TryApply(new BuildAction(Duchy, 1, BuildingType.Market)));
        Assert.Contains(new Building(Duchy, BuildingType.Market), map.Get(1).Buildings);
        Assert.Contains(Fox1, engine.State.Duchy.Hand); // lộ bài chứ không bỏ!

        // Cùng 1 lá Fox1 đã lộ không thể dùng để xây tiếp tòa thứ 2 trong cùng lượt.
        Assert.False(engine.TryApply(new BuildAction(Duchy, 1, BuildingType.Citadel)).Success);

        // Kết thúc lượt: lá Fox1 giữ nguyên + rút thêm 1 cơ bản + 1 từ Market = tổng 3 lá trên tay.
        Assert.True(engine.TryApply(new EndPhaseAction(Duchy)));
        Assert.Equal(3, engine.State.Duchy.Hand.Count);
    }

    [Fact]
    public void SwayMinisters_ChecksClearingSuits_ScoresCrownPoints_AndUnlocksMinisterAbilities()
    {
        var map = TestMapFactory.Line(4);
        map.Get(1).With(Duchy, 2); // Fox
        map.Get(2).With(Duchy, 1); // Rabbit
        var engine = TestMapFactory.DuchyEngine(map);
        engine.State.Duchy.Hand.Clear();
        engine.State.Duchy.Hand.AddRange(new[] { Fox1, Rabbit1, Mouse1, Bird1 });

        // Thất bại khi lộ lá Mouse1 mà Chuột Chũi chưa có quân/công trình ở bãi Mouse (bãi 3).
        var failNoMouse = engine.TryApply(new SwayMinisterAction(
            Duchy, MinisterId.Brigadier, new[] { Fox1.Id, Rabbit1.Id, Mouse1.Id }));
        Assert.False(failNoMouse.Success);

        // Thành công Sway Noble (Brigadier — 3 lá: Fox1, Rabbit1, Bird1 wild) ⇒ +2 VP.
        var okNoble = engine.TryApply(new SwayMinisterAction(
            Duchy, MinisterId.Brigadier, new[] { Fox1.Id, Rabbit1.Id, Bird1.Id }));
        Assert.True(okNoble.Success, okNoble.Error);
        Assert.Equal(2, engine.State.Duchy.VictoryPoints);
        Assert.Contains(MinisterId.Brigadier, engine.State.Duchy.SwayedMinisters);

        // Không được Sway lần thứ 2 trong cùng 1 lượt.
        Assert.False(engine.TryApply(new SwayMinisterAction(
            Duchy, MinisterId.Marshal, new[] { Fox1.Id, Rabbit1.Id })).Success);

        // Kích hoạt Brigadier ngay trong lượt ⇒ +2 hành động (2 + 2 = 4).
        Assert.True(engine.TryApply(new UseMinisterAction(Duchy, MinisterId.Brigadier)));
        Assert.Equal(4, engine.State.Duchy.ActionsRemaining);
        // Không thể dùng lại Brigadier lần 2 trong cùng lượt.
        Assert.False(engine.TryApply(new UseMinisterAction(Duchy, MinisterId.Brigadier)).Success);
    }

    [Fact]
    public void PriceOfFailure_DismissesHighestRankMinister_AndDeductsCrownPoints_WhenBuildingDestroyed()
    {
        var map = TestMapFactory.Line(3);
        map.Get(1)
            .With(Cat, 3)
            .With(Duchy, 0, BuildingType.Citadel)
            .WithToken(Duchy, TokenType.Tunnel);

        // Mèo đi trước với xúc xắc cố định (2, 0) → 2 hit + 1 Defenseless = 3 hit, phá cả Citadel lẫn Tunnel.
        var engine = TestMapFactory.CatEngine(map, (2, 0));
        var duchy = engine.State.Duchy;
        duchy.BuildingsPlaced[BuildingType.Citadel] = 1;
        duchy.TunnelSupply = 2;
        duchy.VictoryPoints = 5;
        duchy.SwayedMinisters.AddRange(new[] { MinisterId.Marshal, MinisterId.Brigadier, MinisterId.EarlOfStone });

        Assert.True(engine.TryApply(new BattleAction(Cat, 1, Duchy)));

        // Citadel bị phá → Price of Failure phải loại bậc cao nhất là EarlOfStone (Lord, −3 VP).
        // Lưu ý: Tunnel cũng bị phá ngay sau đó nhưng token KHÔNG kích hoạt Price of Failure lần 2!
        Assert.DoesNotContain(MinisterId.EarlOfStone, duchy.SwayedMinisters);
        Assert.Contains(MinisterId.Brigadier, duchy.SwayedMinisters);
        Assert.Contains(MinisterId.Marshal, duchy.SwayedMinisters);
        Assert.Equal(2, duchy.VictoryPoints); // 5 − 3 = 2 VP
        Assert.Equal(3, duchy.TunnelSupply);  // Tunnel trả về kho
        Assert.Contains(engine.LastEvents, e =>
            e is PriceOfFailureEvent { DismissedMinister: MinisterId.EarlOfStone, Rank: MinisterRank.Lord, PointsLost: 3 });
    }

    [Fact]
    public void Duchy_CanCraftItem_UsingMarketOrCitadel()
    {
        var map = TestMapFactory.Line(2);
        map.Get(1).With(Duchy, 1, BuildingType.Market); // Bãi 1 là Fox
        var engine = TestMapFactory.DuchyEngine(map);
        engine.State.Duchy.BuildingsPlaced[BuildingType.Market] = 1;
        engine.State.Duchy.Hand.Clear();
        engine.State.Duchy.Hand.Add(CraftTeaFox);

        var res = engine.TryApply(new CraftAction(Duchy, CraftTeaFox.Id));

        Assert.True(res.Success, res.Error);
        Assert.Contains(ItemType.Tea, engine.State.Duchy.Items);
        Assert.Equal(2, engine.State.Duchy.VictoryPoints);
        Assert.Equal(2, engine.State.Duchy.ActionsRemaining); // Craft không tốn hành động Quốc hội
    }

    [Fact]
    public void RevealedBirdCard_IsDiscardedImmediately_WhileSuitCardReturnsAtEvening()
    {
        var map = TestMapFactory.Line(3);
        map.Get(1).With(Duchy, 2); // Fox
        map.Get(2).With(Duchy, 2); // Rabbit
        var engine = TestMapFactory.DuchyEngine(map);
        engine.State.Duchy.Hand.Clear();
        engine.State.Duchy.Hand.AddRange(new[] { Bird1, Rabbit1 });

        // Build bằng lá Bird1 → Bird1 vẫn vào RevealedCardIds trong Daylight, tới Evening mới bị bỏ vào DiscardPile
        Assert.True(engine.TryApply(new BuildAction(Duchy, 1, BuildingType.Market, Bird1.Id)));
        Assert.Contains(Bird1.Id, engine.State.Duchy.RevealedCardIds);
        Assert.Contains(Bird1, engine.State.Duchy.Hand);

        // Build bằng lá Rabbit1 → Rabbit1 nằm trong RevealedCardIds và được trả về tay ở Evening
        Assert.True(engine.TryApply(new BuildAction(Duchy, 2, BuildingType.Citadel, Rabbit1.Id)));
        Assert.Contains(Rabbit1.Id, engine.State.Duchy.RevealedCardIds);
        Assert.Contains(Rabbit1, engine.State.Duchy.Hand);

        Assert.True(engine.TryApply(new EndPhaseAction(Duchy)));
        Assert.Empty(engine.State.Duchy.RevealedCardIds);
        Assert.DoesNotContain(Bird1, engine.State.Duchy.Hand);
        Assert.Contains(Bird1, engine.State.DiscardPile);
        Assert.Contains(Rabbit1, engine.State.Duchy.Hand);
    }

    [Fact]
    public void ManualPhaseFlow_DuchyDaylight_RunsActions_ThenMinisters_ThenSwayOrSkips_ThenEveningCraftBeforeDraw()
    {
        var map = TestMapFactory.Line(3);
        map.Get(1).With(Duchy, 2); // Fox
        var state = new GameState(map) { ManualPhaseFlow = true };
        var engine = new GameEngine(state, Duchy, seed: 10, activeFactions: new[] { Duchy, Cat });
        engine.State.Duchy.SwayedMinisters.Add(MinisterId.Marshal);
        engine.State.Duchy.Hand.Clear();
        engine.State.Duchy.Hand.Add(Fox1); // Chỉ có 1 lá → không đủ bài Sway bất kỳ Bộ trưởng nào (Squire cần 2 lá)

        Assert.Equal(TurnPhase.Birdsong, engine.CurrentPhase);
        Assert.True(engine.TryApply(new EndPhaseAction(Duchy)));
        Assert.Equal(TurnPhase.Daylight, engine.CurrentPhase);
        Assert.Equal(TurnSubStep.Main, engine.State.CurrentSubStep);

        // Trong Main chưa được dùng kỹ năng Bộ trưởng
        Assert.False(engine.TryApply(new UseMinisterAction(Duchy, MinisterId.Marshal)).Success);

        // Kết thúc 2 hành động chính → chuyển sang DuchyMinisters (vì có Marshal sẵn sàng)
        Assert.True(engine.TryApply(new EndPhaseAction(Duchy)));
        Assert.Equal(TurnSubStep.DuchyMinisters, engine.State.CurrentSubStep);
        Assert.True(engine.TryApply(new UseMinisterAction(Duchy, MinisterId.Marshal)));

        // Kết thúc DuchyMinisters khi chỉ có 1 lá (không đủ bài Sway) → bỏ qua DuchySway, vào Evening ở bước CraftWindow (chưa rút bài!)
        Assert.True(engine.TryApply(new EndPhaseAction(Duchy)));
        Assert.Equal(TurnPhase.Evening, engine.CurrentPhase);
        Assert.Equal(TurnSubStep.CraftWindow, engine.State.CurrentSubStep);
        Assert.Single(engine.State.Duchy.Hand); // Chưa rút bài trong lúc đang Craft

        // Xong bước Craft ở Evening → lúc này mới rút bài (+1 lá)
        Assert.True(engine.TryApply(new EndPhaseAction(Duchy)));
        Assert.Equal(TurnPhase.Evening, engine.CurrentPhase);
        Assert.Equal(TurnSubStep.Main, engine.State.CurrentSubStep);
        Assert.Equal(2, engine.State.Duchy.Hand.Count);
    }
}

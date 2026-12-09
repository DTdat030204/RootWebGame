using Root.Core.Enums;
using Root.Core.Models;
using Root.Core.Tests.Fixtures;

namespace Root.Core.Tests.Factions;

public class CorvidConspiracyTests
{
    private const FactionId Corvid = FactionId.CorvidConspiracy;
    private const FactionId Cat = FactionId.MarquiseCat;

    private static readonly Card FoxCard = new(4001, Suit.Fox, "Fox Secret");
    private static readonly Card RabbitCard = new(4002, Suit.Rabbit, "Rabbit Secret");
    private static readonly Card CraftTeaFox = new(4003, Suit.Fox, "Root Tea", ItemType.Tea, Suit.Fox, 1, 2);

    [Fact]
    public void PlacePlot_PlacesFacedownToken_WithEscalatingWarriorSacrifice_AndMaxOnePerClearing()
    {
        var map = TestMapFactory.Line(3);
        map.Get(1).With(Corvid, 2);
        map.Get(2).With(Corvid, 2);
        map.Get(3).With(Corvid, 1);

        var engine = TestMapFactory.CorvidEngine(map);
        engine.State.Corvid.WarriorSupply = 10;

        // Plot thứ 1 trong lượt tốn 1 quân Quạ
        Assert.True(engine.TryApply(new PlacePlotAction(Corvid, 1, PlotType.Extortion)));
        Assert.Single(map.Get(1).Plots);
        Assert.False(map.Get(1).Plots[0].IsRevealed);
        Assert.Equal(1, map.Get(1).Warriors[Corvid]);
        Assert.Equal(11, engine.State.Corvid.WarriorSupply);

        // Không được đặt Plot thứ 2 chồng lên cùng 1 bãi trống
        Assert.False(engine.TryApply(new PlacePlotAction(Corvid, 1, PlotType.Snare)).Success);

        // Plot thứ 2 trong cùng lượt tốn 2 quân Quạ → bãi 3 chỉ có 1 quân nên thất bại, bãi 2 có 2 quân nên thành công!
        Assert.False(engine.TryApply(new PlacePlotAction(Corvid, 3, PlotType.Snare)).Success);
        Assert.True(engine.TryApply(new PlacePlotAction(Corvid, 2, PlotType.Snare)));
        Assert.Equal(0, map.Get(2).Warriors[Corvid]);
        Assert.Equal(1, engine.State.Corvid.PlotSupply[PlotType.Snare]);
        Assert.Contains(engine.LastEvents, e => e is PlotPlacedEvent { ClearingId: 2, PlotType: PlotType.Snare, WarriorsSacrificed: 2 });
    }

    [Fact]
    public void FlipPlot_Bomb_ScoresFlipPoints_DestroysAllEnemyPieces_AndReturnsBombToSupply()
    {
        var map = TestMapFactory.Line(3);
        map.Get(1).With(Corvid, 1).WithPlot(PlotType.Extortion, isRevealed: true); // Đã có sẵn 1 Plot ngửa
        map.Get(2)
            .With(Corvid, 1)
            .With(Cat, 3, BuildingType.Sawmill)
            .WithWood(1)
            .WithPlot(PlotType.Bomb, isRevealed: false);

        var engine = TestMapFactory.CorvidEngine(map);
        engine.State.Corvid.PlotSupply[PlotType.Extortion] = 1;
        engine.State.Corvid.PlotSupply[PlotType.Bomb] = 1;
        engine.State.Marquise.BuildingsPlaced[BuildingType.Sawmill] = 1;

        var res = engine.TryApply(new FlipPlotAction(Corvid, 2));

        Assert.True(res.Success, res.Error);
        // Điểm: +2 VP từ lật Plot thứ 2 đang ngửa + 2 VP từ phá 1 Sawmill & 1 Wood = 4 VP!
        Assert.Equal(4, engine.State.Corvid.VictoryPoints);
        Assert.Equal(0, map.Get(2).Warriors[Cat]);
        Assert.Empty(map.Get(2).Buildings);
        Assert.Empty(map.Get(2).Tokens);
        Assert.Empty(map.Get(2).Plots); // Bomb tự thu hồi về kho
        Assert.Equal(2, engine.State.Corvid.PlotSupply[PlotType.Bomb]);
        Assert.Equal(1, map.Get(2).Warriors[Corvid]); // Quân Quạ an toàn
    }

    [Fact]
    public void FlipPlot_SnareAndExtortion_LockEnemyMovement_StealCard_AndDrawExtraInEvening()
    {
        var map = TestMapFactory.Line(3);
        map.Get(1).With(Corvid, 1).With(Cat, 3).WithPlot(PlotType.Snare, isRevealed: false);
        map.Get(2).With(Corvid, 1).With(Cat, 2).WithPlot(PlotType.Extortion, isRevealed: false);

        var engine = TestMapFactory.CorvidEngine(map);
        engine.State.Corvid.Hand.Clear();
        engine.State.Marquise.Hand.Clear();
        engine.State.Marquise.Hand.Add(FoxCard);

        // Lật Snare ở bãi 1 (+1 VP) & Extortion ở bãi 2 (+2 VP, cướp lá FoxCard từ tay Mèo)
        Assert.True(engine.TryApply(new FlipPlotAction(Corvid, 1)));
        Assert.True(engine.TryApply(new FlipPlotAction(Corvid, 2)));
        Assert.Equal(3, engine.State.Corvid.VictoryPoints);
        Assert.Contains(FoxCard, engine.State.Corvid.Hand);
        Assert.Empty(engine.State.Marquise.Hand);

        // Nội tại Nimble: Quạ vẫn tự do đi từ bãi 1 sang bãi 2 dù Mèo kiểm soát cả 2 bãi!
        Assert.True(engine.TryMove(Corvid, 1, 2, 1));

        // Kết thúc lượt Quạ: Evening rút 1 cơ bản + 1 từ Extortion ngửa = +2 lá (tổng 3 lá trên tay)
        Assert.True(engine.TryApply(new EndPhaseAction(Corvid)));
        Assert.Equal(3, engine.State.Corvid.Hand.Count);

        // Tới lượt Mèo: Mèo bị Snare đã lật ở bãi 1 khoá cứng, không thể di chuyển quân ra khỏi bãi 1!
        Assert.Equal(Cat, engine.CurrentTurn);
        var blockedMove = engine.TryApply(new MoveAction(Cat, 1, 2, 1));
        Assert.False(blockedMove.Success);
        Assert.Contains("Snare", blockedMove.Error);
    }

    [Fact]
    public void Expose_WrongGuessGivesCardToCorvid_CorrectGuessRemovesPlotAndPreventsRaidSpawn()
    {
        var map = TestMapFactory.Line(3);
        map.Get(2).With(Cat, 2).WithPlot(PlotType.Raid, isRevealed: false); // Bãi 2 là Rabbit

        var engine = new GameEngine(map, firstPlayer: Cat, seed: 42, activeFactions: new[] { Cat, Corvid });
        var catCard1 = new Card(4101, Suit.Rabbit, "Rabbit Guess 1");
        var catCard2 = new Card(4102, Suit.Rabbit, "Rabbit Guess 2");
        engine.State.Marquise.Hand.Clear();
        engine.State.Marquise.Hand.AddRange(new[] { catCard1, catCard2 });
        engine.State.Corvid.Hand.Clear();
        engine.State.Corvid.PlotSupply[PlotType.Raid] = 1;

        // 1. Mèo đoán SAI là Bomb ⇒ mất lá catCard1 vào tay Tộc Quạ, Plot vẫn úp trên bãi 2
        Assert.True(engine.TryApply(new ExposePlotAction(Cat, 2, PlotType.Bomb, catCard1.Id)));
        Assert.Contains(catCard1, engine.State.Corvid.Hand);
        Assert.Single(map.Get(2).Plots);
        Assert.False(map.Get(2).Plots[0].IsRevealed);

        // 2. Mèo đoán ĐÚNG là Raid ⇒ gỡ Plot (+1 VP cho Mèo, giữ lại catCard2, KHÔNG kích hoạt Raid gọi quân!)
        Assert.True(engine.TryApply(new ExposePlotAction(Cat, 2, PlotType.Raid, catCard2.Id)));
        Assert.Empty(map.Get(2).Plots);
        Assert.Equal(1, engine.State.Marquise.VictoryPoints);
        Assert.Contains(catCard2, engine.State.Marquise.Hand);
        Assert.Equal(0, map.Get(1).Warriors[Corvid]);
        Assert.Equal(0, map.Get(3).Warriors[Corvid]);
    }

    [Fact]
    public void Raid_DestroyedInBattle_SpawnsCorvidWarriorsInAdjacentClearings_AndEmbeddedAgentsDealsExtraHit()
    {
        var map = TestMapFactory.Line(3);
        // Bãi 2 có 1 Plot Raid úp mặt (không có quân Quạ đứng cùng):
        // Mèo đánh với xúc xắc (1, 0) → 1 + 1 Defenseless = 2 hit phá Raid;
        // Quạ nhờ Embedded Agents (có Plot úp mặt) vẫn phản đòn 0 + 1 = 1 hit vào Mèo!
        map.Get(2).With(Cat, 2).WithPlot(PlotType.Raid, isRevealed: false);

        var engine = new GameEngine(
            map,
            firstPlayer: Cat,
            dice: new Rules.FixedDiceRoller((1, 0)),
            seed: 42,
            activeFactions: new[] { Cat, Corvid });

        Assert.True(engine.TryApply(new BattleAction(Cat, 2, Corvid)));

        Assert.Empty(map.Get(2).Plots);
        Assert.Equal(1, map.Get(2).Warriors[Cat]);    // Mèo mất 1 quân do Embedded Agents!
        Assert.Equal(1, map.Get(1).Warriors[Corvid]); // Raid bị phá trong trận gọi 1 quân ở bãi kề 1
        Assert.Equal(1, map.Get(3).Warriors[Corvid]); // và 1 quân ở bãi kề 3!
    }

    [Fact]
    public void Corvid_Recruit_Trick_AndCraft_WorkInDaylight()
    {
        var map = TestMapFactory.Line(4); // 1 Fox, 2 Rabbit, 3 Mouse, 4 Fox
        map.Get(1).WithPlot(PlotType.Snare, isRevealed: false);
        map.Get(2).WithPlot(PlotType.Bomb, isRevealed: false);

        var engine = TestMapFactory.CorvidEngine(map);
        engine.State.Corvid.Hand.Clear();
        engine.State.Corvid.Hand.AddRange(new[] { FoxCard, CraftTeaFox });

        // Craft bằng Plot tại bãi 1 (Fox)
        Assert.True(engine.TryApply(new CraftAction(Corvid, CraftTeaFox.Id)));
        Assert.Contains(ItemType.Tea, engine.State.Corvid.Items);
        Assert.Equal(2, engine.State.Corvid.VictoryPoints);

        // Recruit bỏ lá FoxCard → đặt 1 quân ở cả bãi 1 (Fox) và bãi 4 (Fox)
        Assert.True(engine.TryApply(new RecruitAction(Corvid, CardId: FoxCard.Id)));
        Assert.Equal(1, map.Get(1).Warriors[Corvid]);
        Assert.Equal(1, map.Get(4).Warriors[Corvid]);

        // Trick tráo Plot úp giữa bãi 1 và bãi 2
        Assert.True(engine.TryApply(new TrickAction(Corvid, 1, 2)));
        Assert.Equal(PlotType.Bomb, map.Get(1).Plots[0].Type);
        Assert.Equal(PlotType.Snare, map.Get(2).Plots[0].Type);
    }

    [Fact]
    public void Exert_GrantsOneExtraDaylightAction_OncePerTurn_AndSkipsEveningCardDraw()
    {
        var map = TestMapFactory.Line(3);
        map.Get(1).With(Corvid, 2).WithPlot(PlotType.Extortion, isRevealed: true);

        var engine = TestMapFactory.CorvidEngine(map);
        var corvid = engine.State.Corvid;
        corvid.Hand.Clear();
        Assert.Equal(3, corvid.ActionsRemaining);

        // Exert lần 1 thành công → +1 Action (lên 4)
        var ok = engine.TryApply(new ExertAction(Corvid));
        Assert.True(ok.Success, ok.Error);
        Assert.Equal(4, corvid.ActionsRemaining);
        Assert.True(corvid.ExertedThisTurn);

        // Không được Exert lần 2 trong cùng một lượt
        Assert.False(engine.TryApply(new ExertAction(Corvid)).Success);

        // Kết thúc lượt: vì đã Exert nên không được rút bài Evening (kể cả khi đang có Extortion ngửa)
        Assert.True(engine.TryApply(new EndPhaseAction(Corvid)));
        Assert.Empty(corvid.Hand);
    }
}

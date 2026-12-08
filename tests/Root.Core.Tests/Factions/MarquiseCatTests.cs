using Root.Core.Enums;
using Root.Core.Models;
using Root.Core.Tests.Fixtures;

namespace Root.Core.Tests.Factions;

public class MarquiseCatTests
{
    private const FactionId Cat = FactionId.MarquiseCat;
    private const FactionId Eyrie = FactionId.EyrieDynasty;

    [Fact]
    public void Birdsong_SawmillProducesWood_AndSkipsToDaylight()
    {
        var map = TestMapFactory.Line();
        map.Get(1).With(Cat, 1, BuildingType.Sawmill);

        var engine = TestMapFactory.CatEngine(map);

        Assert.Equal(TurnPhase.Daylight, engine.CurrentPhase);
        Assert.Equal(1, map.Get(1).CountTokens(Cat, TokenType.Wood));
        Assert.Equal(7, engine.State.Marquise.WoodSupply);
    }

    [Fact]
    public void March_TwoMovesCostOnlyOneAction()
    {
        var map = TestMapFactory.Line();
        map.Get(1).With(Cat, 2);
        var engine = TestMapFactory.CatEngine(map);

        Assert.True(engine.TryMove(Cat, 1, 2, 2));
        Assert.Equal(2, engine.State.Marquise.ActionsRemaining);
        Assert.True(engine.TryMove(Cat, 2, 3, 2));   // bước thứ 2 của March — miễn phí
        Assert.Equal(2, engine.State.Marquise.ActionsRemaining);
        Assert.True(engine.TryMove(Cat, 3, 4, 2));   // March mới
        Assert.Equal(1, engine.State.Marquise.ActionsRemaining);
        Assert.Equal(2, map.Get(4).Warriors[Cat]);
    }

    [Fact]
    public void Cat_CannotExceedThreeActions()
    {
        var map = TestMapFactory.Line();
        map.Get(1).With(Cat, 1, BuildingType.Recruiter);
        var engine = TestMapFactory.CatEngine(map);

        Assert.True(engine.TryApply(new RecruitAction(Cat)));      // 1
        Assert.True(engine.TryMove(Cat, 1, 2, 1));                 // 2 (March, bước 1)
        Assert.True(engine.TryMove(Cat, 2, 3, 1));                 //   (March, bước 2)
        Assert.True(engine.TryMove(Cat, 1, 2, 1));                 // 3
        Assert.True(engine.TryMove(Cat, 2, 1, 1));                 //   (bước 2 vẫn hợp lệ)

        var result = engine.TryMove(Cat, 1, 2, 1);
        Assert.False(result);
        Assert.Equal(0, engine.State.Marquise.ActionsRemaining);
    }

    [Fact]
    public void Recruit_PlacesWarriorAtEachRecruiter_OncePerTurn()
    {
        var map = TestMapFactory.Line();
        map.Get(1).With(Cat, 0, BuildingType.Recruiter);
        map.Get(3).With(Cat, 0, BuildingType.Recruiter);
        var engine = TestMapFactory.CatEngine(map);

        Assert.True(engine.TryApply(new RecruitAction(Cat)));
        Assert.Equal(1, map.Get(1).Warriors[Cat]);
        Assert.Equal(1, map.Get(3).Warriors[Cat]);

        var again = engine.TryApply(new RecruitAction(Cat));
        Assert.False(again.Success);
    }

    [Fact]
    public void Build_SpendsWoodFromConnectedRuledClearings_AndScoresVictoryPoints()
    {
        var map = TestMapFactory.Line();
        map.Get(1).With(Cat, 1);
        map.Get(2).With(Cat, 1).WithWood(1);
        var engine = TestMapFactory.CatEngine(map);
        engine.State.Marquise.BuildingsPlaced[BuildingType.Workshop] = 1; // workshop thứ 2: giá 1 gỗ, +2 VP
        engine.State.Marquise.WoodSupply = 7;

        var result = engine.TryApply(new BuildAction(Cat, 1, BuildingType.Workshop));

        Assert.True(result.Success, result.Error);
        Assert.Contains(new Building(Cat, BuildingType.Workshop), map.Get(1).Buildings);
        Assert.Equal(0, map.Get(2).CountTokens(Cat, TokenType.Wood));
        Assert.Equal(8, engine.State.Marquise.WoodSupply);
        Assert.Equal(2, engine.State.Marquise.VictoryPoints);
        Assert.Equal(2, engine.State.Marquise.BuildingsPlaced[BuildingType.Workshop]);
    }

    [Fact]
    public void Build_Fails_WhenWoodIsCutOffByEnemyRuledClearing()
    {
        var map = TestMapFactory.Line();
        map.Get(1).With(Cat, 1);
        map.Get(2).With(Eyrie, 1);           // Chim chặn đường vận chuyển gỗ
        map.Get(3).With(Cat, 1).WithWood(3);
        var engine = TestMapFactory.CatEngine(map);
        engine.State.Marquise.BuildingsPlaced[BuildingType.Sawmill] = 1;

        var result = engine.TryApply(new BuildAction(Cat, 1, BuildingType.Sawmill));

        Assert.False(result.Success);
        Assert.Empty(map.Get(1).Buildings);
        Assert.Equal(3, map.Get(3).CountTokens(Cat, TokenType.Wood));
        Assert.Equal(3, engine.State.Marquise.ActionsRemaining);
    }

    [Fact]
    public void Build_Fails_WhenNoFreeSlotOrNotRuled()
    {
        var map = TestMapFactory.Line(slots: 1);
        map.Get(1).With(Cat, 1, BuildingType.Workshop).WithWood(2);
        map.Get(2).With(Eyrie, 3).WithWood(2);
        var engine = TestMapFactory.CatEngine(map);

        Assert.False(engine.TryApply(new BuildAction(Cat, 1, BuildingType.Sawmill)));
        Assert.False(engine.TryApply(new BuildAction(Cat, 2, BuildingType.Sawmill)));
        Assert.False(engine.TryApply(new BuildAction(Cat, 1, BuildingType.Roost)));
    }

    [Fact]
    public void Battle_RemovesWarriorsThenBuildings_AndScoresForDestroyedBuildings()
    {
        var map = TestMapFactory.Line();
        map.Get(1).With(Cat, 3).With(Eyrie, 2, BuildingType.Roost);
        var engine = TestMapFactory.CatEngine(map, (3, 1));
        engine.State.Eyrie.RoostsPlaced = 1;

        Assert.True(engine.TryApply(new BattleAction(Cat, 1, Eyrie)));

        var c = map.Get(1);
        Assert.Equal(0, c.Warriors[Eyrie]);
        Assert.Empty(c.Buildings);
        Assert.Equal(2, c.Warriors[Cat]);                    // nhận 1 hit
        Assert.Equal(1, engine.State.Marquise.VictoryPoints); // phá 1 Roost
        Assert.Equal(0, engine.State.Eyrie.RoostsPlaced);
    }

    [Fact]
    public void EndingDaylight_DrawsCard_AndPassesTurnToEyrie()
    {
        var engine = TestMapFactory.CatEngine(TestMapFactory.Line());
        int handBefore = engine.State.Marquise.Hand.Count;

        Assert.True(engine.TryApply(new EndPhaseAction(Cat)));

        Assert.Equal(handBefore + 1, engine.State.Marquise.Hand.Count);
        Assert.Equal(Eyrie, engine.CurrentTurn);
        Assert.Equal(TurnPhase.Birdsong, engine.CurrentPhase);
    }

    [Fact]
    public void Cat_CannotActOnEyrieTurn()
    {
        var map = TestMapFactory.Line();
        map.Get(1).With(Cat, 2);
        var engine = TestMapFactory.EyrieEngine(map);

        Assert.False(engine.TryMove(Cat, 1, 2, 1));
    }

    [Fact]
    public void HawksForHire_SpendsBirdCard_ToGainExtraAction_AndRejectsNonBirdCards()
    {
        var map = TestMapFactory.Line();
        map.Get(1).With(Cat, 1);
        var engine = TestMapFactory.CatEngine(map);
        var cat = engine.State.Marquise;

        cat.Hand.Clear();
        var foxCard = new Card(901, Suit.Fox, "Fox Test");
        var birdCard = new Card(902, Suit.Bird, "Bird Test");
        cat.Hand.AddRange(new[] { foxCard, birdCard });
        cat.ActionsRemaining = 0;

        // Không được dùng lá không phải Bird
        Assert.False(engine.TryApply(new HawksForHireAction(Cat, foxCard.Id)).Success);
        Assert.Equal(0, cat.ActionsRemaining);

        // Bỏ lá Bird → nhận ngay +1 Action kể cả khi đang 0 Action
        var ok = engine.TryApply(new HawksForHireAction(Cat, birdCard.Id));
        Assert.True(ok.Success, ok.Error);
        Assert.Equal(1, cat.ActionsRemaining);
        Assert.DoesNotContain(birdCard, cat.Hand);
        Assert.Contains(birdCard, engine.State.DiscardPile);
    }

    [Fact]
    public void Overwork_SpendsMatchingCard_PlacesWoodAtSawmill_AndCostsOneAction()
    {
        var map = TestMapFactory.Line(); // 1:Fox, 2:Rabbit, 3:Mouse, 4:Fox
        map.Get(1).With(Cat, 1, BuildingType.Sawmill);
        map.Get(2).With(Cat, 1); // không có Sawmill
        var engine = TestMapFactory.CatEngine(map);
        var cat = engine.State.Marquise;

        int woodAt1Before = map.Get(1).CountTokens(Cat, TokenType.Wood);
        int supplyBefore = cat.WoodSupply;

        cat.Hand.Clear();
        var rabbitCard = new Card(910, Suit.Rabbit, "Rabbit Card");
        var foxCard = new Card(911, Suit.Fox, "Fox Card");
        cat.Hand.AddRange(new[] { rabbitCard, foxCard });

        // Sai bãi (bãi 2 không có Sawmill) hoặc sai chất bài (Rabbit không khớp bãi 1 Fox) đều bị từ chối
        Assert.False(engine.TryApply(new OverworkAction(Cat, 2, rabbitCard.Id)).Success);
        Assert.False(engine.TryApply(new OverworkAction(Cat, 1, rabbitCard.Id)).Success);
        Assert.Equal(3, cat.ActionsRemaining);

        // Đúng bãi có Sawmill + đúng lá Fox → đặt +1 gỗ, trừ 1 kho gỗ, tốn 1 Action
        var ok = engine.TryApply(new OverworkAction(Cat, 1, foxCard.Id));
        Assert.True(ok.Success, ok.Error);
        Assert.Equal(woodAt1Before + 1, map.Get(1).CountTokens(Cat, TokenType.Wood));
        Assert.Equal(supplyBefore - 1, cat.WoodSupply);
        Assert.Equal(2, cat.ActionsRemaining);
        Assert.DoesNotContain(foxCard, cat.Hand);
    }
}

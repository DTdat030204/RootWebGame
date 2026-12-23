using Root.Core.Enums;
using Root.Core.Factions;
using Root.Core.Models;
using Root.Core.Tests.Fixtures;

namespace Root.Core.Tests.Factions;

public class EyrieDynastyTests
{
    private const FactionId Cat = FactionId.MarquiseCat;
    private const FactionId Eyrie = FactionId.EyrieDynasty;

    private static readonly Card FoxCard = new(1001, Suit.Fox, "Fox test");
    private static readonly Card RabbitCard = new(1002, Suit.Rabbit, "Rabbit test");
    private static readonly Card BirdCard1 = new(1003, Suit.Bird, "Bird test 1");
    private static readonly Card BirdCard2 = new(1004, Suit.Bird, "Bird test 2");

    /// <summary>Line map: 1 Fox (Roost + 2 quân Chim), 2 Rabbit, 3 Mouse, 4 Fox.</summary>
    private static (GameEngine engine, List<Clearing> map) Setup(params Card[] hand)
    {
        var map = TestMapFactory.Line();
        map.Get(1).With(Eyrie, 2, BuildingType.Roost);
        var engine = TestMapFactory.EyrieEngine(map);
        engine.State.Eyrie.RoostsPlaced = 1;
        engine.State.Eyrie.Hand.Clear();
        engine.State.Eyrie.Hand.AddRange(hand);
        return (engine, map);
    }

    [Fact]
    public void Birdsong_MustAddAtLeastOneCardToDecree()
    {
        var (engine, _) = Setup(FoxCard);

        var result = engine.TryApply(new EndPhaseAction(Eyrie));

        Assert.False(result.Success);
        Assert.Equal(TurnPhase.Birdsong, engine.CurrentPhase);
    }

    [Fact]
    public void Birdsong_AtMostTwoCards_AndAtMostOneBird()
    {
        var (engine, _) = Setup(BirdCard1, BirdCard2, FoxCard, RabbitCard);

        Assert.True(engine.TryApply(new AddToDecreeAction(Eyrie, BirdCard1.Id, DecreeColumn.Battle)));
        Assert.False(engine.TryApply(new AddToDecreeAction(Eyrie, BirdCard2.Id, DecreeColumn.Battle))); // lá Bird thứ 2
        Assert.True(engine.TryApply(new AddToDecreeAction(Eyrie, FoxCard.Id, DecreeColumn.Build)));
        Assert.False(engine.TryApply(new AddToDecreeAction(Eyrie, RabbitCard.Id, DecreeColumn.Move)));   // lá thứ 3

        Assert.Equal(2, engine.State.Eyrie.Hand.Count);
    }

    [Fact]
    public void Daylight_DecreeMustBeResolvedInOrder()
    {
        var (engine, _) = Setup(FoxCard);
        engine.TryApply(new AddToDecreeAction(Eyrie, FoxCard.Id, DecreeColumn.Move));
        engine.TryApply(new EndPhaseAction(Eyrie));
        Assert.Equal(TurnPhase.Daylight, engine.CurrentPhase);

        // Cột Recruit (Vizier) chưa giải quyết → không được Move trước.
        var outOfOrder = engine.TryApply(new MoveAction(Eyrie, 1, 2, 1));
        Assert.False(outOfOrder.Success);

        Assert.True(engine.TryApply(new RecruitAction(Eyrie, 1)));
        Assert.Equal(3, engine.Map[1].Warriors[Eyrie]);
        Assert.True(engine.TryApply(new MoveAction(Eyrie, 1, 2, 1)));   // Vizier (wild)
        Assert.True(engine.TryApply(new MoveAction(Eyrie, 1, 2, 1)));   // Fox card, bãi 1 là Fox
        Assert.True(engine.State.Eyrie.DecreeCompleted);
    }

    [Fact]
    public void Daylight_CardSuitMustMatchClearing()
    {
        var (engine, map) = Setup(RabbitCard);
        engine.TryApply(new AddToDecreeAction(Eyrie, RabbitCard.Id, DecreeColumn.Battle));
        engine.TryApply(new EndPhaseAction(Eyrie));
        map.Get(1).With(Cat, 1);

        engine.TryApply(new RecruitAction(Eyrie, 1));
        engine.TryApply(new MoveAction(Eyrie, 1, 2, 1));

        // Lá Rabbit không thể đánh ở bãi 1 (Fox).
        var result = engine.TryApply(new BattleAction(Eyrie, 1, Cat));
        Assert.False(result.Success);
        Assert.Contains("không khớp", result.Error);
    }

    [Fact]
    public void Turmoil_WhenDecreeCannotBeCompleted_LosesPointsPerBirdCard_AndKeepsViziers()
    {
        var (engine, _) = Setup(BirdCard1, FoxCard);
        engine.State.Eyrie.VictoryPoints = 5;
        engine.TryApply(new AddToDecreeAction(Eyrie, BirdCard1.Id, DecreeColumn.Build));
        engine.TryApply(new AddToDecreeAction(Eyrie, FoxCard.Id, DecreeColumn.Battle));
        engine.TryApply(new EndPhaseAction(Eyrie));

        // Kết thúc Daylight khi Decree chưa xong → Turmoil.
        Assert.True(engine.TryApply(new EndPhaseAction(Eyrie)));

        var eyrie = engine.State.Eyrie;
        Assert.Equal(2, eyrie.VictoryPoints);   // 5 − 3 lá Bird (2 Vizier + 1 Bird), cộng 0 VP Evening từ 1 Roost
        Assert.All(eyrie.AllDecreeCards, d => Assert.True(d.IsVizier));
        Assert.Equal(2, eyrie.AllDecreeCards.Count());
        Assert.Contains(BirdCard1, engine.State.DiscardPile);
        Assert.Contains(FoxCard, engine.State.DiscardPile);
        Assert.Equal(Cat, engine.CurrentTurn);
    }

    [Fact]
    public void Turmoil_CannotDropVictoryPointsBelowZero()
    {
        var (engine, _) = Setup(FoxCard);
        engine.TryApply(new AddToDecreeAction(Eyrie, FoxCard.Id, DecreeColumn.Build));
        engine.TryApply(new EndPhaseAction(Eyrie));
        engine.TryApply(new EndPhaseAction(Eyrie));

        Assert.Equal(0, engine.State.Eyrie.VictoryPoints);
    }

    [Fact]
    public void Evening_ScoresByRoostsOnBoard()
    {
        var (engine, map) = Setup(FoxCard);
        map.Get(3).With(Eyrie, 1, BuildingType.Roost);
        map.Get(4).With(Eyrie, 1, BuildingType.Roost);
        engine.State.Eyrie.RoostsPlaced = 3;

        engine.TryApply(new AddToDecreeAction(Eyrie, FoxCard.Id, DecreeColumn.Recruit));
        engine.TryApply(new EndPhaseAction(Eyrie));
        Assert.True(engine.TryApply(new RecruitAction(Eyrie, 1)));  // Vizier
        Assert.True(engine.TryApply(new RecruitAction(Eyrie, 4)));  // Fox card → bãi 4 (Fox) có Roost
        Assert.True(engine.TryApply(new MoveAction(Eyrie, 1, 2, 1))); // Vizier Move
        Assert.True(engine.State.Eyrie.DecreeCompleted);

        engine.TryApply(new EndPhaseAction(Eyrie));

        Assert.Equal(EyrieDynastyLogic.RoostVictoryPoints[2], engine.State.Eyrie.VictoryPoints);
    }

    [Fact]
    public void Build_RequiresRuleAndNoExistingRoost()
    {
        var (engine, map) = Setup(FoxCard);
        map.Get(4).With(Cat, 2).With(Eyrie, 1);
        engine.TryApply(new AddToDecreeAction(Eyrie, FoxCard.Id, DecreeColumn.Build));
        engine.TryApply(new EndPhaseAction(Eyrie));
        engine.TryApply(new RecruitAction(Eyrie, 1));
        engine.TryApply(new MoveAction(Eyrie, 1, 2, 1));

        Assert.False(engine.TryApply(new BuildAction(Eyrie, 1, BuildingType.Roost))); // đã có Roost
        Assert.False(engine.TryApply(new BuildAction(Eyrie, 4, BuildingType.Roost))); // Mèo kiểm soát

        map.Get(4).Warriors[Eyrie] = 2; // hoà → Chim kiểm soát (Lords of the Forest)
        Assert.True(engine.TryApply(new BuildAction(Eyrie, 4, BuildingType.Roost)));
        Assert.Equal(2, engine.State.Eyrie.RoostsPlaced);
    }

    [Fact]
    public void NoRoostOnBoard_PlacesNewRoostWithThreeWarriors()
    {
        var map = TestMapFactory.Line();
        map.Get(1).With(Cat, 2);
        map.Get(2).With(Cat, 1);
        map.Get(3).With(Cat, 1);
        var engine = TestMapFactory.EyrieEngine(map);
        engine.State.Eyrie.Hand.Clear();
        engine.State.Eyrie.Hand.Add(FoxCard);

        engine.TryApply(new AddToDecreeAction(Eyrie, FoxCard.Id, DecreeColumn.Move));
        engine.TryApply(new EndPhaseAction(Eyrie));

        Assert.Equal(1, engine.State.Eyrie.RoostsPlaced);
        Assert.Contains(new Building(Eyrie, BuildingType.Roost), map.Get(4).Buildings); // bãi ít quân nhất
        Assert.Equal(3, map.Get(4).Warriors[Eyrie]);
    }

    [Fact]
    public void Daylight_ColumnCardsCanBeResolvedInAnyOrder_AndPrioritizeExactSuitBeforeBird()
    {
        // Map Line: 1 Fox (Roost + 2 Chim), 2 Rabbit, 3 Mouse, 4 Fox
        var (engine, map) = Setup(RabbitCard, FoxCard);
        map.Get(2).With(Eyrie, 2); // Bãi 2 (Rabbit) có quân Chim
        map.Get(3).With(Eyrie, 2); // Bãi 3 (Mouse) có quân Chim

        // Thêm RabbitCard vào cột Move (đang có sẵn Vizier Bird ở index 0, RabbitCard ở index 1)
        // và thêm FoxCard vào cột Recruit (Vizier Bird ở index 0, FoxCard ở index 1)
        Assert.True(engine.TryApply(new AddToDecreeAction(Eyrie, RabbitCard.Id, DecreeColumn.Move)));
        Assert.True(engine.TryApply(new AddToDecreeAction(Eyrie, FoxCard.Id, DecreeColumn.Recruit)));
        Assert.True(engine.TryApply(new EndPhaseAction(Eyrie)));

        // 1. Ở cột Recruit [Vizier Bird, Fox]: tuyển ở bãi 1 (Fox) phải ưu tiên tiêu lá Fox trước, giữ lại Vizier Bird!
        Assert.True(engine.TryApply(new RecruitAction(Eyrie, 1)));
        Assert.False(EyrieDynastyLogic.IsCardResolved(engine.State.Eyrie, TurnPhase.Daylight, DecreeColumn.Recruit, 0)); // Bird chưa dùng
        Assert.True(EyrieDynastyLogic.IsCardResolved(engine.State.Eyrie, TurnPhase.Daylight, DecreeColumn.Recruit, 1));  // Fox đã dùng

        // Nhờ còn Vizier Bird nên giả sử có Roost ở bãi 2 (Rabbit), vẫn tuyển được ở bãi Rabbit!
        map.Get(2).Buildings.Add(new Building(Eyrie, BuildingType.Roost));
        Assert.True(engine.TryApply(new RecruitAction(Eyrie, 2)));

        // 2. Sang cột Move [Vizier Bird, Rabbit]: cả bãi 1 (Fox), 2 (Rabbit), 3 (Mouse) đều sáng xanh!
        var moveOrigins = EyrieDynastyLogic.GetValidCurrentStepClearings(engine);
        Assert.Contains(1, moveOrigins);
        Assert.Contains(2, moveOrigins);
        Assert.Contains(3, moveOrigins);

        // Nếu chọn đi từ bãi 2 (Rabbit) trước → ưu tiên tiêu lá Rabbit (index 1), giữ lại Vizier Bird (index 0) để đi từ bãi 3 (Mouse) sau!
        Assert.True(engine.TryApply(new MoveAction(Eyrie, 2, 3, 1)));
        Assert.False(EyrieDynastyLogic.IsCardResolved(engine.State.Eyrie, TurnPhase.Daylight, DecreeColumn.Move, 0));
        Assert.True(EyrieDynastyLogic.IsCardResolved(engine.State.Eyrie, TurnPhase.Daylight, DecreeColumn.Move, 1));

        // Bây giờ vẫn còn Vizier Bird nên đi từ bãi 3 (Mouse) sang bãi 4 hoàn toàn hợp lệ!
        Assert.True(engine.TryApply(new MoveAction(Eyrie, 3, 4, 1)));
        Assert.True(engine.State.Eyrie.DecreeCompleted);
    }
}

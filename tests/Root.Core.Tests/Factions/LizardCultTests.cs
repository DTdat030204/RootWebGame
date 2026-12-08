using Root.Core.Enums;
using Root.Core.Factions;
using Root.Core.Models;
using Root.Core.Tests.Fixtures;

namespace Root.Core.Tests.Factions;

public class LizardCultTests
{
    private const FactionId Lizard = FactionId.LizardCult;
    private const FactionId Cat = FactionId.MarquiseCat;
    private const FactionId Eyrie = FactionId.EyrieDynasty;
    private const FactionId Duchy = FactionId.UndergroundDuchy;

    private static readonly Card Fox1 = new(5001, Suit.Fox, "Fox 1");
    private static readonly Card Fox2 = new(5002, Suit.Fox, "Fox 2");
    private static readonly Card Rabbit1 = new(5003, Suit.Rabbit, "Rabbit 1");
    private static readonly Card Rabbit2 = new(5004, Suit.Rabbit, "Rabbit 2");
    private static readonly Card Mouse1 = new(5005, Suit.Mouse, "Mouse 1");
    private static readonly Card Bird1 = new(5006, Suit.Bird, "Bird 1");
    private static readonly Card CraftTeaFox = new(5007, Suit.Fox, "Root Tea", ItemType.Tea, Suit.Fox, 1, 2);

    [Fact]
    public void Outcast_UpdatesFromLostSouls_AndFlipsToHatedOnRepeatOrTie()
    {
        var map = TestMapFactory.Line(3);
        var engine = TestMapFactory.LizardEngine(map);
        var lizard = engine.State.Lizard;

        // Mặc định OutcastSuit = Fox, IsHated = false.
        Assert.Equal(Suit.Fox, lizard.OutcastSuit);
        Assert.False(lizard.IsHatedOutcast);

        // Đưa 2 lá Rabbit + 1 lá Mouse vào LostSouls → qua vòng tới lượt Thằn Lằn: Outcast đổi sang Rabbit (chưa Hated).
        lizard.LostSouls.AddRange(new[] { Rabbit1, Rabbit2, Mouse1 });
        OutcastChangedEvent? capturedEvent = null;
        engine.DomainEventPublished += ev => { if (ev is OutcastChangedEvent o) capturedEvent = o; };

        Assert.True(engine.TryApply(new EndPhaseAction(Lizard)));
        Assert.True(engine.TryApply(new EndPhaseAction(Cat)));

        Assert.Equal(Suit.Rabbit, lizard.OutcastSuit);
        Assert.False(lizard.IsHatedOutcast);
        Assert.Empty(lizard.LostSouls); // Đã xả sang DiscardPile
        Assert.NotNull(capturedEvent);
        Assert.Equal(Suit.Rabbit, capturedEvent!.NewSuit);

        // Hoà số lượng cao nhất trong LostSouls (1 Fox, 1 Mouse) → giữ nguyên Rabbit và lật sang Hated Outcast!
        lizard.LostSouls.AddRange(new[] { Fox1, Mouse1 });
        Assert.True(engine.TryApply(new EndPhaseAction(Lizard)));
        Assert.True(engine.TryApply(new EndPhaseAction(Cat)));

        Assert.Equal(Suit.Rabbit, lizard.OutcastSuit);
        Assert.True(lizard.IsHatedOutcast);
        Assert.Equal(Suit.Rabbit, lizard.HatedOutcastSuit);
    }

    [Fact]
    public void Gardens_AutomaticallyRuleClearing_ScorePoints_AndRestrictCraftToOutcastSuit()
    {
        var map = TestMapFactory.Line(4); // 1 Fox, 2 Rabbit, 3 Mouse, 4 Fox
        // Bãi 1 có 1 Garden của Thằn Lằn vs 5 quân Chim → Gardens Rule thắng tuyệt đối cả Chim!
        map.Get(1).With(Lizard, 0, BuildingType.Garden).With(Eyrie, 5);
        map.Get(4).With(Lizard, 1); // Thằn Lằn kiểm soát bãi 4 (Fox)

        Assert.Equal(Lizard, map.Get(1).GetRuler());

        var engine = TestMapFactory.LizardEngine(map);
        var lizard = engine.State.Lizard;
        lizard.GardensPlaced[Suit.Fox] = 1;
        lizard.Hand.Clear();
        lizard.Hand.AddRange(new[] { Bird1, Fox1, Fox2, CraftTeaFox });

        // Luật Thằn Lằn: không được dùng bài Bird để xây Garden hay Score Gardens!
        lizard.Hand.Remove(Fox1);
        lizard.Hand.Remove(Fox2);
        lizard.Hand.Remove(CraftTeaFox);
        Assert.False(engine.TryApply(new BuildAction(Lizard, 4, BuildingType.Garden)).Success);

        // Đưa lại Fox1, Fox2, CraftTeaFox: lộ Fox1 xây Garden thứ 2 chất Fox tại bãi 4
        lizard.Hand.AddRange(new[] { Fox1, Fox2, CraftTeaFox });
        Assert.True(engine.TryApply(new BuildAction(Lizard, 4, BuildingType.Garden)));
        Assert.Equal(2, lizard.GardensPlaced[Suit.Fox]);

        // Bỏ Fox2 để Score Gardens chất Fox (2 Gardens = +2 VP) → Fox2 bay vào LostSouls!
        Assert.True(engine.TryApply(new ScoreGardensAction(Lizard, Fox2.Id)));
        Assert.Equal(2, lizard.VictoryPoints);
        Assert.Contains(Fox2, lizard.LostSouls);

        // Outcast hiện là Fox → được phép Craft bằng Garden ở bãi Fox; nếu Outcast là Rabbit thì KHÔNG được Craft bằng Garden Fox!
        lizard.OutcastSuit = Suit.Rabbit;
        Assert.False(engine.TryApply(new CraftAction(Lizard, CraftTeaFox.Id)).Success);
        lizard.OutcastSuit = Suit.Fox;
        Assert.True(engine.TryApply(new CraftAction(Lizard, CraftTeaFox.Id)).Success);
        Assert.Contains(ItemType.Tea, lizard.Items);
    }

    [Fact]
    public void Sacrifice_AndHatedOutcastConspiracies_Convert_Sanctify_AndCrusade_WorkWithDiscount()
    {
        var map = TestMapFactory.Line(3); // 1 Fox, 2 Rabbit, 3 Mouse
        map.Get(2)
            .With(Cat, 2)
            .With(Duchy, 0, BuildingType.Citadel); // Bãi 2 (Rabbit) có quân Mèo + Citadel Chuột Chũi
        map.Get(3).With(Cat, 1);

        var engine = new GameEngine(
            map,
            firstPlayer: Lizard,
            dice: new Rules.FixedDiceRoller((2, 0)),
            seed: 42,
            activeFactions: new[] { Lizard, Cat, Duchy });

        var lizard = engine.State.Lizard;
        lizard.OutcastSuit = Suit.Rabbit;
        lizard.IsHatedOutcast = true; // Hated Outcast: giảm 1 Acolyte cho mọi Conspiracy!
        lizard.Acolytes = 3;
        lizard.Hand.Clear();
        lizard.Hand.Add(Bird1);

        engine.State.Duchy.BuildingsPlaced[BuildingType.Citadel] = 1;
        engine.State.Duchy.SwayedMinisters.Add(MinisterId.Marshal); // Squire (1 VP)
        engine.State.Duchy.VictoryPoints = 2;

        // Pilgrims: không được đi hoặc đánh thường!
        Assert.False(engine.TryApply(new MoveAction(Lizard, 2, 3, 1)).Success);

        // 1. Sacrifice lá Bird1 ⇒ +1 Acolyte (tổng 4 Acolytes)
        Assert.True(engine.TryApply(new SacrificeAction(Lizard, Bird1.Id)));
        Assert.Equal(4, lizard.Acolytes);

        // Không được Convert ở bãi 3 (Mouse != Outcast Rabbit)
        Assert.False(engine.TryApply(new ConvertAction(Lizard, 3, Cat)).Success);

        // 2. Convert tại bãi 2 (Hated Rabbit: giá giảm từ 2 → 1 Acolyte, còn 3): biến 1 quân Mèo thành 1 quân Thằn Lằn!
        Assert.True(engine.TryApply(new ConvertAction(Lizard, 2, Cat)));
        Assert.Equal(3, lizard.Acolytes);
        Assert.Equal(1, map.Get(2).Warriors[Cat]);
        Assert.Equal(1, map.Get(2).Warriors[Lizard]);

        // 3. Sanctify tại bãi 2 (Hated Rabbit: giá giảm từ 3 → 2 Acolytes, còn 1):
        //    biến Citadel của Chuột Chũi thành Garden (+1 VP cho Thằn Lằn, đồng thời kích hoạt Price of Failure cho Chuột Chũi!)
        Assert.True(engine.TryApply(new SanctifyAction(Lizard, 2, Duchy)));
        Assert.Equal(1, lizard.Acolytes);
        Assert.True(map.Get(2).HasBuilding(Lizard, BuildingType.Garden));
        Assert.Equal(1, lizard.GardensPlaced[Suit.Rabbit]);
        Assert.Equal(1, lizard.VictoryPoints);
        Assert.Empty(engine.State.Duchy.SwayedMinisters); // Price of Failure đã kích hoạt!
        Assert.Equal(1, engine.State.Duchy.VictoryPoints);

        // 4. Crusade từ bãi 2 (Hated Rabbit: giá giảm từ 2 → 1 Acolyte, còn 0):
        //    di chuyển 1 quân Thằn Lằn sang bãi 3 và đánh luôn quân Mèo tại bãi 3!
        Assert.True(engine.TryApply(new CrusadeAction(
            Lizard,
            FromClearingId: 2,
            MoveToClearingId: 3,
            MoveCount: 1,
            BattleDefender: Cat)));
        Assert.Equal(0, lizard.Acolytes);
        Assert.Equal(1, map.Get(3).Warriors[Lizard]);
        Assert.Equal(0, map.Get(3).Warriors[Cat]);
    }

    [Fact]
    public void Revenge_AndFearOfTheFaithful_TriggerWhenLosingWarriorsAndGardenAtHatedOutcast()
    {
        var map = TestMapFactory.Line(2); // Bãi 1 là Fox
        map.Get(1)
            .With(Cat, 3)
            .With(Lizard, 2, BuildingType.Garden);

        // Mèo đánh tại bãi 1 với xúc xắc (3, 0) → 3 hit: giết 2 chiến binh Thằn Lằn + phá luôn 1 Garden!
        var engine = new GameEngine(
            map,
            firstPlayer: Cat,
            dice: new Rules.FixedDiceRoller((3, 0)),
            seed: 42,
            activeFactions: new[] { Cat, Lizard });

        var lizard = engine.State.Lizard;
        lizard.GardensPlaced[Suit.Fox] = 1;
        lizard.OutcastSuit = Suit.Fox;
        lizard.IsHatedOutcast = true; // Bãi 1 thuộc HatedOutcastSuit (Fox)
        lizard.Hand.Clear();
        lizard.Hand.Add(Rabbit1);

        Assert.True(engine.TryApply(new BattleAction(Cat, 1, Lizard)));

        // Kiểm tra Revenge + Fear of the Faithful:
        // - 2 chiến binh tử trận phòng thủ vào Acolytes (+2) + 1 Acolyte tử đạo HatedOutcast khi chết quân (+1)
        // - Mất Garden tại bãi Fox: GardensPlaced[Fox] về 0, lá Rabbit1 trên tay bị bỏ vào LostSouls, +1 Acolyte tử đạo HatedOutcast (+1)
        Assert.Equal(0, lizard.GardensPlaced[Suit.Fox]);
        Assert.Empty(lizard.Hand);
        Assert.Contains(Rabbit1, lizard.LostSouls);
        Assert.Equal(4, lizard.Acolytes);
        Assert.Contains(engine.LastEvents, e => e is GardenLostReactionEvent { ClearingId: 1, BonusAcolytesGained: 1 });
    }
}

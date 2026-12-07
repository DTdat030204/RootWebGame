using Root.Core.Enums;
using Root.Core.Factions;
using Root.Core.Models;
using Root.Core.Tests.Fixtures;

namespace Root.Core.Tests.Factions;

public class LordOfTheHundredsTests
{
    private const FactionId Hundreds = FactionId.LordOfTheHundreds;
    private const FactionId Cat = FactionId.MarquiseCat;
    private const FactionId Duchy = FactionId.UndergroundDuchy;

    private static readonly Card FoxCard = new(3001, Suit.Fox, "Fox Card");
    private static readonly Card CraftBootFox = new(3002, Suit.Fox, "Travel Gear", ItemType.Boot, Suit.Fox, 1, 1);

    private static (GameEngine engine, List<Clearing> map) CreateHundredsAtClearing1(params (int, int)[] dice)
    {
        var map = TestMapFactory.Line(4);
        map.Get(1).HasWarlord = true;
        map.Get(1).With(Hundreds, 2, BuildingType.Stronghold);
        var engine = TestMapFactory.HundredsEngine(map, dice);
        engine.State.Hundreds.WarlordClearingId = 1;
        engine.State.Hundreds.StrongholdsPlaced = 1;
        return (engine, map);
    }

    [Fact]
    public void Warlord_CountsTowardRuleAndCombat_DiesAfterRegularWarriors_AndRespawnsViaAnoint()
    {
        var map = TestMapFactory.Line(3);
        // Bãi 1: chỉ có 1 quân thường + 1 Warlord = tổng 2 hiện diện (thắng 1 quân Mèo).
        map.Get(1).HasWarlord = true;
        map.Get(1).With(Hundreds, 1).With(Cat, 1);
        map.Get(2).With(Hundreds, 2); // Quân dự phòng ở bãi 2 để Anoint sau khi Warlord tử trận

        Assert.Equal(Hundreds, map.Get(1).GetRuler());

        // Mèo tấn công với xúc xắc (3, 0) khi có 3 quân Mèo → 3 hit: giết 1 quân thường trước, rồi hạ gục Warlord!
        map.Get(1).With(Cat, 2);
        var engine = new GameEngine(
            map,
            firstPlayer: Cat,
            dice: new Rules.FixedDiceRoller((3, 0)),
            seed: 42,
            activeFactions: new[] { Cat, Hundreds });
        engine.State.Hundreds.WarlordClearingId = 1;

        Assert.True(engine.TryApply(new BattleAction(Cat, 1, Hundreds)));
        Assert.Equal(0, map.Get(1).Warriors[Hundreds]);
        Assert.False(map.Get(1).HasWarlord);
        Assert.Null(engine.State.Hundreds.WarlordClearingId);
        Assert.Equal(0, engine.State.Marquise.VictoryPoints); // Warlord là quân lính, không cho VP như công trình

        // Qua lượt Chuột Lửa (Birdsong): Anoint tại bãi 2 (thay thế 1 quân thường bằng Warlord mới).
        Assert.True(engine.TryApply(new EndPhaseAction(Cat)));
        Assert.Equal(Hundreds, engine.CurrentTurn);
        Assert.Equal(TurnPhase.Birdsong, engine.CurrentPhase);

        // Không được Anoint ở bãi 1 không có quân khi bãi 2 vẫn còn quân Chuột Lửa.
        Assert.False(engine.TryApply(new AnointAction(Hundreds, 1)).Success);

        Assert.True(engine.TryApply(new AnointAction(Hundreds, 2)));
        Assert.True(map.Get(2).HasWarlord);
        Assert.Equal(1, map.Get(2).Warriors[Hundreds]); // 2 quân thường giảm còn 1 (1 người lên làm Warlord)
        Assert.Equal(2, engine.State.Hundreds.WarlordClearingId);
    }

    [Fact]
    public void Hoard_ScalesCommandActions_AndProwessRecruiting_IncludingCraftedItems()
    {
        var (engine, map) = CreateHundredsAtClearing1();
        var hundreds = engine.State.Hundreds;

        // Thêm 2 trang bị Command (Tea, Bag) + 2 trang bị Prowess (Sword, Hammer)
        hundreds.AddItemToHoard(ItemType.Tea);
        hundreds.AddItemToHoard(ItemType.Bag);
        hundreds.AddItemToHoard(ItemType.Sword);
        hundreds.AddItemToHoard(ItemType.Hammer);

        Assert.Equal(3, hundreds.Command); // 1 + 2 Command items
        Assert.Equal(3, hundreds.Prowess); // 1 + 2 Prowess items

        int beforeWarriorsAt1 = map.Get(1).Warriors[Hundreds];
        Assert.True(engine.TryApply(new SelectMoodAction(Hundreds, MoodType.Lavish))); // Sword & Tea & Bag đã khoá Wrathful/Stubborn/Rowdy
        Assert.True(engine.TryApply(new EndPhaseAction(Hundreds))); // Birdsong → Daylight

        // Birdsong tuyển: 1 quân từ Stronghold + 3 quân (Prowess) tại Warlord = +4 quân!
        Assert.Equal(beforeWarriorsAt1 + 4, map.Get(1).Warriors[Hundreds]);
        Assert.Equal(3, hundreds.CommandActionsRemaining);
        Assert.Equal(2, hundreds.WarlordActionsRemaining); // 1 cơ bản + 1 từ Lavish

        // Craft trang bị Boot ở Daylight → đưa thẳng vào CommandHoard (Command tăng lên 4, 0 VP).
        hundreds.Hand.Clear();
        hundreds.Hand.Add(CraftBootFox);
        Assert.True(engine.TryApply(new CraftAction(Hundreds, CraftBootFox.Id)));
        Assert.Equal(4, hundreds.Command);
        Assert.Equal(0, hundreds.VictoryPoints);
    }

    [Fact]
    public void MoodStateMachine_ForbidsImmediateRepeat_UnlessAllOtherMoodsExhausted_AndAppliesCombatBuffs()
    {
        // Xúc xắc (1, 1) cho trận 1 (Wrathful +1 hit = 2 hit) và (2, 1) cho trận 2 (Stubborn -1 hit nhận vào = 0 hit)
        var (engine, map) = CreateHundredsAtClearing1((1, 1), (2, 1));
        map.Get(1).With(Cat, 4);

        // Không được rời Birdsong khi chưa chọn Mood
        Assert.False(engine.TryApply(new EndPhaseAction(Hundreds)).Success);

        // Lượt 1: Chọn Wrathful → Warlord tấn công được +1 Hit (xúc xắc 1 + 1 Wrathful = 2 quân Mèo bị tiêu diệt)
        Assert.True(engine.TryApply(new SelectMoodAction(Hundreds, MoodType.Wrathful)));
        Assert.True(engine.TryApply(new EndPhaseAction(Hundreds)));
        Assert.True(engine.TryApply(new BattleAction(Hundreds, 1, Cat)));
        Assert.Equal(2, map.Get(1).Warriors[Cat]); // 4 − 2 = 2

        // Qua vòng tới lượt Chuột Lửa lại
        Assert.True(engine.TryApply(new EndPhaseAction(Hundreds)));
        Assert.True(engine.TryApply(new EndPhaseAction(Cat)));
        Assert.True(engine.TryApply(new EndPhaseAction(Duchy)));

        // Lượt 2: Không được chọn lại Wrathful vừa dùng ở lượt trước!
        var repeatAttempt = engine.TryApply(new SelectMoodAction(Hundreds, MoodType.Wrathful));
        Assert.False(repeatAttempt.Success);

        // Chọn Stubborn → bỏ qua 1 Hit nhận vào tại bãi Warlord (xúc xắc thấp = 1 ⇒ 1 − 1 = 0 quân Chuột Lửa chết)
        Assert.True(engine.TryApply(new SelectMoodAction(Hundreds, MoodType.Stubborn)));
        Assert.True(engine.TryApply(new EndPhaseAction(Hundreds)));
        int hundredsBefore = map.Get(1).Warriors[Hundreds];
        Assert.True(engine.TryApply(new BattleAction(Hundreds, 1, Cat)));
        Assert.Equal(hundredsBefore, map.Get(1).Warriors[Hundreds]);

        // Edge case "đã cạn": nếu Hoard khoá cả 5 Mood còn lại thì lượt kế ĐƯỢC phép chọn lại Stubborn!
        engine.State.Hundreds.Items.AddRange(new[]
        {
            ItemType.Sword, ItemType.Boot, ItemType.Crossbow, ItemType.Bag, ItemType.Coin
        });
        Assert.True(engine.TryApply(new EndPhaseAction(Hundreds)));
        Assert.True(engine.TryApply(new EndPhaseAction(Cat)));
        Assert.True(engine.TryApply(new EndPhaseAction(Duchy)));
        Assert.True(engine.TryApply(new SelectMoodAction(Hundreds, MoodType.Stubborn)).Success);
    }

    [Fact]
    public void MobRaze_DestroysEnemyBuildingsAndTokens_StealsItemsIntoHoard_AndTriggersDuchyPriceOfFailure()
    {
        var (engine, map) = CreateHundredsAtClearing1();

        // Đặt 1 Citadel của Chuột Chũi + 1 Gỗ của Mèo + 1 Ruin Item (Hammer) tại bãi 2 (Rabbit)
        map.Get(2)
            .With(Hundreds, 1)
            .With(Duchy, 0, BuildingType.Citadel)
            .WithWood(1);
        map.Get(2).Items.Add(ItemType.Hammer);

        engine.State.Duchy.BuildingsPlaced[BuildingType.Citadel] = 1;
        engine.State.Duchy.SwayedMinisters.Add(MinisterId.BaronOfDirt); // Lord (3 VP)
        engine.State.Duchy.VictoryPoints = 4;
        engine.State.Marquise.Items.Add(ItemType.Tea); // Mèo đang giữ 1 bình Tea

        // Lượt 1: vào Daylight, bỏ bài đặt Mob tại bãi 2
        Assert.True(engine.TryApply(new SelectMoodAction(Hundreds, MoodType.Relentless)));
        Assert.True(engine.TryApply(new EndPhaseAction(Hundreds)));
        var rabbitCard = new Card(3099, Suit.Rabbit, "Rabbit Mob Card");
        engine.State.Hundreds.Hand.Add(rabbitCard);
        Assert.True(engine.TryApply(new InciteMobAction(Hundreds, ClearingId: 2, CardId: rabbitCard.Id)));
        Assert.True(map.Get(2).HasToken(Hundreds, TokenType.Mob));

        // Chuyển qua hết lượt Mèo & Chuột Chũi để quay lại Birdsong của Chuột Lửa → Mob tự động Raze!
        Assert.True(engine.TryApply(new EndPhaseAction(Hundreds)));
        Assert.True(engine.TryApply(new EndPhaseAction(Cat)));
        Assert.True(engine.TryApply(new EndPhaseAction(Duchy)));

        Assert.Equal(Hundreds, engine.CurrentTurn);
        Assert.Equal(TurnPhase.Birdsong, engine.CurrentPhase);

        // Kiểm tra kết quả Raze tại bãi 2:
        Assert.Empty(map.Get(2).Buildings);                                    // Citadel bị phá huỷ
        Assert.Equal(0, map.Get(2).CountTokens(Cat, TokenType.Wood));          // Gỗ Mèo bị phá huỷ
        Assert.True(map.Get(2).HasToken(Hundreds, TokenType.Mob));             // Mob của Chuột Lửa vẫn còn
        Assert.Empty(map.Get(2).Items);                                        // Đã cướp Hammer từ phế tích
        Assert.Empty(engine.State.Marquise.Items);                             // Đã cướp luôn Tea từ Mèo
        Assert.Contains(ItemType.Hammer, engine.State.Hundreds.ProwessHoard);
        Assert.Contains(ItemType.Tea, engine.State.Hundreds.CommandHoard);

        // Chuột Chũi mất Citadel bởi Raze ⇒ Price of Failure phải bãi nhiệm BaronOfDirt (−3 VP)!
        Assert.Empty(engine.State.Duchy.SwayedMinisters);
        Assert.Equal(1, engine.State.Duchy.VictoryPoints); // 4 − 3 = 1 VP
    }

    [Fact]
    public void Oppress_ScoresOnlyForClearingsCompletelyFreeOfEnemyPieces()
    {
        var map = TestMapFactory.Line(6);
        map.Get(1).HasWarlord = true; // Độc chiếm 1 (chỉ có Warlord)
        map.Get(2).With(Hundreds, 2); // Độc chiếm 2
        map.Get(3).With(Hundreds, 1); // Độc chiếm 3
        map.Get(4).With(Hundreds, 3).WithWood(1); // Bãi 4 Chuột Lửa Rule nhưng còn 1 token Gỗ của Mèo ⇒ KHÔNG tính Oppress!
        map.Get(5).With(Hundreds, 2).With(Cat, 1); // Bãi 5 còn 1 quân Mèo ⇒ KHÔNG tính Oppress!
        // Bãi 6 trống trơn ⇒ KHÔNG tính Oppress!

        var engine = TestMapFactory.HundredsEngine(map);
        engine.State.Hundreds.WarlordClearingId = 1;

        Assert.Equal(3, LordOfTheHundredsLogic.CountOppressedClearings(engine.Board.Clearings));

        Assert.True(engine.TryApply(new SelectMoodAction(Hundreds, MoodType.Relentless)));
        Assert.True(engine.TryApply(new EndPhaseAction(Hundreds))); // → Daylight
        Assert.True(engine.TryApply(new EndPhaseAction(Hundreds))); // → Evening (Oppress 3 bãi = +2 VP)

        Assert.Equal(LordOfTheHundredsLogic.OppressVictoryPoints[3], engine.State.Hundreds.VictoryPoints);
        Assert.Equal(2, engine.State.Hundreds.VictoryPoints);
    }
}

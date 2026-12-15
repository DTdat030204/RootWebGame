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

        // Khi Hoard giữ cả 6 trang bị gắn với 6 thẻ Mood (Tea, Hammer, Bag, Boot, Sword, Crossbow),
        // cả 6 Mood đó đều bị khoá; Stubborn vừa dùng lượt trước nên chỉ còn Lavish mở!
        engine.State.Hundreds.Items.AddRange(new[]
        {
            ItemType.Tea, ItemType.Hammer, ItemType.Bag, ItemType.Boot, ItemType.Sword, ItemType.Crossbow
        });
        Assert.True(engine.TryApply(new EndPhaseAction(Hundreds)));
        Assert.True(engine.TryApply(new EndPhaseAction(Cat)));
        Assert.True(engine.TryApply(new EndPhaseAction(Duchy)));

        var available = MoodStateMachine.GetAvailableMoods(engine.State.Hundreds);
        Assert.Single(available);
        Assert.Equal(MoodType.Lavish, available[0]);
        Assert.False(engine.TryApply(new SelectMoodAction(Hundreds, MoodType.Stubborn)).Success);
        Assert.True(engine.TryApply(new SelectMoodAction(Hundreds, MoodType.Lavish)).Success);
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

    [Fact]
    public void Looters_DealsNoRolledHits_AndStealsChosenDefenderItem_WhenHundredsRuleAfterBattle()
    {
        var (engine, map) = CreateHundredsAtClearing1((3, 0));
        map.Get(1).With(Cat, 1);
        engine.State.Marquise.Items.Add(ItemType.Tea);
        engine.State.Marquise.Items.Add(ItemType.Coin);
        engine.State.ManualPhaseFlow = true;

        Assert.True(engine.TryApply(new SelectMoodAction(Hundreds, MoodType.Stubborn)));
        Assert.True(engine.TryApply(new EndPhaseAction(Hundreds))); // Birdsong → Daylight (CraftWindow)
        Assert.True(engine.State.IsInCraftWindow);
        Assert.Equal(PhaseAdvanceVisual.ContinueOrEndTurn, engine.GetAdvanceButtonVisual());
        Assert.True(engine.TryApply(new EndPhaseAction(Hundreds))); // Daylight (CraftWindow) → Daylight (Main)
        Assert.False(engine.State.IsInCraftWindow);
        Assert.Equal(PhaseAdvanceVisual.ToEvening, engine.GetAdvanceButtonVisual());

        // Mở giao tranh tại bãi 1: Mèo đang có trang bị nên tạm dừng hỏi "Loot the Defender?" (Hình 5)
        Assert.True(engine.TryApply(new BattleAction(Hundreds, 1, Cat)));
        Assert.NotNull(engine.State.PendingCombat);
        Assert.Equal(CombatStage.AttackerDeclareLooters, engine.State.PendingCombat!.Stage);

        // Chọn Yes và nhắm cướp Coin: xúc xắc 3 không gây rolled hit nào lên quân Mèo, nhưng Chuột Lửa vẫn Rule bãi 1 nên cướp được Coin vào ProwessHoard!
        Assert.True(engine.TryApply(new RespondCombatAction(Hundreds, DeclareLooters: true, TargetLootItem: ItemType.Coin)));
        Assert.Null(engine.State.PendingCombat);
        Assert.Equal(1, map.Get(1).Warriors[Cat]); // Không nhận rolled hit nào
        Assert.DoesNotContain(ItemType.Coin, engine.State.Marquise.Items);
        Assert.Contains(ItemType.Coin, engine.State.Hundreds.ProwessHoard);
        Assert.Equal(2, engine.State.Hundreds.Prowess);
    }

    [Fact]
    public void EveningIncite_AllowsUnlimitedPlacementsWithMatchingCards_AndRequiresHundredsWarriors()
    {
        var (engine, map) = CreateHundredsAtClearing1();
        map.Get(2).With(Hundreds, 1); // Bãi 2 (Rabbit): có 1 quân Chuột
        engine.State.ManualPhaseFlow = true;

        Assert.True(engine.TryApply(new SelectMoodAction(Hundreds, MoodType.Relentless)));
        Assert.True(engine.TryApply(new EndPhaseAction(Hundreds))); // → Daylight (CraftWindow)
        Assert.True(engine.TryApply(new EndPhaseAction(Hundreds))); // → Daylight (Main)
        // Đặt Stronghold vào Bãi 3 sau bước tuyển quân Birdsong để Bãi 3 chỉ có nhà, KHÔNG có quân Chuột hay Warlord
        map.Get(3).Buildings.Add(new Building(Hundreds, BuildingType.Stronghold));
        Assert.True(engine.TryApply(new EndPhaseAction(Hundreds))); // → Evening (dừng ở Hoàng hôn để thực hiện Incite!)
        Assert.Equal(TurnPhase.Evening, engine.CurrentPhase);

        var foxCard = new Card(3101, Suit.Fox, "Fox Incite");
        var rabbitCard = new Card(3102, Suit.Rabbit, "Rabbit Incite");
        var birdCard = new Card(3103, Suit.Bird, "Bird Incite");
        engine.State.Hundreds.Hand.Clear();
        engine.State.Hundreds.Hand.AddRange(new[] { foxCard, rabbitCard, birdCard });

        // Đặt liên tiếp 2 token Mob ở Bãi 1 (có Warlord + quân) và Bãi 2 (có 1 quân Chuột) trong cùng pha Evening
        Assert.True(engine.TryApply(new InciteMobAction(Hundreds, 1, foxCard.Id)).Success);
        Assert.True(engine.TryApply(new InciteMobAction(Hundreds, 2, rabbitCard.Id)).Success);
        Assert.True(map.Get(1).HasToken(Hundreds, TokenType.Mob));
        Assert.True(map.Get(2).HasToken(Hundreds, TokenType.Mob));

        // Không được đặt thêm Mob vào Bãi 1 đã có Mob, và không được đặt vào Bãi 3 không có quân Chuột/Warlord
        Assert.False(engine.TryApply(new InciteMobAction(Hundreds, 1, birdCard.Id)).Success);
        Assert.False(engine.TryApply(new InciteMobAction(Hundreds, 3, birdCard.Id)).Success);
    }

    [Fact]
    public void ItemSupply_BlocksOtherFactionsFromCraftingDepletedItem()
    {
        var map = TestMapFactory.Line(3);
        map.Get(1).HasWarlord = true;
        map.Get(1).With(Hundreds, 2, BuildingType.Stronghold);
        map.Get(2).With(Cat, 2, BuildingType.Workshop);

        var engine = new GameEngine(
            map,
            firstPlayer: Hundreds,
            seed: 99,
            activeFactions: new[] { Hundreds, Cat });
        engine.State.Hundreds.WarlordClearingId = 1;
        engine.State.Hundreds.StrongholdsPlaced = 1;

        // Crossbow chỉ có đúng 1 cái trong kho chung (GameState.GetInitialItemSupply(Crossbow) == 1)
        Assert.Equal(1, engine.State.ItemSupply[ItemType.Crossbow]);

        var crossbowCard1 = new Card(8, Suit.Bird, "Crossbow", ItemType.Crossbow, Suit.Fox, 1, 1);
        var crossbowCard2 = new Card(45, Suit.Mouse, "Crossbow", ItemType.Crossbow, Suit.Rabbit, 1, 1);

        Assert.True(engine.TryApply(new SelectMoodAction(Hundreds, MoodType.Relentless)));
        Assert.True(engine.TryApply(new EndPhaseAction(Hundreds))); // → Daylight của Chuột Lửa

        engine.State.Hundreds.Hand.Add(crossbowCard1);
        Assert.True(engine.TryApply(new CraftAction(Hundreds, crossbowCard1.Id)).Success);
        Assert.Equal(0, engine.State.ItemSupply[ItemType.Crossbow]);

        // Qua lượt Mèo: kho chung đã hết Crossbow (0 cái) nên Mèo KHÔNG thể craft ra Crossbow nữa!
        Assert.True(engine.TryApply(new EndPhaseAction(Hundreds)));
        Assert.Equal(Cat, engine.CurrentTurn);
        engine.State.Marquise.Hand.Add(crossbowCard2);
        var failedCraft = engine.TryApply(new CraftAction(Cat, crossbowCard2.Id));
        Assert.False(failedCraft.Success);
        Assert.DoesNotContain(ItemType.Crossbow, engine.State.Marquise.Items);
    }

    [Fact]
    public void ContemptForTrade_AllowsChoosingScoreVpInsteadOfHoard()
    {
        var (engine, _) = CreateHundredsAtClearing1();
        var hundreds = engine.State.Hundreds;

        Assert.True(engine.TryApply(new SelectMoodAction(Hundreds, MoodType.Relentless)));
        Assert.True(engine.TryApply(new EndPhaseAction(Hundreds))); // → Daylight

        var swordCard = new Card(19, Suit.Fox, "Foxfolk Steel", ItemType.Sword, Suit.Fox, 1, 2);
        hundreds.Hand.Add(swordCard);

        Assert.True(engine.TryApply(new CraftAction(Hundreds, swordCard.Id, TakePointsInsteadOfHoard: true)).Success);
        Assert.Equal(2, hundreds.VictoryPoints);
        Assert.Empty(hundreds.Items);
        Assert.Empty(hundreds.ProwessHoard);
        Assert.Equal(1, hundreds.Prowess);
        Assert.Equal(1, engine.State.ItemSupply[ItemType.Sword]);
    }

    [Fact]
    public void ManualPhaseFlow_EnforcesFactionSpecificCraftWindows_AndAdvanceButtonVisuals()
    {
        var map = TestMapFactory.Line(4);
        map.Get(1).With(FactionId.CorvidConspiracy, 2);
        map.Get(1).Plots.Add(new PlotToken(PlotType.Extortion, false));
        map.Get(2).With(Cat, 2, BuildingType.Workshop);
        map.Get(3).With(FactionId.UndergroundDuchy, 2, BuildingType.Market);

        var state = new GameState(map) { ManualPhaseFlow = true };
        var engine = new GameEngine(
            state,
            firstPlayer: FactionId.CorvidConspiracy,
            seed: 123,
            activeFactions: new[] { FactionId.CorvidConspiracy, Cat, FactionId.UndergroundDuchy });

        // 1. Quạ (Corvid Conspiracy): Birdsong gồm CraftWindow (ContinueOrEndTurn) → Flip (ContinueOrEndTurn) → Recruit (ToDaylight)
        Assert.Equal(FactionId.CorvidConspiracy, engine.CurrentTurn);
        Assert.Equal(TurnPhase.Birdsong, engine.CurrentPhase);
        Assert.True(engine.State.IsInCraftWindow);
        Assert.Equal(PhaseAdvanceVisual.ContinueOrEndTurn, engine.GetAdvanceButtonVisual());

        var corvidBoot = new Card(5001, Suit.Fox, "Fox Boot", ItemType.Boot, Suit.Fox, 1, 1);
        engine.State.Corvid.Hand.Add(corvidBoot);
        Assert.Contains(corvidBoot.Id, Root.Core.Rules.CraftResolver.GetCraftableCardIdsNow(engine, FactionId.CorvidConspiracy));
        Assert.True(engine.TryApply(new CraftAction(FactionId.CorvidConspiracy, corvidBoot.Id)).Success);

        Assert.True(engine.TryApply(new EndPhaseAction(FactionId.CorvidConspiracy)).Success); // Birdsong CraftWindow → CorvidFlip
        Assert.Equal(TurnPhase.Birdsong, engine.CurrentPhase);
        Assert.Equal(TurnSubStep.CorvidFlip, engine.State.CurrentSubStep);
        Assert.Equal(PhaseAdvanceVisual.ContinueOrEndTurn, engine.GetAdvanceButtonVisual());

        Assert.True(engine.TryApply(new EndPhaseAction(FactionId.CorvidConspiracy)).Success); // Birdsong CorvidFlip → CorvidRecruit
        Assert.Equal(TurnPhase.Birdsong, engine.CurrentPhase);
        Assert.Equal(TurnSubStep.CorvidRecruit, engine.State.CurrentSubStep);
        Assert.Equal(PhaseAdvanceVisual.ToDaylight, engine.GetAdvanceButtonVisual());

        Assert.True(engine.TryApply(new EndPhaseAction(FactionId.CorvidConspiracy)).Success); // Birdsong CorvidRecruit → Daylight (Main)
        Assert.Equal(TurnPhase.Daylight, engine.CurrentPhase);
        Assert.False(engine.State.IsInCraftWindow);
        Assert.Equal(PhaseAdvanceVisual.ToEvening, engine.GetAdvanceButtonVisual());
        Assert.True(engine.TryApply(new EndPhaseAction(FactionId.CorvidConspiracy)).Success); // → Evening
        Assert.True(engine.TryApply(new EndPhaseAction(FactionId.CorvidConspiracy)).Success); // → Lượt Mèo

        // 2. Mèo (Marquise de Cat): Birdsong (ToDaylight) → Đầu Daylight là CraftWindow (ContinueOrEndTurn) → Daylight Main (ToEvening)
        Assert.Equal(Cat, engine.CurrentTurn);
        Assert.Equal(TurnPhase.Birdsong, engine.CurrentPhase);
        Assert.False(engine.State.IsInCraftWindow);
        Assert.Equal(PhaseAdvanceVisual.ToDaylight, engine.GetAdvanceButtonVisual());

        Assert.True(engine.TryApply(new EndPhaseAction(Cat)).Success); // → Đầu Daylight (CraftWindow)
        Assert.Equal(TurnPhase.Daylight, engine.CurrentPhase);
        Assert.True(engine.State.IsInCraftWindow);
        Assert.Equal(PhaseAdvanceVisual.ContinueOrEndTurn, engine.GetAdvanceButtonVisual());
        // Khi đang ở CraftWindow, không được đi các hành động thường trước khi bấm Tiếp tục
        Assert.False(engine.TryApply(new MoveAction(Cat, 2, 1, 1)).Success);

        Assert.True(engine.TryApply(new EndPhaseAction(Cat)).Success); // → Daylight (Main)
        Assert.Equal(TurnPhase.Daylight, engine.CurrentPhase);
        Assert.False(engine.State.IsInCraftWindow);
        Assert.Equal(PhaseAdvanceVisual.ToEvening, engine.GetAdvanceButtonVisual());
        Assert.True(engine.TryApply(new MoveAction(Cat, 2, 1, 1)).Success);

        Assert.True(engine.TryApply(new EndPhaseAction(Cat)).Success); // → Evening
        Assert.True(engine.TryApply(new EndPhaseAction(Cat)).Success); // → Lượt Chuột Chũi

        // 3. Chuột Chũi (Underground Duchy): Đầu Daylight là Main (ContinueOrEndTurn) → Cuối Daylight mới vào CraftWindow (ToEvening)
        Assert.Equal(FactionId.UndergroundDuchy, engine.CurrentTurn);
        Assert.True(engine.TryApply(new EndPhaseAction(FactionId.UndergroundDuchy)).Success); // Birdsong → Daylight (Main)
        Assert.Equal(TurnPhase.Daylight, engine.CurrentPhase);
        Assert.False(engine.State.IsInCraftWindow);
        Assert.Equal(PhaseAdvanceVisual.ContinueOrEndTurn, engine.GetAdvanceButtonVisual());

        var duchyTea = new Card(5002, Suit.Mouse, "Mouse Tea", ItemType.Tea, Suit.Mouse, 1, 2);
        engine.State.Duchy.Hand.Add(duchyTea);
        Assert.False(engine.TryApply(new CraftAction(FactionId.UndergroundDuchy, duchyTea.Id)).Success); // Chưa tới giai đoạn Craft của Chuột Chũi

        Assert.True(engine.TryApply(new EndPhaseAction(FactionId.UndergroundDuchy)).Success); // Daylight (Main) → Cuối Daylight (CraftWindow)
        Assert.Equal(TurnPhase.Daylight, engine.CurrentPhase);
        Assert.True(engine.State.IsInCraftWindow);
        Assert.Equal(PhaseAdvanceVisual.ToEvening, engine.GetAdvanceButtonVisual()); // Hoạt động cuối trước Evening → act_to_evening!
        Assert.True(engine.TryApply(new CraftAction(FactionId.UndergroundDuchy, duchyTea.Id)).Success);

        Assert.True(engine.TryApply(new EndPhaseAction(FactionId.UndergroundDuchy)).Success); // CraftWindow → Evening
        Assert.Equal(TurnPhase.Evening, engine.CurrentPhase);
    }

    [Fact]
    public void FeedbackPopups_RecordVictoryPoints_SawmillWood_AndCardDraws()
    {
        var map = TestMapFactory.Line(3);
        map.Get(1).With(Cat, 3, BuildingType.Sawmill);
        map.Get(2).With(FactionId.EyrieDynasty, 3, BuildingType.Roost);

        var engine = new GameEngine(
            map,
            firstPlayer: Cat,
            seed: 55,
            activeFactions: new[] { Cat, FactionId.EyrieDynasty });
        engine.State.Marquise.BuildingsPlaced[BuildingType.Sawmill] = 1;
        engine.State.Marquise.BuildingsPlaced[BuildingType.Workshop] = 1;
        engine.State.Eyrie.RoostsPlaced = 1;

        // Birdsong của Mèo đã sinh gỗ từ Sawmill ở bãi 1 → có popup WoodProduced tại bãi 1 (onSawmill: true)
        Assert.Contains(engine.State.RecentFeedbackPopups, p =>
            p.Kind == FeedbackPopupKind.WoodProduced &&
            p.Faction == Cat &&
            p.ClearingId == 1 &&
            p.OnSawmill &&
            p.Amount == 1);

        // Mèo xây Workshop đầu tiên (+2 VP) tại bãi 1 → có popup VictoryPoints tại bãi 1
        Assert.True(engine.TryApply(new BuildAction(Cat, 1, BuildingType.Workshop)).Success);
        Assert.Contains(engine.State.RecentFeedbackPopups, p =>
            p.Kind == FeedbackPopupKind.VictoryPoints &&
            p.Faction == Cat &&
            p.ClearingId == 1 &&
            p.Amount == 2);

        // Kết thúc lượt Mèo → rút bài Evening tạo popup CardsDrawn + log rút bài
        Assert.True(engine.TryApply(new EndPhaseAction(Cat)).Success);
        Assert.Contains(engine.State.RecentFeedbackPopups, p =>
            p.Kind == FeedbackPopupKind.CardsDrawn &&
            p.Faction == Cat &&
            p.Amount >= 1);
    }
}

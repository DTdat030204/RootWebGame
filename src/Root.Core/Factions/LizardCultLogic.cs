using Root.Core.Enums;
using Root.Core.Models;
using Root.Core.Rules;

namespace Root.Core.Factions;

/// <summary>
/// Luật phe Tộc Thằn Lằn (Lizard Cult):
/// <list type="bullet">
/// <item>Nội tại Gardens Rule (bãi có Garden tự động thuộc quyền kiểm soát của Thằn Lằn) và Pilgrims (chỉ di chuyển/tấn công qua Crusade).</item>
/// <item>Birdsong: cập nhật OutcastSuit và HatedOutcast dựa trên chất chiếm đa số trong chồng bài LostSouls, xả LostSouls sang DiscardPile, phát OutcastChangedEvent.</item>
/// <item>Conspiracies (tốn Acolytes tại bãi khớp OutcastSuit, giảm 1 Acolyte khi IsHatedOutcast): Crusade, Convert, Sanctify.</item>
/// <item>Hand Rituals (Daylight): Build Garden (lộ bài đúng chất), Recruit (lộ bài đúng chất), Sacrifice (lộ bài Bird → +1 Acolyte),
/// ScoreGardens (bỏ bài đúng chất ghi điểm theo số Garden chất đó), và Craft bằng các Garden khớp OutcastSuit.</item>
/// <item>Phản ứng bị tấn công: lính tử trận phòng thủ thành Acolytes (Revenge, +1 tử đạo nếu ở bãi HatedOutcast);
/// mất Garden bị mất 1 lá bài trên tay (Fear of the Faithful, +1 Acolyte nếu ở bãi HatedOutcast).</item>
/// </list>
/// </summary>
public sealed class LizardCultLogic : IFactionLogic
{
    public const int StartingWarriors = 25;

    /// <summary>Bảng điểm Score Gardens theo số Garden của chất đó đang có trên bàn (0..5 Garden).</summary>
    public static readonly int[] GardenVictoryPoints = { 0, 0, 2, 2, 3, 4 };

    private static readonly Suit[] ClearingSuits = { Suit.Fox, Suit.Rabbit, Suit.Mouse };

    public FactionId Id => FactionId.LizardCult;

    public FactionState CreateState() => new LizardState { WarriorSupply = StartingWarriors };

    public bool OnBirdsong(GameEngine engine)
    {
        var lizard = engine.State.Lizard;
        UpdateOutcastFromLostSouls(engine, lizard);
        lizard.RevealedCardIds.Clear();
        lizard.ScoredSuitsThisTurn.Clear();
        return !engine.State.ManualPhaseFlow; // ManualPhaseFlow: dừng ở Birdsong để chọn Outcast đầu & Conspiracies.
    }

    public void OnDaylight(GameEngine engine) { }

    public ActionResult TryExecute(GameEngine engine, GameAction action)
    {
        var lizard = engine.State.Lizard;
        var phase = engine.State.CurrentPhase;

        if (phase == TurnPhase.Birdsong)
        {
            return action switch
            {
                SelectInitialOutcastAction init => SelectInitialOutcast(engine, lizard, init.OutcastSuit),
                CrusadeAction c => Crusade(engine, lizard, c),
                ConvertAction c => Convert(engine, lizard, c),
                SanctifyAction s => Sanctify(engine, lizard, s),
                _ => ActionResult.Fail("Birdsong của Tộc Thằn Lằn chỉ thực hiện Conspiracies (Crusade, Convert, Sanctify).")
            };
        }

        if (phase == TurnPhase.Evening)
        {
            return action switch
            {
                CraftAction c => CraftResolver.TryCraft(engine, Id, c.CardId),
                _ => ActionResult.Fail("Evening của Tộc Thằn Lằn chỉ thực hiện Chế tạo (Craft) bằng các Garden khớp Outcast.")
            };
        }

        if (phase != TurnPhase.Daylight)
            return ActionResult.Fail("Pha hiện tại không hợp lệ.");

        return action switch
        {
            CraftAction c when !engine.State.ManualPhaseFlow => CraftResolver.TryCraft(engine, Id, c.CardId),
            CrusadeAction c when !engine.State.ManualPhaseFlow => Crusade(engine, lizard, c),
            ConvertAction c when !engine.State.ManualPhaseFlow => Convert(engine, lizard, c),
            SanctifyAction s when !engine.State.ManualPhaseFlow => Sanctify(engine, lizard, s),
            BuildAction b => BuildGarden(engine, lizard, b),
            RecruitAction r => Recruit(engine, lizard, r),
            SacrificeAction s => Sacrifice(engine, lizard, s),
            ScoreGardensAction s => ScoreGardens(engine, lizard, s),
            MoveAction or BattleAction => ActionResult.Fail(
                "Tộc Thằn Lằn (Pilgrims) không di chuyển hay tấn công thường — hãy dùng nghi thức Crusade tại bãi Outcast."),
            _ => ActionResult.Fail($"Tộc Thằn Lằn không hỗ trợ hành động {action.GetType().Name}.")
        };
    }

    public ActionResult TryEndPhase(GameEngine engine)
    {
        var lizard = engine.State.Lizard;
        if (engine.State.ManualPhaseFlow &&
            engine.State.CurrentPhase == TurnPhase.Birdsong &&
            !lizard.InitialOutcastChosen)
        {
            return ActionResult.Fail("Hãy chọn chất Outcast khởi đầu cho Tộc Thằn Lằn trước khi chuyển sang Daylight.");
        }
        if (engine.State.CurrentPhase == TurnPhase.Daylight)
        {
            lizard.RevealedCardIds.Clear();
        }
        return ActionResult.Ok();
    }

    private ActionResult SelectInitialOutcast(GameEngine engine, LizardState lizard, Suit suit)
    {
        if (lizard.InitialOutcastChosen)
            return ActionResult.Fail("Đã chọn Outcast khởi đầu rồi.");
        if (suit == Suit.Bird)
            return ActionResult.Fail("Outcast chỉ có thể là Cáo (Fox), Thỏ (Rabbit) hoặc Chuột (Mouse).");

        var prevSuit = lizard.OutcastSuit;
        bool prevHated = lizard.IsHatedOutcast;
        lizard.OutcastSuit = suit;
        lizard.IsHatedOutcast = false;
        lizard.InitialOutcastChosen = true;
        engine.AddLog($"🦎 Tộc Thằn Lằn: chọn chất Outcast khởi đầu là {suit}.");
        engine.PublishEvent(new OutcastChangedEvent(prevSuit, prevHated, suit, false));
        return ActionResult.Ok();
    }

    public void OnEvening(GameEngine engine)
    {
        var lizard = engine.State.Lizard;
        lizard.RevealedCardIds.Clear();
        int bonusDraw = lizard.GardensPlaced.Values.Count(g => g >= 2);
        engine.DrawCards(Id, 1 + bonusDraw);
    }

    // ---------------------------------------------------------------- Birdsong: Outcast & Hated Outcast

    public static int GetConspiracyCost(LizardState lizard, int baseCost) =>
        Math.Max(1, baseCost - (lizard.IsHatedOutcast ? 1 : 0));

    private void UpdateOutcastFromLostSouls(GameEngine engine, LizardState lizard)
    {
        // Lượt đầu tiên trước khi chọn Outcast khởi đầu thì chưa xét Lost Souls;
        // từ lượt sau trở đi, nếu LostSouls trống (không có bài bỏ) ⇒ hoà 0-0-0 ⇒ lật sang Hated Outcast.
        if (lizard.LostSouls.Count == 0 && !lizard.InitialOutcastChosen) return;

        var prevSuit = lizard.OutcastSuit;
        bool prevHated = lizard.IsHatedOutcast;

        var counts = ClearingSuits.ToDictionary(
            s => s,
            s => lizard.LostSouls.Count(c => c.Suit == s));

        int maxCount = counts.Values.Max();
        if (maxCount == 0)
        {
            // Chỉ toàn bài Bird trong LostSouls ⇒ không đổi chất, lật sang Hated Outcast.
            lizard.IsHatedOutcast = true;
        }
        else
        {
            var winners = ClearingSuits.Where(s => counts[s] == maxCount).ToList();
            if (winners.Count == 1)
            {
                var nextSuit = winners[0];
                if (nextSuit == lizard.OutcastSuit)
                {
                    lizard.IsHatedOutcast = true;
                }
                else
                {
                    lizard.OutcastSuit = nextSuit;
                    lizard.IsHatedOutcast = false;
                }
            }
            else
            {
                // Hoà số lượng chất cao nhất ⇒ giữ nguyên OutcastSuit và chuyển sang Hated Outcast.
                lizard.IsHatedOutcast = true;
            }
        }

        // Xả toàn bộ LostSouls về chồng bài bỏ chung.
        engine.State.DiscardPile.AddRange(lizard.LostSouls);
        lizard.LostSouls.Clear();

        if (lizard.OutcastSuit != prevSuit || lizard.IsHatedOutcast != prevHated)
        {
            string hatedTag = lizard.IsHatedOutcast ? " (HATED)" : "";
            engine.AddLog($"Tộc Thằn Lằn: Outcast chuyển sang {lizard.OutcastSuit}{hatedTag}.");
            engine.PublishEvent(new OutcastChangedEvent(prevSuit, prevHated, lizard.OutcastSuit, lizard.IsHatedOutcast));
        }
    }

    // ---------------------------------------------------------------- Outcast Conspiracies (Acolytes)

    private ActionResult Crusade(GameEngine engine, LizardState lizard, CrusadeAction c)
    {
        int cost = GetConspiracyCost(lizard, baseCost: 2);
        if (lizard.Acolytes < cost)
            return ActionResult.Fail($"Crusade cần {cost} Acolytes (hiện có {lizard.Acolytes}).");
        if (!engine.Board.TryGet(c.FromClearingId, out var from))
            return ActionResult.Fail("Bãi xuất phát không tồn tại.");
        if (from.Suit != lizard.OutcastSuit)
            return ActionResult.Fail($"Crusade chỉ khởi phát từ bãi thuộc OutcastSuit ({lizard.OutcastSuit}).");
        if (from.Warriors[Id] <= 0)
            return ActionResult.Fail("Cần có chiến binh Thằn Lằn tại bãi Outcast để thực hiện Crusade.");
        if (!c.MoveToClearingId.HasValue && !c.BattleDefender.HasValue)
            return ActionResult.Fail("Crusade phải thực hiện ít nhất Move hoặc Battle.");

        if (c.MoveToClearingId is int toId)
        {
            if (!engine.Board.TryGet(toId, out var to))
                return ActionResult.Fail("Bãi đích không tồn tại.");

            int moveCount = c.MoveCount > 0 ? c.MoveCount : from.Warriors[Id];
            var moveCheck = engine.Board.CanMove(Id, from.Id, to.Id, moveCount);
            if (!moveCheck) return moveCheck;

            if (c.BattleDefender is FactionId defAfterMove)
            {
                if (defAfterMove == Id) return ActionResult.Fail("Không thể tự tấn công chính mình.");
                if (!to.HasAnyPiece(defAfterMove))
                    return ActionResult.Fail("Phe phòng thủ không có quân cờ tại bãi đích của Crusade.");
            }

            lizard.Acolytes -= cost;
            engine.ExecuteMove(Id, from.Id, to.Id, moveCount);
            if (c.BattleDefender is FactionId defender)
                engine.ResolveBattle(Id, to.Id, defender);

            engine.PublishEvent(new LizardRitualPerformedEvent("Crusade", to.Id, cost, 0));
            return ActionResult.Ok();
        }
        else
        {
            var defender = c.BattleDefender!.Value;
            var battleCheck = BattleResolver.Validate(engine.State, Id, from.Id, defender);
            if (!battleCheck) return battleCheck;

            lizard.Acolytes -= cost;
            engine.ResolveBattle(Id, from.Id, defender);
            engine.PublishEvent(new LizardRitualPerformedEvent("Crusade", from.Id, cost, 0));
            return ActionResult.Ok();
        }
    }

    private ActionResult Convert(GameEngine engine, LizardState lizard, ConvertAction a)
    {
        int cost = GetConspiracyCost(lizard, baseCost: 2);
        if (lizard.Acolytes < cost)
            return ActionResult.Fail($"Convert cần {cost} Acolytes (hiện có {lizard.Acolytes}).");
        if (a.TargetEnemy == Id)
            return ActionResult.Fail("Không thể tự Convert quân mình.");
        if (!engine.Board.TryGet(a.ClearingId, out var c))
            return ActionResult.Fail("Bãi trống không tồn tại.");
        if (c.Suit != lizard.OutcastSuit)
            return ActionResult.Fail($"Convert chỉ thực hiện được tại bãi thuộc OutcastSuit ({lizard.OutcastSuit}).");
        if (c.IsLockedBySnareFor(Id))
            return ActionResult.Fail("Bãi trống đang có Snare của Tộc Quạ — không thể đặt quân mới.");
        if (c.Warriors[a.TargetEnemy] <= 0)
            return ActionResult.Fail("Phe mục tiêu không có quân lính thường tại bãi này để Convert.");
        if (lizard.WarriorSupply <= 0)
            return ActionResult.Fail("Kho quân Thằn Lằn đã cạn.");

        lizard.Acolytes -= cost;
        c.Warriors[a.TargetEnemy]--;
        engine.State.Factions[a.TargetEnemy].WarriorSupply++;

        c.Warriors[Id]++;
        lizard.WarriorSupply--;

        engine.State.RecordFeedbackPopup(
            FeedbackPopupKind.LizardConvert,
            Id,
            1,
            $"Convert +1 quân tại Bãi #{c.Id}",
            c.Id);
        engine.AddLog($"Tộc Thằn Lằn (Convert): cải đạo 1 quân {a.TargetEnemy} thành quân Thằn Lằn tại bãi {c.Id} (−{cost} Acolytes).");
        engine.PublishEvent(new LizardRitualPerformedEvent("Convert", c.Id, cost, 0));
        return ActionResult.Ok();
    }

    private ActionResult Sanctify(GameEngine engine, LizardState lizard, SanctifyAction s)
    {
        int cost = GetConspiracyCost(lizard, baseCost: 3);
        if (lizard.Acolytes < cost)
            return ActionResult.Fail($"Sanctify cần {cost} Acolytes (hiện có {lizard.Acolytes}).");
        if (s.TargetEnemy == Id)
            return ActionResult.Fail("Không thể Sanctify công trình của chính mình.");
        if (!engine.Board.TryGet(s.ClearingId, out var c))
            return ActionResult.Fail("Bãi trống không tồn tại.");
        if (c.Suit != lizard.OutcastSuit)
            return ActionResult.Fail($"Sanctify chỉ thực hiện được tại bãi thuộc OutcastSuit ({lizard.OutcastSuit}).");
        if (c.IsLockedBySnareFor(Id))
            return ActionResult.Fail("Bãi trống đang có Snare của Tộc Quạ — không thể đặt Garden.");
        if (lizard.GardensPlaced[c.Suit] >= LizardState.MaxGardensPerSuit)
            return ActionResult.Fail($"Đã xây hết {LizardState.MaxGardensPerSuit} Garden chất {c.Suit}.");

        var enemyBuilding = c.Buildings.FirstOrDefault(b => b.Owner == s.TargetEnemy);
        if (enemyBuilding is null)
            return ActionResult.Fail("Phe mục tiêu không có công trình nào tại bãi trống này để Sanctify.");

        lizard.Acolytes -= cost;
        PieceRemoval.DestroyBuilding(engine.State, c, enemyBuilding, engine.PublishEvent);
        engine.AwardVictoryPoints(Id, 1, $"Sanctify tại Bãi #{c.Id}", c.Id); // Phá công trình địch ghi +1 VP

        c.Buildings.Add(new Building(Id, BuildingType.Garden));
        lizard.GardensPlaced[c.Suit]++;

        engine.AddLog($"Tộc Thằn Lằn (Sanctify): thánh hoá {enemyBuilding.Type} của {s.TargetEnemy} tại bãi {c.Id} thành Garden (+1 VP, −{cost} Acolytes).");
        engine.PublishEvent(new LizardRitualPerformedEvent("Sanctify", c.Id, cost, 1));
        return ActionResult.Ok();
    }

    // ---------------------------------------------------------------- Daylight Hand Rituals

    private ActionResult BuildGarden(GameEngine engine, LizardState lizard, BuildAction b)
    {
        if (b.Building != BuildingType.Garden)
            return ActionResult.Fail("Tộc Thằn Lằn chỉ xây công trình Garden.");
        if (!engine.Board.TryGet(b.ClearingId, out var c))
            return ActionResult.Fail("Bãi trống không tồn tại.");
        if (c.IsLockedBySnareFor(Id))
            return ActionResult.Fail("Bãi trống đang bị khoá bởi Snare của Tộc Quạ.");
        if (!engine.Board.Rules(Id, c.Id))
            return ActionResult.Fail("Phải kiểm soát bãi trống để xây Garden.");
        if (c.FreeSlots <= 0)
            return ActionResult.Fail("Bãi trống không còn ô xây.");
        if (lizard.GardensPlaced[c.Suit] >= LizardState.MaxGardensPerSuit)
            return ActionResult.Fail($"Đã xây tối đa {LizardState.MaxGardensPerSuit} Garden chất {c.Suit}.");

        // Luật Thằn Lằn: bài Bird KHÔNG phải wild cho các nghi thức lộ bài theo chất!
        var card = b.CardId.HasValue
            ? lizard.Hand.FirstOrDefault(x => x.Id == b.CardId.Value && !lizard.RevealedCardIds.Contains(x.Id) && x.Suit == c.Suit)
            : lizard.Hand.FirstOrDefault(x => !lizard.RevealedCardIds.Contains(x.Id) && x.Suit == c.Suit);
        if (card is null)
            return ActionResult.Fail($"Cần lộ 1 lá bài đúng chất {c.Suit} (không dùng bài Bird) chưa lộ trong lượt để xây Garden.");

        lizard.RevealedCardIds.Add(card.Id);
        c.Buildings.Add(new Building(Id, BuildingType.Garden));
        lizard.GardensPlaced[c.Suit]++;

        engine.AddLog($"Tộc Thằn Lằn: lộ {card.Name} xây Garden ({c.Suit}) tại bãi {c.Id}.");
        engine.PublishEvent(new PublicRevealEvent(engine.State.AnnouncePublicCard(Id, card, PublicRevealKind.CardRevealed, $"Lộ bài xây Garden tại bãi #{c.Id}")));
        engine.PublishEvent(new LizardRitualPerformedEvent("BuildGarden", c.Id, 0, 0));
        return ActionResult.Ok();
    }

    private ActionResult Recruit(GameEngine engine, LizardState lizard, RecruitAction r)
    {
        if (!r.ClearingId.HasValue || !engine.Board.TryGet(r.ClearingId.Value, out var c))
            return ActionResult.Fail("Tộc Thằn Lằn phải chọn 1 bãi trống cụ thể để Recruit.");
        if (c.IsLockedBySnareFor(Id))
            return ActionResult.Fail("Bãi trống đang bị khoá bởi Snare của Tộc Quạ.");
        if (lizard.WarriorSupply <= 0)
            return ActionResult.Fail("Kho quân Thằn Lằn đã hết.");

        var card = r.CardId.HasValue
            ? lizard.Hand.FirstOrDefault(x => x.Id == r.CardId.Value && !lizard.RevealedCardIds.Contains(x.Id) && x.Suit == c.Suit)
            : lizard.Hand.FirstOrDefault(x => !lizard.RevealedCardIds.Contains(x.Id) && x.Suit == c.Suit);

        if (card is null)
            return ActionResult.Fail($"Cần lộ 1 lá bài đúng chất {c.Suit} (không dùng bài Bird) chưa lộ trong lượt để tuyển quân.");

        lizard.RevealedCardIds.Add(card.Id);
        c.Warriors[Id]++;
        lizard.WarriorSupply--;

        engine.State.RecordFeedbackPopup(FeedbackPopupKind.WarriorsRecruited, Id, 1, $"Tuyển +1 quân tại Bãi #{c.Id}", c.Id);
        engine.AddLog($"Tộc Thằn Lằn: lộ {card.Name} tuyển 1 quân tại bãi {c.Id} ({c.Suit}).");
        engine.PublishEvent(new PublicRevealEvent(engine.State.AnnouncePublicCard(Id, card, PublicRevealKind.CardRevealed, $"Lộ bài tuyển quân tại bãi #{c.Id}")));
        engine.PublishEvent(new LizardRitualPerformedEvent("Recruit", c.Id, 0, 0));
        return ActionResult.Ok();
    }

    private ActionResult Sacrifice(GameEngine engine, LizardState lizard, SacrificeAction s)
    {
        if (lizard.WarriorSupply <= 0)
            return ActionResult.Fail("Kho quân Thằn Lằn đã hết quân để hiến tế (Sacrifice).");

        var card = lizard.Hand.FirstOrDefault(x => x.Id == s.CardId && !lizard.RevealedCardIds.Contains(x.Id));
        if (card is null)
            return ActionResult.Fail("Lá bài không có trên tay hoặc đã được lộ trong lượt này.");
        if (card.Suit != Suit.Bird)
            return ActionResult.Fail("Nghi thức Sacrifice bắt buộc phải lộ 1 lá bài chất Bird.");

        lizard.RevealedCardIds.Add(card.Id);
        lizard.WarriorSupply--;
        lizard.Acolytes++;

        engine.AddLog($"Tộc Thằn Lằn (Sacrifice): lộ {card.Name} hiến tế 1 chiến binh sang hộp Acolytes (tổng {lizard.Acolytes}).");
        engine.PublishEvent(new PublicRevealEvent(engine.State.AnnouncePublicCard(Id, card, PublicRevealKind.LizardSacrifice, "Nghi thức Sacrifice (+1 Acolyte)")));
        engine.PublishEvent(new AcolytesGainedEvent(1, lizard.Acolytes, "Sacrifice"));
        engine.PublishEvent(new LizardRitualPerformedEvent("Sacrifice", null, 0, 0));
        return ActionResult.Ok();
    }

    private ActionResult ScoreGardens(GameEngine engine, LizardState lizard, ScoreGardensAction s)
    {
        var card = lizard.Hand.FirstOrDefault(x => x.Id == s.CardId && !lizard.RevealedCardIds.Contains(x.Id));
        if (card is null)
            return ActionResult.Fail("Lá bài không có trên tay hoặc đã được lộ trong lượt này.");
        if (card.Suit == Suit.Bird)
            return ActionResult.Fail("Không thể dùng bài Bird để thực hiện Score Gardens.");
        if (lizard.ScoredSuitsThisTurn.Contains(card.Suit))
            return ActionResult.Fail($"Đã ghi điểm Garden chất {card.Suit} trong lượt này rồi.");

        int gardens = lizard.GardensPlaced[card.Suit];
        int vp = GardenVictoryPoints[Math.Clamp(gardens, 0, GardenVictoryPoints.Length - 1)];
        if (vp <= 0)
            return ActionResult.Fail($"Cần ít nhất 2 Garden chất {card.Suit} trên bản đồ để ghi điểm.");

        lizard.Hand.Remove(card);
        engine.State.DiscardCard(card);
        lizard.ScoredSuitsThisTurn.Add(card.Suit);
        engine.AwardVictoryPoints(Id, vp, $"Score Gardens ({card.Suit})");

        engine.AddLog($"Tộc Thằn Lằn (Score Gardens): bỏ {card.Name} ghi +{vp} VP từ {gardens} Garden ({card.Suit}).");
        engine.PublishEvent(new PublicRevealEvent(engine.State.AnnouncePublicCard(Id, card, PublicRevealKind.CardPlayed, $"Score Gardens (+{vp} VP)")));
        engine.PublishEvent(new LizardRitualPerformedEvent("ScoreGardens", null, 0, vp));
        return ActionResult.Ok();
    }
}

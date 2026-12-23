using Root.Core.Enums;
using Root.Core.Models;
using Root.Core.Rules;

namespace Root.Core.Factions;

public sealed record EyrieLeaderInfo(
    EyrieLeader Leader,
    string Name,
    string EnglishRuleText,
    string VietnameseRuleText,
    DecreeColumn VizierColumn1,
    DecreeColumn VizierColumn2);

/// <summary>
/// Luật phe Chim (Eyrie Dynasties) với đầy đủ 4 vị Vua (Builder, Charismatic, Commander, Despot):
/// <list type="bullet">
/// <item>Birdsong: nếu chưa có Vua cầm quyền thì chọn 1 trong 4 Vua (nhận 2 Loyal Vizier tương ứng); thêm 1–2 lá vào Decree (tối đa 1 lá Bird). Nếu không còn Roost → dựng Roost + 3 quân.</item>
/// <item>Daylight: giải quyết Decree theo thứ tự Recruit → Move → Battle → Build; mỗi lá yêu cầu
/// bãi trống cùng chất (Bird = wild). Kết thúc Daylight khi Decree chưa xong ⇒ Turmoil &amp; thoái vị Vua.</item>
/// <item>Evening: ghi điểm theo số Roost trên bàn, rút bài.</item>
/// </list>
/// </summary>
public sealed class EyrieDynastyLogic : IFactionLogic
{
    public const int StartingWarriors = 20;

    /// <summary>Điểm Evening theo số Roost trên bàn (index = số Roost − 1).</summary>
    public static readonly int[] RoostVictoryPoints = { 0, 1, 2, 3, 4, 4, 5 };

    public static readonly IReadOnlyList<EyrieLeaderInfo> Leaders = new[]
    {
        new EyrieLeaderInfo(
            EyrieLeader.Builder,
            "Builder",
            "Whenever you craft, you ignore your Disdain for Trade.",
            "Khi chế tạo vật phẩm (Crafted Items), bỏ qua Disdain for Trade và ghi trọn vẹn điểm VP trên lá bài.",
            DecreeColumn.Recruit,
            DecreeColumn.Move),
        new EyrieLeaderInfo(
            EyrieLeader.Charismatic,
            "Charismatic",
            "Whenever you take a recruit action, you must place two warriors instead of one.",
            "Mỗi lần giải quyết 1 lá ở cột Recruit, bạn đặt 2 quân Chim thay vì 1 quân.",
            DecreeColumn.Recruit,
            DecreeColumn.Battle),
        new EyrieLeaderInfo(
            EyrieLeader.Commander,
            "Commander",
            "In battle as attacker, you deal an extra hit.",
            "Khi làm phe Tấn công (Attacker) trong giao tranh, bạn gây thêm +1 sát thương.",
            DecreeColumn.Move,
            DecreeColumn.Battle),
        new EyrieLeaderInfo(
            EyrieLeader.Despot,
            "Despot",
            "If you remove at least one enemy building or token in battle, score one point.",
            "Nếu bạn phá huỷ ít nhất 1 công trình hoặc token đối phương trong giao tranh, ghi thêm +1 điểm VP.",
            DecreeColumn.Move,
            DecreeColumn.Build)
    };

    public static EyrieLeaderInfo GetLeaderInfo(EyrieLeader leader) =>
        Leaders[(int)leader];

    public static void ApplyLeaderAndViziers(EyrieState eyrie, EyrieLeader leader, bool recordUsed = true)
    {
        foreach (var col in eyrie.Decree.Values)
            col.RemoveAll(d => d.IsVizier);

        var info = GetLeaderInfo(leader);
        eyrie.ActiveLeader = leader;
        eyrie.NeedsLeaderSelection = false;
        if (recordUsed)
        {
            if (eyrie.UsedLeaders.Count >= Leaders.Count)
                eyrie.UsedLeaders.Clear();
            eyrie.UsedLeaders.Add(leader);
        }

        eyrie.Decree[info.VizierColumn1].Insert(0, new DecreeCard(new Card(-1, Suit.Bird, "Loyal Vizier"), IsVizier: true));
        eyrie.Decree[info.VizierColumn2].Insert(0, new DecreeCard(new Card(-2, Suit.Bird, "Loyal Vizier"), IsVizier: true));
    }

    public static ActionResult TrySelectLeader(GameEngine engine, SelectEyrieLeaderAction action)
    {
        if (action.Faction != FactionId.EyrieDynasty)
            return ActionResult.Fail("Chỉ Tộc Chim mới có hệ thống chọn Vua.");

        var eyrie = engine.State.Eyrie;
        if (!eyrie.NeedsLeaderSelection)
            return ActionResult.Fail("Tộc Chim hiện đã có Vua đang cầm quyền.");

        if (eyrie.UsedLeaders.Count >= Leaders.Count)
            eyrie.UsedLeaders.Clear();

        if (eyrie.UsedLeaders.Contains(action.Leader))
            return ActionResult.Fail($"Vị Vua {GetLeaderInfo(action.Leader).Name} đã thoái vị trong chu kỳ này — hãy chọn một vị Vua khác.");

        var info = GetLeaderInfo(action.Leader);
        ApplyLeaderAndViziers(eyrie, action.Leader, recordUsed: true);
        engine.AddLog($"🦅 Tộc Chim tôn [{info.Name}] lên cầm quyền (2 Loyal Vizier tại {info.VizierColumn1} & {info.VizierColumn2}).");
        engine.PublishEvent(new EyrieLeaderSelectedEvent(action.Leader));
        return ActionResult.Ok();
    }

    public FactionId Id => FactionId.EyrieDynasty;

    public FactionState CreateState()
    {
        var s = new EyrieState { WarriorSupply = StartingWarriors };
        // Leader mặc định (Builder): 2 Loyal Vizier ở cột Recruit và Move.
        ApplyLeaderAndViziers(s, EyrieLeader.Builder, recordUsed: false);
        return s;
    }

    public BattleModifiers GetBattleModifiers(GameState state, int clearingId, bool isAttacker) =>
        isAttacker && state.Eyrie.ActiveLeader == EyrieLeader.Commander
            ? new BattleModifiers(BonusHitsDealt: 1, BonusLabel: "Commander")
            : default;

    public bool OnBirdsong(GameEngine engine)
    {
        var eyrie = engine.State.Eyrie;
        eyrie.CardsAddedThisTurn = 0;
        eyrie.BirdCardsAddedThisTurn = 0;
        if (eyrie.Hand.Count == 0) engine.DrawCards(Id, 1);
        return false; // cần người chơi chọn bài cho Decree
    }

    public void OnDaylight(GameEngine engine)
    {
        var eyrie = engine.State.Eyrie;
        eyrie.CursorColumn = DecreeColumn.Recruit;
        eyrie.CursorIndex = 0;
        eyrie.ResolvedColumnIndices.Clear();
        eyrie.DecreeCompleted = false;
        NormalizeCursor(eyrie);
    }

    public ActionResult TryExecute(GameEngine engine, GameAction action) => engine.State.CurrentPhase switch
    {
        TurnPhase.Birdsong => action is AddToDecreeAction add
            ? AddToDecree(engine, add)
            : ActionResult.Fail("Birdsong: chỉ được thêm bài vào Decree."),
        TurnPhase.Daylight => action is CraftAction craft
            ? CraftResolver.TryCraft(engine, Id, craft.CardId)
            : ResolveDecree(engine, action),
        _ => ActionResult.Fail("Không thể hành động trong Evening.")
    };

    public ActionResult TryEndPhase(GameEngine engine)
    {
        var eyrie = engine.State.Eyrie;
        switch (engine.State.CurrentPhase)
        {
            case TurnPhase.Birdsong:
                if (eyrie.NeedsLeaderSelection)
                    return ActionResult.Fail("Hãy chọn 1 trong 4 vị Vua Tộc Chim lên cầm quyền trước.");
                if (eyrie.CardsAddedThisTurn == 0 && eyrie.Hand.Count > 0)
                    return ActionResult.Fail("Phải thêm ít nhất 1 lá vào Decree.");
                if (eyrie.RoostsPlaced == 0) PlaceNewRoost(engine);
                return ActionResult.Ok();

            case TurnPhase.Daylight:
                if (!eyrie.DecreeCompleted) Turmoil(engine);
                return ActionResult.Ok();

            default:
                return ActionResult.Ok();
        }
    }

    public void OnEvening(GameEngine engine)
    {
        var eyrie = engine.State.Eyrie;
        if (eyrie.RoostsPlaced > 0)
        {
            int vp = RoostVictoryPoints[eyrie.RoostsPlaced - 1];
            engine.AwardVictoryPoints(Id, vp, $"{eyrie.RoostsPlaced} Roost (Evening)");
            if (vp > 0) engine.AddLog($"Chim: +{vp} VP từ {eyrie.RoostsPlaced} Roost.");
        }
        int drawCount = 1 + (eyrie.RoostsPlaced >= 3 ? 1 : 0) + (eyrie.RoostsPlaced >= 6 ? 1 : 0);
        engine.DrawCards(Id, drawCount);
    }

    // ---------------------------------------------------------------- Birdsong

    private ActionResult AddToDecree(GameEngine engine, AddToDecreeAction a)
    {
        var eyrie = engine.State.Eyrie;
        if (eyrie.NeedsLeaderSelection)
            return ActionResult.Fail("Hãy chọn 1 trong 4 vị Vua Tộc Chim lên cầm quyền trước khi thêm bài vào Decree.");
        var card = eyrie.Hand.FirstOrDefault(c => c.Id == a.CardId);
        if (card is null) return ActionResult.Fail("Lá bài không có trên tay.");
        if (eyrie.CardsAddedThisTurn >= 2) return ActionResult.Fail("Mỗi lượt chỉ thêm tối đa 2 lá vào Decree.");
        if (card.Suit == Suit.Bird && eyrie.BirdCardsAddedThisTurn >= 1)
            return ActionResult.Fail("Mỗi lượt chỉ thêm tối đa 1 lá Bird vào Decree.");

        eyrie.Hand.Remove(card);
        eyrie.Decree[a.Column].Add(new DecreeCard(card));
        eyrie.CardsAddedThisTurn++;
        if (card.Suit == Suit.Bird) eyrie.BirdCardsAddedThisTurn++;
        engine.AddLog($"Chim: thêm {card.Name} ({card.Suit}) vào cột {a.Column}.");
        engine.PublishEvent(new PublicRevealEvent(engine.State.AnnouncePublicCard(Id, card, PublicRevealKind.CardPlayed, $"Đưa bài vào Sắc lệnh ({a.Column})")));
        return ActionResult.Ok();
    }

    private void PlaceNewRoost(GameEngine engine)
    {
        var eyrie = engine.State.Eyrie;
        var target = engine.Board.Clearings
            .Where(c => c.FreeSlots > 0)
            .OrderBy(c => c.Warriors.Values.Sum())
            .ThenBy(c => c.Id)
            .FirstOrDefault();
        if (target is null) return;

        target.Buildings.Add(new Building(Id, BuildingType.Roost));
        eyrie.RoostsPlaced++;
        int w = Math.Min(3, eyrie.WarriorSupply);
        target.Warriors[Id] += w;
        eyrie.WarriorSupply -= w;
        engine.AddLog($"Chim: không còn Roost — dựng Roost mới tại bãi {target.Id} cùng {w} quân.");
    }

    // ---------------------------------------------------------------- Daylight

    public static DecreeCard? CurrentDecreeCard(EyrieState eyrie)
    {
        if (eyrie.DecreeCompleted) return null;
        var cards = eyrie.Decree[eyrie.CursorColumn];
        for (int i = 0; i < cards.Count; i++)
        {
            if (!eyrie.ResolvedColumnIndices.Contains(i))
                return cards[i];
        }
        return null;
    }

    public static IEnumerable<(int Index, DecreeCard Entry)> GetUnresolvedColumnCards(EyrieState eyrie)
    {
        if (eyrie.DecreeCompleted) yield break;
        var cards = eyrie.Decree[eyrie.CursorColumn];
        for (int i = 0; i < cards.Count; i++)
        {
            if (!eyrie.ResolvedColumnIndices.Contains(i))
                yield return (i, cards[i]);
        }
    }

    public static bool CanAnyUnresolvedCardMatch(EyrieState eyrie, Suit clearingSuit) =>
        GetUnresolvedColumnCards(eyrie).Any(x => x.Entry.Card.Matches(clearingSuit));

    /// <summary>
    /// Chọn lá bài chưa dùng trong cột hiện tại khớp với <paramref name="clearingSuit"/>:
    /// luôn ưu tiên lá bài đúng chất cụ thể (Fox/Rabbit/Mouse) trước, chỉ khi không có mới dùng lá Bird (wild).
    /// </summary>
    public static int? FindBestMatchingUnresolvedCardIndex(EyrieState eyrie, Suit clearingSuit)
    {
        int? birdFallbackIdx = null;
        foreach (var (idx, entry) in GetUnresolvedColumnCards(eyrie))
        {
            if (entry.Card.Suit == clearingSuit)
                return idx;
            if (entry.Card.Suit == Suit.Bird && birdFallbackIdx is null)
                birdFallbackIdx = idx;
        }
        return birdFallbackIdx;
    }

    public static string GetUnresolvedSuitSummary(EyrieState eyrie)
    {
        var suits = GetUnresolvedColumnCards(eyrie).Select(x => x.Entry.Card.Suit).Distinct().ToList();
        if (suits.Count == 0) return "";
        if (suits.Contains(Suit.Bird)) return "mọi chất (có Bird)";
        return string.Join(" / ", suits);
    }

    private static DecreeColumn? ColumnFor(GameAction action) => action switch
    {
        RecruitAction => DecreeColumn.Recruit,
        MoveAction => DecreeColumn.Move,
        BattleAction => DecreeColumn.Battle,
        BuildAction => DecreeColumn.Build,
        _ => null
    };

    private ActionResult ResolveDecree(GameEngine engine, GameAction action)
    {
        var eyrie = engine.State.Eyrie;
        if (eyrie.DecreeCompleted) return ActionResult.Fail("Decree đã giải quyết xong — hãy kết thúc lượt.");

        var column = ColumnFor(action);
        if (column is null) return ActionResult.Fail($"Chim không hỗ trợ hành động {action.GetType().Name}.");
        if (column != eyrie.CursorColumn)
            return ActionResult.Fail($"Phải giải quyết Decree theo thứ tự — đang ở cột {eyrie.CursorColumn}.");

        int? targetClearingId = action switch
        {
            RecruitAction r => r.ClearingId,
            MoveAction m => m.FromId,
            BattleAction b => b.ClearingId,
            BuildAction b => b.ClearingId,
            _ => null
        };

        Card card;
        int matchedIdx;
        if (targetClearingId is int cid && engine.Board.TryGet(cid, out var targetClearing))
        {
            if (FindBestMatchingUnresolvedCardIndex(eyrie, targetClearing.Suit) is not int bestIdx)
            {
                var remaining = string.Join(", ", GetUnresolvedColumnCards(eyrie).Select(x => x.Entry.Card.Suit));
                return ActionResult.Fail($"Các lá còn lại ở cột {eyrie.CursorColumn} ({remaining}) không khớp chất bãi {targetClearing.Id} ({targetClearing.Suit}).");
            }
            matchedIdx = bestIdx;
            card = eyrie.Decree[eyrie.CursorColumn][matchedIdx].Card;
        }
        else
        {
            matchedIdx = eyrie.CursorIndex;
            card = CurrentDecreeCard(eyrie)!.Card;
        }

        var result = action switch
        {
            RecruitAction r => Recruit(engine, eyrie, card, r),
            MoveAction m => Move(engine, card, m),
            BattleAction b => Battle(engine, card, b),
            BuildAction b => Build(engine, eyrie, card, b),
            _ => ActionResult.Fail("Hành động không hợp lệ.")
        };

        if (result.Success)
        {
            eyrie.ResolvedColumnIndices.Add(matchedIdx);
            NormalizeCursor(eyrie);
        }
        return result;
    }

    private ActionResult Recruit(GameEngine engine, EyrieState eyrie, Card card, RecruitAction r)
    {
        if (r.ClearingId is not int id || !engine.Board.TryGet(id, out var c))
            return ActionResult.Fail("Chim phải chọn bãi trống có Roost để Recruit.");
        if (!c.Buildings.Contains(new Building(Id, BuildingType.Roost)))
            return ActionResult.Fail("Chỉ Recruit ở bãi trống có Roost.");
        if (!card.Matches(c.Suit)) return SuitMismatch(card, c);
        if (eyrie.WarriorSupply == 0) return ActionResult.Fail("Hết quân trong kho.");

        int perRecruit = eyrie.ActiveLeader == EyrieLeader.Charismatic ? 2 : 1;
        int placed = Math.Min(perRecruit, eyrie.WarriorSupply);
        c.Warriors[Id] += placed;
        eyrie.WarriorSupply -= placed;
        if (placed > 0)
            engine.State.RecordFeedbackPopup(FeedbackPopupKind.WarriorsRecruited, Id, placed, $"Tuyển +{placed} quân tại Bãi #{c.Id}", c.Id);
        return ActionResult.Ok();
    }

    private ActionResult Move(GameEngine engine, Card card, MoveAction m)
    {
        if (!engine.Board.TryGet(m.FromId, out var from)) return ActionResult.Fail("Bãi trống không tồn tại.");
        if (!card.Matches(from.Suit)) return SuitMismatch(card, from);
        var check = engine.Board.CanMove(Id, m.FromId, m.ToId, m.Count);
        if (!check) return check;
        engine.ExecuteMove(Id, m.FromId, m.ToId, m.Count);
        return ActionResult.Ok();
    }

    private ActionResult Battle(GameEngine engine, Card card, BattleAction b)
    {
        if (!engine.Board.TryGet(b.ClearingId, out var c)) return ActionResult.Fail("Bãi trống không tồn tại.");
        if (!card.Matches(c.Suit)) return SuitMismatch(card, c);
        var check = BattleResolver.Validate(engine.State, Id, b.ClearingId, b.Defender);
        if (!check) return check;
        engine.ResolveBattle(Id, b.ClearingId, b.Defender, BattleOptions.FromAction(b));
        return ActionResult.Ok();
    }

    private ActionResult Build(GameEngine engine, EyrieState eyrie, Card card, BuildAction b)
    {
        if (b.Building != BuildingType.Roost) return ActionResult.Fail("Chim chỉ xây Roost.");
        if (!engine.Board.TryGet(b.ClearingId, out var c)) return ActionResult.Fail("Bãi trống không tồn tại.");
        if (!card.Matches(c.Suit)) return SuitMismatch(card, c);
        if (!engine.Board.Rules(Id, c.Id)) return ActionResult.Fail("Phải kiểm soát bãi trống để xây Roost.");
        if (c.FreeSlots <= 0) return ActionResult.Fail("Bãi trống không còn ô xây.");
        if (c.HasBuilding(BuildingType.Roost)) return ActionResult.Fail("Bãi trống đã có Roost.");
        if (eyrie.RoostsPlaced >= EyrieState.MaxRoosts) return ActionResult.Fail("Đã dùng hết Roost.");

        c.Buildings.Add(new Building(Id, BuildingType.Roost));
        eyrie.RoostsPlaced++;
        engine.AddLog($"Chim: xây Roost tại bãi {c.Id}.");
        return ActionResult.Ok();
    }

    private static ActionResult SuitMismatch(Card card, Clearing c) =>
        ActionResult.Fail($"Lá {card.Name} ({card.Suit}) không khớp chất bãi {c.Id} ({c.Suit}).");

    /// <summary>Bỏ qua các cột rỗng / đã dùng hết toàn bộ lá trong cột; đánh dấu hoàn tất khi qua cột Build.</summary>
    private static void NormalizeCursor(EyrieState eyrie)
    {
        while (eyrie.ResolvedColumnIndices.Count >= eyrie.Decree[eyrie.CursorColumn].Count)
        {
            eyrie.ResolvedColumnIndices.Clear();
            if (eyrie.CursorColumn == DecreeColumn.Build)
            {
                eyrie.CursorIndex = 0;
                eyrie.DecreeCompleted = true;
                return;
            }
            eyrie.CursorColumn++;
        }

        var cards = eyrie.Decree[eyrie.CursorColumn];
        eyrie.CursorIndex = 0;
        for (int i = 0; i < cards.Count; i++)
        {
            if (!eyrie.ResolvedColumnIndices.Contains(i))
            {
                eyrie.CursorIndex = i;
                break;
            }
        }
    }

    /// <summary>
    /// Turmoil (vỡ trận): mất VP bằng số lá Bird trong Decree (kể cả Vizier),
    /// bỏ toàn bộ Decree trừ Vizier, kết thúc Daylight.
    /// </summary>
    private void Turmoil(GameEngine engine)
    {
        var eyrie = engine.State.Eyrie;
        int loss = eyrie.BirdCardsInDecree;
        eyrie.VictoryPoints = Math.Max(0, eyrie.VictoryPoints - loss);

        foreach (var column in eyrie.Decree.Values)
        {
            foreach (var d in column.Where(d => !d.IsVizier)) engine.State.DiscardCard(d.Card);
            column.RemoveAll(d => !d.IsVizier);
        }
        eyrie.ResolvedColumnIndices.Clear();
        eyrie.DecreeCompleted = true;

        if (engine.State.ManualPhaseFlow)
        {
            var deposed = eyrie.ActiveLeader;
            eyrie.UsedLeaders.Add(deposed);
            if (eyrie.UsedLeaders.Count >= Leaders.Count)
                eyrie.UsedLeaders.Clear();
            foreach (var column in eyrie.Decree.Values)
                column.Clear();
            eyrie.NeedsLeaderSelection = true;
            engine.AddLog($"Chim: TURMOIL! Mất {loss} VP, Vua [{GetLeaderInfo(deposed).Name}] thoái vị — hãy tôn Vua mới lên cầm quyền!");
        }
        else
        {
            engine.AddLog($"Chim: TURMOIL! Mất {loss} VP, Decree bị xoá (giữ lại Vizier).");
        }
    }

    // ---------------------------------------------------------------- UI / Board Query Helpers

    public static bool IsCardResolved(EyrieState eyrie, TurnPhase phase, DecreeColumn column, int index) =>
        phase == TurnPhase.Daylight &&
        (eyrie.DecreeCompleted ||
         column < eyrie.CursorColumn ||
         (column == eyrie.CursorColumn && eyrie.ResolvedColumnIndices.Contains(index)));

    public static IReadOnlyList<int> GetValidMoveOrigins(GameEngine engine)
    {
        var eyrie = engine.State.Eyrie;
        if (eyrie.DecreeCompleted || eyrie.CursorColumn != DecreeColumn.Move)
            return Array.Empty<int>();

        return engine.Board.Clearings
            .Where(c => CanAnyUnresolvedCardMatch(eyrie, c.Suit) &&
                        c.Warriors[FactionId.EyrieDynasty] > 0 &&
                        engine.Board.NeighborsFor(c.Id, FactionId.EyrieDynasty)
                            .Any(n => engine.Board.CanMove(FactionId.EyrieDynasty, c.Id, n.Id, 1).Success))
            .Select(c => c.Id)
            .ToList();
    }

    public static IReadOnlyList<int> GetValidMoveTargets(GameEngine engine, int fromId, int count)
    {
        var eyrie = engine.State.Eyrie;
        if (eyrie.DecreeCompleted || eyrie.CursorColumn != DecreeColumn.Move)
            return Array.Empty<int>();
        if (!engine.Board.TryGet(fromId, out var from) || !CanAnyUnresolvedCardMatch(eyrie, from.Suit))
            return Array.Empty<int>();

        return engine.Board.NeighborsFor(fromId, FactionId.EyrieDynasty)
            .Where(n => engine.Board.CanMove(FactionId.EyrieDynasty, fromId, n.Id, Math.Max(1, count)).Success)
            .Select(n => n.Id)
            .ToList();
    }

    public static IReadOnlyList<int> GetValidCurrentStepClearings(GameEngine engine, int? selectedOrigin = null, int moveCount = 1)
    {
        var eyrie = engine.State.Eyrie;
        if (engine.CurrentPhase != TurnPhase.Daylight || eyrie.DecreeCompleted)
            return Array.Empty<int>();

        return eyrie.CursorColumn switch
        {
            DecreeColumn.Recruit => eyrie.WarriorSupply <= 0
                ? Array.Empty<int>()
                : engine.Board.Clearings
                    .Where(c => CanAnyUnresolvedCardMatch(eyrie, c.Suit) &&
                                c.HasBuilding(FactionId.EyrieDynasty, BuildingType.Roost))
                    .Select(c => c.Id)
                    .ToList(),

            DecreeColumn.Move => selectedOrigin is int fromId &&
                                 engine.Board.TryGet(fromId, out var fc) &&
                                 CanAnyUnresolvedCardMatch(eyrie, fc.Suit) &&
                                 fc.Warriors[FactionId.EyrieDynasty] > 0
                ? GetValidMoveTargets(engine, fromId, Math.Min(moveCount, fc.Warriors[FactionId.EyrieDynasty]))
                : GetValidMoveOrigins(engine),

            DecreeColumn.Battle => engine.Board.Clearings
                .Where(c => CanAnyUnresolvedCardMatch(eyrie, c.Suit) &&
                            engine.State.TurnOrder.Any(enemy =>
                                enemy != FactionId.EyrieDynasty &&
                                BattleResolver.Validate(engine.State, FactionId.EyrieDynasty, c.Id, enemy).Success))
                .Select(c => c.Id)
                .ToList(),

            DecreeColumn.Build => eyrie.RoostsPlaced >= EyrieState.MaxRoosts
                ? Array.Empty<int>()
                : engine.Board.Clearings
                    .Where(c => CanAnyUnresolvedCardMatch(eyrie, c.Suit) &&
                                c.FreeSlots > 0 &&
                                !c.HasBuilding(BuildingType.Roost) &&
                                engine.Board.Rules(FactionId.EyrieDynasty, c.Id))
                    .Select(c => c.Id)
                    .ToList(),

            _ => Array.Empty<int>()
        };
    }
}

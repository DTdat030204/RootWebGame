using Root.Core.Enums;
using Root.Core.Models;
using Root.Core.Rules;

namespace Root.Core.Factions;

/// <summary>
/// Luật phe Chim (Eyrie Dynasties), bản rút gọn:
/// <list type="bullet">
/// <item>Birdsong: thêm 1–2 lá vào Decree (tối đa 1 lá Bird). Nếu không còn Roost → dựng Roost + 3 quân.</item>
/// <item>Daylight: giải quyết Decree theo thứ tự Recruit → Move → Battle → Build; mỗi lá yêu cầu
/// bãi trống cùng chất (Bird = wild). Kết thúc Daylight khi Decree chưa xong ⇒ Turmoil.</item>
/// <item>Evening: ghi điểm theo số Roost trên bàn, rút 1 lá.</item>
/// </list>
/// </summary>
public sealed class EyrieDynastyLogic : IFactionLogic
{
    public const int StartingWarriors = 20;

    /// <summary>Điểm Evening theo số Roost trên bàn (index = số Roost − 1).</summary>
    public static readonly int[] RoostVictoryPoints = { 0, 1, 2, 3, 4, 4, 5 };

    public FactionId Id => FactionId.EyrieDynasty;

    public FactionState CreateState()
    {
        var s = new EyrieState { WarriorSupply = StartingWarriors };
        // Leader mặc định (Builder): 2 Loyal Vizier ở cột Recruit và Move.
        s.Decree[DecreeColumn.Recruit].Add(new DecreeCard(new Card(-1, Suit.Bird, "Loyal Vizier"), IsVizier: true));
        s.Decree[DecreeColumn.Move].Add(new DecreeCard(new Card(-2, Suit.Bird, "Loyal Vizier"), IsVizier: true));
        return s;
    }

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
            eyrie.VictoryPoints += vp;
            if (vp > 0) engine.AddLog($"Chim: +{vp} VP từ {eyrie.RoostsPlaced} Roost.");
        }
        int drawCount = 1 + (eyrie.RoostsPlaced >= 3 ? 1 : 0) + (eyrie.RoostsPlaced >= 6 ? 1 : 0);
        engine.DrawCards(Id, drawCount);
    }

    // ---------------------------------------------------------------- Birdsong

    private ActionResult AddToDecree(GameEngine engine, AddToDecreeAction a)
    {
        var eyrie = engine.State.Eyrie;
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

    public static DecreeCard? CurrentDecreeCard(EyrieState eyrie) =>
        eyrie.DecreeCompleted ? null : eyrie.Decree[eyrie.CursorColumn][eyrie.CursorIndex];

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

        var card = CurrentDecreeCard(eyrie)!.Card;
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
            eyrie.CursorIndex++;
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

        c.Warriors[Id]++;
        eyrie.WarriorSupply--;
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

    /// <summary>Bỏ qua các cột rỗng / đã hết lá; đánh dấu hoàn tất khi qua cột Build.</summary>
    private static void NormalizeCursor(EyrieState eyrie)
    {
        while (eyrie.CursorIndex >= eyrie.Decree[eyrie.CursorColumn].Count)
        {
            if (eyrie.CursorColumn == DecreeColumn.Build)
            {
                eyrie.DecreeCompleted = true;
                return;
            }
            eyrie.CursorColumn++;
            eyrie.CursorIndex = 0;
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
        eyrie.DecreeCompleted = true;
        engine.AddLog($"Chim: TURMOIL! Mất {loss} VP, Decree bị xoá (giữ lại Vizier).");
    }

    // ---------------------------------------------------------------- UI / Board Query Helpers

    public static bool IsCardResolved(EyrieState eyrie, TurnPhase phase, DecreeColumn column, int index) =>
        phase == TurnPhase.Daylight &&
        (eyrie.DecreeCompleted ||
         column < eyrie.CursorColumn ||
         (column == eyrie.CursorColumn && index < eyrie.CursorIndex));

    public static IReadOnlyList<int> GetValidMoveOrigins(GameEngine engine)
    {
        var eyrie = engine.State.Eyrie;
        if (CurrentDecreeCard(eyrie) is not { } dc || eyrie.CursorColumn != DecreeColumn.Move)
            return Array.Empty<int>();

        return engine.Board.Clearings
            .Where(c => dc.Card.Matches(c.Suit) &&
                        c.Warriors[FactionId.EyrieDynasty] > 0 &&
                        engine.Board.NeighborsFor(c.Id, FactionId.EyrieDynasty)
                            .Any(n => engine.Board.CanMove(FactionId.EyrieDynasty, c.Id, n.Id, 1).Success))
            .Select(c => c.Id)
            .ToList();
    }

    public static IReadOnlyList<int> GetValidMoveTargets(GameEngine engine, int fromId, int count)
    {
        var eyrie = engine.State.Eyrie;
        if (CurrentDecreeCard(eyrie) is not { } dc || eyrie.CursorColumn != DecreeColumn.Move)
            return Array.Empty<int>();
        if (!engine.Board.TryGet(fromId, out var from) || !dc.Card.Matches(from.Suit))
            return Array.Empty<int>();

        return engine.Board.NeighborsFor(fromId, FactionId.EyrieDynasty)
            .Where(n => engine.Board.CanMove(FactionId.EyrieDynasty, fromId, n.Id, Math.Max(1, count)).Success)
            .Select(n => n.Id)
            .ToList();
    }

    public static IReadOnlyList<int> GetValidCurrentStepClearings(GameEngine engine, int? selectedOrigin = null, int moveCount = 1)
    {
        var eyrie = engine.State.Eyrie;
        if (engine.CurrentPhase != TurnPhase.Daylight || CurrentDecreeCard(eyrie) is not { } dc)
            return Array.Empty<int>();

        var card = dc.Card;
        return eyrie.CursorColumn switch
        {
            DecreeColumn.Recruit => eyrie.WarriorSupply <= 0
                ? Array.Empty<int>()
                : engine.Board.Clearings
                    .Where(c => card.Matches(c.Suit) && c.HasBuilding(FactionId.EyrieDynasty, BuildingType.Roost))
                    .Select(c => c.Id)
                    .ToList(),

            DecreeColumn.Move => selectedOrigin is int fromId &&
                                 engine.Board.TryGet(fromId, out var fc) &&
                                 card.Matches(fc.Suit) &&
                                 fc.Warriors[FactionId.EyrieDynasty] > 0
                ? GetValidMoveTargets(engine, fromId, Math.Min(moveCount, fc.Warriors[FactionId.EyrieDynasty]))
                : GetValidMoveOrigins(engine),

            DecreeColumn.Battle => engine.Board.Clearings
                .Where(c => card.Matches(c.Suit) &&
                            engine.State.TurnOrder.Any(enemy =>
                                enemy != FactionId.EyrieDynasty &&
                                BattleResolver.Validate(engine.State, FactionId.EyrieDynasty, c.Id, enemy).Success))
                .Select(c => c.Id)
                .ToList(),

            DecreeColumn.Build => eyrie.RoostsPlaced >= EyrieState.MaxRoosts
                ? Array.Empty<int>()
                : engine.Board.Clearings
                    .Where(c => card.Matches(c.Suit) &&
                                c.FreeSlots > 0 &&
                                !c.HasBuilding(BuildingType.Roost) &&
                                engine.Board.Rules(FactionId.EyrieDynasty, c.Id))
                    .Select(c => c.Id)
                    .ToList(),

            _ => Array.Empty<int>()
        };
    }
}

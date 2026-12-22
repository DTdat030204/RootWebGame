using Root.Core.Enums;
using Root.Core.Models;
using Root.Core.Rules;

namespace Root.Core.Factions;

/// <summary>
/// Luật phe Mèo (Marquise de Cat), bản rút gọn:
/// <list type="bullet">
/// <item>Birdsong (tự động): mỗi Sawmill sinh 1 gỗ.</item>
/// <item>Daylight: 3 hành động — March (2 lần di chuyển), Battle, Build (tốn gỗ), Recruit (1 lần/lượt).</item>
/// <item>Evening: rút 1 lá.</item>
/// </list>
/// </summary>
public sealed class MarquiseCatLogic : IFactionLogic
{
    public const int StartingWarriors = 25;

    /// <summary>Giá gỗ cho công trình thứ n (index = số công trình loại đó đã có trên bàn).</summary>
    public static readonly int[] BuildCost = { 0, 1, 2, 3, 3, 4 };

    public static readonly IReadOnlyDictionary<BuildingType, int[]> BuildVictoryPoints = new Dictionary<BuildingType, int[]>
    {
        [BuildingType.Sawmill] = new[] { 0, 1, 2, 3, 4, 5 },
        [BuildingType.Workshop] = new[] { 0, 2, 2, 3, 4, 5 },
        [BuildingType.Recruiter] = new[] { 0, 1, 2, 3, 3, 4 },
    };

    public FactionId Id => FactionId.MarquiseCat;

    public FactionState CreateState() => new MarquiseState { WarriorSupply = StartingWarriors };

    public bool OnBirdsong(GameEngine engine)
    {
        var cat = engine.State.Marquise;
        int produced = 0;
        foreach (var c in engine.Board.Clearings)
            foreach (var _ in c.Buildings.Where(b => b.Owner == Id && b.Type == BuildingType.Sawmill))
            {
                if (cat.WoodSupply == 0) break;
                c.Tokens.Add(new Token(Id, TokenType.Wood));
                cat.WoodSupply--;
                produced++;
                engine.State.RecordFeedbackPopup(
                    FeedbackPopupKind.WoodProduced,
                    Id,
                    1,
                    $"Sawmill sản xuất +1 Gỗ tại Bãi #{c.Id}",
                    clearingId: c.Id,
                    onSawmill: true);
                engine.PublishEvent(new WoodProducedEvent(Id, c.Id, 1, "Sawmill"));
            }
        if (produced > 0) engine.AddLog($"Mèo: Sawmill sản xuất +{produced} gỗ.");
        return true; // Birdsong của Mèo hoàn toàn tự động.
    }

    public void OnDaylight(GameEngine engine)
    {
        var cat = engine.State.Marquise;
        cat.ActionsRemaining = MarquiseState.ActionsPerTurn;
        cat.RecruitedThisTurn = false;
        cat.HasPendingMarchMove = false;
    }

    public ActionResult TryExecute(GameEngine engine, GameAction action)
    {
        if (engine.State.CurrentPhase != TurnPhase.Daylight)
            return ActionResult.Fail("Mèo chỉ hành động trong Daylight.");

        var cat = engine.State.Marquise;
        if (action is CraftAction craft) return CraftResolver.TryCraft(engine, Id, craft.CardId);
        if (action is HawksForHireAction hawks) return HawksForHire(engine, cat, hawks);
        if (action is MoveAction move) return Move(engine, cat, move);

        if (cat.ActionsRemaining <= 0) return ActionResult.Fail("Đã hết hành động trong lượt.");

        var result = action switch
        {
            BattleAction b => Battle(engine, b),
            BuildAction b => Build(engine, cat, b),
            RecruitAction => Recruit(engine, cat),
            OverworkAction ow => Overwork(engine, cat, ow),
            _ => ActionResult.Fail($"Mèo không hỗ trợ hành động {action.GetType().Name}.")
        };

        if (result.Success)
        {
            cat.ActionsRemaining--;
            cat.HasPendingMarchMove = false;
        }
        return result;
    }

    public ActionResult TryEndPhase(GameEngine engine)
    {
        engine.State.Marquise.HasPendingMarchMove = false;
        return ActionResult.Ok();
    }

    public void OnEvening(GameEngine engine)
    {
        int recruiters = engine.State.Marquise.BuildingsPlaced[BuildingType.Recruiter];
        int drawCount = 1 + (recruiters >= 3 ? 1 : 0) + (recruiters >= 5 ? 1 : 0);
        engine.DrawCards(Id, drawCount);
    }

    // ---------------------------------------------------------------- Actions

    private ActionResult Move(GameEngine engine, MarquiseState cat, MoveAction m)
    {
        if (!cat.HasPendingMarchMove && cat.ActionsRemaining <= 0)
            return ActionResult.Fail("Đã hết hành động trong lượt.");

        var check = engine.Board.CanMove(Id, m.FromId, m.ToId, m.Count);
        if (!check) return check;

        engine.ExecuteMove(Id, m.FromId, m.ToId, m.Count);

        if (cat.HasPendingMarchMove)
        {
            cat.HasPendingMarchMove = false; // lần di chuyển thứ 2 của March — miễn phí
        }
        else
        {
            cat.ActionsRemaining--;
            cat.HasPendingMarchMove = true;
        }
        return ActionResult.Ok();
    }

    private ActionResult Battle(GameEngine engine, BattleAction b)
    {
        var check = BattleResolver.Validate(engine.State, Id, b.ClearingId, b.Defender);
        if (!check) return check;
        engine.ResolveBattle(Id, b.ClearingId, b.Defender, BattleOptions.FromAction(b));
        return ActionResult.Ok();
    }

    private ActionResult Recruit(GameEngine engine, MarquiseState cat)
    {
        if (cat.RecruitedThisTurn) return ActionResult.Fail("Mèo chỉ được Recruit 1 lần mỗi lượt.");

        var recruiters = engine.Board.Clearings
            .SelectMany(c => c.Buildings.Where(b => b.Owner == Id && b.Type == BuildingType.Recruiter).Select(_ => c))
            .ToList();
        if (recruiters.Count == 0) return ActionResult.Fail("Chưa có Recruiter nào trên bàn.");
        if (cat.WarriorSupply == 0) return ActionResult.Fail("Hết quân trong kho.");

        int placed = 0;
        var placedByClearing = new Dictionary<int, int>();
        foreach (var c in recruiters)
        {
            if (cat.WarriorSupply == 0) break;
            c.Warriors[Id]++;
            cat.WarriorSupply--;
            placed++;
            placedByClearing[c.Id] = placedByClearing.GetValueOrDefault(c.Id, 0) + 1;
        }
        cat.RecruitedThisTurn = true;
        foreach (var (cid, cnt) in placedByClearing)
            engine.State.RecordFeedbackPopup(FeedbackPopupKind.WarriorsRecruited, Id, cnt, $"Tuyển +{cnt} quân tại Bãi #{cid}", cid);
        engine.AddLog($"Mèo: tuyển {placed} quân.");
        return ActionResult.Ok();
    }

    private ActionResult Build(GameEngine engine, MarquiseState cat, BuildAction b)
    {
        if (!cat.BuildingsPlaced.ContainsKey(b.Building))
            return ActionResult.Fail("Mèo chỉ xây Sawmill, Workshop hoặc Recruiter.");
        if (!engine.Board.TryGet(b.ClearingId, out var target))
            return ActionResult.Fail("Bãi trống không tồn tại.");
        if (!engine.Board.Rules(Id, b.ClearingId))
            return ActionResult.Fail("Phải kiểm soát bãi trống để xây.");
        if (target.FreeSlots <= 0)
            return ActionResult.Fail("Bãi trống không còn ô xây.");

        int? cost = GetBuildCost(cat, b.Building);
        if (cost is null) return ActionResult.Fail($"Đã xây hết {b.Building}.");

        var sources = engine.Board.RuledComponent(Id, b.ClearingId);
        int available = sources.Sum(c => c.CountTokens(Id, TokenType.Wood));
        if (available < cost)
            return ActionResult.Fail($"Cần {cost} gỗ trong các bãi nối liền do Mèo kiểm soát (đang có {available}).");

        // Trả gỗ: lấy từ bãi gần nhất trước (thứ tự BFS).
        int toPay = cost.Value;
        foreach (var c in sources)
            while (toPay > 0 && c.Tokens.FirstOrDefault(t => t.Owner == Id && t.Type == TokenType.Wood) is { } wood)
            {
                c.Tokens.Remove(wood);
                cat.WoodSupply++;
                toPay--;
            }

        int vp = BuildVictoryPoints[b.Building][cat.BuildingsPlaced[b.Building]];
        target.Buildings.Add(new Building(Id, b.Building));
        cat.BuildingsPlaced[b.Building]++;
        engine.AwardVictoryPoints(Id, vp, $"Xây {b.Building} tại Bãi #{b.ClearingId}", b.ClearingId);
        engine.AddLog($"Mèo: xây {b.Building} tại bãi {b.ClearingId} (−{cost} gỗ, +{vp} VP).");
        return ActionResult.Ok();
    }

    private ActionResult HawksForHire(GameEngine engine, MarquiseState cat, HawksForHireAction h)
    {
        Card? birdCard = h.CardId.HasValue
            ? cat.Hand.FirstOrDefault(c => c.Id == h.CardId.Value)
            : cat.Hand.FirstOrDefault(c => c.Suit == Suit.Bird);

        if (birdCard is null)
            return ActionResult.Fail("Không tìm thấy lá bài Chim (Bird) trên tay để dùng Hawks for Hire.");
        if (birdCard.Suit != Suit.Bird)
            return ActionResult.Fail("Hawks for Hire bắt buộc phải bỏ 1 lá bài chất Chim (Bird).");

        cat.Hand.Remove(birdCard);
        engine.State.DiscardCard(birdCard);
        cat.ActionsRemaining++;
        engine.AddLog($"Mèo (Hawks for Hire): bỏ lá {birdCard.Name} → +1 hành động (còn {cat.ActionsRemaining}).");
        engine.PublishEvent(new PublicRevealEvent(engine.State.AnnouncePublicCard(Id, birdCard, PublicRevealKind.CardPlayed, "Hawks for Hire (+1 Hành động)")));
        return ActionResult.Ok();
    }

    private ActionResult Overwork(GameEngine engine, MarquiseState cat, OverworkAction ow)
    {
        if (!engine.Board.TryGet(ow.ClearingId, out var target) || target.IsBurrow)
            return ActionResult.Fail("Bãi trống không hợp lệ.");
        if (!target.HasBuilding(Id, BuildingType.Sawmill))
            return ActionResult.Fail("Overwork chỉ thực hiện được tại bãi trống có xưởng gỗ (Sawmill) của Mèo.");
        if (cat.WoodSupply <= 0)
            return ActionResult.Fail("Kho gỗ của Mèo đã hết sạch.");

        Card? card = ow.CardId.HasValue
            ? cat.Hand.FirstOrDefault(c => c.Id == ow.CardId.Value)
            : cat.Hand.FirstOrDefault(c => c.Suit == target.Suit) ?? cat.Hand.FirstOrDefault(c => c.Suit == Suit.Bird);

        if (card is null)
            return ActionResult.Fail($"Cần có 1 lá bài khớp chất {target.Suit} (hoặc Bird) trên tay để Overwork.");
        if (!card.Matches(target.Suit))
            return ActionResult.Fail($"Lá bài {card.Name} ({card.Suit}) không khớp với chất {target.Suit} của bãi {ow.ClearingId}.");

        cat.Hand.Remove(card);
        engine.State.DiscardCard(card);
        target.Tokens.Add(new Token(Id, TokenType.Wood));
        cat.WoodSupply--;
        engine.AddLog($"Mèo (Overwork): bỏ lá {card.Name} đặt +1 gỗ tại Sawmill bãi {ow.ClearingId}.");
        engine.State.RecordFeedbackPopup(
            FeedbackPopupKind.WoodProduced,
            Id,
            1,
            $"Overwork +1 Gỗ tại Sawmill Bãi #{ow.ClearingId}",
            clearingId: ow.ClearingId,
            onSawmill: true);
        engine.PublishEvent(new WoodProducedEvent(Id, ow.ClearingId, 1, "Overwork"));
        engine.PublishEvent(new PublicRevealEvent(engine.State.AnnouncePublicCard(Id, card, PublicRevealKind.CardPlayed, $"Overwork (+1 Gỗ bãi #{ow.ClearingId})")));
        return ActionResult.Ok();
    }

    public static int? GetBuildCost(MarquiseState cat, BuildingType type) =>
        cat.BuildingsPlaced.TryGetValue(type, out int placed) && placed < MarquiseState.BuildingsPerType
            ? BuildCost[placed]
            : null;

    public static int? GetNextBuildVp(MarquiseState cat, BuildingType type) =>
        cat.BuildingsPlaced.TryGetValue(type, out int placed) &&
        placed < MarquiseState.BuildingsPerType &&
        BuildVictoryPoints.TryGetValue(type, out var row)
            ? row[placed]
            : null;

    public static IReadOnlyList<int> GetValidMoveOrigins(GameEngine engine) =>
        engine.Board.Clearings
            .Where(c => c.Warriors[FactionId.MarquiseCat] > 0 &&
                        engine.Board.NeighborsFor(c.Id, FactionId.MarquiseCat)
                            .Any(n => engine.Board.CanMove(FactionId.MarquiseCat, c.Id, n.Id, 1).Success))
            .Select(c => c.Id)
            .ToList();

    public static IReadOnlyList<int> GetValidMoveTargets(GameEngine engine, int fromId, int count) =>
        engine.Board.NeighborsFor(fromId, FactionId.MarquiseCat)
            .Where(n => engine.Board.CanMove(FactionId.MarquiseCat, fromId, n.Id, Math.Max(1, count)).Success)
            .Select(n => n.Id)
            .ToList();

    public static IReadOnlyList<int> GetValidBuildClearings(GameEngine engine, BuildingType building)
    {
        var cat = engine.State.Marquise;
        if (GetBuildCost(cat, building) is not int cost) return Array.Empty<int>();

        return engine.Board.Clearings
            .Where(c => c.FreeSlots > 0 &&
                        engine.Board.Rules(FactionId.MarquiseCat, c.Id) &&
                        engine.Board.RuledComponent(FactionId.MarquiseCat, c.Id)
                            .Sum(src => src.CountTokens(FactionId.MarquiseCat, TokenType.Wood)) >= cost)
            .Select(c => c.Id)
            .ToList();
    }

    public static IReadOnlyList<int> GetValidBattleClearings(GameEngine engine) =>
        engine.Board.Clearings
            .Where(c => engine.State.TurnOrder.Any(enemy =>
                enemy != FactionId.MarquiseCat &&
                BattleResolver.Validate(engine.State, FactionId.MarquiseCat, c.Id, enemy).Success))
            .Select(c => c.Id)
            .ToList();

    public static IReadOnlyList<int> GetValidOverworkClearings(GameEngine engine, int? selectedCardId = null)
    {
        var cat = engine.State.Marquise;
        if (cat.WoodSupply <= 0 || cat.Hand.Count == 0) return Array.Empty<int>();

        Card? chosen = selectedCardId.HasValue ? cat.Hand.FirstOrDefault(c => c.Id == selectedCardId.Value) : null;

        return engine.Board.Clearings
            .Where(c => c.HasBuilding(FactionId.MarquiseCat, BuildingType.Sawmill) &&
                        (chosen is not null ? chosen.Matches(c.Suit) : cat.Hand.Any(card => card.Matches(c.Suit))))
            .Select(c => c.Id)
            .ToList();
    }
}

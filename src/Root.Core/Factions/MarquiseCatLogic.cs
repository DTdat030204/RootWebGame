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
            }
        if (produced > 0) engine.AddLog($"Mèo: Sawmill sản xuất {produced} gỗ.");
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
        if (action is MoveAction move) return Move(engine, cat, move);

        if (cat.ActionsRemaining <= 0) return ActionResult.Fail("Đã hết hành động trong lượt.");

        var result = action switch
        {
            BattleAction b => Battle(engine, b),
            BuildAction b => Build(engine, cat, b),
            RecruitAction => Recruit(engine, cat),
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

    public void OnEvening(GameEngine engine) => engine.DrawCards(Id, 1);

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
        engine.ResolveBattle(Id, b.ClearingId, b.Defender);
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
        foreach (var c in recruiters)
        {
            if (cat.WarriorSupply == 0) break;
            c.Warriors[Id]++;
            cat.WarriorSupply--;
            placed++;
        }
        cat.RecruitedThisTurn = true;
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
        cat.VictoryPoints += vp;
        engine.AddLog($"Mèo: xây {b.Building} tại bãi {b.ClearingId} (−{cost} gỗ, +{vp} VP).");
        return ActionResult.Ok();
    }

    public static int? GetBuildCost(MarquiseState cat, BuildingType type) =>
        cat.BuildingsPlaced.TryGetValue(type, out int placed) && placed < MarquiseState.BuildingsPerType
            ? BuildCost[placed]
            : null;
}

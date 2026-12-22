using Root.Core.Enums;
using Root.Core.Models;
using Root.Core.Rules;

namespace Root.Core.Factions;

/// <summary>
/// Luật phe Chuột Lửa (Lord of the Hundreds):
/// <list type="bullet">
/// <item>Birdsong: (1) Mob kích hoạt Raze — phá toàn bộ công trình &amp; token địch tại bãi có Mob (+1 VP mỗi cái)
/// và cướp trang bị đưa vào Hoard; (2) Anoint phong tướng mới nếu Warlord tử trận; (3) Chọn thẻ Mood qua State Machine;
/// (4) Tuyển quân theo chỉ số Prowess tại Warlord (+1 quân mỗi Stronghold).</item>
/// <item>Daylight: Thực hiện số hành động theo chỉ số Command + hành động riêng của Warlord (Move, Battle, Build Stronghold),
/// Craft trang bị vào Hoard, và Incite Mob (bỏ bài đặt Mob).</item>
/// <item>Evening (Oppress): Ghi điểm dựa trên số lượng bãi trống mà Chuột Lửa độc chiếm hoàn toàn, rút bài.</item>
/// </list>
/// </summary>
public sealed class LordOfTheHundredsLogic : IFactionLogic
{
    public const int StartingWarriors = 20;

    /// <summary>Bảng điểm Oppress theo số bãi trống độc chiếm hoàn toàn (0, 1, 2, 3, 4, 5, 6+).</summary>
    public static readonly int[] OppressVictoryPoints = { 0, 1, 1, 2, 2, 3, 4 };

    public FactionId Id => FactionId.LordOfTheHundreds;

    public FactionState CreateState() => new HundredsState { WarriorSupply = StartingWarriors };

    public BattleModifiers GetBattleModifiers(GameState state, int clearingId, bool isAttacker) =>
        state.Clearings.TryGetValue(clearingId, out var c)
            ? MoodStateMachine.GetBattleModifiers(state.Hundreds, c, isAttacker)
            : default;

    public bool OnBirdsong(GameEngine engine)
    {
        var hundreds = engine.State.Hundreds;
        SyncWarlordLocation(engine);
        ResolveAllMobRazes(engine, hundreds);
        if (engine.Board.Clearings.Any(c => c.HasToken(Id, TokenType.Mob)))
        {
            RollAndSpreadMobDie(engine, hundreds);
        }
        MoodStateMachine.BeginBirdsong(hundreds);
        return false; // Chờ người chơi chọn Mood (và tuỳ chọn Anoint nếu Warlord đã chết)
    }

    public void OnDaylight(GameEngine engine)
    {
        var hundreds = engine.State.Hundreds;
        hundreds.CommandActionsRemaining = hundreds.Command + (hundreds.ActiveMood is MoodType.Relentless or MoodType.Grandiose ? 1 : 0);
        hundreds.WarlordActionsRemaining = 1 + (hundreds.ActiveMood == MoodType.Lavish ? 1 : 0);
    }

    public ActionResult TryExecute(GameEngine engine, GameAction action) => engine.State.CurrentPhase switch
    {
        TurnPhase.Birdsong => ExecuteBirdsong(engine, action),
        TurnPhase.Daylight => ExecuteDaylight(engine, action),
        TurnPhase.Evening => ExecuteEvening(engine, action),
        _ => ActionResult.Fail("Pha hiện tại không hợp lệ.")
    };

    public ActionResult TryEndPhase(GameEngine engine)
    {
        var hundreds = engine.State.Hundreds;
        if (engine.State.CurrentPhase == TurnPhase.Birdsong)
        {
            if (!hundreds.MoodChosenThisTurn)
                return ActionResult.Fail("Phải chọn 1 thẻ Mood cho Warlord trước khi kết thúc Birdsong.");

            SyncWarlordLocation(engine);
            if (hundreds.WarlordClearingId is null)
                AutoAnointWarlord(engine, hundreds);

            RecruitByProwess(engine, hundreds);

            if (hundreds.ActiveMood == MoodType.Bitter &&
                hundreds.WarlordClearingId is int wId &&
                hundreds.MobSupply > 0 &&
                !engine.Board[wId].HasToken(Id, TokenType.Mob))
            {
                engine.Board[wId].Tokens.Add(new Token(Id, TokenType.Mob));
                hundreds.MobSupply--;
                engine.AddLog($"Chuột Lửa (Mood Bitter): đặt 1 token Mob tại bãi {wId}.");
            }
        }
        return ActionResult.Ok();
    }

    public void OnEvening(GameEngine engine)
    {
        var hundreds = engine.State.Hundreds;
        int oppressed = CountOppressedClearings(engine.Board.Clearings);
        int vp = OppressVictoryPoints[Math.Min(oppressed, OppressVictoryPoints.Length - 1)];
        if (vp > 0)
        {
            engine.AwardVictoryPoints(Id, vp, $"Oppress {oppressed} bãi độc chiếm");
            engine.AddLog($"Chuột Lửa (Oppress): độc chiếm {oppressed} bãi trống ⇒ +{vp} VP.");
        }
        engine.PublishEvent(new OppressScoredEvent(oppressed, vp));

        int cards = 1 + (hundreds.ActiveMood == MoodType.Rowdy ? 2 : 0);
        engine.DrawCards(Id, cards);
    }

    /// <summary>
    /// Kiểm tra Chuột Lửa có độc chiếm hoàn toàn bãi trống không:
    /// phải kiểm soát (Rule) bãi trống VÀ không có bất kỳ quân/công trình/token nào của phe địch.
    /// </summary>
    public static bool IsOppressedByHundreds(Clearing clearing) =>
        !clearing.IsBurrow &&
        clearing.GetRuler() == FactionId.LordOfTheHundreds &&
        Enum.GetValues<FactionId>()
            .Where(f => f != FactionId.LordOfTheHundreds)
            .All(enemy => !clearing.HasAnyPiece(enemy));

    public static int CountOppressedClearings(IEnumerable<Clearing> clearings) =>
        clearings.Count(IsOppressedByHundreds);

    public static int GetCurrentOppressVp(IEnumerable<Clearing> clearings)
    {
        int count = CountOppressedClearings(clearings);
        return OppressVictoryPoints[Math.Min(count, OppressVictoryPoints.Length - 1)];
    }

    // ---------------------------------------------------------------- Helpers gợi ý bãi trống hợp lệ cho giao diện

    public static IReadOnlyList<int> GetValidMoveOrigins(GameEngine engine)
    {
        var h = engine.State.Hundreds;
        if (h.CommandActionsRemaining <= 0 && h.WarlordActionsRemaining <= 0)
            return Array.Empty<int>();

        return engine.Board.Clearings
            .Where(c =>
            {
                if (c.EffectiveWarriors(FactionId.LordOfTheHundreds) <= 0) return false;
                if (h.CommandActionsRemaining <= 0 && !c.HasWarlord) return false;
                return engine.Board.Neighbors(c.Id)
                    .Any(dst => engine.Board.CanMove(FactionId.LordOfTheHundreds, c.Id, dst.Id, 1).Success);
            })
            .Select(c => c.Id)
            .ToList();
    }

    public static IReadOnlyList<int> GetValidMoveTargets(GameEngine engine, int fromId, int count = 1) =>
        engine.Board.Neighbors(fromId)
            .Where(dst => engine.Board.CanMove(FactionId.LordOfTheHundreds, fromId, dst.Id, count).Success)
            .Select(dst => dst.Id)
            .ToList();

    public static IReadOnlyList<int> GetValidBattleClearings(GameEngine engine)
    {
        var h = engine.State.Hundreds;
        if (h.CommandActionsRemaining <= 0 && h.WarlordActionsRemaining <= 0)
            return Array.Empty<int>();

        return engine.Board.Clearings
            .Where(c =>
            {
                if (c.EffectiveWarriors(FactionId.LordOfTheHundreds) <= 0) return false;
                if (h.CommandActionsRemaining <= 0 && !c.HasWarlord) return false;
                return engine.State.TurnOrder.Any(f => f != FactionId.LordOfTheHundreds && c.HasAnyPiece(f));
            })
            .Select(c => c.Id)
            .ToList();
    }

    public static IReadOnlyList<int> GetValidBuildClearings(GameEngine engine)
    {
        var h = engine.State.Hundreds;
        if ((h.CommandActionsRemaining <= 0 && h.WarlordActionsRemaining <= 0) ||
            h.StrongholdsPlaced >= HundredsState.MaxStrongholds)
        {
            return Array.Empty<int>();
        }

        return engine.Board.Clearings
            .Where(c =>
            {
                if (h.CommandActionsRemaining <= 0 && !c.HasWarlord) return false;
                return c.FreeSlots > 0 &&
                       !c.HasBuilding(FactionId.LordOfTheHundreds, BuildingType.Stronghold) &&
                       !c.HasToken(FactionId.MarquiseCat, TokenType.Keep) &&
                       !c.IsLockedBySnareFor(FactionId.LordOfTheHundreds) &&
                       engine.Board.Rules(FactionId.LordOfTheHundreds, c.Id);
            })
            .Select(c => c.Id)
            .ToList();
    }

    /// <summary>
    /// Các bãi trống đủ điều kiện đặt token Mob (Incite):
    /// có ít nhất 1 quân Chuột Lửa (tính cả Warlord), chưa có token Mob, không bị chặn bởi Keep/Snare, và trên tay còn lá bài khớp màu bãi đó.
    /// </summary>
    public static IReadOnlyList<int> GetValidInciteClearings(GameEngine engine, int? selectedCardId = null)
    {
        var h = engine.State.Hundreds;
        if (h.MobSupply <= 0 || h.Hand.Count == 0)
            return Array.Empty<int>();

        Card? preselected = selectedCardId.HasValue
            ? h.Hand.FirstOrDefault(x => x.Id == selectedCardId.Value)
            : null;

        return engine.Board.Clearings
            .Where(c =>
                c.EffectiveWarriors(FactionId.LordOfTheHundreds) > 0 &&
                !c.HasToken(FactionId.LordOfTheHundreds, TokenType.Mob) &&
                !c.HasToken(FactionId.MarquiseCat, TokenType.Keep) &&
                !c.IsLockedBySnareFor(FactionId.LordOfTheHundreds) &&
                (preselected is not null ? preselected.Matches(c.Suit) : h.Hand.Any(card => card.Matches(c.Suit))))
            .Select(c => c.Id)
            .ToList();
    }

    public static IReadOnlyList<int> GetValidAnointClearings(GameEngine engine)
    {
        if (engine.Board.Clearings.Any(c => c.HasWarlord))
            return Array.Empty<int>();

        bool anyWarriors = engine.Board.Clearings.Any(c => c.Warriors[FactionId.LordOfTheHundreds] > 0);
        return engine.Board.Clearings
            .Where(c => anyWarriors
                ? c.Warriors[FactionId.LordOfTheHundreds] > 0
                : !c.HasToken(FactionId.MarquiseCat, TokenType.Keep) && !c.IsLockedBySnareFor(FactionId.LordOfTheHundreds))
            .Select(c => c.Id)
            .ToList();
    }

    // ---------------------------------------------------------------- Birdsong: Raze, Anoint & Moods

    private ActionResult ExecuteBirdsong(GameEngine engine, GameAction action)
    {
        var hundreds = engine.State.Hundreds;
        return action switch
        {
            AnointAction anoint => Anoint(engine, hundreds, anoint.ClearingId),
            SelectMoodAction mood => SelectMood(engine, hundreds, mood.Mood),
            _ => ActionResult.Fail("Birdsong của Chuột Lửa chỉ cho phép Anoint (khi mất Warlord) và chọn thẻ Mood.")
        };
    }

    private ActionResult SelectMood(GameEngine engine, HundredsState hundreds, MoodType mood)
    {
        var res = MoodStateMachine.TryTransition(hundreds, mood);
        if (!res) return res;

        engine.AddLog($"Chuột Lửa: Warlord chọn Mood {mood} ({MoodStateMachine.Definitions[mood].Description})");
        engine.PublishEvent(new MoodSelectedEvent(mood));
        return ActionResult.Ok();
    }

    private ActionResult Anoint(GameEngine engine, HundredsState hundreds, int clearingId)
    {
        SyncWarlordLocation(engine);
        if (hundreds.WarlordClearingId.HasValue)
            return ActionResult.Fail("Warlord vẫn đang có mặt trên bản đồ, không cần Anoint.");
        if (!engine.Board.TryGet(clearingId, out var target))
            return ActionResult.Fail("Bãi trống không tồn tại.");

        bool anyWarriorsOnBoard = engine.Board.Clearings.Any(c => c.Warriors[Id] > 0);
        if (anyWarriorsOnBoard && target.Warriors[Id] <= 0)
            return ActionResult.Fail("Phải chọn bãi trống đang có quân Chuột Lửa để phong làm Warlord mới (Anoint).");

        if (target.Warriors[Id] > 0)
        {
            target.Warriors[Id]--;
            hundreds.WarriorSupply++;
        }

        target.HasWarlord = true;
        hundreds.WarlordClearingId = target.Id;
        engine.AddLog($"Chuột Lửa: Anoint phong Warlord mới tại bãi {target.Id}!");
        engine.PublishEvent(new WarlordAnointedEvent(target.Id));
        return ActionResult.Ok();
    }

    private void AutoAnointWarlord(GameEngine engine, HundredsState hundreds)
    {
        var target = engine.Board.Clearings
            .OrderByDescending(c => c.Warriors[Id])
            .ThenByDescending(c => c.HasBuilding(Id, BuildingType.Stronghold))
            .ThenBy(c => c.Warriors.Values.Sum())
            .ThenBy(c => c.Id)
            .FirstOrDefault();

        if (target is not null)
            Anoint(engine, hundreds, target.Id);
    }

    private void RecruitByProwess(GameEngine engine, HundredsState hundreds)
    {
        int totalPlaced = 0;

        // Mỗi Stronghold tuyển 1 quân.
        foreach (var c in engine.Board.Clearings.Where(c => c.HasBuilding(Id, BuildingType.Stronghold)))
        {
            int count = c.Buildings.Count(b => b.Owner == Id && b.Type == BuildingType.Stronghold);
            int add = Math.Min(count, hundreds.WarriorSupply);
            if (add > 0)
            {
                c.Warriors[Id] += add;
                hundreds.WarriorSupply -= add;
                totalPlaced += add;
                engine.State.RecordFeedbackPopup(FeedbackPopupKind.WarriorsRecruited, Id, add, $"Tuyển +{add} quân tại Stronghold Bãi #{c.Id}", c.Id);
            }
        }

        // Tuyển số quân bằng Prowess tại bãi trống của Warlord.
        if (hundreds.WarlordClearingId is int wId && engine.Board.TryGet(wId, out var warlordClearing))
        {
            int add = Math.Min(hundreds.Prowess, hundreds.WarriorSupply);
            if (add > 0)
            {
                warlordClearing.Warriors[Id] += add;
                hundreds.WarriorSupply -= add;
                totalPlaced += add;
                engine.State.RecordFeedbackPopup(FeedbackPopupKind.WarriorsRecruited, Id, add, $"Tuyển +{add} quân theo Prowess tại Bãi #{wId}", wId);
            }
        }

        if (totalPlaced > 0)
            engine.AddLog($"Chuột Lửa: tuyển {totalPlaced} quân (Prowess = {hundreds.Prowess}).");
    }

    private void ResolveAllMobRazes(GameEngine engine, HundredsState hundreds)
    {
        var state = engine.State;
        var mobClearings = engine.Board.Clearings
            .Where(c => c.HasToken(Id, TokenType.Mob))
            .OrderBy(c => c.Id)
            .ToList();

        foreach (var c in mobClearings)
        {
            var affectedEnemies = Enum.GetValues<FactionId>()
                .Where(f => f != Id && (c.CountBuildings(f) > 0 || c.Tokens.Any(t => t.Owner == f) || c.EffectiveWarriors(f) > 0))
                .ToList();

            var enemyBuildings = c.Buildings.Where(b => b.Owner != Id).ToList();
            foreach (var b in enemyBuildings)
                PieceRemoval.DestroyBuilding(state, c, b, engine.PublishEvent);

            var enemyTokens = c.Tokens.Where(t => t.Owner != Id).ToList();
            foreach (var t in enemyTokens)
                PieceRemoval.DestroyToken(state, c, t);

            var enemyPlots = c.Plots.ToList();
            foreach (var p in enemyPlots)
                PieceRemoval.DestroyPlot(state, c, p, byExposure: false, engine.PublishEvent);

            int totalTokensDestroyed = enemyTokens.Count + enemyPlots.Count;
            int vpGained = enemyBuildings.Count + totalTokensDestroyed;
            engine.AwardVictoryPoints(Id, vpGained, $"Mob Raze tại Bãi #{c.Id}", c.Id);

            var looted = new List<ItemType>();

            // 1. Cướp trang bị nằm tại bãi trống (vd: phế tích Ruin).
            if (c.Items.Count > 0)
            {
                var ruinItem = c.Items[0];
                if (hundreds.AddItemToHoard(ruinItem))
                {
                    c.Items.RemoveAt(0);
                    looted.Add(ruinItem);
                }
            }

            // 2. Cướp tối đa 1 trang bị từ mỗi phe địch bị tàn phá tại bãi trống đó.
            foreach (var enemy in affectedEnemies)
            {
                var enemyItems = state.Factions[enemy].Items;
                if (enemyItems.Count == 0) continue;
                var stolen = enemyItems[0];
                if (hundreds.AddItemToHoard(stolen))
                {
                    enemyItems.RemoveAt(0);
                    looted.Add(stolen);
                }
            }

            if (vpGained > 0 || looted.Count > 0)
            {
                string lootText = looted.Count > 0 ? $", cướp [{string.Join(", ", looted)}] vào Hoard" : "";
                engine.AddLog($"Chuột Lửa — MOB RAZE tại bãi {c.Id}: phá {enemyBuildings.Count} nhà, {totalTokensDestroyed} token (+{vpGained} VP{lootText}).");
                engine.PublishEvent(new MobRazedEvent(c.Id, enemyBuildings.Count, totalTokensDestroyed, looted));
            }
        }
    }

    /// <summary>
    /// Quay xúc xắc Mob Die 3 mặt (Fox / Rabbit / Mouse — Hình 6) bằng mã băm tất định (không làm lệch seed bài hay xúc xắc giao tranh)
    /// và tự lan thêm 1 token Mob sang bãi trống kề có cùng chất vừa đổ (nếu còn token Mob trong kho).
    /// </summary>
    public void RollAndSpreadMobDie(GameEngine engine, HundredsState hundreds)
    {
        int seq = ++hundreds.MobDieRollSequence;
        uint h = 2166136261u;
        unchecked
        {
            h = (h ^ (uint)engine.State.DeckSeed) * 16777619u;
            h = (h ^ (uint)engine.State.RoundNumber) * 16777619u;
            h = (h ^ (uint)seq) * 16777619u;
        }

        Suit[] faces = { Suit.Fox, Suit.Rabbit, Suit.Mouse };
        Suit rolledSuit = faces[h % 3];
        hundreds.LastMobDieSuit = rolledSuit;
        hundreds.LastMobDiePlacedClearingId = null;

        if (hundreds.MobSupply > 0)
        {
            var mobClearings = engine.Board.Clearings
                .Where(c => c.HasToken(Id, TokenType.Mob))
                .ToList();

            var candidate = mobClearings
                .SelectMany(mc => engine.Board.Neighbors(mc.Id))
                .DistinctBy(adj => adj.Id)
                .Where(adj =>
                    !adj.IsBurrow &&
                    adj.Suit == rolledSuit &&
                    !adj.HasToken(Id, TokenType.Mob) &&
                    !adj.HasToken(FactionId.MarquiseCat, TokenType.Keep) &&
                    !adj.IsLockedBySnareFor(Id))
                .OrderByDescending(adj => adj.Buildings.Count(b => b.Owner != Id) + adj.Tokens.Count(t => t.Owner != Id))
                .ThenBy(adj => adj.Id)
                .FirstOrDefault();

            if (candidate is not null)
            {
                candidate.Tokens.Add(new Token(Id, TokenType.Mob));
                hundreds.MobSupply--;
                hundreds.LastMobDiePlacedClearingId = candidate.Id;
                engine.AddLog($"🎲 Chuột Lửa — Mob Die ra chất [{rolledSuit}] ⇒ Mob lan rộng sang bãi {candidate.Id}!");
                engine.PublishEvent(new MobDieRolledEvent(rolledSuit, candidate.Id));
                return;
            }
        }

        engine.AddLog($"🎲 Chuột Lửa — Mob Die ra chất [{rolledSuit}] (không có bãi kề chất {rolledSuit} trống để lan thêm Mob).");
        engine.PublishEvent(new MobDieRolledEvent(rolledSuit, null));
    }

    // ---------------------------------------------------------------- Daylight: Command, Warlord & Incite Mob

    private ActionResult ExecuteDaylight(GameEngine engine, GameAction action)
    {
        var hundreds = engine.State.Hundreds;
        SyncWarlordLocation(engine);

        return action switch
        {
            CraftAction c => CraftResolver.TryCraft(engine, Id, c.CardId, c.TakePointsInsteadOfHoard == true),
            InciteMobAction m => InciteMob(engine, hundreds, m),
            MoveAction m => Move(engine, hundreds, m),
            BattleAction b => Battle(engine, hundreds, b),
            BuildAction b => BuildStronghold(engine, hundreds, b),
            _ => ActionResult.Fail($"Chuột Lửa không hỗ trợ hành động {action.GetType().Name} trong Daylight.")
        };
    }

    private ActionResult Move(GameEngine engine, HundredsState hundreds, MoveAction m)
    {
        if (!engine.Board.TryGet(m.FromId, out var from))
            return ActionResult.Fail("Bãi trống không tồn tại.");

        bool movesWarlord = from.HasWarlord && (m.IncludeWarlord || m.Count > from.Warriors[Id] ||
                            (hundreds.CommandActionsRemaining == 0 && hundreds.WarlordActionsRemaining > 0));

        if (!CanSpendAction(hundreds, canUseWarlordPool: movesWarlord))
            return ActionResult.Fail("Đã hết hành động Command và Warlord trong lượt.");

        var check = engine.Board.CanMove(Id, m.FromId, m.ToId, m.Count);
        if (!check) return check;

        SpendAction(hundreds, preferWarlordPool: movesWarlord);
        engine.ExecuteMove(Id, m.FromId, m.ToId, m.Count, includeWarlord: movesWarlord);
        return ActionResult.Ok();
    }

    private ActionResult Battle(GameEngine engine, HundredsState hundreds, BattleAction b)
    {
        bool atWarlord = hundreds.WarlordClearingId == b.ClearingId;
        if (!CanSpendAction(hundreds, canUseWarlordPool: atWarlord))
            return ActionResult.Fail("Đã hết hành động Command và Warlord trong lượt.");

        var check = BattleResolver.Validate(engine.State, Id, b.ClearingId, b.Defender);
        if (!check) return check;

        SpendAction(hundreds, preferWarlordPool: atWarlord);
        engine.ResolveBattle(Id, b.ClearingId, b.Defender, BattleOptions.FromAction(b));
        return ActionResult.Ok();
    }

    private ActionResult BuildStronghold(GameEngine engine, HundredsState hundreds, BuildAction b)
    {
        if (b.Building != BuildingType.Stronghold)
            return ActionResult.Fail("Chuột Lửa chỉ xây Stronghold.");
        if (!engine.Board.TryGet(b.ClearingId, out var target))
            return ActionResult.Fail("Bãi trống không tồn tại.");

        bool atWarlord = hundreds.WarlordClearingId == b.ClearingId;
        if (!CanSpendAction(hundreds, canUseWarlordPool: atWarlord))
            return ActionResult.Fail("Đã hết hành động trong lượt.");
        if (hundreds.StrongholdsPlaced >= HundredsState.MaxStrongholds)
            return ActionResult.Fail($"Đã xây tối đa {HundredsState.MaxStrongholds} Stronghold.");
        if (target.HasToken(FactionId.MarquiseCat, TokenType.Keep))
            return ActionResult.Fail("Không thể xây Stronghold tại bãi có pháo đài Keep của Mèo.");
        if (target.IsLockedBySnareFor(Id))
            return ActionResult.Fail("Bãi trống đang bị khoá bởi bẫy Snare của Tộc Quạ.");
        if (!engine.Board.Rules(Id, b.ClearingId))
            return ActionResult.Fail("Phải kiểm soát bãi trống để xây Stronghold.");
        if (target.FreeSlots <= 0)
            return ActionResult.Fail("Bãi trống không còn ô xây.");
        if (target.HasBuilding(Id, BuildingType.Stronghold))
            return ActionResult.Fail("Bãi trống này đã có Stronghold.");

        SpendAction(hundreds, preferWarlordPool: atWarlord);
        target.Buildings.Add(new Building(Id, BuildingType.Stronghold));
        hundreds.StrongholdsPlaced++;
        engine.AddLog($"Chuột Lửa: xây Stronghold tại bãi {b.ClearingId}.");
        return ActionResult.Ok();
    }

    private ActionResult ExecuteEvening(GameEngine engine, GameAction action)
    {
        var hundreds = engine.State.Hundreds;
        SyncWarlordLocation(engine);

        return action switch
        {
            InciteMobAction m => InciteMob(engine, hundreds, m),
            _ => ActionResult.Fail("Trong pha Evening (Hoàng hôn), Chuột Lửa chỉ thực hiện Incite (bỏ bài khớp màu ô đất để đặt token Mob) hoặc Kết thúc lượt.")
        };
    }

    private ActionResult InciteMob(GameEngine engine, HundredsState hundreds, InciteMobAction m)
    {
        if (!engine.Board.TryGet(m.ClearingId, out var target) || target.IsBurrow)
            return ActionResult.Fail("Bãi trống không tồn tại.");
        if (target.EffectiveWarriors(Id) <= 0)
            return ActionResult.Fail("Ô đất phải có ít nhất 1 quân Chuột (tính cả Warlord) của bạn để đặt token Mob.");
        if (target.HasToken(Id, TokenType.Mob))
            return ActionResult.Fail("Ô đất này đã có token Mob rồi.");
        if (target.HasToken(FactionId.MarquiseCat, TokenType.Keep))
            return ActionResult.Fail("Không thể đặt token Mob tại bãi có pháo đài Keep của Mèo.");
        if (target.IsLockedBySnareFor(Id))
            return ActionResult.Fail("Bãi trống đang bị khoá bởi bẫy Snare của Tộc Quạ.");
        if (hundreds.MobSupply <= 0)
            return ActionResult.Fail("Không còn token Mob trong kho (tối đa 5 Mob).");

        Card? card = m.CardId.HasValue
            ? hundreds.Hand.FirstOrDefault(c => c.Id == m.CardId.Value && c.Matches(target.Suit))
            : hundreds.Hand.Where(c => c.Matches(target.Suit)).OrderBy(c => c.Suit == Suit.Bird ? 1 : 0).FirstOrDefault();

        if (card is null)
            return ActionResult.Fail($"Cần bỏ 1 lá bài khớp màu chất {target.Suit} để đặt token Mob.");

        hundreds.Hand.Remove(card);
        engine.State.DiscardCard(card);
        target.Tokens.Add(new Token(Id, TokenType.Mob));
        hundreds.MobSupply--;
        engine.AddLog($"Chuột Lửa (Incite): tiêu lá [{card.Name}] đặt 1 token Mob tại bãi {target.Id}.");
        engine.PublishEvent(new PublicRevealEvent(engine.State.AnnouncePublicCard(Id, card, PublicRevealKind.CardIncited, $"Incite · Đặt Mob tại bãi #{target.Id}")));

        if (hundreds.ActiveMood == MoodType.Jubilant && hundreds.MobSupply > 0)
        {
            RollAndSpreadMobDie(engine, hundreds);
        }

        return ActionResult.Ok();
    }

    private static bool CanSpendAction(HundredsState hundreds, bool canUseWarlordPool) =>
        hundreds.CommandActionsRemaining > 0 || (canUseWarlordPool && hundreds.WarlordActionsRemaining > 0);

    private static void SpendAction(HundredsState hundreds, bool preferWarlordPool)
    {
        if (preferWarlordPool && hundreds.WarlordActionsRemaining > 0)
            hundreds.WarlordActionsRemaining--;
        else
            hundreds.CommandActionsRemaining--;
    }

    private void SyncWarlordLocation(GameEngine engine)
    {
        var warlordClearing = engine.Board.Clearings.FirstOrDefault(c => c.HasWarlord);
        engine.State.Hundreds.WarlordClearingId = warlordClearing?.Id;
    }
}

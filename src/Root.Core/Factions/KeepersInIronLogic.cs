using Root.Core.Enums;
using Root.Core.Models;
using Root.Core.Rules;

namespace Root.Core.Factions;

/// <summary>
/// Tộc Lửng Mật (Keepers in Iron):
/// - Devout Knights: giảm -1 sát thương nhận vào khi giao tranh tại bãi có Di tích (Relic).
/// - Birdsong: Encamp (đổi 1 quân thành Waystation), Decamp (thu hồi Waystation thành 1 quân), Recruit (tiêu 1 lá bài tuyển 2 quân tại Waystation).
/// - Daylight: Craft (bằng Waystation), thực thi Retinue (Move, Battle, Delve khai quật Di tích, Recover thu hồi Di tích về bảng để ghi điểm).
/// - Evening: thêm tối đa 3 lá bài vào Retinue và rút 1 + số Waystation lá bài.
/// </summary>
public sealed class KeepersInIronLogic : IFactionLogic
{
    public const int StartingWarriors = 15;

    public FactionId Id => FactionId.KeepersInIron;

    public FactionState CreateState() => new KeepersState { WarriorSupply = StartingWarriors };

    public BattleModifiers GetBattleModifiers(GameState state, int clearingId, bool isAttacker) =>
        state.Clearings.TryGetValue(clearingId, out var c) && c.Relics.Count > 0 && c.Warriors[Id] > 0
            ? new BattleModifiers(HitsIgnored: 1)
            : default;

    public bool OnBirdsong(GameEngine engine)
    {
        engine.State.Keepers.RecruitedThisTurn = false;
        return false;
    }

    public void OnDaylight(GameEngine engine)
    {
        var k = engine.State.Keepers;
        k.CursorColumn = RetinueColumn.Move;
        k.CursorIndex = 0;
        k.RetinueCompleted = false;
        AdvanceCursorPastEmptyColumns(k);
    }

    public void OnEvening(GameEngine engine)
    {
        var k = engine.State.Keepers;
        k.CardsAddedToRetinueThisTurn = 0;
        int draw = 1 + k.WaystationsPlacedCount;
        engine.DrawCards(Id, draw);
    }

    public ActionResult TryExecute(GameEngine engine, GameAction action) => engine.State.CurrentPhase switch
    {
        TurnPhase.Birdsong => ExecuteBirdsong(engine, action),
        TurnPhase.Daylight => ExecuteDaylight(engine, action),
        TurnPhase.Evening => ExecuteEvening(engine, action),
        _ => ActionResult.Fail("Pha hiện tại không hợp lệ.")
    };

    public ActionResult TryEndPhase(GameEngine engine) => ActionResult.Ok();

    // ---------------------------------------------------------------- Helpers cho UI & Retinue

    public static DecreeCard? CurrentRetinueCard(KeepersState k)
    {
        if (k.RetinueCompleted) return null;
        var list = k.Retinue[k.CursorColumn];
        return k.CursorIndex < list.Count ? list[k.CursorIndex] : null;
    }

    private static void AdvanceCursor(KeepersState k)
    {
        k.CursorIndex++;
        AdvanceCursorPastEmptyColumns(k);
    }

    private static void AdvanceCursorPastEmptyColumns(KeepersState k)
    {
        var cols = Enum.GetValues<RetinueColumn>();
        while (true)
        {
            var list = k.Retinue[k.CursorColumn];
            if (k.CursorIndex < list.Count) return;

            int nextIdx = Array.IndexOf(cols, k.CursorColumn) + 1;
            if (nextIdx >= cols.Length)
            {
                k.RetinueCompleted = true;
                return;
            }
            k.CursorColumn = cols[nextIdx];
            k.CursorIndex = 0;
        }
    }

    public static IReadOnlyList<int> GetValidEncampClearings(GameEngine engine)
    {
        var k = engine.State.Keepers;
        if (k.WaystationsPlaced.Values.All(v => v)) return Array.Empty<int>();
        return engine.Board.Clearings
            .Where(c =>
                !c.IsBurrow &&
                c.Warriors[FactionId.KeepersInIron] > 0 &&
                c.FreeSlots > 0 &&
                !c.HasBuilding(FactionId.KeepersInIron, BuildingType.Waystation) &&
                !c.IsLockedBySnareFor(FactionId.KeepersInIron))
            .Select(c => c.Id)
            .ToList();
    }

    public static IReadOnlyList<int> GetValidDecampClearings(GameEngine engine) =>
        engine.Board.Clearings
            .Where(c => c.HasBuilding(FactionId.KeepersInIron, BuildingType.Waystation))
            .Select(c => c.Id)
            .ToList();

    public static IReadOnlyList<int> GetValidRecruitClearings(GameEngine engine)
    {
        var k = engine.State.Keepers;
        if (k.WarriorSupply <= 0 || k.Hand.Count == 0) return Array.Empty<int>();
        return engine.Board.Clearings
            .Where(c =>
                c.HasBuilding(FactionId.KeepersInIron, BuildingType.Waystation) &&
                k.Hand.Any(card => card.Matches(c.Suit)))
            .Select(c => c.Id)
            .ToList();
    }

    public static IReadOnlyList<int> GetValidDelveOrRecoverClearings(GameEngine engine)
    {
        var k = engine.State.Keepers;
        var cur = CurrentRetinueCard(k);
        if (cur is null || k.CursorColumn != RetinueColumn.Delve)
        {
            // Ngoài Retinue Delve, luôn có thể Recover tại Waystation nếu có Relic
            return engine.Board.Clearings
                .Where(c => c.Relics.Count > 0 && c.HasBuilding(FactionId.KeepersInIron, BuildingType.Waystation))
                .Select(c => c.Id)
                .ToList();
        }
        return engine.Board.Clearings
            .Where(c =>
                !c.IsBurrow &&
                cur.Card.Matches(c.Suit) &&
                c.Warriors[FactionId.KeepersInIron] > 0 &&
                c.Relics.Count > 0)
            .Select(c => c.Id)
            .ToList();
    }

    // ---------------------------------------------------------------- Birdsong: Encamp, Decamp & Recruit

    private ActionResult ExecuteBirdsong(GameEngine engine, GameAction action)
    {
        var k = engine.State.Keepers;
        return action switch
        {
            EncampAction e => Encamp(engine, k, e.ClearingId, e.WaystationSuit),
            DecampAction d => Decamp(engine, k, d.ClearingId),
            RecruitAction r => Recruit(engine, k, r.ClearingId ?? 0),
            _ => ActionResult.Fail("Birdsong của Lửng Mật gồm Encamp (dựng Waystation), Decamp (thu hồi Waystation) và Recruit.")
        };
    }

    private ActionResult Encamp(GameEngine engine, KeepersState k, int clearingId, Suit? preferredSuit)
    {
        if (!engine.Board.TryGet(clearingId, out var c) || c.IsBurrow)
            return ActionResult.Fail("Bãi trống không tồn tại.");
        if (c.Warriors[Id] <= 0)
            return ActionResult.Fail("Cần ít nhất 1 quân Lửng Mật tại bãi để dựng Waystation (Encamp).");
        if (c.FreeSlots <= 0)
            return ActionResult.Fail("Bãi trống không còn ô xây.");
        if (c.HasBuilding(Id, BuildingType.Waystation))
            return ActionResult.Fail("Bãi này đã có Waystation rồi.");
        if (c.IsLockedBySnareFor(Id))
            return ActionResult.Fail("Bãi trống đang bị khoá bởi bẫy Snare.");

        Suit chosen = preferredSuit is Suit ps && k.WaystationsPlaced.TryGetValue(ps, out bool used) && !used
            ? ps
            : k.WaystationsPlaced.FirstOrDefault(kv => !kv.Value).Key;
        if (k.WaystationsPlaced[chosen])
            return ActionResult.Fail("Đã dựng tối đa 3 Waystation trên bản đồ.");

        c.Warriors[Id]--;
        k.WarriorSupply++;
        c.Buildings.Add(new Building(Id, BuildingType.Waystation));
        k.WaystationsPlaced[chosen] = true;
        engine.AddLog($"🦡 Lửng Mật (Encamp): đổi 1 quân thành Waystation ({chosen}) tại bãi #{c.Id}.");
        return ActionResult.Ok();
    }

    private ActionResult Decamp(GameEngine engine, KeepersState k, int clearingId)
    {
        if (!engine.Board.TryGet(clearingId, out var c))
            return ActionResult.Fail("Bãi trống không tồn tại.");
        var ws = c.Buildings.FirstOrDefault(b => b.Owner == Id && b.Type == BuildingType.Waystation);
        if (ws is null)
            return ActionResult.Fail("Bãi này không có Waystation của Lửng Mật.");

        c.Buildings.Remove(ws);
        var placedKey = k.WaystationsPlaced.FirstOrDefault(kv => kv.Value).Key;
        if (k.WaystationsPlaced.ContainsKey(placedKey))
            k.WaystationsPlaced[placedKey] = false;

        if (k.WarriorSupply > 0)
        {
            c.Warriors[Id]++;
            k.WarriorSupply--;
        }
        engine.AddLog($"🦡 Lửng Mật (Decamp): thu hồi Waystation tại bãi #{c.Id} về kho (+1 quân).");
        return ActionResult.Ok();
    }

    private ActionResult Recruit(GameEngine engine, KeepersState k, int clearingId)
    {
        if (!engine.Board.TryGet(clearingId, out var c) || !c.HasBuilding(Id, BuildingType.Waystation))
            return ActionResult.Fail("Chỉ có thể Recruit tại bãi có Waystation.");
        if (k.WarriorSupply <= 0)
            return ActionResult.Fail("Đã hết quân trong kho dự bị.");

        var card = k.Hand.Where(h => h.Matches(c.Suit)).OrderBy(h => h.Suit == Suit.Bird ? 1 : 0).FirstOrDefault();
        if (card is null)
            return ActionResult.Fail($"Cần bỏ 1 lá bài khớp chất {c.Suit} để tuyển quân tại bãi #{c.Id}.");

        k.Hand.Remove(card);
        engine.State.DiscardCard(card);
        int spawn = Math.Min(2, k.WarriorSupply);
        c.Warriors[Id] += spawn;
        k.WarriorSupply -= spawn;
        k.RecruitedThisTurn = true;
        if (spawn > 0)
            engine.State.RecordFeedbackPopup(FeedbackPopupKind.WarriorsRecruited, Id, spawn, $"Tuyển +{spawn} quân tại Bãi #{c.Id}", c.Id);
        engine.AddLog($"🦡 Lửng Mật (Recruit): tiêu [{card.Name}] tuyển +{spawn} quân tại Waystation bãi #{c.Id}.");
        return ActionResult.Ok();
    }

    // ---------------------------------------------------------------- Daylight: Craft, Retinue & Recover

    private ActionResult ExecuteDaylight(GameEngine engine, GameAction action)
    {
        var k = engine.State.Keepers;
        return action switch
        {
            CraftAction c => CraftResolver.TryCraft(engine, Id, c.CardId),
            RecoverRelicAction rec => RecoverRelic(engine, k, rec.ClearingId, rec.RelicId),
            MoveAction m => ResolveRetinueMove(engine, k, m),
            BattleAction b => ResolveRetinueBattle(engine, k, b),
            DelveAction d => ResolveRetinueDelve(engine, k, d),
            _ => ActionResult.Fail("Daylight của Lửng Mật gồm Craft, thực thi Retinue (Move, Battle, Delve) và Recover Relic.")
        };
    }

    private ActionResult ResolveRetinueMove(GameEngine engine, KeepersState k, MoveAction m)
    {
        var cur = CurrentRetinueCard(k);
        if (cur is null || k.CursorColumn != RetinueColumn.Move)
            return ActionResult.Fail("Hiện không ở bước Move trong Retinue (hoặc Retinue đã hoàn tất).");
        if (!engine.Board.TryGet(m.FromId, out var from))
            return ActionResult.Fail("Bãi xuất phát không tồn tại.");
        if (!cur.Card.Matches(from.Suit))
            return ActionResult.Fail($"Lá Retinue hiện tại ({cur.Card.Suit}) yêu cầu xuất phát từ bãi {cur.Card.Suit}.");

        // Khi quân Lửng Mật hành quân, hộ tống tối đa số Di tích bằng số quân di chuyển (mỗi quân mang được 1 Relic)
        var can = engine.Board.CanMove(Id, m.FromId, m.ToId, m.Count);
        if (!can) return can;

        int relicsToCarry = Math.Min(m.Count, from.Relics.Count);
        engine.ExecuteMove(Id, m.FromId, m.ToId, m.Count);

        if (relicsToCarry > 0 && engine.Board.TryGet(m.ToId, out var dest))
        {
            for (int i = 0; i < relicsToCarry; i++)
            {
                var rel = from.Relics[0];
                from.Relics.RemoveAt(0);
                dest.Relics.Add(rel);
            }
            engine.AddLog($"🏺 Lửng Mật hộ tống {relicsToCarry} Di tích từ Bãi #{m.FromId} sang Bãi #{m.ToId}.");
        }

        AdvanceCursor(k);
        return ActionResult.Ok();
    }

    private ActionResult ResolveRetinueBattle(GameEngine engine, KeepersState k, BattleAction b)
    {
        var cur = CurrentRetinueCard(k);
        if (cur is null || k.CursorColumn != RetinueColumn.Battle)
            return ActionResult.Fail("Hiện không ở bước Battle trong Retinue.");
        if (!engine.Board.TryGet(b.ClearingId, out var c) || !cur.Card.Matches(c.Suit))
            return ActionResult.Fail($"Lá Retinue hiện tại ({cur.Card.Suit}) yêu cầu giao tranh tại bãi {cur.Card.Suit}.");

        var can = BattleResolver.Validate(engine.State, Id, b.ClearingId, b.Defender);
        if (!can) return can;
        engine.ResolveBattle(Id, b.ClearingId, b.Defender, BattleOptions.FromAction(b));
        AdvanceCursor(k);
        return ActionResult.Ok();
    }

    private ActionResult ResolveRetinueDelve(GameEngine engine, KeepersState k, DelveAction d)
    {
        var cur = CurrentRetinueCard(k);
        if (cur is null || k.CursorColumn != RetinueColumn.Delve)
            return ActionResult.Fail("Hiện không ở bước Delve trong Retinue.");
        if (!engine.Board.TryGet(d.ClearingId, out var c) || c.IsBurrow)
            return ActionResult.Fail("Bãi trống không tồn tại.");
        if (!cur.Card.Matches(c.Suit))
            return ActionResult.Fail($"Lá Retinue hiện tại ({cur.Card.Suit}) yêu cầu Delve tại bãi {c.Suit}.");
        if (c.Warriors[Id] <= 0)
            return ActionResult.Fail("Cần có quân Lửng Mật tại bãi để khai quật Di tích (Delve).");
        if (c.Relics.Count == 0)
            return ActionResult.Fail("Bãi này không có Di tích nào để khai quật.");

        var relic = d.RelicId.HasValue
            ? c.Relics.FirstOrDefault(r => r.Id == d.RelicId.Value) ?? c.Relics[0]
            : c.Relics[0];
        relic.IsRevealed = true;

        // Nếu chưa kiểm soát bãi khi Delve, lá Retinue bị bỏ về Discard
        bool rulesClearing = engine.Board.Rules(Id, c.Id);
        if (!rulesClearing)
        {
            k.Retinue[RetinueColumn.Delve].RemoveAt(k.CursorIndex);
            engine.State.DiscardCard(cur.Card);
            engine.AddLog($"🦡 Lửng Mật (Delve): lật Di tích {relic.Type} (+{relic.Value} VP) tại Bãi #{c.Id}, nhưng chưa kiểm soát bãi nên mất 1 lá Retinue.");
            AdvanceCursorPastEmptyColumns(k);
        }
        else
        {
            engine.AddLog($"🦡 Lửng Mật (Delve): khai quật thành công Di tích {relic.Type} ({relic.Value} VP) tại Bãi #{c.Id}!");
            AdvanceCursor(k);
        }

        // Nếu tại chính bãi đó có Waystation → thu hồi (Recover) ngay lập tức
        if (c.HasBuilding(Id, BuildingType.Waystation))
        {
            RecoverSingleRelic(engine, k, c, relic);
        }

        return ActionResult.Ok();
    }

    private ActionResult RecoverRelic(GameEngine engine, KeepersState k, int clearingId, int? relicId)
    {
        if (!engine.Board.TryGet(clearingId, out var c) || !c.HasBuilding(Id, BuildingType.Waystation))
            return ActionResult.Fail("Chỉ có thể thu hồi Di tích (Recover) tại bãi có Waystation của Lửng Mật.");
        if (c.Relics.Count == 0)
            return ActionResult.Fail("Không có Di tích nào tại bãi này để thu hồi.");

        var relic = relicId.HasValue
            ? c.Relics.FirstOrDefault(r => r.Id == relicId.Value) ?? c.Relics[0]
            : c.Relics[0];
        RecoverSingleRelic(engine, k, c, relic);
        return ActionResult.Ok();
    }

    private void RecoverSingleRelic(GameEngine engine, KeepersState k, Clearing c, RelicPiece relic)
    {
        c.Relics.Remove(relic);
        relic.IsRevealed = true;
        k.RecoveredRelics.Add(relic);

        // Nếu vừa hoàn thành đủ 1 bộ 3 loại (Tablet + Jewel + Idol) → thưởng thêm +2 VP!
        int minSetBefore = Enum.GetValues<RelicType>().Min(t => k.RecoveredRelics.Count(x => x.Type == t) - (t == relic.Type ? 1 : 0));
        int minSetAfter = Enum.GetValues<RelicType>().Min(t => k.RecoveredRelics.Count(x => x.Type == t));
        int setBonus = minSetAfter > minSetBefore ? 2 : 0;
        int totalVp = relic.Value + setBonus;

        engine.AwardVictoryPoints(Id, totalVp, $"Thu hồi {relic.Type}{(setBonus > 0 ? " + Bộ đủ 3!" : "")}", c.Id);
        engine.AddLog($"🏆 Lửng Mật (Recover): thu hồi {relic.Type} tại Bãi #{c.Id} (+{totalVp} VP).");
    }

    // ---------------------------------------------------------------- Evening: Add to Retinue

    private ActionResult ExecuteEvening(GameEngine engine, GameAction action)
    {
        var k = engine.State.Keepers;
        if (action is not AddToRetinueAction add)
            return ActionResult.Fail("Trong pha Evening, Lửng Mật chỉ thêm bài vào Retinue (tối đa 3 lá/lượt) hoặc Kết thúc lượt.");

        if (k.CardsAddedToRetinueThisTurn >= KeepersState.MaxCardsAddedPerEvening)
            return ActionResult.Fail("Mỗi buổi tối chỉ được thêm tối đa 3 lá bài vào Retinue.");
        if (k.RetinueTotalCount >= KeepersState.MaxRetinueSize)
            return ActionResult.Fail($"Retinue đã đạt tối đa {KeepersState.MaxRetinueSize} lá bài.");

        var card = k.Hand.FirstOrDefault(c => c.Id == add.CardId);
        if (card is null)
            return ActionResult.Fail("Lá bài không có trên tay Lửng Mật.");

        k.Hand.Remove(card);
        k.Retinue[add.Column].Add(new DecreeCard(card, IsVizier: false));
        k.CardsAddedToRetinueThisTurn++;
        engine.AddLog($"📜 Lửng Mật: thêm [{card.Name}] vào cột {add.Column} của Retinue.");
        return ActionResult.Ok();
    }
}

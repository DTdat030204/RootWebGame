using Root.Core.Enums;
using Root.Core.Models;
using Root.Core.Rules;

namespace Root.Core.Factions;

/// <summary>
/// Liên Minh Rừng Xanh (Woodland Alliance):
/// - Guerrilla War: khi phòng thủ, luôn lấy xúc xắc CAO hơn (đã xử lý trong BattleResolver).
/// - Outrage: khi phe khác di chuyển vào hoặc phá token Sympathy, phe đó phải nộp 1 lá bài khớp chất vào Supporters.
/// - Birdsong: Revolt (tiêu 2 Supporters khớp chất đặt Base + quân + 1 Officer) &amp; Spread Sympathy (tiêu Supporters đặt Sympathy + ghi VP).
/// - Daylight: Craft (bằng Sympathy), Mobilize (đưa bài từ tay vào Supporters), Train (tiêu bài khớp Base tăng +1 Officer).
/// - Evening: Military Operations (Move, Battle, Recruit tại Base, Organize đổi 1 quân thành 1 Sympathy) và rút 1 + số Base lá bài.
/// </summary>
public sealed class WoodlandAllianceLogic : IFactionLogic
{
    public const int StartingWarriors = 10;

    public FactionId Id => FactionId.WoodlandAlliance;

    public FactionState CreateState() => new AllianceState { WarriorSupply = StartingWarriors };

    public BattleModifiers GetBattleModifiers(GameState state, int clearingId, bool isAttacker) =>
        !isAttacker ? new BattleModifiers(SwapDiceForDefender: true) : default;

    public bool OnBirdsong(GameEngine engine) => false;

    public void OnDaylight(GameEngine engine)
    {
        // Daylight cho phép Craft, Mobilize, Train tự do miễn còn bài hợp lệ.
    }

    public void OnEvening(GameEngine engine)
    {
        var alliance = engine.State.Alliance;
        alliance.OperationsRemaining = alliance.Officers;
        int drawCount = 1 + alliance.BasesPlacedCount;
        engine.DrawCards(Id, drawCount);
    }

    public ActionResult TryExecute(GameEngine engine, GameAction action) => engine.State.CurrentPhase switch
    {
        TurnPhase.Birdsong => ExecuteBirdsong(engine, action),
        TurnPhase.Daylight => ExecuteDaylight(engine, action),
        TurnPhase.Evening => ExecuteEvening(engine, action),
        _ => ActionResult.Fail("Pha hiện tại không hợp lệ.")
    };

    public ActionResult TryEndPhase(GameEngine engine) => ActionResult.Ok();

    // ---------------------------------------------------------------- Outrage Trigger (gọi từ GameEngine & PieceRemoval)

    public static void TriggerOutrage(GameState state, FactionId offender, Clearing clearing, Action<GameEvent>? emit = null)
    {
        if (offender == FactionId.WoodlandAlliance) return;
        if (!state.TurnOrder.Contains(FactionId.WoodlandAlliance) ||
            !state.Factions.TryGetValue(FactionId.WoodlandAlliance, out var fs) ||
            fs is not AllianceState alliance)
        {
            return;
        }

        var offenderHand = state.Factions[offender].Hand;
        var card = offenderHand.FirstOrDefault(c => c.Matches(clearing.Suit));
        if (card is not null)
        {
            offenderHand.Remove(card);
            AddSupporter(alliance, card, state);
            state.Log.Add($"✊ Outrage tại Bãi #{clearing.Id}: {offender} phải nộp [{card.Name}] vào Supporters của Liên Minh!");
        }
        else if (state.Deck.Count > 0)
        {
            var top = state.Deck[^1];
            state.Deck.RemoveAt(state.Deck.Count - 1);
            AddSupporter(alliance, top, state);
            state.Log.Add($"✊ Outrage tại Bãi #{clearing.Id}: {offender} không có bài {clearing.Suit} — Liên Minh rút 1 lá từ bộ bài vào Supporters!");
        }
    }

    private static void AddSupporter(AllianceState alliance, Card card, GameState state)
    {
        if (alliance.Supporters.Count >= alliance.SupporterLimit)
        {
            state.DiscardCard(card);
            return;
        }
        alliance.Supporters.Add(card);
    }

    // ---------------------------------------------------------------- Helpers cho UI

    public static IReadOnlyList<int> GetValidRevoltClearings(GameEngine engine)
    {
        var alliance = engine.State.Alliance;
        return engine.Board.Clearings
            .Where(c =>
                !c.IsBurrow &&
                c.HasToken(FactionId.WoodlandAlliance, TokenType.Sympathy) &&
                alliance.BasesPlaced.TryGetValue(c.Suit, out bool built) && !built &&
                c.FreeSlots > 0 &&
                !c.HasToken(FactionId.MarquiseCat, TokenType.Keep) &&
                !c.IsLockedBySnareFor(FactionId.WoodlandAlliance) &&
                alliance.Supporters.Count(s => s.Matches(c.Suit)) >= 2)
            .Select(c => c.Id)
            .ToList();
    }

    public static IReadOnlyList<int> GetValidSympathyClearings(GameEngine engine)
    {
        var alliance = engine.State.Alliance;
        if (alliance.SympathySupply <= 0) return Array.Empty<int>();
        int cost = alliance.NextSympathyCost;

        var existingSympathy = engine.Board.Clearings
            .Where(c => c.HasToken(FactionId.WoodlandAlliance, TokenType.Sympathy))
            .ToList();

        return engine.Board.Clearings
            .Where(c =>
                !c.IsBurrow &&
                !c.HasToken(FactionId.WoodlandAlliance, TokenType.Sympathy) &&
                !c.HasToken(FactionId.MarquiseCat, TokenType.Keep) &&
                !c.IsLockedBySnareFor(FactionId.WoodlandAlliance) &&
                (existingSympathy.Count == 0 || existingSympathy.Any(sc => sc.ConnectedClearings.Contains(c.Id))) &&
                alliance.Supporters.Count(s => s.Matches(c.Suit)) >= cost)
            .Select(c => c.Id)
            .ToList();
    }

    public static IReadOnlyList<int> GetValidRecruitClearings(GameEngine engine)
    {
        var alliance = engine.State.Alliance;
        if (alliance.WarriorSupply <= 0 || alliance.OperationsRemaining <= 0) return Array.Empty<int>();
        return engine.Board.Clearings
            .Where(c => c.HasBuilding(FactionId.WoodlandAlliance, BuildingType.Base))
            .Select(c => c.Id)
            .ToList();
    }

    public static IReadOnlyList<int> GetValidOrganizeClearings(GameEngine engine)
    {
        var alliance = engine.State.Alliance;
        if (alliance.SympathySupply <= 0 || alliance.OperationsRemaining <= 0) return Array.Empty<int>();
        return engine.Board.Clearings
            .Where(c =>
                !c.IsBurrow &&
                c.Warriors[FactionId.WoodlandAlliance] > 0 &&
                !c.HasToken(FactionId.WoodlandAlliance, TokenType.Sympathy) &&
                !c.HasToken(FactionId.MarquiseCat, TokenType.Keep) &&
                !c.IsLockedBySnareFor(FactionId.WoodlandAlliance))
            .Select(c => c.Id)
            .ToList();
    }

    // ---------------------------------------------------------------- Birdsong

    private ActionResult ExecuteBirdsong(GameEngine engine, GameAction action)
    {
        var alliance = engine.State.Alliance;
        return action switch
        {
            RevoltAction r => Revolt(engine, alliance, r.ClearingId),
            SpreadSympathyAction s => SpreadSympathy(engine, alliance, s.ClearingId),
            _ => ActionResult.Fail("Trong pha Birdsong, Liên Minh chỉ thực hiện Khởi nghĩa (Revolt) hoặc Lan tỏa Cảm tình (Spread Sympathy).")
        };
    }

    private ActionResult Revolt(GameEngine engine, AllianceState alliance, int clearingId)
    {
        if (!engine.Board.TryGet(clearingId, out var c) || c.IsBurrow)
            return ActionResult.Fail("Bãi trống không tồn tại.");
        if (!c.HasToken(Id, TokenType.Sympathy))
            return ActionResult.Fail("Chỉ có thể Khởi nghĩa (Revolt) tại bãi đang có token Sympathy.");
        if (alliance.BasesPlaced[c.Suit])
            return ActionResult.Fail($"Đã xây Căn cứ (Base) chất {c.Suit} rồi.");
        if (c.HasToken(FactionId.MarquiseCat, TokenType.Keep))
            return ActionResult.Fail("Không thể Khởi nghĩa tại bãi có pháo đài Keep của Mèo.");
        if (c.IsLockedBySnareFor(Id))
            return ActionResult.Fail("Bãi trống đang bị khoá bởi bẫy Snare.");
        if (c.FreeSlots <= 0)
            return ActionResult.Fail("Bãi trống không còn ô xây để dựng Base.");

        var matching = alliance.Supporters
            .Where(s => s.Matches(c.Suit))
            .OrderBy(s => s.Suit == Suit.Bird ? 1 : 0)
            .Take(2)
            .ToList();
        if (matching.Count < 2)
            return ActionResult.Fail($"Cần ít nhất 2 lá Supporters khớp chất {c.Suit} để Khởi nghĩa.");

        foreach (var card in matching)
        {
            alliance.Supporters.Remove(card);
            engine.State.DiscardCard(card);
        }

        // Phá hủy toàn bộ quân/công trình/token/plot của các phe địch tại bãi khởi nghĩa
        foreach (var enemy in Enum.GetValues<FactionId>().Where(f => f != Id))
        {
            int removed = c.Warriors[enemy];
            if (removed > 0)
            {
                c.Warriors[enemy] = 0;
                engine.State.Factions[enemy].WarriorSupply += removed;
                if (enemy == FactionId.MarquiseCat)
                    PieceRemoval.TryTriggerFieldHospital(engine.State, c, removed);
            }
            if (enemy == FactionId.LordOfTheHundreds && c.HasWarlord)
            {
                c.HasWarlord = false;
                engine.State.Hundreds.WarlordClearingId = null;
            }
        }
        foreach (var b in c.Buildings.Where(b => b.Owner != Id).ToList())
            PieceRemoval.DestroyBuilding(engine.State, c, b, engine.PublishEvent);
        foreach (var t in c.Tokens.Where(t => t.Owner != Id).ToList())
            PieceRemoval.DestroyToken(engine.State, c, t);
        foreach (var p in c.Plots.ToList())
            PieceRemoval.DestroyPlot(engine.State, c, p, byExposure: false, engine.PublishEvent);

        // Dựng Base + đặt quân bằng số lượng Sympathy cùng chất đang có + 1 Officer
        c.Buildings.Add(new Building(Id, BuildingType.Base));
        alliance.BasesPlaced[c.Suit] = true;

        int symCount = engine.Board.Clearings.Count(cl => cl.Suit == c.Suit && cl.HasToken(Id, TokenType.Sympathy));
        int spawn = Math.Min(symCount, alliance.WarriorSupply);
        if (spawn > 0)
        {
            c.Warriors[Id] += spawn;
            alliance.WarriorSupply -= spawn;
        }
        if (alliance.WarriorSupply > 0)
        {
            alliance.WarriorSupply--;
            alliance.Officers++;
        }

        engine.AddLog($"✊ Liên Minh (Revolt): quét sạch bãi #{c.Id}, dựng Base ({c.Suit}) + {spawn} quân và +1 Sĩ quan!");
        return ActionResult.Ok();
    }

    private ActionResult SpreadSympathy(GameEngine engine, AllianceState alliance, int clearingId)
    {
        if (!engine.Board.TryGet(clearingId, out var c) || c.IsBurrow)
            return ActionResult.Fail("Bãi trống không tồn tại.");
        if (c.HasToken(Id, TokenType.Sympathy))
            return ActionResult.Fail("Bãi này đã có token Sympathy rồi.");
        if (alliance.SympathySupply <= 0)
            return ActionResult.Fail("Đã hết token Sympathy trong kho.");
        if (c.HasToken(FactionId.MarquiseCat, TokenType.Keep))
            return ActionResult.Fail("Không thể đặt Sympathy tại bãi có pháo đài Keep.");
        if (c.IsLockedBySnareFor(Id))
            return ActionResult.Fail("Bãi trống đang bị khoá bởi bẫy Snare.");

        bool hasAnySympathy = engine.Board.Clearings.Any(cl => cl.HasToken(Id, TokenType.Sympathy));
        if (hasAnySympathy && !c.ConnectedClearings.Any(nid => engine.Board.TryGet(nid, out var adj) && adj.HasToken(Id, TokenType.Sympathy)))
            return ActionResult.Fail("Phải chọn bãi kề với một bãi đã có Sympathy.");

        int cost = alliance.NextSympathyCost;
        var matching = alliance.Supporters
            .Where(s => s.Matches(c.Suit))
            .OrderBy(s => s.Suit == Suit.Bird ? 1 : 0)
            .Take(cost)
            .ToList();
        if (matching.Count < cost)
            return ActionResult.Fail($"Cần {cost} lá Supporters khớp chất {c.Suit} để đặt Sympathy.");

        foreach (var card in matching)
        {
            alliance.Supporters.Remove(card);
            engine.State.DiscardCard(card);
        }

        int trackIdx = Math.Clamp(alliance.SympathyPlaced, 0, AllianceState.SympathyVpTrack.Length - 1);
        int vp = AllianceState.SympathyVpTrack[trackIdx];
        c.Tokens.Add(new Token(Id, TokenType.Sympathy));
        alliance.SympathySupply--;

        if (vp > 0)
            engine.AwardVictoryPoints(Id, vp, $"Spread Sympathy tại Bãi #{c.Id}", c.Id);

        engine.AddLog($"🌿 Liên Minh (Sympathy): tiêu {cost} Supporters đặt Sympathy tại bãi #{c.Id} (+{vp} VP).");
        return ActionResult.Ok();
    }

    // ---------------------------------------------------------------- Daylight: Craft, Mobilize & Train

    private ActionResult ExecuteDaylight(GameEngine engine, GameAction action)
    {
        var alliance = engine.State.Alliance;
        return action switch
        {
            CraftAction c => CraftResolver.TryCraft(engine, Id, c.CardId),
            MobilizeAction m => Mobilize(engine, alliance, m.CardId),
            TrainAction t => Train(engine, alliance, t.CardId),
            _ => ActionResult.Fail("Daylight của Liên Minh chỉ cho phép Craft, Mobilize (đưa bài vào Supporters) hoặc Train (tuyển Sĩ quan).")
        };
    }

    private ActionResult Mobilize(GameEngine engine, AllianceState alliance, int cardId)
    {
        var card = alliance.Hand.FirstOrDefault(c => c.Id == cardId);
        if (card is null)
            return ActionResult.Fail("Lá bài không có trên tay Liên Minh.");
        if (alliance.Supporters.Count >= alliance.SupporterLimit)
            return ActionResult.Fail("Chưa có Căn cứ (Base) nên Supporters tối đa chỉ giữ được 5 lá.");

        alliance.Hand.Remove(card);
        alliance.Supporters.Add(card);
        engine.AddLog($"✊ Liên Minh (Mobilize): đưa 1 lá bài từ tay vào chồng Supporters ({alliance.Supporters.Count} lá).");
        return ActionResult.Ok();
    }

    private ActionResult Train(GameEngine engine, AllianceState alliance, int cardId)
    {
        if (alliance.WarriorSupply <= 0)
            return ActionResult.Fail("Đã hết quân trong kho để thăng cấp Sĩ quan (Officer).");

        var card = alliance.Hand.FirstOrDefault(c => c.Id == cardId);
        if (card is null)
            return ActionResult.Fail("Lá bài không có trên tay Liên Minh.");

        bool matchesAnyBase = alliance.BasesPlaced.Any(kv => kv.Value && card.Matches(kv.Key));
        if (!matchesAnyBase)
            return ActionResult.Fail("Phải dùng lá bài khớp chất với một Căn cứ (Base) đã dựng trên sân (hoặc bài Chim).");

        alliance.Hand.Remove(card);
        engine.State.DiscardCard(card);
        alliance.WarriorSupply--;
        alliance.Officers++;
        engine.AddLog($"🎖 Liên Minh (Train): tiêu [{card.Name}] phong thêm +1 Sĩ quan (tổng {alliance.Officers} Officers).");
        return ActionResult.Ok();
    }

    // ---------------------------------------------------------------- Evening: Military Operations

    private ActionResult ExecuteEvening(GameEngine engine, GameAction action)
    {
        var alliance = engine.State.Alliance;
        if (alliance.OperationsRemaining <= 0)
            return ActionResult.Fail("Đã hết lượt Military Operations (Officers) trong buổi tối.");

        return action switch
        {
            MoveAction m => Move(engine, alliance, m),
            BattleAction b => Battle(engine, alliance, b),
            RecruitAction r => Recruit(engine, alliance, r.ClearingId ?? 0),
            OrganizeAction o => Organize(engine, alliance, o.ClearingId),
            _ => ActionResult.Fail("Evening của Liên Minh chỉ thực hiện Move, Battle, Recruit hoặc Organize.")
        };
    }

    private ActionResult Move(GameEngine engine, AllianceState alliance, MoveAction m)
    {
        var can = engine.Board.CanMove(Id, m.FromId, m.ToId, m.Count);
        if (!can) return can;
        engine.ExecuteMove(Id, m.FromId, m.ToId, m.Count);
        alliance.OperationsRemaining--;
        return ActionResult.Ok();
    }

    private ActionResult Battle(GameEngine engine, AllianceState alliance, BattleAction b)
    {
        var can = BattleResolver.Validate(engine.State, Id, b.ClearingId, b.Defender);
        if (!can) return can;
        engine.ResolveBattle(Id, b.ClearingId, b.Defender, BattleOptions.FromAction(b));
        alliance.OperationsRemaining--;
        return ActionResult.Ok();
    }

    private ActionResult Recruit(GameEngine engine, AllianceState alliance, int clearingId)
    {
        if (!engine.Board.TryGet(clearingId, out var c) || !c.HasBuilding(Id, BuildingType.Base))
            return ActionResult.Fail("Chỉ có thể Recruit tại bãi có Căn cứ (Base) của Liên Minh.");
        if (alliance.WarriorSupply <= 0)
            return ActionResult.Fail("Đã hết quân trong kho dự bị.");

        c.Warriors[Id]++;
        alliance.WarriorSupply--;
        alliance.OperationsRemaining--;
        engine.State.RecordFeedbackPopup(FeedbackPopupKind.WarriorsRecruited, Id, 1, $"Tuyển +1 quân tại Bãi #{c.Id}", c.Id);
        engine.AddLog($"🌿 Liên Minh (Recruit): tuyển +1 quân tại Base bãi #{c.Id}.");
        return ActionResult.Ok();
    }

    private ActionResult Organize(GameEngine engine, AllianceState alliance, int clearingId)
    {
        if (!engine.Board.TryGet(clearingId, out var c) || c.IsBurrow)
            return ActionResult.Fail("Bãi trống không tồn tại.");
        if (c.Warriors[Id] <= 0)
            return ActionResult.Fail("Phải có ít nhất 1 quân Liên Minh tại bãi để Organize.");
        if (c.HasToken(Id, TokenType.Sympathy))
            return ActionResult.Fail("Bãi này đã có token Sympathy rồi.");
        if (alliance.SympathySupply <= 0)
            return ActionResult.Fail("Đã hết token Sympathy trong kho.");
        if (c.HasToken(FactionId.MarquiseCat, TokenType.Keep) || c.IsLockedBySnareFor(Id))
            return ActionResult.Fail("Không thể đặt Sympathy tại bãi bị chặn bởi Keep/Snare.");

        c.Warriors[Id]--;
        alliance.WarriorSupply++;
        int trackIdx = Math.Clamp(alliance.SympathyPlaced, 0, AllianceState.SympathyVpTrack.Length - 1);
        int vp = AllianceState.SympathyVpTrack[trackIdx];
        c.Tokens.Add(new Token(Id, TokenType.Sympathy));
        alliance.SympathySupply--;
        alliance.OperationsRemaining--;

        if (vp > 0)
            engine.AwardVictoryPoints(Id, vp, $"Organize Sympathy tại Bãi #{c.Id}", c.Id);

        engine.AddLog($"✊ Liên Minh (Organize): chuyển 1 quân thành 1 Sympathy tại bãi #{c.Id} (+{vp} VP).");
        return ActionResult.Ok();
    }
}

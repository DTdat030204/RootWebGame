using Root.Core.Enums;
using Root.Core.Factions;
using Root.Core.Models;

namespace Root.Core.Rules;

public sealed record BattleResult(
    int RollHigh, int RollLow,
    int HitsOnDefender, int HitsOnAttacker,
    int AttackerPointsScored, int DefenderPointsScored,
    int AmbushHitsOnAttacker = 0);

/// <summary>Tùy chọn sử dụng thẻ bài chiến đấu (Ambush, Brutal Tactics, Armorers, Sappers) và Looters trong một trận đánh.</summary>
public sealed record BattleOptions(
    bool UseBrutalTactics = false,
    bool DiscardArmorers = false,
    bool DefenderDiscardArmorers = false,
    bool DefenderDiscardSappers = false,
    bool PlayDefenderAmbush = false,
    bool UseLooters = false,
    ItemType? TargetLootItem = null)
{
    public static BattleOptions FromAction(BattleAction b) =>
        new(b.UseBrutalTactics, b.DiscardArmorers, b.DefenderDiscardArmorers, b.DefenderDiscardSappers, b.PlayDefenderAmbush, b.UseLooters, b.TargetLootItem);
}

/// <summary>
/// Hệ thống giải quyết giao tranh dùng chung &amp; mở rộng cho mọi phe:
/// <list type="number">
/// <item><b>Trước tung xúc xắc (Pre-Roll):</b> kiểm tra Scouting Party; nếu phe Thủ có lá Ambush! khớp chất bãi trống thì cho phép tung Phục kích (2 Hit); nếu phe Công cũng có lá Ambush! khớp chất thì cho phép Phản phục kích (Counter-Ambush) để vô hiệu hoá.</item>
/// <item><b>Tung xúc xắc 12 mặt (0..3):</b> mặc định phe Công lấy số cao, phe Thủ lấy số thấp (hỗ trợ đảo qua <see cref="BattleModifiers.SwapDiceForDefender"/> cho phe mới); giới hạn Hit cơ bản theo số lính hiệu dụng trên sân (hoặc <see cref="BattleModifiers.MaxRollHitsCapOverride"/>).</item>
/// <item><b>Hiệu ứng &amp; thẻ bài sau xúc xắc:</b> Defenseless! (+1 Hit khi phe Thủ có 0 quân lính), nội tại phe (<see cref="IFactionLogic.GetBattleModifiers"/>), Brutal Tactics (+1 Hit công, Thủ +1 VP), Sappers (+1 Hit thủ), Armorers (bỏ qua toàn bộ Hit xúc xắc nhận vào).</item>
/// <item><b>Phân bổ sát thương:</b> Quân thường → Warlord → Công trình (+1 VP) → Token (+1 VP) → Plot (+1 VP).</item>
/// </list>
/// Khi <see cref="GameState.ManualPhaseFlow"/> bật (chơi trên giao diện Web/Online), trận đánh tự động tạm dừng ở đúng bước mà người chơi có thẻ phản ứng hợp lệ; nếu không ai có thẻ phản ứng thì giải quyết trọn gói ngay lập tức và xuất <see cref="GameState.LastCombat"/> cho màn hình VS.
/// </summary>
public static class BattleResolver
{
    public static ActionResult Validate(GameState state, FactionId attacker, int clearingId, FactionId defender)
    {
        if (attacker == defender) return ActionResult.Fail("Không thể tự tấn công chính mình.");
        if (!state.Clearings.TryGetValue(clearingId, out var c) || c.IsBurrow)
            return ActionResult.Fail("Bãi trống không tồn tại.");
        if (c.EffectiveWarriors(attacker) == 0)
            return ActionResult.Fail("Cần có quân lính tại bãi trống để tấn công.");
        if (!c.HasAnyPiece(defender))
            return ActionResult.Fail("Phe phòng thủ không có quân cờ ở đây.");
        return ActionResult.Ok();
    }

    /// <summary>
    /// Điểm vào chính từ <see cref="GameEngine.ResolveBattle"/>:
    /// - Ở chế độ tự động (unit test, <c>ManualPhaseFlow == false</c>): giải quyết tức thời 1 bước qua <see cref="Resolve"/>.
    /// - Ở chế độ tương tác (<c>ManualPhaseFlow == true</c>): mở phiên <see cref="CombatSessionState"/>, chỉ tạm dừng nếu phe Thủ/Công thực sự có lá bài phản ứng cần hỏi.
    /// </summary>
    public static BattleResult BeginOrResolve(
        GameState state,
        IDiceRoller dice,
        FactionId attacker,
        int clearingId,
        FactionId defender,
        IReadOnlyDictionary<FactionId, IFactionLogic>? factions = null,
        Action<GameEvent>? emit = null,
        BattleOptions? options = null)
    {
        if (!state.ManualPhaseFlow)
            return Resolve(state, dice, attacker, clearingId, defender, factions, emit, options);

        options ??= new BattleOptions();
        var c = state.Clearings[clearingId];
        var atkState = state.Factions[attacker];
        var defState = state.Factions[defender];
        bool hasScouting = atkState.HasCraftedEffect(CardEffectType.ScoutingParty);

        var session = new CombatSessionState
        {
            BattleId = ++state.CombatSequenceId,
            ClearingId = clearingId,
            ClearingSuit = c.Suit,
            Attacker = attacker,
            Defender = defender,
            AttackerWarriorsInitial = c.EffectiveWarriors(attacker),
            DefenderWarriorsInitial = c.EffectiveWarriors(defender),
            AttackerWarriorsAtRoll = c.EffectiveWarriors(attacker),
            DefenderWarriorsAtRoll = c.EffectiveWarriors(defender),
            IsDefenseless = c.EffectiveWarriors(defender) == 0,
            AttackerHasScoutingParty = hasScouting,
            UseBrutalTactics = options.UseBrutalTactics,
            AttackerDiscardArmorers = options.DiscardArmorers,
            DefenderDiscardArmorers = options.DefenderDiscardArmorers,
            DefenderDiscardSappers = options.DefenderDiscardSappers,
            IsLootingDeclared = options.UseLooters,
            ChosenLootItem = options.TargetLootItem
        };

        if (hasScouting && FindMatchingAmbushCards(defState, c.Suit).Count > 0)
        {
            session.Modifiers.Add(new CombatModifierTag("ScoutingParty", "Scouting Party (Miễn nhiễm Phục kích)", 0, true));
        }

        // Bước 0 (Hình 5): Nếu Chuột Lửa tấn công phe Thủ đang giữ trang bị và Hoard còn chỗ -> hỏi Loot the Defender? (No / Yes)
        if (attacker == FactionId.LordOfTheHundreds &&
            !options.UseLooters &&
            defState.Items.Count > 0 &&
            state.Hundreds.CanAddAnyItemToHoard)
        {
            session.Stage = CombatStage.AttackerDeclareLooters;
            session.AwaitingFaction = attacker;
            session.CandidateLootItems.AddRange(defState.Items.Distinct());
            session.ChosenLootItem = session.CandidateLootItems[0];
            state.PendingCombat = session;
            state.LastCombat = session;
            state.Log.Add($"🔥 Chuột Lửa tấn công {defender} tại bãi {clearingId} — chọn cướp trang bị (Looters) hay đánh thường?");
            emit?.Invoke(new CombatPromptedEvent(session.BattleId, clearingId, attacker, defender, session.Stage, attacker));
            return new BattleResult(0, 0, 0, 0, 0, 0);
        }

        // Bước 1: Kiểm tra cửa sổ Ambush! của phe Thủ
        var defAmbushes = hasScouting ? new List<Card>() : FindMatchingAmbushCards(defState, c.Suit);
        if (options.PlayDefenderAmbush && defAmbushes.Count > 0)
        {
            return ApplyDefenderAmbushChoice(state, dice, session, defAmbushes[0].Id, factions, emit);
        }

        if (defAmbushes.Count > 0)
        {
            session.Stage = CombatStage.DefenderAmbush;
            session.AwaitingFaction = defender;
            session.CandidateAmbushCardIds.AddRange(defAmbushes.Select(x => x.Id));
            state.PendingCombat = session;
            state.LastCombat = session;
            state.Log.Add($"⚔ {attacker} tấn công {defender} tại bãi {clearingId} — chờ {defender} phản ứng trước giao tranh.");
            emit?.Invoke(new CombatPromptedEvent(session.BattleId, clearingId, attacker, defender, session.Stage, defender));
            return new BattleResult(0, 0, 0, 0, 0, 0);
        }

        return RollAndContinueInteractive(state, dice, session, factions, emit);
    }

    public static ActionResult RespondInteractive(
        GameState state,
        IDiceRoller dice,
        RespondCombatAction reply,
        IReadOnlyDictionary<FactionId, IFactionLogic>? factions = null,
        Action<GameEvent>? emit = null)
    {
        if (state.PendingCombat is not { } session)
            return ActionResult.Fail("Hiện không có trận giao tranh nào đang chờ phản ứng.");
        if (session.AwaitingFaction != reply.Faction)
            return ActionResult.Fail($"Hiện đang chờ phản ứng từ phe {session.AwaitingFaction}.");

        var c = state.Clearings[session.ClearingId];
        var atkState = state.Factions[session.Attacker];
        var defState = state.Factions[session.Defender];

        switch (session.Stage)
        {
            case CombatStage.AttackerDeclareLooters:
            {
                bool loot = reply.DeclareLooters == true && defState.Items.Count > 0 && state.Hundreds.CanAddAnyItemToHoard;
                session.IsLootingDeclared = loot;
                if (loot)
                {
                    var chosen = reply.TargetLootItem.HasValue && defState.Items.Contains(reply.TargetLootItem.Value)
                        ? reply.TargetLootItem.Value
                        : defState.Items[0];
                    session.ChosenLootItem = chosen;
                    state.Log.Add($"🔥 Chuột Lửa tuyên bố Looters! (Không gây Hit xúc xắc — sẽ cướp {chosen} nếu kiểm soát bãi #{c.Id} sau trận).");
                }
                session.CandidateLootItems.Clear();

                var defAmbushesAfterLoot = session.AttackerHasScoutingParty
                    ? new List<Card>()
                    : FindMatchingAmbushCards(defState, c.Suit);
                if (defAmbushesAfterLoot.Count > 0)
                {
                    session.Stage = CombatStage.DefenderAmbush;
                    session.AwaitingFaction = session.Defender;
                    session.CandidateAmbushCardIds.Clear();
                    session.CandidateAmbushCardIds.AddRange(defAmbushesAfterLoot.Select(x => x.Id));
                    state.PendingCombat = session;
                    state.LastCombat = session;
                    emit?.Invoke(new CombatPromptedEvent(session.BattleId, c.Id, session.Attacker, session.Defender, session.Stage, session.Defender));
                    return ActionResult.Ok();
                }

                RollAndContinueInteractive(state, dice, session, factions, emit);
                return ActionResult.Ok();
            }

            case CombatStage.DefenderAmbush:
            {
                session.CandidateAmbushCardIds.Clear();
                if (reply.AmbushCardId is int cardId)
                {
                    var card = defState.Hand.FirstOrDefault(x => x.Id == cardId);
                    if (card is null || card.Effect != CardEffectType.Ambush || !card.Matches(c.Suit))
                        return ActionResult.Fail("Lá bài Phục kích (Ambush!) không hợp lệ với chất bãi trống này.");

                    ApplyDefenderAmbushChoice(state, dice, session, cardId, factions, emit);
                    return ActionResult.Ok();
                }

                // Phe Thủ chọn bỏ qua Ambush → tung xúc xắc
                RollAndContinueInteractive(state, dice, session, factions, emit);
                return ActionResult.Ok();
            }

            case CombatStage.AttackerCounterAmbush:
            {
                session.CandidateAmbushCardIds.Clear();
                if (reply.AmbushCardId is int foilCardId)
                {
                    var foilCard = atkState.Hand.FirstOrDefault(x => x.Id == foilCardId);
                    if (foilCard is null || foilCard.Effect != CardEffectType.Ambush || !foilCard.Matches(c.Suit))
                        return ActionResult.Fail("Lá bài Phản phục kích (Ambush!) không hợp lệ.");

                    atkState.Hand.Remove(foilCard);
                    state.DiscardCard(foilCard);
                    session.AttackerCounterAmbushCardName = foilCard.Name;
                    session.AmbushFoiled = true;
                    session.Modifiers.Add(new CombatModifierTag("CounterAmbush", $"Phản phục kích ({foilCard.Name})", 0, true));
                    state.Log.Add($"🛡 {session.Attacker} tung {foilCard.Name} vô hiệu hoá đòn Phục kích của {session.Defender}!");
                    emit?.Invoke(new PublicRevealEvent(state.AnnouncePublicCard(session.Attacker, foilCard, PublicRevealKind.CardPlayed, "Phản Phục kích (Ambush!)")));
                }
                else
                {
                    ExecuteAmbushDamageOnAttacker(state, c, session, emit);
                    if (c.EffectiveWarriors(session.Attacker) == 0)
                    {
                        return CompleteAmbushWipeoutResult(state, session, emit);
                    }
                }

                RollAndContinueInteractive(state, dice, session, factions, emit);
                return ActionResult.Ok();
            }

            case CombatStage.AttackerModifiers:
            {
                session.UseBrutalTactics = reply.UseBrutalTactics && session.CanChooseBrutalTactics;
                session.AttackerDiscardArmorers = reply.DiscardArmorers && session.CanChooseAttackerArmorers;
                session.CanChooseBrutalTactics = false;
                session.CanChooseAttackerArmorers = false;

                if (PromptDefenderPostRollIfAvailable(state, session, emit))
                    return ActionResult.Ok();

                FinalizeInteractiveDamage(state, session, factions, emit);
                return ActionResult.Ok();
            }

            case CombatStage.DefenderModifiers:
            {
                session.DefenderDiscardArmorers = reply.DiscardArmorers && session.CanChooseDefenderArmorers;
                session.DefenderDiscardSappers = reply.DiscardSappers && session.CanChooseDefenderSappers;
                session.CanChooseDefenderArmorers = false;
                session.CanChooseDefenderSappers = false;

                FinalizeInteractiveDamage(state, session, factions, emit);
                return ActionResult.Ok();
            }

            default:
                return ActionResult.Fail("Trận giao tranh này đã kết thúc.");
        }
    }

    /// <summary>
    /// Giải quyết trọn gói 1 lần gọi (giữ nguyên tương thích cho toàn bộ Unit Test và chế độ không tạm dừng).
    /// </summary>
    public static BattleResult Resolve(
        GameState state,
        IDiceRoller dice,
        FactionId attacker,
        int clearingId,
        FactionId defender,
        IReadOnlyDictionary<FactionId, IFactionLogic>? factions = null,
        Action<GameEvent>? emit = null,
        BattleOptions? options = null)
    {
        options ??= new BattleOptions();
        var c = state.Clearings[clearingId];
        var atkState = state.Factions[attacker];
        var defState = state.Factions[defender];
        bool hasScoutingParty = atkState.HasCraftedEffect(CardEffectType.ScoutingParty);

        var session = new CombatSessionState
        {
            BattleId = ++state.CombatSequenceId,
            ClearingId = clearingId,
            ClearingSuit = c.Suit,
            Attacker = attacker,
            Defender = defender,
            AttackerWarriorsInitial = c.EffectiveWarriors(attacker),
            DefenderWarriorsInitial = c.EffectiveWarriors(defender),
            UseBrutalTactics = options.UseBrutalTactics,
            AttackerDiscardArmorers = options.DiscardArmorers,
            DefenderDiscardArmorers = options.DefenderDiscardArmorers,
            DefenderDiscardSappers = options.DefenderDiscardSappers,
            AttackerHasScoutingParty = hasScoutingParty,
            IsLootingDeclared = options.UseLooters && attacker == FactionId.LordOfTheHundreds,
            ChosenLootItem = options.TargetLootItem
        };

        if (options.PlayDefenderAmbush && !hasScoutingParty)
        {
            var ambushCard = defState.Hand.FirstOrDefault(x => x.Effect == CardEffectType.Ambush && x.Matches(c.Suit));
            if (ambushCard is not null)
            {
                defState.Hand.Remove(ambushCard);
                state.DiscardCard(ambushCard);
                session.DefenderAmbushCardName = ambushCard.Name;
                ExecuteAmbushDamageOnAttacker(state, c, session, emit);
            }
        }

        // Nếu phe tấn công bị Ambush quét sạch toàn bộ quân trước khi lăn xúc xắc thì kết thúc trận ngay.
        if (c.EffectiveWarriors(attacker) == 0)
        {
            session.AttackerWarriorsAtRoll = 0;
            session.DefenderWarriorsAtRoll = c.EffectiveWarriors(defender);
            session.Stage = CombatStage.Resolved;
            session.AwaitingFaction = null;
            state.PendingCombat = null;
            state.LastCombat = session;
            emit?.Invoke(new BattleResolvedEvent(attacker, defender, clearingId, 0, 0, 0, session.AmbushHitsOnAttacker));
            return new BattleResult(0, 0, 0, session.AmbushHitsOnAttacker, 0, session.AmbushDefenderVpScored, session.AmbushHitsOnAttacker);
        }

        PerformDiceRoll(state, dice, session, factions);
        return FinalizeInteractiveDamage(state, session, factions, emit);
    }

    // ---------------------------------------------------------------- Internal Pipeline Helpers

    private static List<Card> FindMatchingAmbushCards(FactionState fs, Suit clearingSuit) =>
        fs.Hand.Where(x => x.Effect == CardEffectType.Ambush && x.Matches(clearingSuit)).ToList();

    private static BattleResult ApplyDefenderAmbushChoice(
        GameState state,
        IDiceRoller dice,
        CombatSessionState session,
        int ambushCardId,
        IReadOnlyDictionary<FactionId, IFactionLogic>? factions,
        Action<GameEvent>? emit)
    {
        var c = state.Clearings[session.ClearingId];
        var defState = state.Factions[session.Defender];
        var atkState = state.Factions[session.Attacker];

        var ambushCard = defState.Hand.First(x => x.Id == ambushCardId);
        defState.Hand.Remove(ambushCard);
        state.DiscardCard(ambushCard);
        session.DefenderAmbushCardName = ambushCard.Name;
        emit?.Invoke(new PublicRevealEvent(state.AnnouncePublicCard(session.Defender, ambushCard, PublicRevealKind.CardPlayed, "Phục kích (Ambush!)")));

        // Luật chuẩn Root: nếu phe Công cũng cầm lá Ambush! khớp chất trên tay thì được quyền Phản phục kích (Foil)!
        var counterCards = FindMatchingAmbushCards(atkState, c.Suit);
        if (counterCards.Count > 0)
        {
            session.Stage = CombatStage.AttackerCounterAmbush;
            session.AwaitingFaction = session.Attacker;
            session.CandidateAmbushCardIds.Clear();
            session.CandidateAmbushCardIds.AddRange(counterCards.Select(x => x.Id));
            state.PendingCombat = session;
            state.LastCombat = session;
            state.Log.Add($"⚡ {session.Defender} tung {ambushCard.Name} tại bãi {c.Id} — chờ {session.Attacker} quyết định Phản phục kích!");
            emit?.Invoke(new CombatPromptedEvent(session.BattleId, c.Id, session.Attacker, session.Defender, session.Stage, session.Attacker));
            return new BattleResult(0, 0, 0, 0, 0, 0);
        }

        ExecuteAmbushDamageOnAttacker(state, c, session, emit);
        if (c.EffectiveWarriors(session.Attacker) == 0)
        {
            CompleteAmbushWipeoutResult(state, session, emit);
            return new BattleResult(0, 0, 0, session.AmbushHitsOnAttacker, 0, session.AmbushDefenderVpScored, session.AmbushHitsOnAttacker);
        }

        return RollAndContinueInteractive(state, dice, session, factions, emit);
    }

    private static void ExecuteAmbushDamageOnAttacker(
        GameState state,
        Clearing c,
        CombatSessionState session,
        Action<GameEvent>? emit)
    {
        var defState = state.Factions[session.Defender];
        int ambushPiecePoints = ApplyHits(state, c, session.Attacker, 2, isDefender: false, emit);
        int ambushScored = ambushPiecePoints;
        if (session.Defender == FactionId.EyrieDynasty &&
            state.Eyrie.ActiveLeader == EyrieLeader.Despot &&
            ambushPiecePoints > 0)
        {
            ambushScored += 1;
            session.Modifiers.Add(new CombatModifierTag("Despot", "Despot (+1 VP phá công trình/token)", 0, false));
            state.Log.Add("🦅 Despot: Chim phá công trình/token địch bằng Ambush ⇒ +1 VP thưởng!");
        }
        defState.VictoryPoints += ambushScored;
        if (ambushScored > 0)
        {
            state.RecordFeedbackPopup(FeedbackPopupKind.VictoryPoints, session.Defender, ambushScored, $"+{ambushScored} VP · Phục kích Ambush tại Bãi #{session.ClearingId}", session.ClearingId);
            emit?.Invoke(new VictoryPointsScoredEvent(session.Defender, ambushScored, $"Phục kích Ambush tại Bãi #{session.ClearingId}", session.ClearingId));
        }
        session.AmbushHitsOnAttacker = 2;
        session.AmbushDefenderVpScored = ambushScored;
        session.DefenderVpScored += ambushScored;
        session.Modifiers.Add(new CombatModifierTag("Ambush", $"Ambush! ({session.DefenderAmbushCardName ?? "Phục kích"}: +2 Hit trước xúc xắc)", 2, false));
        state.Log.Add($"⚡ {session.Defender} kích hoạt phục kích ({session.DefenderAmbushCardName ?? "Ambush!"}) tại bãi {c.Id}: gây ngay 2 Hit trước khi tung xúc xắc!");
    }

    private static ActionResult CompleteAmbushWipeoutResult(
        GameState state,
        CombatSessionState session,
        Action<GameEvent>? emit)
    {
        var c = state.Clearings[session.ClearingId];
        session.AttackerWarriorsAtRoll = 0;
        session.DefenderWarriorsAtRoll = c.EffectiveWarriors(session.Defender);
        session.Stage = CombatStage.Resolved;
        session.AwaitingFaction = null;
        state.PendingCombat = null;
        state.LastCombat = session;
        state.Log.Add($"💥 Toàn bộ quân tấn công của {session.Attacker} tại bãi {c.Id} đã bị Phục kích quét sạch — trận đánh kết thúc!");
        emit?.Invoke(new BattleResolvedEvent(session.Attacker, session.Defender, c.Id, 0, 0, 0, session.AmbushHitsOnAttacker));
        return ActionResult.Ok();
    }

    private static BattleResult RollAndContinueInteractive(
        GameState state,
        IDiceRoller dice,
        CombatSessionState session,
        IReadOnlyDictionary<FactionId, IFactionLogic>? factions,
        Action<GameEvent>? emit)
    {
        PerformDiceRoll(state, dice, session, factions);

        var atkState = state.Factions[session.Attacker];
        bool canBrutal = !session.UseBrutalTactics && atkState.HasCraftedEffect(CardEffectType.BrutalTactics);
        bool canAtkArmorers = !session.AttackerDiscardArmorers &&
                              atkState.HasCraftedEffect(CardEffectType.Armorers) &&
                              session.DefenderRolledHits > 0;

        if (canBrutal || canAtkArmorers)
        {
            session.Stage = CombatStage.AttackerModifiers;
            session.AwaitingFaction = session.Attacker;
            session.CanChooseBrutalTactics = atkState.HasCraftedEffect(CardEffectType.BrutalTactics);
            session.CanChooseAttackerArmorers = atkState.HasCraftedEffect(CardEffectType.Armorers) && session.DefenderRolledHits > 0;
            UpdateLivePreviewTotals(state, session, factions);
            state.PendingCombat = session;
            state.LastCombat = session;
            emit?.Invoke(new CombatPromptedEvent(session.BattleId, session.ClearingId, session.Attacker, session.Defender, session.Stage, session.Attacker));
            return new BattleResult(session.RollHigh, session.RollLow, 0, session.AmbushHitsOnAttacker, 0, session.AmbushDefenderVpScored, session.AmbushHitsOnAttacker);
        }

        if (PromptDefenderPostRollIfAvailable(state, session, emit, factions))
        {
            return new BattleResult(session.RollHigh, session.RollLow, 0, session.AmbushHitsOnAttacker, 0, session.AmbushDefenderVpScored, session.AmbushHitsOnAttacker);
        }

        return FinalizeInteractiveDamage(state, session, factions, emit);
    }

    private static bool PromptDefenderPostRollIfAvailable(
        GameState state,
        CombatSessionState session,
        Action<GameEvent>? emit,
        IReadOnlyDictionary<FactionId, IFactionLogic>? factions = null)
    {
        var defState = state.Factions[session.Defender];
        bool canDefArmorers = !session.DefenderDiscardArmorers &&
                              defState.HasCraftedEffect(CardEffectType.Armorers) &&
                              session.AttackerRolledHits > 0;
        bool canDefSappers = !session.DefenderDiscardSappers &&
                             defState.HasCraftedEffect(CardEffectType.Sappers);

        if (!canDefArmorers && !canDefSappers) return false;

        session.Stage = CombatStage.DefenderModifiers;
        session.AwaitingFaction = session.Defender;
        session.CanChooseDefenderArmorers = defState.HasCraftedEffect(CardEffectType.Armorers) && session.AttackerRolledHits > 0;
        session.CanChooseDefenderSappers = defState.HasCraftedEffect(CardEffectType.Sappers);
        UpdateLivePreviewTotals(state, session, factions);
        state.PendingCombat = session;
        state.LastCombat = session;
        emit?.Invoke(new CombatPromptedEvent(session.BattleId, session.ClearingId, session.Attacker, session.Defender, session.Stage, session.Defender));
        return true;
    }

    private static void PerformDiceRoll(
        GameState state,
        IDiceRoller dice,
        CombatSessionState session,
        IReadOnlyDictionary<FactionId, IFactionLogic>? factions)
    {
        var c = state.Clearings[session.ClearingId];
        var (a, b) = dice.Roll();
        int high = Math.Max(a, b), low = Math.Min(a, b);

        var atkMod = factions is not null && factions.TryGetValue(session.Attacker, out var atkLogic)
            ? atkLogic.GetBattleModifiers(state, session.ClearingId, isAttacker: true)
            : default;
        var defMod = factions is not null && factions.TryGetValue(session.Defender, out var defLogic)
            ? defLogic.GetBattleModifiers(state, session.ClearingId, isAttacker: false)
            : default;

        int attackerWarriors = c.EffectiveWarriors(session.Attacker);
        int defenderWarriors = c.EffectiveWarriors(session.Defender);
        int attackerCap = atkMod.MaxRollHitsCapOverride ?? attackerWarriors;
        int defenderCap = defMod.MaxRollHitsCapOverride ?? defenderWarriors;

        bool swapDice = defMod.SwapDiceForDefender;
        int attackerDie = swapDice ? low : high;
        int defenderDie = swapDice ? high : low;

        session.DiceRolled = true;
        session.RollHigh = high;
        session.RollLow = low;
        session.AttackerDie = attackerDie;
        session.DefenderDie = defenderDie;
        session.AttackerWarriorsAtRoll = attackerWarriors;
        session.DefenderWarriorsAtRoll = defenderWarriors;
        session.AttackerRollCap = attackerCap;
        session.DefenderRollCap = defenderCap;
        session.IsDefenseless = defenderWarriors == 0;
        session.AttackerRolledHits = Math.Min(attackerDie, attackerCap);
        session.DefenderRolledHits = Math.Min(defenderDie, defenderCap);
    }

    private static void UpdateLivePreviewTotals(
        GameState state,
        CombatSessionState session,
        IReadOnlyDictionary<FactionId, IFactionLogic>? factions)
    {
        var atkMod = factions is not null && factions.TryGetValue(session.Attacker, out var atkLogic)
            ? atkLogic.GetBattleModifiers(state, session.ClearingId, isAttacker: true)
            : default;
        var defMod = factions is not null && factions.TryGetValue(session.Defender, out var defLogic)
            ? defLogic.GetBattleModifiers(state, session.ClearingId, isAttacker: false)
            : default;

        int rolledOnDef = (session.IsLootingDeclared || session.DefenderDiscardArmorers) ? 0 : session.AttackerRolledHits;
        int rolledOnAtk = session.AttackerDiscardArmorers ? 0 : session.DefenderRolledHits;
        int defless = session.IsDefenseless ? 1 : 0;
        int brutal = session.UseBrutalTactics ? 1 : 0;
        int sappers = session.DefenderDiscardSappers ? 1 : 0;

        int finalOnDef = Math.Max(0, rolledOnDef + defless + atkMod.BonusHitsDealt + brutal - defMod.HitsIgnored);
        int finalOnAtk = Math.Max(0, rolledOnAtk + defMod.BonusHitsDealt + sappers - atkMod.HitsIgnored);

        session.FinalHitsOnDefender = finalOnDef;
        session.FinalHitsOnAttacker = finalOnAtk;
        session.AttackerExtraHits = finalOnDef - session.AttackerRolledHits;
        session.DefenderExtraHits = finalOnAtk - session.DefenderRolledHits;
    }

    private static BattleResult FinalizeInteractiveDamage(
        GameState state,
        CombatSessionState session,
        IReadOnlyDictionary<FactionId, IFactionLogic>? factions,
        Action<GameEvent>? emit)
    {
        var c = state.Clearings[session.ClearingId];
        var atkState = state.Factions[session.Attacker];
        var defState = state.Factions[session.Defender];

        var atkMod = factions is not null && factions.TryGetValue(session.Attacker, out var atkLogic)
            ? atkLogic.GetBattleModifiers(state, session.ClearingId, isAttacker: true)
            : default;
        var defMod = factions is not null && factions.TryGetValue(session.Defender, out var defLogic)
            ? defLogic.GetBattleModifiers(state, session.ClearingId, isAttacker: false)
            : default;

        if (defMod.SwapDiceForDefender)
        {
            session.Modifiers.Add(new CombatModifierTag("Guerrilla", defMod.BonusLabel ?? "Guerrilla Warfare (Thủ lấy xúc xắc cao)", 0, false));
        }

        int rolledOnDefender = session.AttackerRolledHits;
        int rolledOnAttacker = session.DefenderRolledHits;

        if (session.IsLootingDeclared)
        {
            session.Modifiers.Add(new CombatModifierTag("Looters", $"Looters (Không gây {rolledOnDefender} Hit xúc xắc để cướp trang bị)", -rolledOnDefender, true));
            rolledOnDefender = 0;
        }

        if (session.AttackerDiscardArmorers && ConsumeCraftedCard(state, atkState, CardEffectType.Armorers) is { } atkArm)
        {
            session.Modifiers.Add(new CombatModifierTag("AtkArmorers", $"Armorers (Chặn {rolledOnAttacker} Hit xúc xắc)", -rolledOnAttacker, false));
            rolledOnAttacker = 0;
            state.Log.Add($"{session.Attacker} bỏ lá {atkArm.Name} để chặn toàn bộ hit xúc xắc nhận vào.");
            emit?.Invoke(new PublicRevealEvent(state.AnnouncePublicCard(session.Attacker, atkArm, PublicRevealKind.CardPlayed, "Kích hoạt Armorers")));
        }
        if (session.DefenderDiscardArmorers && ConsumeCraftedCard(state, defState, CardEffectType.Armorers) is { } defArm)
        {
            session.Modifiers.Add(new CombatModifierTag("DefArmorers", $"Armorers (Chặn {rolledOnDefender} Hit xúc xắc)", -rolledOnDefender, true));
            rolledOnDefender = 0;
            state.Log.Add($"{session.Defender} bỏ lá {defArm.Name} để chặn toàn bộ hit xúc xắc nhận vào.");
            emit?.Invoke(new PublicRevealEvent(state.AnnouncePublicCard(session.Defender, defArm, PublicRevealKind.CardPlayed, "Kích hoạt Armorers")));
        }

        if (session.IsDefenseless)
        {
            session.Modifiers.Add(new CombatModifierTag("Defenseless", "Defenseless! (+1 Hit)", 1, true));
        }

        if (atkMod.BonusHitsDealt > 0)
        {
            session.Modifiers.Add(new CombatModifierTag("AtkPassiveBonus", $"{atkMod.BonusLabel ?? "Kỹ năng phe Công"} (+{atkMod.BonusHitsDealt})", atkMod.BonusHitsDealt, true));
        }
        if (defMod.BonusHitsDealt > 0)
        {
            session.Modifiers.Add(new CombatModifierTag("DefPassiveBonus", $"{defMod.BonusLabel ?? "Kỹ năng phe Thủ"} (+{defMod.BonusHitsDealt})", defMod.BonusHitsDealt, false));
        }

        int brutalExtra = 0;
        int brutalGiftVp = 0;
        if (session.UseBrutalTactics && atkState.HasCraftedEffect(CardEffectType.BrutalTactics))
        {
            brutalExtra = 1;
            brutalGiftVp = 1;
            session.Modifiers.Add(new CombatModifierTag("BrutalTactics", "Brutal Tactics (+1 Hit, Thủ +1 VP)", 1, true));
            state.Log.Add($"{session.Attacker} dùng Brutal Tactics (+1 hit, nhưng {session.Defender} được +1 VP).");
        }

        int sapperExtra = 0;
        if (session.DefenderDiscardSappers && ConsumeCraftedCard(state, defState, CardEffectType.Sappers) is { } sapperCard)
        {
            sapperExtra = 1;
            session.Modifiers.Add(new CombatModifierTag("Sappers", "Sappers (+1 Hit phòng thủ)", 1, false));
            state.Log.Add($"{session.Defender} bỏ lá {sapperCard.Name} để gây thêm +1 hit phòng thủ.");
            emit?.Invoke(new PublicRevealEvent(state.AnnouncePublicCard(session.Defender, sapperCard, PublicRevealKind.CardPlayed, "Kích hoạt Sappers (+1 Hit)")));
        }

        if (defMod.HitsIgnored > 0)
        {
            session.Modifiers.Add(new CombatModifierTag("DefPassiveIgnore", $"{defMod.IgnoreLabel ?? "Giảm sát thương"} (−{defMod.HitsIgnored})", -defMod.HitsIgnored, true));
        }
        if (atkMod.HitsIgnored > 0)
        {
            session.Modifiers.Add(new CombatModifierTag("AtkPassiveIgnore", $"{atkMod.IgnoreLabel ?? "Giảm sát thương"} (−{atkMod.HitsIgnored})", -atkMod.HitsIgnored, false));
        }

        int rawHitsOnDefender = rolledOnDefender + (session.IsDefenseless ? 1 : 0) + atkMod.BonusHitsDealt + brutalExtra;
        int rawHitsOnAttacker = rolledOnAttacker + defMod.BonusHitsDealt + sapperExtra;

        int hitsOnDefender = Math.Max(0, rawHitsOnDefender - defMod.HitsIgnored);
        int hitsOnAttacker = Math.Max(0, rawHitsOnAttacker - atkMod.HitsIgnored);

        int attackerPiecePoints = ApplyHits(state, c, session.Defender, hitsOnDefender, isDefender: true, emit);
        int defenderPiecePoints = ApplyHits(state, c, session.Attacker, hitsOnAttacker, isDefender: false, emit);

        int attackerScored = attackerPiecePoints;
        if (session.Attacker == FactionId.EyrieDynasty &&
            state.Eyrie.ActiveLeader == EyrieLeader.Despot &&
            attackerPiecePoints > 0)
        {
            attackerScored += 1;
            session.Modifiers.Add(new CombatModifierTag("Despot", "Despot (+1 VP phá công trình/token)", 0, true));
            state.Log.Add("🦅 Despot: Chim phá công trình/token địch trong trận ⇒ +1 VP thưởng!");
        }

        int defenderScoredFromRoll = defenderPiecePoints + brutalGiftVp;
        if (session.Defender == FactionId.EyrieDynasty &&
            state.Eyrie.ActiveLeader == EyrieLeader.Despot &&
            defenderPiecePoints > 0 &&
            session.AmbushDefenderVpScored == 0)
        {
            defenderScoredFromRoll += 1;
            session.Modifiers.Add(new CombatModifierTag("Despot", "Despot (+1 VP phá công trình/token)", 0, false));
            state.Log.Add("🦅 Despot: Chim phá công trình/token địch khi phòng thủ ⇒ +1 VP thưởng!");
        }

        atkState.VictoryPoints += attackerScored;
        defState.VictoryPoints += defenderScoredFromRoll;
        if (attackerScored > 0)
        {
            state.RecordFeedbackPopup(FeedbackPopupKind.VictoryPoints, session.Attacker, attackerScored, $"+{attackerScored} VP · Giao tranh tại Bãi #{c.Id}", c.Id);
            emit?.Invoke(new VictoryPointsScoredEvent(session.Attacker, attackerScored, $"Giao tranh tại Bãi #{c.Id}", c.Id));
        }
        if (defenderScoredFromRoll > 0)
        {
            state.RecordFeedbackPopup(FeedbackPopupKind.VictoryPoints, session.Defender, defenderScoredFromRoll, $"+{defenderScoredFromRoll} VP · Phòng thủ tại Bãi #{c.Id}", c.Id);
            emit?.Invoke(new VictoryPointsScoredEvent(session.Defender, defenderScoredFromRoll, $"Phòng thủ tại Bãi #{c.Id}", c.Id));
        }

        // Kỹ năng Looters của Chuột Lửa: cuối trận nếu vẫn kiểm soát (Rule) bãi trống thì cướp 1 trang bị của phe Thủ đưa vào Hoard!
        if (session.IsLootingDeclared &&
            session.Attacker == FactionId.LordOfTheHundreds &&
            c.GetRuler() == FactionId.LordOfTheHundreds &&
            defState.Items.Count > 0 &&
            state.Hundreds.CanAddAnyItemToHoard)
        {
            ItemType loot = session.ChosenLootItem.HasValue && defState.Items.Contains(session.ChosenLootItem.Value)
                ? session.ChosenLootItem.Value
                : defState.Items[0];
            if (state.Hundreds.AddItemToHoard(loot))
            {
                defState.Items.Remove(loot);
                session.LootedItemAwarded = loot;
                session.Modifiers.Add(new CombatModifierTag("LootSuccess", $"Cướp thành công [{loot}] vào Hoard!", 0, true));
                state.Log.Add($"🔥 Chuột Lửa (Looters): kiểm soát bãi {c.Id} sau giao tranh ⇒ cướp trang bị [{loot}] từ {session.Defender} đưa vào Hoard!");
                emit?.Invoke(new LootersStolenEvent(session.Defender, loot, c.Id));
            }
        }

        session.FinalHitsOnDefender = hitsOnDefender;
        session.FinalHitsOnAttacker = hitsOnAttacker;
        session.AttackerExtraHits = hitsOnDefender - session.AttackerRolledHits;
        session.DefenderExtraHits = hitsOnAttacker - session.DefenderRolledHits;
        session.AttackerVpScored = attackerScored;
        session.DefenderVpScored = session.AmbushDefenderVpScored + defenderScoredFromRoll;
        session.Stage = CombatStage.Resolved;
        session.AwaitingFaction = null;

        state.PendingCombat = null;
        state.LastCombat = session;

        int totalHitsOnAttacker = hitsOnAttacker + session.AmbushHitsOnAttacker;
        state.Log.Add($"{session.Attacker} tấn công {session.Defender} tại bãi {c.Id}: xúc xắc {session.RollHigh}/{session.RollLow}, " +
                      $"gây {hitsOnDefender} hit, nhận {totalHitsOnAttacker} hit.");

        emit?.Invoke(new BattleResolvedEvent(
            session.Attacker, session.Defender, c.Id,
            session.RollHigh, session.RollLow,
            hitsOnDefender, totalHitsOnAttacker));

        return new BattleResult(
            session.RollHigh, session.RollLow,
            hitsOnDefender, totalHitsOnAttacker,
            session.AttackerVpScored, session.DefenderVpScored,
            session.AmbushHitsOnAttacker);
    }

    private static Card? ConsumeCraftedCard(GameState state, FactionState owner, CardEffectType effect)
    {
        var card = owner.CraftedCards.FirstOrDefault(x => x.Effect == effect);
        if (card is null) return null;
        owner.CraftedCards.Remove(card);
        state.DiscardCard(card);
        return card;
    }

    /// <summary>Loại quân cờ của <paramref name="victim"/>; trả về số VP đối thủ ghi được.</summary>
    private static int ApplyHits(GameState state, Clearing c, FactionId victim, int hits, bool isDefender, Action<GameEvent>? emit)
    {
        int points = 0;
        var fs = state.Factions[victim];

        // 1. Quân lính thường hấp thụ sát thương trước.
        int warriorLoss = Math.Min(hits, c.Warriors[victim]);
        if (warriorLoss > 0)
        {
            c.Warriors[victim] -= warriorLoss;
            hits -= warriorLoss;

            // Revenge của Tộc Thằn Lằn: lính tử trận khi phòng thủ chuyển sang hộp Acolytes thay vì về kho thường!
            if (isDefender && victim == FactionId.LizardCult && fs is LizardState lizard)
            {
                lizard.Acolytes += warriorLoss;
                int gained = warriorLoss;
                if (lizard.IsHatedOutcast && c.Suit == lizard.OutcastSuit && lizard.WarriorSupply > 0)
                {
                    lizard.WarriorSupply--;
                    lizard.Acolytes++;
                    gained++;
                }
                state.Log.Add($"Tộc Thằn Lằn (Revenge): {warriorLoss} lính tử trận phòng thủ ⇒ +{gained} Acolytes (tổng {lizard.Acolytes}).");
                emit?.Invoke(new AcolytesGainedEvent(gained, lizard.Acolytes, "Revenge khi phòng thủ"));
            }
            else
            {
                fs.WarriorSupply += warriorLoss;
                if (victim == FactionId.MarquiseCat)
                    PieceRemoval.TryTriggerFieldHospital(state, c, warriorLoss);
            }
        }

        // 2. Warlord chỉ bị hạ gục khi không còn quân thường của Chuột Lửa tại ô đó.
        if (hits > 0 && victim == FactionId.LordOfTheHundreds && c.HasWarlord)
        {
            c.HasWarlord = false;
            if (fs is HundredsState h) h.WarlordClearingId = null;
            state.Log.Add($"Chuột Lửa: Warlord tử trận tại bãi {c.Id}!");
            hits--;
        }

        // 3. Công trình (+1 VP mỗi công trình bị phá; kích hoạt Price of Failure hoặc Fear of the Faithful).
        while (hits > 0 && c.Buildings.FirstOrDefault(x => x.Owner == victim) is { } building)
        {
            PieceRemoval.DestroyBuilding(state, c, building, emit);
            points++;
            hits--;
        }

        // 4. Token thường (+1 VP mỗi token bị phá).
        while (hits > 0 && c.Tokens.FirstOrDefault(t => t.Owner == victim) is { } token)
        {
            PieceRemoval.DestroyToken(state, c, token);
            points++;
            hits--;
        }

        // 5. Plot token của Tộc Quạ (+1 VP mỗi Plot bị phá; Raid bị phá trong trận tự gọi quân ở bãi kề).
        if (victim == FactionId.CorvidConspiracy)
        {
            while (hits > 0 && c.Plots.FirstOrDefault() is { } plot)
            {
                PieceRemoval.DestroyPlot(state, c, plot, byExposure: false, emit);
                points++;
                hits--;
            }
        }

        return points;
    }
}

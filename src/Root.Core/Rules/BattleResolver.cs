using Root.Core.Enums;
using Root.Core.Factions;
using Root.Core.Models;

namespace Root.Core.Rules;

public sealed record BattleResult(
    int RollHigh, int RollLow,
    int HitsOnDefender, int HitsOnAttacker,
    int AttackerPointsScored, int DefenderPointsScored,
    int AmbushHitsOnAttacker = 0);

/// <summary>Tùy chọn sử dụng thẻ bài chiến đấu (Ambush, Brutal Tactics, Armorers, Sappers) trong một trận đánh.</summary>
public sealed record BattleOptions(
    bool UseBrutalTactics = false,
    bool DiscardArmorers = false,
    bool DefenderDiscardArmorers = false,
    bool DefenderDiscardSappers = false,
    bool PlayDefenderAmbush = false)
{
    public static BattleOptions FromAction(BattleAction b) =>
        new(b.UseBrutalTactics, b.DiscardArmorers, b.DefenderDiscardArmorers, b.DefenderDiscardSappers, b.PlayDefenderAmbush);
}

/// <summary>
/// Giải quyết trận đánh dùng chung cho mọi phe:
/// kẻ tấn công lấy xúc xắc cao, phòng thủ lấy xúc xắc thấp, số hit cơ bản tối đa bằng EffectiveWarriors
/// (bao gồm cả Warlord). Phòng thủ không có quân → +1 hit (Defenseless).
/// Hỗ trợ BattleModifiers (Moods / Embedded Agents) và thẻ chiến đấu 50 lá (Ambush!, Scouting Party, Brutal Tactics, Armorers, Sappers).
/// Hit loại quân lính thường trước, sau đó Warlord, công trình, rồi token / Plot. Mỗi công trình/token/Plot bị phá = +1 VP.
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

        int ambushHits = 0;
        bool hasScoutingParty = atkState.HasCraftedEffect(CardEffectType.ScoutingParty);
        if (options.PlayDefenderAmbush && !hasScoutingParty)
        {
            var ambushCard = defState.Hand.FirstOrDefault(x => x.Effect == CardEffectType.Ambush && x.Matches(c.Suit));
            if (ambushCard is not null)
            {
                defState.Hand.Remove(ambushCard);
                state.DiscardCard(ambushCard);
                int ambushScored = ApplyHits(state, c, attacker, 2, isDefender: false, emit);
                defState.VictoryPoints += ambushScored;
                ambushHits = 2;
                state.Log.Add($"{defender} kích hoạt phục kích ({ambushCard.Name}) tại bãi {clearingId}: gây 2 hit trước khi tung xúc xắc!");
            }
        }

        // Nếu phe tấn công bị Ambush quét sạch toàn bộ quân trước khi lăn xúc xắc thì kết thúc trận ngay.
        if (c.EffectiveWarriors(attacker) == 0)
        {
            emit?.Invoke(new BattleResolvedEvent(attacker, defender, clearingId, 0, 0, 0, ambushHits));
            return new BattleResult(0, 0, 0, ambushHits, 0, 0, ambushHits);
        }

        var (a, b) = dice.Roll();
        int high = Math.Max(a, b), low = Math.Min(a, b);

        var atkMod = factions is not null && factions.TryGetValue(attacker, out var atkLogic)
            ? atkLogic.GetBattleModifiers(state, clearingId, isAttacker: true)
            : default;
        var defMod = factions is not null && factions.TryGetValue(defender, out var defLogic)
            ? defLogic.GetBattleModifiers(state, clearingId, isAttacker: false)
            : default;

        int attackerWarriors = c.EffectiveWarriors(attacker);
        int defenderWarriors = c.EffectiveWarriors(defender);

        int rolledOnDefender = Math.Min(high, attackerWarriors);
        int rolledOnAttacker = Math.Min(low, defenderWarriors);

        if (options.DiscardArmorers && ConsumeCraftedCard(state, atkState, CardEffectType.Armorers) is { } atkArm)
        {
            rolledOnAttacker = 0;
            state.Log.Add($"{attacker} bỏ lá {atkArm.Name} để chặn toàn bộ hit xúc xắc nhận vào.");
        }
        if (options.DefenderDiscardArmorers && ConsumeCraftedCard(state, defState, CardEffectType.Armorers) is { } defArm)
        {
            rolledOnDefender = 0;
            state.Log.Add($"{defender} bỏ lá {defArm.Name} để chặn toàn bộ hit xúc xắc nhận vào.");
        }

        int brutalExtra = 0;
        int brutalGiftVp = 0;
        if (options.UseBrutalTactics && atkState.HasCraftedEffect(CardEffectType.BrutalTactics))
        {
            brutalExtra = 1;
            brutalGiftVp = 1;
            state.Log.Add($"{attacker} dùng Brutal Tactics (+1 hit, nhưng {defender} được +1 VP).");
        }

        int sapperExtra = 0;
        if (options.DefenderDiscardSappers && ConsumeCraftedCard(state, defState, CardEffectType.Sappers) is { } sapperCard)
        {
            sapperExtra = 1;
            state.Log.Add($"{defender} bỏ lá {sapperCard.Name} để gây thêm +1 hit phòng thủ.");
        }

        int rawHitsOnDefender = rolledOnDefender + (defenderWarriors == 0 ? 1 : 0) + atkMod.BonusHitsDealt + brutalExtra;
        int rawHitsOnAttacker = rolledOnAttacker + defMod.BonusHitsDealt + sapperExtra;

        int hitsOnDefender = Math.Max(0, rawHitsOnDefender - defMod.HitsIgnored);
        int hitsOnAttacker = Math.Max(0, rawHitsOnAttacker - atkMod.HitsIgnored);

        int attackerScored = ApplyHits(state, c, defender, hitsOnDefender, isDefender: true, emit);
        int defenderScored = ApplyHits(state, c, attacker, hitsOnAttacker, isDefender: false, emit) + brutalGiftVp;

        atkState.VictoryPoints += attackerScored;
        defState.VictoryPoints += defenderScored;

        emit?.Invoke(new BattleResolvedEvent(attacker, defender, clearingId, high, low, hitsOnDefender, hitsOnAttacker + ambushHits));
        return new BattleResult(high, low, hitsOnDefender, hitsOnAttacker + ambushHits, attackerScored, defenderScored, ambushHits);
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

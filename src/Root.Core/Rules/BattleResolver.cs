using Root.Core.Enums;
using Root.Core.Factions;
using Root.Core.Models;

namespace Root.Core.Rules;

public sealed record BattleResult(
    int RollHigh, int RollLow,
    int HitsOnDefender, int HitsOnAttacker,
    int AttackerPointsScored, int DefenderPointsScored);

/// <summary>
/// Giải quyết trận đánh dùng chung cho mọi phe:
/// kẻ tấn công lấy xúc xắc cao, phòng thủ lấy xúc xắc thấp, số hit cơ bản tối đa bằng EffectiveWarriors
/// (bao gồm cả Warlord). Phòng thủ không có quân → +1 hit (Defenseless). Hỗ trợ BattleModifiers (Moods / Embedded Agents).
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
        Action<GameEvent>? emit = null)
    {
        var c = state.Clearings[clearingId];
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

        int rawHitsOnDefender = Math.Min(high, attackerWarriors) + (defenderWarriors == 0 ? 1 : 0) + atkMod.BonusHitsDealt;
        int rawHitsOnAttacker = Math.Min(low, defenderWarriors) + defMod.BonusHitsDealt;

        int hitsOnDefender = Math.Max(0, rawHitsOnDefender - defMod.HitsIgnored);
        int hitsOnAttacker = Math.Max(0, rawHitsOnAttacker - atkMod.HitsIgnored);

        int attackerScored = ApplyHits(state, c, defender, hitsOnDefender, isDefender: true, emit);
        int defenderScored = ApplyHits(state, c, attacker, hitsOnAttacker, isDefender: false, emit);

        state.Factions[attacker].VictoryPoints += attackerScored;
        state.Factions[defender].VictoryPoints += defenderScored;

        emit?.Invoke(new BattleResolvedEvent(attacker, defender, clearingId, high, low, hitsOnDefender, hitsOnAttacker));
        return new BattleResult(high, low, hitsOnDefender, hitsOnAttacker, attackerScored, defenderScored);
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
